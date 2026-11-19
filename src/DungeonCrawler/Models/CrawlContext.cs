namespace DungeonCrawler.Models;

/// <summary>
/// The state of a single crawl, shared with the crawler's components.
/// </summary>
/// <param name="StartUrl">The URL the crawl started from.</param>
public sealed record CrawlContext(Uri StartUrl);
