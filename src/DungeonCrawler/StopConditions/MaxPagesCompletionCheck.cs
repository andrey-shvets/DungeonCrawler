using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

/// <summary>
/// Completes the crawl once a maximum number of pages has been crawled.
/// </summary>
public sealed class MaxPagesCompletionCheck : ICompletionCheck
{
    /// <summary>
    /// The maximum number of pages used when none is given.
    /// </summary>
    public const int DefaultMaxPages = 1000;

    /// <summary>
    /// Initializes a new instance of the <see cref="MaxPagesCompletionCheck"/> class.
    /// </summary>
    /// <param name="maxPages">The number of crawled pages after which the crawl is complete; must be positive.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPages"/> is zero or negative.</exception>
    public MaxPagesCompletionCheck(int maxPages = DefaultMaxPages)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPages);
        MaxPages = maxPages;
    }

    /// <summary>
    /// Gets the number of crawled pages after which the crawl is complete.
    /// </summary>
    public int MaxPages { get; }

    /// <inheritdoc/>
    public bool IsComplete(CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.CrawledPages.Count >= MaxPages;
    }
}
