using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows a URL when the robots.txt of its origin allows it. The rules of each origin are loaded once per crawl and shared by all concurrent checks.
/// Placeholder: robots.txt is not fetched, and every URL is allowed.
/// </summary>
public sealed class RobotsTxtFilter : IUrlFilter
{
    /// <inheritdoc/>
    [SuppressMessage("Usage", "VSTHRD011:Use AsyncLazy<T>", Justification = "There is no synchronization context to deadlock on, and the factory only starts the load; AsyncLazy<T> needs the Microsoft.VisualStudio.Threading package.")]
    public async ValueTask<bool> IsAllowedToCrawlAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        UrlFilterArguments.Validate(url, context);

        var rulesByOrigin = context.GetOrAddState(this, static () => new ConcurrentDictionary<string, Lazy<Task<RobotsTxtRules>>>(StringComparer.OrdinalIgnoreCase));
        var origin = url.GetLeftPart(UriPartial.Authority);
        var rules = rulesByOrigin.GetOrAdd(origin, static origin => new Lazy<Task<RobotsTxtRules>>(() => LoadRulesAsync(origin), LazyThreadSafetyMode.ExecutionAndPublication));

        // The load is shared by every check of the origin, so it is not cancelled with one caller's token; only this caller stops waiting.
        var loadedRules = await rules.Value.WaitAsync(cancellationToken);

        return loadedRules.IsAllowed(url);
    }

    /// <summary>
    /// Loads the robots.txt rules of an origin. Placeholder: returns rules that allow every URL without fetching robots.txt.
    /// </summary>
    /// <param name="origin">The scheme, host and port, for example <c>https://books.toscrape.com</c>.</param>
    /// <returns>The rules of the origin.</returns>
    private static Task<RobotsTxtRules> LoadRulesAsync(string origin) => Task.FromResult(RobotsTxtRules.AllowAll);
}
