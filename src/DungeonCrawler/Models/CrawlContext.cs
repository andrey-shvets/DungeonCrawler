namespace DungeonCrawler.Models;

/// <summary>
/// The state of a single crawl, shared with the crawler's components.
/// </summary>
/// <param name="StartUrl">The URL the crawl started from.</param>
/// <param name="CrawledPages">The pages crawled so far, in crawl order; the crawler adds each page as soon as it is processed.</param>
public sealed record CrawlContext(Uri StartUrl, IReadOnlyCollection<CrawlResult> CrawledPages);
