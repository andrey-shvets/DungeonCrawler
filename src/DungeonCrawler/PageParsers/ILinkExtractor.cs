namespace DungeonCrawler.PageParsers;

public interface ILinkExtractor
{
    IEnumerable<Uri> Extract(string html, Uri pageUrl);
}
