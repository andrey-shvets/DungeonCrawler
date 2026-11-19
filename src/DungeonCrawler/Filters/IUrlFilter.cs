using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

public interface IUrlFilter
{
    bool IsAllowed(Uri url, CrawlContext context);
}
