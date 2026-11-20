using DungeonCrawler.Filters;

namespace DungeonCrawler.Utils;

/// <summary>
/// Configures the filters of a <see cref="CompositeUrlFilter"/> and creates it. The filters run in the order they are added.
/// </summary>
public sealed class UrlFilterBuilder
{
    private UrlFilterBuilder()
    {
    }

    private List<IUrlFilter> Filters { get; } = [];

    public static UrlFilterBuilder Configure() => new UrlFilterBuilder();

    /// <summary>
    /// Adds a filter that allows only http and https URLs.
    /// </summary>
    /// <returns>This builder.</returns>
    public UrlFilterBuilder AllowHttpOnly() => Add(new HttpSchemeFilter());

    /// <summary>
    /// Adds a filter that allows only URLs on the given hosts; without hosts, the filter allows every URL.
    /// </summary>
    /// <param name="hosts">The whitelisted <c>host</c> or <c>host:port</c> entries; an entry without a port matches only the default port of the URL's scheme.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="hosts"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
    public UrlFilterBuilder AllowHosts(params IEnumerable<string> hosts) => Add(new AllowedHostsFilter(hosts));

    /// <summary>
    /// Adds a filter that rejects URLs on the given hosts.
    /// </summary>
    /// <param name="hosts">The blacklisted <c>host</c> or <c>host:port</c> entries; an entry without a port matches only the default port of the URL's scheme.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="hosts"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
    public UrlFilterBuilder BlockHosts(params IEnumerable<string> hosts) => Add(new BlockedHostsFilter(hosts));

    /// <summary>
    /// Creates a filter that allows a URL when every added filter allows it. Without added filters, it allows every URL.
    /// </summary>
    /// <returns>The created filter.</returns>
    public CompositeUrlFilter Build() => new CompositeUrlFilter([.. Filters]);

    private UrlFilterBuilder Add(IUrlFilter filter)
    {
        Filters.Add(filter);

        return this;
    }
}
