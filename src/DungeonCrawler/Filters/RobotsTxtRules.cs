namespace DungeonCrawler.Filters;

/// <summary>
/// The robots.txt rules of one origin.
/// </summary>
internal sealed class RobotsTxtRules
{
    private RobotsTxtRules()
    {
    }

    public static RobotsTxtRules AllowAll { get; } = new RobotsTxtRules();

    public bool IsAllowed(Uri url) => true;
}
