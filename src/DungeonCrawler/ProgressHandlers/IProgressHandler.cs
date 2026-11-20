using DungeonCrawler.Models;

namespace DungeonCrawler.ProgressHandlers;

public interface IProgressHandler
{
    /// <summary>
    /// Handles a fetched page, including a page that failed to load. Called once for each fetched page, after the page is added to the crawled pages;
    /// can be called concurrently.
    /// </summary>
    /// <param name="page">The fetched page.</param>
    /// <param name="context">The state of the current crawl.</param>
    /// <exception cref="ArgumentNullException"><paramref name="page"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    void Handle(FetchedPage page, CrawlContext context);
}
