using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows URLs on the whitelisted hosts; without entries, allows every URL. An entry is <c>host</c> or <c>host:port</c>; an entry without a port matches only the default port of the URL's scheme.
/// </summary>
public sealed class AllowedHostsFilter : IUrlFilter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AllowedHostsFilter"/> class.
    /// </summary>
    /// <param name="hosts">The whitelisted <c>host</c> or <c>host:port</c> entries; empty allows every URL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="hosts"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
    public AllowedHostsFilter(IEnumerable<string> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        Entries = [.. hosts.Select(HostEntry.Parse)];
    }

    private IReadOnlyList<HostEntry> Entries { get; }

    /// <inheritdoc/>
    public ValueTask<bool> IsAllowedToCrawlAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        UrlFilterArguments.Validate(url, context);

        return ValueTask.FromResult(Entries.Count == 0 || Entries.Any(entry => entry.Matches(url)));
    }
}
