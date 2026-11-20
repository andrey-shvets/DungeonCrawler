using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

internal static class UrlFilterArguments
{
    /// <summary>
    /// Checks the arguments of <see cref="IUrlFilter.IsAllowedToCrawlAsync"/>.
    /// </summary>
    /// <param name="url">The URL to check.</param>
    /// <param name="context">The crawl context.</param>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is not absolute.</exception>
    public static void Validate(Uri url, CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(context);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));
    }
}
