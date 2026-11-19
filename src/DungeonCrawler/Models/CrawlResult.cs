namespace DungeonCrawler.Models;

public sealed record CrawlResult(string Url, IReadOnlyList<string> Links);
