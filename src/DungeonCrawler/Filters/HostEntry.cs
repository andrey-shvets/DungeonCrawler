namespace DungeonCrawler.Filters;

/// <summary>
/// A host with an optional port, as given in a host whitelist or blacklist.
/// </summary>
internal sealed record HostEntry(string Host, int? Port)
{
    /// <summary>
    /// Parses a <c>host</c> or <c>host:port</c> entry.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The parsed entry.</returns>
    /// <exception cref="ArgumentException"><paramref name="entry"/> is empty or is not a host with an optional port.</exception>
    public static HostEntry Parse(string entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entry);

        if (!Uri.TryCreate($"http://{entry}", UriKind.Absolute, out var uri) || uri.Authority.Length == 0 || uri.PathAndQuery != "/" || uri.UserInfo.Length > 0
            || !string.Equals($"http://{entry}/", uri.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase)
            && !string.Equals($"http://{entry}/", $"http://{uri.Host}:{uri.Port}/", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"'{entry}' is not a host with an optional port.", nameof(entry));

        var hasPort = entry.EndsWith($":{uri.Port}", StringComparison.Ordinal);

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
