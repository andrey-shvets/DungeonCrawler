namespace DungeonCrawler.Models;

/// <summary>
/// A page that failed to load.
/// </summary>
/// <param name="Url">The URL of the page; the final URL when the request was redirected.</param>
/// <param name="Exception">The error that made the page fail to load.</param>
public sealed record CrawlError(Uri Url, Exception Exception);
