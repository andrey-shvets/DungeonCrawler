using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler;

public sealed class Crawler
{
    private HttpClient HttpClient { get; }
    private UrlNormalizer UrlNormalizer { get; }
    private LinkExtractor LinkExtractor { get; }
    private CompletionCheck CompletionCheck { get; }
    private ErrorHandler ErrorHandler { get; }

    public Crawler(HttpClient httpClient, UrlNormalizer urlNormalizer, LinkExtractor linkExtractor, CompletionCheck completionCheck, ErrorHandler errorHandler)
    {
        HttpClient = httpClient;
        UrlNormalizer = urlNormalizer;
        LinkExtractor = linkExtractor;
        CompletionCheck = completionCheck;
        ErrorHandler = errorHandler;
    }

    public async Task<List<CrawlResult>> CrawlAsync(Uri startUrl, CancellationToken cancellationToken)
    {
        var scopeFilter = new ScopeFilter(startUrl);
        var results = new List<CrawlResult>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<Uri>();
        queue.Enqueue(startUrl);

        while (queue.Count > 0)
        {
            var url = queue.Dequeue();

            if (!visited.Add(UrlNormalizer.ToVisitedKey(url)))
                continue;

            var page = await FetchAsync(url, scopeFilter, cancellationToken);

            if (page is null)
                continue;

            visited.Add(UrlNormalizer.ToVisitedKey(page.FinalUrl));

            var links = new List<string>();
            var seenLinks = new HashSet<string>(StringComparer.Ordinal);

            foreach (var link in LinkExtractor.Extract(page.Html, page.FinalUrl))
            {
                var normalizedLink = UrlNormalizer.Normalize(link);

                if (!seenLinks.Add(normalizedLink))
                    continue;

                links.Add(normalizedLink);

                if (scopeFilter.IsInScope(link) && !visited.Contains(UrlNormalizer.ToVisitedKey(link)))
                    queue.Enqueue(link);
            }

            results.Add(new CrawlResult(UrlNormalizer.Normalize(url), links));

            if (CompletionCheck.IsComplete(results.Count))
                break;
        }

        return results;
    }

    /// <summary>
    /// Fetches a page and reads its HTML content.
    /// </summary>
    /// <param name="url">The URL to fetch.</param>
    /// <param name="scopeFilter">The filter the final (post-redirect) URL is checked against.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The fetched page, or <see langword="null"/> when the request was redirected out of scope.</returns>
    private async Task<Page?> FetchAsync(Uri url, ScopeFilter scopeFilter, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await HttpClient.GetAsync(url, cancellationToken);
            var finalUrl = response.RequestMessage?.RequestUri ?? url;

            if (!scopeFilter.IsInScope(finalUrl))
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
