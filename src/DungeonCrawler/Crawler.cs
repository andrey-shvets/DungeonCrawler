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
    internal Crawler(IUrlFilter urlFilter, IUrlNormalizer urlNormalizer, ILinkExtractor linkExtractor, ICompletionCheck completionCheck, IProgressHandler progressHandler, CrawlerConfiguration configuration)
    {
        if (!IncludesVisitedUrlFilter(urlFilter))
            throw new ArgumentException($"The URL filter must include a {nameof(VisitedUrlFilter)}; without it, a site with cyclic links is crawled endlessly.", nameof(urlFilter));

        UrlFilter = urlFilter;
        UrlNormalizer = urlNormalizer;
        LinkExtractor = linkExtractor;
        CompletionCheck = completionCheck;
        ProgressHandler = progressHandler;
        Configuration = configuration;

        HttpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd(configuration.UserAgent);
    }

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
    private CrawlerConfiguration Configuration { get; }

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

        var channel = Channel.CreateUnbounded<string>();

        context.AddPendingUrl();
        var isCompleted = false;
        string? completionReason = null;
        channel.Writer.TryWrite(UrlNormalizer.Normalize(startUrl));

        var options = new ParallelOptions { MaxDegreeOfParallelism = Configuration.MaxDegreeOfParallelism, CancellationToken = cancellationToken };

        await Parallel.ForEachAsync(channel.Reader.ReadAllAsync(cancellationToken), options, async (normalizedUrl, token) =>
        {
            try
            {
                if (Volatile.Read(ref isCompleted))
                    return;

                var page = await FetchPageAsync(new Uri(normalizedUrl), normalizedUrl, context, token);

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

                    context.AddPendingUrl();
                    channel.Writer.TryWrite(normalizedLink);
                }

                crawledPages.Enqueue(new CrawlResult(UrlNormalizer.Normalize(page.FinalUrl), links));
                ProgressHandler.OnPageFetched(page, context);

                var completion = CompletionCheck.CheckCompletion(context);

                if (completion.IsComplete)
                {
                    Interlocked.CompareExchange(ref completionReason, completion.Description, null);
                    Volatile.Write(ref isCompleted, true);
                    channel.Writer.TryComplete();
                }
            }
            finally
            {
                if (context.RemovePendingUrl() == 0)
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
    /// <param name="normalizedUrl">The normalized form of <paramref name="url"/>.</param>
    /// <param name="context">The crawl context the final URL of a redirect is checked against.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The fetched page, or <see langword="null"/> when the request was redirected to a URL the filter does not allow.
    /// A page that failed to load has no links and carries the error.
    /// </returns>
    private async Task<FetchedPage?> FetchPageAsync(Uri url, string normalizedUrl, CrawlContext context, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Configuration.RequestTimeout);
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

            if (UrlNormalizer.Normalize(finalUrl) != normalizedUrl && !await UrlFilter.IsAllowedToCrawlAsync(finalUrl, context, cancellationToken))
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

            return await FetchLinksFormPageAsync(response, finalUrl, timeout.Token, cancellationToken);
        }
    }

    private async Task<FetchedPage?> FetchLinksFormPageAsync(HttpResponseMessage response, Uri finalUrl, CancellationToken timeoutToken, CancellationToken cancellationToken)
    {
        try
        {
            var links = await LinkExtractor.ExtractAsync(response.Content, finalUrl, timeoutToken);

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
