namespace DungeonCrawler.Normalizers;

public interface IUrlNormalizer
{
    string Normalize(Uri url);

    /// <summary>
    /// Builds the identity used for the visited check.
    /// </summary>
    /// <param name="url">The URL to build the identity for.</param>
    /// <returns>The identity; URLs that refer to the same page have the same identity.</returns>
    string ToVisitedKey(Uri url);
}
