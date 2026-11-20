using System.Collections.Concurrent;
using System.Threading.Channels;
using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler;

public sealed class Crawler : IDisposable
{
    internal Crawler(IUrlFilter urlFilter, IUrlNormalizer urlNormalizer, ILinkExtractor linkExtractor, ICompletionCheck completionCheck, IErrorHandler errorHandler)
    {
        UrlFilter = urlFilter;
        UrlNormalizer = urlNormalizer;
        LinkExtractor = linkExtractor;
        CompletionCheck = completionCheck;
        ErrorHandler = errorHandler;

        // The request timeout is applied per request, so that it also covers reading the response body.
        HttpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>
    /// Gets the timeout applied to each HTTP request, including reading the response body.
    /// </summary>
    public static TimeSpan RequestTimeout { get; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets the <c>User-Agent</c> header value sent with each request.
    /// </summary>
    public static string UserAgent { get; } = "DungeonCrawler/1.0";

    /// <summary>
    /// Gets the maximum number of pages processed at the same time.
    /// </summary>
    public static int MaxDegreeOfParallelism { get; } = Environment.ProcessorCount;

    private HttpClient HttpClient { get; }
    private IUrlFilter UrlFilter { get; }
    private IUrlNormalizer UrlNormalizer { get; }
    private ILinkExtractor LinkExtractor { get; }
    private ICompletionCheck CompletionCheck { get; }
    private IErrorHandler ErrorHandler { get; }

    public async Task<List<CrawlResult>> CrawlAsync(Uri startUrl, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(startUrl);

        if (!startUrl.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(startUrl));

        var crawledPages = new ConcurrentQueue<CrawlResult>();
        var context = new CrawlContext(startUrl, crawledPages);

        var visitedUrls = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        visitedUrls.TryAdd(UrlNormalizer.Normalize(startUrl), 0);

        // Unbounded, because every worker also writes: with a full bounded channel all workers could wait on a write and none would read.
        var channel = Channel.CreateUnbounded<Uri>();

        // Counts URLs until their page is fully processed, not only while they wait in the channel: an empty channel does not
        // end the crawl while a page in progress can still add links. Decremented in finally, so an exception cannot leave it above zero.
        var pendingUrls = 1;
        channel.Writer.TryWrite(startUrl);

        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = cancellationToken };

        await Parallel.ForEachAsync(channel.Reader.ReadAllAsync(cancellationToken), options, async (url, token) =>
        {
            try
            {
                var page = await FetchPageAsync(url, context, visitedUrls, token);

                if (page is null)
                    return;

                if (page.Error is not null)
                    ErrorHandler.Handle(page.FinalUrl, page.Error);

                var links = new HashSet<string>(StringComparer.Ordinal);

                foreach (var link in page.Links)
                {
                    var normalizedLink = UrlNormalizer.Normalize(link);

                    if (!links.Add(normalizedLink))
                        continue;

                    if (!UrlFilter.IsAllowedToCrawl(link, context))
                        continue;

                    if (!visitedUrls.TryAdd(normalizedLink, 0))
                        continue;

                    Interlocked.Increment(ref pendingUrls);
                    channel.Writer.TryWrite(link);
                }

                crawledPages.Enqueue(new CrawlResult(UrlNormalizer.Normalize(page.FinalUrl), links));

                if (CompletionCheck.IsComplete(context))
                    channel.Writer.TryComplete();
            }
            finally
            {
                if (Interlocked.Decrement(ref pendingUrls) == 0)
                    channel.Writer.TryComplete();
            }
        });

        return [.. crawledPages];
    }

    public void Dispose() => HttpClient.Dispose();

    /// <summary>
    /// Fetches a page and extracts its links. A failed request, a timeout, an error status code and unreadable content make the page fail to load;
    /// any other exception, including a cancellation requested by the caller, propagates.
    /// </summary>
    /// <param name="url">The URL to fetch.</param>
    /// <param name="context">The crawl context the final (post-redirect) URL is checked against.</param>
    /// <param name="visitedUrls">The normalized URLs that are queued or fetched; the final URL of a redirect is added.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The fetched page, or <see langword="null"/> when the request was redirected to a URL the filter does not allow or to a URL that is already known.
    /// A page that failed to load has no links and carries the error.
    /// </returns>
    private async Task<Page?> FetchPageAsync(Uri url, CrawlContext context, ConcurrentDictionary<string, byte> visitedUrls, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        HttpResponseMessage response;

        try
        {
            response = await HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        }
        catch (HttpRequestException exception)
        {
            return new Page(url, [], exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new Page(url, [], exception);
        }

        using (response)
        {
            var finalUrl = response.RequestMessage?.RequestUri ?? url;

            if (!UrlFilter.IsAllowedToCrawl(finalUrl, context))
                return null;

            var normalizedFinalUrl = UrlNormalizer.Normalize(finalUrl);

            if (normalizedFinalUrl != UrlNormalizer.Normalize(url) && !visitedUrls.TryAdd(normalizedFinalUrl, 0))
                return null;

            if (!response.IsSuccessStatusCode)
            {
                var message = $"Response status code does not indicate success: {(int)response.StatusCode} ({response.ReasonPhrase}).";
                var statusCodeError = new HttpRequestException(message, inner: null, response.StatusCode);

                return new Page(finalUrl, [], statusCodeError);
            }

            var isHtml = string.Equals(response.Content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase);

            if (!isHtml)
                return new Page(finalUrl, []);

            return await FetchLinksFormPageAsync(timeout, response, finalUrl, cancellationToken);
        }
    }

    private async Task<Page?> FetchLinksFormPageAsync(CancellationTokenSource timeout, HttpResponseMessage response, Uri finalUrl, CancellationToken cancellationToken)
    {
        try
        {
            var links = await LinkExtractor.ExtractAsync(response.Content, finalUrl, timeout.Token);

            return new Page(finalUrl, links);
        }
        catch (InvalidOperationException exception)
        {
            return new Page(finalUrl, [], exception);
        }
        catch (HttpRequestException exception)
        {
            return new Page(finalUrl, [], exception);
        }
        catch (IOException exception)
        {
            return new Page(finalUrl, [], exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new Page(finalUrl, [], exception);
        }
    }

    /// <summary>
    /// A fetched page.
    /// </summary>
    /// <param name="FinalUrl">The URL after redirects; the requested URL when no response was received.</param>
    /// <param name="Links">The links of the page; empty for non-HTML content and for a page that failed to load.</param>
    /// <param name="Error">The error that made the page fail to load, or <see langword="null"/> when it loaded.</param>
    private sealed record Page(Uri FinalUrl, IReadOnlyList<Uri> Links, Exception? Error = null);
}
