using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

public sealed class ScopeFilter : IUrlFilter
{
    /// <inheritdoc/>
    public bool IsAllowedToCrawl(Uri url, CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(context);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));

        var startUrl = context.StartUrl;

        return IsHttp(url)
            && string.Equals(url.Host, startUrl.Host, StringComparison.OrdinalIgnoreCase)
            && IsSamePort(url, startUrl);
    }

    private static bool IsHttp(Uri url) => url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;

    /// <summary>
    /// Checks whether two http(s) URLs use the same port: either both use the default port of their own scheme, or both use the same non-default port.
    /// </summary>
    /// <param name="url">The URL to check.</param>
    /// <param name="startUrl">The start URL of the crawl.</param>
    /// <returns><see langword="true"/> when the ports match.</returns>
    private static bool IsSamePort(Uri url, Uri startUrl) =>
        url.IsDefaultPort ? startUrl.IsDefaultPort : !startUrl.IsDefaultPort && url.Port == startUrl.Port;
}
