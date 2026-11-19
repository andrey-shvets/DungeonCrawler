namespace DungeonCrawler.StopConditions;

public interface ICompletionCheck
{
    bool IsComplete(int visitedPageCount);
}
