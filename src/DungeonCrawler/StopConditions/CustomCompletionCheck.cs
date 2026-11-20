using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

/// <summary>
/// Completes the crawl when a predicate over the crawl context is met.
/// </summary>
public sealed class CustomCompletionCheck : ICompletionCheck
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomCompletionCheck"/> class.
    /// </summary>
    /// <param name="description">The description of the condition, reported when it completes the crawl.</param>
    /// <param name="predicate">Returns <see langword="true"/> when the crawl is complete; can be called concurrently.</param>
    /// <exception cref="ArgumentException"><paramref name="description"/> is <see langword="null"/>, empty or white space.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    public CustomCompletionCheck(string description, Func<CrawlContext, bool> predicate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(predicate);

        Description = description;
        Predicate = predicate;
    }

    /// <summary>
    /// Gets the description of the condition.
    /// </summary>
    public string Description { get; }

    private Func<CrawlContext, bool> Predicate { get; }

    /// <inheritdoc/>
    public CompletionResult CheckCompletion(CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return Predicate(context) ? CompletionResult.Complete(Description) : CompletionResult.NotComplete;
    }
}
