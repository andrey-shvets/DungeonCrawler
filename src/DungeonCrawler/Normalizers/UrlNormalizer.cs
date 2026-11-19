namespace DungeonCrawler.Normalizers;

public sealed class UrlNormalizer : IUrlNormalizer
{
    public string Normalize(Uri url) => GetComponents(url, UriComponents.HttpRequestUrl);

    /// <summary>
    /// Builds the identity used for the visited check.
    /// </summary>
    /// <param name="url">The URL to build the identity for.</param>
    /// <returns>Same as <see cref="Normalize"/>, but without the scheme, so http and https are the same page.</returns>
    public string ToVisitedKey(Uri url) => GetComponents(url, UriComponents.Host | UriComponents.Port | UriComponents.PathAndQuery);

    private static string GetComponents(Uri url, UriComponents components)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));

        return url.GetComponents(components, UriFormat.UriEscaped);
    }
}
