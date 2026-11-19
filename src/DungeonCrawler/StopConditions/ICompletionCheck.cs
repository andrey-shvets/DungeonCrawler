using DungeonCrawler.Models;

namespace DungeonCrawler.StopConditions;

public interface ICompletionCheck
{
    bool IsComplete(CrawlContext context);
}
