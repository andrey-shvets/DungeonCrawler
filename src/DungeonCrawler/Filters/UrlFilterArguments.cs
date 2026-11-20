using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

internal static class UrlFilterArguments
{
    public static void Validate(Uri url, CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(context);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));
    }
}
