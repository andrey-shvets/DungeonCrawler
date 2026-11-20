namespace DungeonCrawler.Models;

public sealed record CrawlResult(string Url, IReadOnlyCollection<string> Links);
