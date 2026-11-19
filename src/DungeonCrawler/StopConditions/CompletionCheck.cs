namespace DungeonCrawler.StopConditions;

public sealed class CompletionCheck
{
    private const int MaxPages = 100;

    public bool IsComplete(int visitedPageCount) => visitedPageCount >= MaxPages;
}
