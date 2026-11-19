using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

public interface ICompletionCheck
{
    /// <summary>
    /// Checks whether the crawl is complete. Called after each crawled page.
    /// </summary>
    /// <param name="context">The state of the current crawl, including the pages crawled so far.</param>
    /// <returns><see langword="true"/> when the crawl stops.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    bool IsComplete(CrawlContext context);
}
