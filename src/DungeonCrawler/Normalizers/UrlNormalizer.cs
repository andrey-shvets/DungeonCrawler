namespace DungeonCrawler.Normalizers;

public sealed class UrlNormalizer
{
    public string Normalize(Uri url) => url.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped);

    /// <summary>
    /// Builds the identity used for the visited check.
    /// </summary>
    /// <param name="url">The URL to build the identity for.</param>
    /// <returns>Same as <see cref="Normalize"/>, but without the scheme, so http and https are the same page.</returns>
    public string ToVisitedKey(Uri url) =>
        url.GetComponents(UriComponents.Host | UriComponents.Port | UriComponents.PathAndQuery, UriFormat.UriEscaped);
}
