namespace DungeonCrawler.StopConditions;

/// <summary>
/// The result of a completion check.
/// </summary>
/// <param name="IsComplete"><see langword="true"/> when the crawl stops.</param>
/// <param name="Description">The description of the condition that completed the crawl; <see langword="null"/> when the crawl is not complete.</param>
public sealed record CompletionResult(bool IsComplete, string? Description)
{
    /// <summary>
    /// Gets the result of a check whose condition is not met.
    /// </summary>
    public static CompletionResult NotComplete { get; } = new CompletionResult(false, null);

    /// <summary>
    /// Creates the result of a check whose condition is met.
    /// </summary>
    /// <param name="description">The description of the condition.</param>
    /// <returns>A complete result with the description.</returns>
    /// <exception cref="ArgumentException"><paramref name="description"/> is <see langword="null"/>, empty or white space.</exception>
    public static CompletionResult Complete(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        return new CompletionResult(true, description);
    }
}
