namespace DungeonCrawler.Filters;

/// <summary>
/// The robots.txt rules of one origin.
/// </summary>
internal sealed class RobotsTxtRules
{
    private RobotsTxtRules()
    {
    }

    /// <summary>
    /// Gets rules that allow every URL.
    /// </summary>
    public static RobotsTxtRules AllowAll { get; } = new RobotsTxtRules();

    /// <summary>
    /// Checks whether the rules allow a URL.
    /// </summary>
    /// <param name="url">The absolute URL on the origin of these rules.</param>
    /// <returns><see langword="true"/> when the URL may be crawled.</returns>
    public bool IsAllowed(Uri url) => true;
}
