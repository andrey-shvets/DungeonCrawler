namespace DungeonCrawler.Filters;

/// <summary>
/// A set of <c>host</c> or <c>host:port</c> entries. An entry without a port matches only the default port of the URL's scheme.
/// </summary>
internal sealed class HostEntrySet
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HostEntrySet"/> class.
    /// </summary>
    /// <param name="hosts">The <c>host</c> or <c>host:port</c> entries. A scheme (<c>https://</c>) and a trailing <c>/</c> are ignored.</param>
    /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port and an optional scheme.</exception>
    public HostEntrySet(IEnumerable<string> hosts)
    {
        Entries = [.. hosts.Select(Parse)];
    }

    /// <summary>
    /// Gets the number of distinct entries.
    /// </summary>
    public int Count => Entries.Count;

    private HashSet<(string Host, int? Port)> Entries { get; }

    /// <summary>
    /// Checks whether a URL is on one of the hosts and ports in the set.
    /// </summary>
    /// <param name="url">The absolute URL.</param>
    /// <returns><see langword="true"/> when the URL matches an entry.</returns>
    public bool Contains(Uri url) =>
        Entries.Contains((url.Host, url.Port)) || url.IsDefaultPort && Entries.Contains((url.Host, null));

    private static (string Host, int? Port) Parse(string entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entry);

        var schemeEnd = entry.IndexOf("://", StringComparison.Ordinal);
        var hostAndPort = (schemeEnd < 0 ? entry : entry[(schemeEnd + 3)..]).TrimEnd('/');

        if (hostAndPort.Length == 0 || hostAndPort.IndexOfAny(['/', '?', '#', '@']) >= 0 || !Uri.TryCreate($"http://{hostAndPort}", UriKind.Absolute, out var uri))
            throw new ArgumentException($"'{entry}' is not a valid host. Expected a host with an optional port, for example example.com, example.com:8080 or https://example.com.");

        var hasPort = hostAndPort.EndsWith($":{uri.Port}", StringComparison.Ordinal);

        return (uri.Host, hasPort ? uri.Port : null);
    }
}
