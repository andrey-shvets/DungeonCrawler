using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

/// <summary>
/// Completes the crawl when any of its checks does; the checks run in order, and the checks after the first met one are not run.
/// </summary>
public sealed class CompositeCompletionCheck : ICompletionCheck
{
    internal CompositeCompletionCheck(IReadOnlyList<ICompletionCheck> checks) => Checks = checks;

    private IReadOnlyList<ICompletionCheck> Checks { get; }

    /// <inheritdoc/>
    public CompletionResult CheckCompletion(CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        foreach (var check in Checks)
        {
            var result = check.CheckCompletion(context);

            if (result.IsComplete)
                return result;
        }

        return CompletionResult.NotComplete;
    }
}
