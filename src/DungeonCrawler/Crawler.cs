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
            var isRedirected = finalVisitedKey != visitedKey;

            // Skip the page when the request was redirected to a page that is already visited.
            if (isRedirected && !visited.Add(finalVisitedKey))
                continue;

            if (page.Error is not null)
                ErrorHandler.Handle(page.FinalUrl, page.Error);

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

    /// <summary>
    /// Fetches a page and reads its HTML content. A failed request, a timeout, an error status code and unreadable content make the page fail to load;
    /// any other exception, including a cancellation requested by the caller, propagates.
    /// </summary>
    /// <param name="url">The URL to fetch.</param>
    /// <param name="context">The crawl context the final (post-redirect) URL is checked against.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The fetched page, or <see langword="null"/> when the request was redirected to a URL the filter does not allow.
    /// A page that failed to load has empty HTML and carries the error.
    /// </returns>
    private async Task<Page?> FetchPageAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;

        try
        {
            response = await HttpClient.GetAsync(url, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            return new Page(url, string.Empty, exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout elapsed; a cancellation requested by the caller propagates.
            return new Page(url, string.Empty, exception);
        }

        using (response)
        {
            var finalUrl = response.RequestMessage?.RequestUri ?? url;

            if (!UrlFilter.IsAllowed(finalUrl, context))
                return null;

            if (!response.IsSuccessStatusCode)
            {
                var message = $"Response status code does not indicate success: {(int)response.StatusCode} ({response.ReasonPhrase}).";
                var statusCodeError = new HttpRequestException(message, inner: null, response.StatusCode);

                return new Page(finalUrl, string.Empty, statusCodeError);
            }

            var isHtml = string.Equals(response.Content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase);

            if (!isHtml)
                return new Page(finalUrl, string.Empty);

            try
            {
                var html = await response.Content.ReadAsStringAsync(cancellationToken);

                return new Page(finalUrl, html);
            }
            catch (InvalidOperationException exception)
            {
                // Thrown when the charset in the Content-Type header is not supported.
                return new Page(finalUrl, string.Empty, exception);
            }
        }
    }

    /// <summary>
    /// A fetched page.
    /// </summary>
    /// <param name="FinalUrl">The URL after redirects; the requested URL when no response was received.</param>
    /// <param name="Html">The HTML content; empty for non-HTML content and for a page that failed to load.</param>
    /// <param name="Error">The error that made the page fail to load, or <see langword="null"/> when it loaded.</param>
    private sealed record Page(Uri FinalUrl, string Html, Exception? Error = null);

    public void Dispose() => HttpClient.Dispose();
}
