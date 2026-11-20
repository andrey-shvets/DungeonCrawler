using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows http and https URLs.
/// </summary>
public sealed class HttpSchemeFilter : IUrlFilter
{
    /// <inheritdoc/>
    public bool IsAllowedToCrawl(Uri url, CrawlContext context)
    {
        UrlFilterArguments.Validate(url, context);

        return url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;
    }
}
