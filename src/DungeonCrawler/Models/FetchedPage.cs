namespace DungeonCrawler.Models;

/// <summary>
/// A fetched page.
/// </summary>
/// <param name="FinalUrl">The URL after redirects; the requested URL when no response was received.</param>
/// <param name="Links">The links of the page; empty for non-HTML content and for a page that failed to load.</param>
/// <param name="Error">The error that made the page fail to load, or <see langword="null"/> when it loaded.</param>
public sealed record FetchedPage(Uri FinalUrl, IReadOnlyList<Uri> Links, Exception? Error = null);
