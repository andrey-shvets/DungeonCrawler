using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Rejects URLs on the blacklisted hosts. An entry is <c>host</c> or <c>host:port</c>; an entry without a port matches only the default port of the URL's scheme.
/// </summary>
public sealed class BlockedHostsFilter : IUrlFilter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BlockedHostsFilter"/> class.
    /// </summary>
    /// <param name="hosts">The blacklisted <c>host</c> or <c>host:port</c> entries.</param>
    /// <exception cref="ArgumentNullException"><paramref name="hosts"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
    public BlockedHostsFilter(IEnumerable<string> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        Entries = [.. hosts.Select(HostEntry.Parse)];
    }

    private IReadOnlyList<HostEntry> Entries { get; }

    /// <inheritdoc/>
    public bool IsAllowedToCrawl(Uri url, CrawlContext context)
    {
        UrlFilterArguments.Validate(url, context);

        return !Entries.Any(entry => entry.Matches(url));
    }
}
