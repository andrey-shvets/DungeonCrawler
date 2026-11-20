using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

public interface IUrlFilter
{
    /// <summary>
    /// Checks whether a URL may be crawled. Called for every extracted link and for the final URL after a redirect.
    /// </summary>
    /// <param name="url">The absolute URL to check.</param>
    /// <param name="context">The state of the current crawl, including its start URL.</param>
    /// <returns><see langword="true"/> when the URL may be crawled.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is not absolute.</exception>
    bool IsAllowedToCrawl(Uri url, CrawlContext context);
}
