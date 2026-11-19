namespace DungeonCrawler.Normalizers;

public interface IUrlNormalizer
{
    /// <summary>
    /// Normalizes a URL for the crawl results: drops the fragment and the user info, lowercases the scheme and the host, removes the default port
    /// and uppercases the hex digits of percent-encodings. The path case, a trailing slash and the query are kept.
    /// </summary>
    /// <param name="url">The absolute URL to normalize.</param>
    /// <returns>The normalized URL.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is not absolute.</exception>
    string Normalize(Uri url);

    /// <summary>
    /// Builds the identity used for the visited check.
    /// </summary>
    /// <param name="url">The absolute URL to build the identity for.</param>
    /// <returns>Same as <see cref="Normalize"/>, but without the scheme, so http and https are the same page.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is not absolute.</exception>
    string ToVisitedKey(Uri url);
}
