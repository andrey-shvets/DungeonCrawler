using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

public sealed class ScopeFilter : IUrlFilter
{
    public bool IsAllowed(Uri url, CrawlContext context) =>
        IsHttp(url)
        && string.Equals(url.Host, context.StartUrl.Host, StringComparison.OrdinalIgnoreCase)
        && (url.Port == context.StartUrl.Port || url.IsDefaultPort && context.StartUrl.IsDefaultPort);

    private static bool IsHttp(Uri url) => url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;
}
