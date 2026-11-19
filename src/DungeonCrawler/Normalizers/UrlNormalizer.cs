using System.Text.RegularExpressions;

namespace DungeonCrawler.Normalizers;

public sealed partial class UrlNormalizer : IUrlNormalizer
{
    public string Normalize(Uri url) => GetComponents(url, UriComponents.HttpRequestUrl);

    /// <summary>
    /// Builds the identity used for the visited check.
    /// </summary>
    /// <param name="url">The URL to build the identity for.</param>
    /// <returns>Same as <see cref="Normalize"/>, but without the scheme, so http and https are the same page.</returns>
    public string ToVisitedKey(Uri url) => GetComponents(url, UriComponents.Host | UriComponents.Port | UriComponents.PathAndQuery);

    /// <summary>
    /// Extracts the given components and uppercases the hex digits of percent-encodings (RFC 3986, section 6.2.2.1).
    /// </summary>
    /// <param name="url">The absolute URL to extract the components from.</param>
    /// <param name="components">The components to extract.</param>
    /// <returns>The extracted components.</returns>
    private static string GetComponents(Uri url, UriComponents components)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));

        var value = url.GetComponents(components, UriFormat.UriEscaped);

        return PercentEncodingRegex().Replace(value, match => match.Value.ToUpperInvariant());
    }

    [GeneratedRegex("%[0-9A-Fa-f]{2}")]
    private static partial Regex PercentEncodingRegex();
}
