namespace DungeonCrawler.TestCore.Sites;

/// <summary>
/// A generated website served by a local server.
/// </summary>
/// <param name="Responses">The responses by path and query, for example <c>/section-3?page=2&amp;sort=date</c>. Any other URL is not found.</param>
/// <param name="ExpectedCrawlResultCount">The number of results a complete crawl from the home page returns: every HTML page, file and broken link. Redirects resolve to pages.</param>
public sealed record TestSite(IReadOnlyDictionary<string, TestSiteResponse> Responses, int ExpectedCrawlResultCount);
