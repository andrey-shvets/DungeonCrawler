using DungeonCrawler.Models;

namespace DungeonCrawler.ProgressHandlers;

public interface IProgressHandler
{
    /// <summary>
    /// Called once when a crawl starts, before the start URL is fetched.
    /// </summary>
    /// <param name="context">The state of the crawl.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    void OnCrawlStarted(CrawlContext context);

    /// <summary>
    /// Called once for each fetched page, including a page that failed to load, after the page is added to the crawled pages; can be called concurrently.
    /// </summary>
    /// <param name="page">The fetched page.</param>
    /// <param name="context">The state of the crawl.</param>
    /// <exception cref="ArgumentNullException"><paramref name="page"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    void OnPageFetched(FetchedPage page, CrawlContext context);

    /// <summary>
    /// Called once when a crawl finishes. Not called when the crawl ends with an exception, including a cancellation.
    /// </summary>
    /// <param name="context">The state of the crawl.</param>
    /// <param name="reason">Why the crawl finished: the description of the met completion condition, or that every reachable page was crawled.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="reason"/> is <see langword="null"/>.</exception>
    void OnCrawlFinished(CrawlContext context, string reason);
}
