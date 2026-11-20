namespace DungeonCrawler.PageParsers;

public interface ILinkExtractor
{
    /// <summary>
    /// Reads the HTML content of a page and extracts its http(s) links, in document order. The charset of the <c>Content-Type</c> header selects the encoding.
    /// </summary>
    /// <param name="content">The HTML content of the page.</param>
    /// <param name="pageUrl">The absolute URL of the page; relative links are resolved against it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The absolute http(s) links, including duplicates; links with other schemes are skipped.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> or <paramref name="pageUrl"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="pageUrl"/> is not absolute.</exception>
    /// <exception cref="InvalidOperationException">The charset of the <c>Content-Type</c> header is not supported.</exception>
    /// <exception cref="HttpRequestException">The content could not be read.</exception>
    /// <exception cref="IOException">The content stream failed while it was read.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    Task<IReadOnlyList<Uri>> ExtractAsync(HttpContent content, Uri pageUrl, CancellationToken cancellationToken);
}
