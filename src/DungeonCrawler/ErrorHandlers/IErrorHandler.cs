namespace DungeonCrawler.ErrorHandlers;

public interface IErrorHandler
{
    /// <summary>
    /// Handles a page that failed to load. The crawl continues; the page is listed without links.
    /// </summary>
    /// <param name="url">The absolute URL of the page.</param>
    /// <param name="exception">The error that made the page fail to load.</param>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> or <paramref name="exception"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is not absolute.</exception>
    void Handle(Uri url, Exception exception);
}
