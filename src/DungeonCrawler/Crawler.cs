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
        HttpClient = new HttpClient { Timeout = RequestTimeout };
    }

    /// <summary>
    /// Gets the timeout applied to each HTTP request.
    /// </summary>
    public static TimeSpan RequestTimeout { get; } = TimeSpan.FromSeconds(5);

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

        var crawledPages = new List<CrawlResult>();
        var context = new CrawlContext(startUrl, crawledPages);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<Uri>();
        queue.Enqueue(startUrl);

        while (queue.Count > 0)
        {
            var url = queue.Dequeue();
            var visitedKey = UrlNormalizer.ToVisitedKey(url);

            if (!visited.Add(visitedKey))
                continue;

            var page = await FetchPageAsync(url, context, cancellationToken);

            if (page is null)
                continue;

            var finalVisitedKey = UrlNormalizer.ToVisitedKey(page.FinalUrl);

            // A redirect to an already visited page would report that page twice.
            if (finalVisitedKey != visitedKey && !visited.Add(finalVisitedKey))
                continue;

            var links = new List<string>();
            var seenLinks = new HashSet<string>(StringComparer.Ordinal);

            foreach (var link in LinkExtractor.Extract(page.Html, page.FinalUrl))
            {
                var normalizedLink = UrlNormalizer.Normalize(link);

                if (!seenLinks.Add(normalizedLink))
                    continue;

                links.Add(normalizedLink);

                if (UrlFilter.IsAllowed(link, context) && !visited.Contains(UrlNormalizer.ToVisitedKey(link)))
                    queue.Enqueue(link);
            }

            crawledPages.Add(new CrawlResult(UrlNormalizer.Normalize(page.FinalUrl), links));

            if (CompletionCheck.IsComplete(context))
                break;
        }

        return crawledPages;
    }

    public void Dispose() => HttpClient.Dispose();

    /// <summary>
    /// Fetches a page and reads its HTML content.
    /// </summary>
    /// <param name="url">The URL to fetch.</param>
    /// <param name="context">The crawl context the final (post-redirect) URL is checked against.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The fetched page, or <see langword="null"/> when the request was redirected to a URL the filter does not allow.</returns>
    private async Task<Page?> FetchPageAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await HttpClient.GetAsync(url, cancellationToken);
            var finalUrl = response.RequestMessage?.RequestUri ?? url;

            if (!UrlFilter.IsAllowed(finalUrl, context))
                return null;

            response.EnsureSuccessStatusCode();

            var isHtml = string.Equals(response.Content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase);
            var html = isHtml ? await response.Content.ReadAsStringAsync(cancellationToken) : string.Empty;

            return new Page(finalUrl, html);
        }
        catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            ErrorHandler.Handle(url, exception);

            return new Page(url, string.Empty);
        }
    }

    private sealed record Page(Uri FinalUrl, string Html);
}
