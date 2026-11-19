namespace DungeonCrawler.PageParsers;

public interface ILinkExtractor
{
    /// <summary>
    /// Extracts the http(s) links of a page, in document order.
    /// </summary>
    /// <param name="html">The HTML of the page.</param>
    /// <param name="pageUrl">The absolute URL of the page; relative links are resolved against it.</param>
    /// <returns>The absolute http(s) links, including duplicates; links with other schemes are skipped.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="html"/> or <paramref name="pageUrl"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="pageUrl"/> is not absolute.</exception>
    IEnumerable<Uri> Extract(string html, Uri pageUrl);
}
