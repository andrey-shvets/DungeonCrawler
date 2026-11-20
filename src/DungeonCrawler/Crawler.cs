using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler;

public sealed class Crawler : IDisposable
{
    internal Crawler(IUrlFilter urlFilter, IUrlNormalizer urlNormalizer, ILinkExtractor linkExtractor, ICompletionCheck completionCheck, IProgressHandler progressHandler)
    {
        if (!IncludesVisitedUrlFilter(urlFilter))
            throw new ArgumentException($"The URL filter must include a {nameof(VisitedUrlFilter)}; without it, a site with cyclic links is crawled endlessly.", nameof(urlFilter));

        UrlFilter = urlFilter;
        UrlNormalizer = urlNormalizer;
        LinkExtractor = linkExtractor;
        CompletionCheck = completionCheck;
        ProgressHandler = progressHandler;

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
    public static string UserAgent { get; } = "DungeonCrawler/0.42";

    /// <summary>
    /// Gets the maximum number of pages processed at the same time.
    /// </summary>
    public static int MaxDegreeOfParallelism { get; } = Environment.ProcessorCount;

    /// <summary>
    /// Gets the reason passed to <see cref="IProgressHandler.OnCrawlFinished"/> when no completion condition was met.
    /// </summary>
    public static string AllPagesCrawledReason { get; } = "All reachable pages crawled";

    /// <summary>
    /// Gets the reason passed to <see cref="IProgressHandler.OnCrawlFinished"/> when the URL filter rejects the start URL.
    /// </summary>
    public static string StartUrlNotAllowedReason { get; } = "Start URL not allowed by the URL filter";

    private HttpClient HttpClient { get; }
    private IUrlFilter UrlFilter { get; }
    private IUrlNormalizer UrlNormalizer { get; }
    private ILinkExtractor LinkExtractor { get; }
    private ICompletionCheck CompletionCheck { get; }
    private IProgressHandler ProgressHandler { get; }

    public async Task<List<CrawlResult>> CrawlAsync(Uri startUrl, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(startUrl);

        if (!startUrl.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(startUrl));

        var crawledPages = new ConcurrentQueue<CrawlResult>();
        var errors = new ConcurrentQueue<CrawlError>();
        var context = new CrawlContext(startUrl, crawledPages, errors, new ConcurrentDictionary<string, byte>(StringComparer.Ordinal), Stopwatch.GetTimestamp());

        ProgressHandler.OnCrawlStarted(context);

        if (!await UrlFilter.IsAllowedToCrawlAsync(startUrl, context, cancellationToken))
        {
            ProgressHandler.OnCrawlFinished(context, StartUrlNotAllowedReason);

            return [];
        }

        // Unbounded, because every worker also writes: with a full bounded channel all workers could wait on a write and none would read.
        var channel = Channel.CreateUnbounded<Uri>();

        // Counts URLs until their page is fully processed, not only while they wait in the channel: an empty channel does not
        // end the crawl while a page in progress can still add links. Decremented in finally, so an exception cannot leave it above zero.
        var pendingUrls = 1;
        string? completionReason = null;
        channel.Writer.TryWrite(startUrl);

        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = cancellationToken };

        await Parallel.ForEachAsync(channel.Reader.ReadAllAsync(cancellationToken), options, async (url, token) =>
        {
            try
            {
                var page = await FetchPageAsync(url, context, token);

                if (page is null)
                    return;

                if (page.Error is not null)
                    errors.Enqueue(new CrawlError(page.FinalUrl, page.Error));

                var links = new HashSet<string>(StringComparer.Ordinal);

                foreach (var link in page.Links)
                {
                    var normalizedLink = UrlNormalizer.Normalize(link);

                    if (!links.Add(normalizedLink))
                        continue;

                    if (!await UrlFilter.IsAllowedToCrawlAsync(link, context, token))
                        continue;

                    Interlocked.Increment(ref pendingUrls);
                    channel.Writer.TryWrite(link);
                }

                crawledPages.Enqueue(new CrawlResult(UrlNormalizer.Normalize(page.FinalUrl), links));
                ProgressHandler.OnPageFetched(page, context);

                var completion = CompletionCheck.CheckCompletion(context);

                if (completion.IsComplete)
                {
                    Interlocked.CompareExchange(ref completionReason, completion.Description, null);
                    channel.Writer.TryComplete();
                }
            }
            finally
            {
                if (Interlocked.Decrement(ref pendingUrls) == 0)
                    channel.Writer.TryComplete();
            }
        });

        ProgressHandler.OnCrawlFinished(context, completionReason ?? AllPagesCrawledReason);

        return [.. crawledPages];
    }

    public void Dispose() => HttpClient.Dispose();

    private static bool IncludesVisitedUrlFilter(IUrlFilter urlFilter) =>
        urlFilter is VisitedUrlFilter || urlFilter is CompositeUrlFilter compositeUrlFilter && compositeUrlFilter.Includes<VisitedUrlFilter>();

    /// <summary>
    /// Fetches a page and extracts its links. A failed request, a timeout, an error status code and unreadable content make the page fail to load;
    /// any other exception, including a cancellation requested by the caller, propagates.
    /// </summary>
    /// <param name="url">The URL to fetch.</param>
    /// <param name="context">The crawl context the final URL of a redirect is checked against.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The fetched page, or <see langword="null"/> when the request was redirected to a URL the filter does not allow.
    /// A page that failed to load has no links and carries the error.
    /// </returns>
    private async Task<FetchedPage?> FetchPageAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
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
            return new FetchedPage(url, [], exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new FetchedPage(url, [], exception);
        }

        using (response)
        {
            var finalUrl = response.RequestMessage?.RequestUri ?? url;

            if (UrlNormalizer.Normalize(finalUrl) != UrlNormalizer.Normalize(url) && !await UrlFilter.IsAllowedToCrawlAsync(finalUrl, context, cancellationToken))
                return null;

            if (!response.IsSuccessStatusCode)
            {
                var message = $"Response status code does not indicate success: {(int)response.StatusCode} ({response.ReasonPhrase}).";
                var statusCodeError = new HttpRequestException(message, inner: null, response.StatusCode);

                return new FetchedPage(finalUrl, [], statusCodeError);
            }

            var isHtml = string.Equals(response.Content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase);

            if (!isHtml)
                return new FetchedPage(finalUrl, []);

            return await FetchLinksFormPageAsync(timeout, response, finalUrl, cancellationToken);
        }
    }

    private async Task<FetchedPage?> FetchLinksFormPageAsync(CancellationTokenSource timeout, HttpResponseMessage response, Uri finalUrl, CancellationToken cancellationToken)
    {
        try
        {
            var links = await LinkExtractor.ExtractAsync(response.Content, finalUrl, timeout.Token);

            return new FetchedPage(finalUrl, links);
        }
        catch (InvalidOperationException exception)
        {
            return new FetchedPage(finalUrl, [], exception);
        }
        catch (HttpRequestException exception)
        {
            return new FetchedPage(finalUrl, [], exception);
        }
        catch (IOException exception)
        {
            return new FetchedPage(finalUrl, [], exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new FetchedPage(finalUrl, [], exception);
        }
    }
}
