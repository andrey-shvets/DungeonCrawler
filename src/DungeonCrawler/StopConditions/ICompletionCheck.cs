using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

public interface ICompletionCheck
{
    /// <summary>
    /// Checks whether the crawl is complete. Called after each crawled page; can be called concurrently.
    /// </summary>
    /// <param name="context">The state of the current crawl, including the pages crawled so far.</param>
    /// <returns>A complete result with the description of the met condition when the crawl stops; otherwise <see cref="CompletionResult.NotComplete"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    CompletionResult CheckCompletion(CrawlContext context);
}
