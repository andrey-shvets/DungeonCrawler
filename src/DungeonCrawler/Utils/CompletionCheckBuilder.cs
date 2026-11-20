using DungeonCrawler.Models;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Utils;

/// <summary>
/// Configures the checks of a <see cref="CompositeCompletionCheck"/> and creates it. The checks run in the order they are added.
/// </summary>
public sealed class CompletionCheckBuilder
{
    private CompletionCheckBuilder()
    {
    }

    private List<ICompletionCheck> Checks { get; } = [];

    public static CompletionCheckBuilder Configure() => new CompletionCheckBuilder();

    /// <summary>
    /// Adds a check that completes the crawl once the given number of pages has been crawled.
    /// </summary>
    /// <param name="maxPages">The number of crawled pages; must be positive.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPages"/> is zero or negative.</exception>
    public CompletionCheckBuilder CompleteAfterPages(int maxPages)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPages);

        return CompleteWhen($"Page limit reached: {maxPages} pages", context => context.CrawledPages.Count >= maxPages);
    }

    /// <summary>
    /// Adds a check that completes the crawl once the given time has elapsed since the crawl started.
    /// </summary>
    /// <param name="timeLimit">The time limit; must be positive.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeLimit"/> is zero or negative.</exception>
    public CompletionCheckBuilder CompleteAfterTime(TimeSpan timeLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeLimit, TimeSpan.Zero);

        return CompleteWhen($"Time limit exceeded: {timeLimit}", context => context.Elapsed >= timeLimit);
    }

    /// <summary>
    /// Adds a check that completes the crawl when the predicate is met.
    /// </summary>
    /// <param name="description">The description of the condition, reported when it completes the crawl.</param>
    /// <param name="predicate">Returns <see langword="true"/> when the crawl is complete; can be called concurrently.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException"><paramref name="description"/> is <see langword="null"/>, empty or white space.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    public CompletionCheckBuilder CompleteWhen(string description, Func<CrawlContext, bool> predicate) =>
        CompleteWhen(new CustomCompletionCheck(description, predicate));

    /// <summary>
    /// Adds a check.
    /// </summary>
    /// <param name="check">The check.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public CompletionCheckBuilder CompleteWhen(ICompletionCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        Checks.Add(check);

        return this;
    }

    /// <summary>
    /// Creates a check that completes the crawl when any of the added checks does. Without added checks, it never completes the crawl.
    /// </summary>
    /// <returns>The created check.</returns>
    public CompositeCompletionCheck Build() => new CompositeCompletionCheck([.. Checks]);
}
