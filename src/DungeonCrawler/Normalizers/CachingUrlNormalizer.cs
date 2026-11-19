using System.Text;

namespace DungeonCrawler.Normalizers;

/// <summary>
/// Produces the same results as <see cref="UrlNormalizer"/>. Results are cached by URL string, and no regular expressions are used.
/// Not safe for concurrent use.
/// </summary>
public sealed class CachingUrlNormalizer : IUrlNormalizer
{
    private Dictionary<string, string> NormalizedUrls { get; } = new(StringComparer.Ordinal);

    private Dictionary<string, string> VisitedKeys { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public string Normalize(Uri url)
    {
        ValidateUrl(url);

        if (NormalizedUrls.TryGetValue(url.OriginalString, out var normalized))
            return normalized;

        normalized = UppercasePercentEncodingHex(CreateNormalized(url));
        NormalizedUrls.Add(url.OriginalString, normalized);

        return normalized;
    }

    /// <inheritdoc/>
    public string ToVisitedKey(Uri url)
    {
        ValidateUrl(url);

        if (VisitedKeys.TryGetValue(url.OriginalString, out var visitedKey))
            return visitedKey;

        visitedKey = UppercasePercentEncodingHex(CreateVisitedKey(url));
        VisitedKeys.Add(url.OriginalString, visitedKey);

        return visitedKey;
    }

    /// <summary>
    /// Removes all cached results.
    /// </summary>
    public void Clear()
    {
        NormalizedUrls.Clear();
        VisitedKeys.Clear();
    }

    private static void ValidateUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));
    }

    private static string CreateNormalized(Uri url) =>
        IsAbsoluteUriNormalized(url) ? url.AbsoluteUri : url.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped);

    private static string CreateVisitedKey(Uri url) =>
        IsAbsoluteUriNormalized(url)
            ? url.AbsoluteUri[(url.Scheme.Length + Uri.SchemeDelimiter.Length)..]
            : url.GetComponents(UriComponents.Host | UriComponents.Port | UriComponents.PathAndQuery, UriFormat.UriEscaped);

    /// <summary>
    /// Checks whether <see cref="Uri.AbsoluteUri"/> already has the normalized form: an ASCII http(s) URL without user info (no <c>@</c>) and without a fragment (no <c>#</c>).
    /// </summary>
    /// <param name="url">The absolute URL to check.</param>
    /// <returns><see langword="true"/> when <see cref="Uri.AbsoluteUri"/> can be used instead of <see cref="Uri.GetComponents"/>.</returns>
    private static bool IsAbsoluteUriNormalized(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
            return false;

        var absoluteUri = url.AbsoluteUri.AsSpan();

        return !absoluteUri.ContainsAny('@', '#') && Ascii.IsValid(absoluteUri);
    }

    /// <summary>
    /// Uppercases the hex digits of percent-encodings (RFC 3986, section 6.2.2.1). Allocates only when a lowercase hex digit is found.
    /// </summary>
    /// <param name="value">The URL or visited key.</param>
    /// <returns>The value with uppercase percent-encodings; the same instance when nothing changes.</returns>
    private static string UppercasePercentEncodingHex(string value)
    {
        if (!HasLowercasePercentEncoding(value))
            return value;

        return string.Create(value.Length, value, static (destination, source) =>
        {
            source.AsSpan().CopyTo(destination);

            for (var index = destination.IndexOf('%'); index >= 0; index = NextPercentSign(destination, index))
            {
                if (IsPercentEncoding(destination, index))
                {
                    destination[index + 1] = char.ToUpperInvariant(destination[index + 1]);
                    destination[index + 2] = char.ToUpperInvariant(destination[index + 2]);
                }
            }
        });
    }

    private static bool HasLowercasePercentEncoding(ReadOnlySpan<char> value)
    {
        for (var index = value.IndexOf('%'); index >= 0; index = NextPercentSign(value, index))
        {
            if (IsPercentEncoding(value, index) && (char.IsAsciiLetterLower(value[index + 1]) || char.IsAsciiLetterLower(value[index + 2])))
                return true;
        }

        return false;
    }

    private static bool IsPercentEncoding(ReadOnlySpan<char> value, int index) =>
        index + 2 < value.Length && char.IsAsciiHexDigit(value[index + 1]) && char.IsAsciiHexDigit(value[index + 2]);

    private static int NextPercentSign(ReadOnlySpan<char> value, int index)
    {
        var next = value[(index + 1)..].IndexOf('%');

        return next < 0 ? -1 : index + 1 + next;
    }
}
