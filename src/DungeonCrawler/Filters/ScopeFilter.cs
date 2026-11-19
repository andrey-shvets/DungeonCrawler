namespace DungeonCrawler.Filters;

public sealed class ScopeFilter
{
    private Uri StartUrl { get; }

    public ScopeFilter(Uri startUrl) => StartUrl = startUrl;

    public bool IsInScope(Uri url) =>
        IsHttp(url)
        && string.Equals(url.Host, StartUrl.Host, StringComparison.OrdinalIgnoreCase)
        && (url.Port == StartUrl.Port || url.IsDefaultPort && StartUrl.IsDefaultPort);

    private static bool IsHttp(Uri url) => url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;
}
