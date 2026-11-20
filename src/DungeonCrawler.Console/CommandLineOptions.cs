namespace DungeonCrawler.Console;

/// <summary>
/// The command-line arguments: <c>&lt;start-url&gt; [--allow &lt;host[:port]&gt;]... [--block &lt;host[:port]&gt;]...</c>.
/// </summary>
/// <param name="StartUrl">The absolute http or https URL the crawl starts from.</param>
/// <param name="AllowedHosts">The start URL's host and port, followed by the <c>--allow</c> values.</param>
/// <param name="BlockedHosts">The <c>--block</c> values.</param>
internal sealed record CommandLineOptions(Uri StartUrl, IReadOnlyList<string> AllowedHosts, IReadOnlyList<string> BlockedHosts)
{
    public const string Usage =
        "Usage: DungeonCrawler.Console <start-url> [--allow <host[:port]>]... [--block <host[:port]>]...  (start URL: absolute http or https URL)";

    /// <summary>
    /// Parses the command-line arguments. The host values are not validated here.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <param name="options">The parsed options, or <see langword="null"/> when the arguments are not valid.</param>
    /// <returns><see langword="true"/> when the arguments are valid.</returns>
    public static bool TryParse(IReadOnlyList<string> args, out CommandLineOptions? options)
    {
        options = null;

        if (args.Count == 0 || !TryParseStartUrl(args[0], out var startUrl))
            return false;

        List<string> allowedHosts = [startUrl.Authority];
        List<string> blockedHosts = [];

        for (var index = 1; index < args.Count; index += 2)
        {
            if (index + 1 >= args.Count)
                return false;

            switch (args[index])
            {
                case "--allow":
                    allowedHosts.Add(args[index + 1]);
                    break;
                case "--block":
                    blockedHosts.Add(args[index + 1]);
                    break;
                default:
                    return false;
            }
        }

        options = new CommandLineOptions(startUrl, allowedHosts, blockedHosts);

        return true;
    }

    private static bool TryParseStartUrl(string value, out Uri startUrl) =>
        Uri.TryCreate(value, UriKind.Absolute, out startUrl!)
        && (startUrl.Scheme == Uri.UriSchemeHttp || startUrl.Scheme == Uri.UriSchemeHttps);
}
