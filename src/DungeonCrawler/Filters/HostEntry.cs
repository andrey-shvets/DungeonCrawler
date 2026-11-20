namespace DungeonCrawler.Filters;

/// <summary>
/// A host with an optional port, as given in a host whitelist or blacklist.
/// </summary>
/// <param name="Host">The host.</param>
/// <param name="Port">The port, or <see langword="null"/> when the entry has none.</param>
internal sealed record HostEntry(string Host, int? Port)
{
    /// <summary>
    /// Parses a <c>host</c> or <c>host:port</c> entry. A scheme (<c>https://</c>) and a trailing <c>/</c> are ignored.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The parsed entry.</returns>
    /// <exception cref="ArgumentException"><paramref name="entry"/> is empty or is not a host with an optional port and an optional scheme.</exception>
    public static HostEntry Parse(string entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entry);

        var schemeEnd = entry.IndexOf("://", StringComparison.Ordinal);
        var hostAndPort = (schemeEnd < 0 ? entry : entry[(schemeEnd + 3)..]).TrimEnd('/');

        if (hostAndPort.Length == 0 || hostAndPort.IndexOfAny(['/', '?', '#', '@']) >= 0 || !Uri.TryCreate($"http://{hostAndPort}", UriKind.Absolute, out var uri))
            throw new ArgumentException($"'{entry}' is not a valid host. Expected a host with an optional port, for example example.com, example.com:8080 or https://example.com.");

        var hasPort = hostAndPort.EndsWith($":{uri.Port}", StringComparison.Ordinal);

        return new HostEntry(uri.Host, hasPort ? uri.Port : null);
    }

    /// <summary>
    /// Checks whether a URL is on this host and port. An entry without a port matches only the default port of the URL's scheme.
    /// </summary>
    /// <param name="url">The absolute URL.</param>
    /// <returns><see langword="true"/> when the URL matches.</returns>
    public bool Matches(Uri url) =>
        string.Equals(url.Host, Host, StringComparison.OrdinalIgnoreCase)
        && (Port is null ? url.IsDefaultPort : url.Port == Port);
}
