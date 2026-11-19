namespace DungeonCrawler.StopConditions;

public sealed class CompletionCheck : ICompletionCheck
{
    private const int MaxPages = 100;

    public bool IsComplete(int visitedPageCount) => visitedPageCount >= MaxPages;
}
