using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows a URL when every filter allows it; the filters run in order, and the filters after the first rejecting one are not run.
/// </summary>
public sealed class CompositeUrlFilter : IUrlFilter
{
    internal CompositeUrlFilter(IReadOnlyList<IUrlFilter> filters) => Filters = filters;

    private IReadOnlyList<IUrlFilter> Filters { get; }

    /// <inheritdoc/>
    public bool IsAllowedToCrawl(Uri url, CrawlContext context)
    {
        UrlFilterArguments.Validate(url, context);

        foreach (var filter in Filters)
        {
            if (!filter.IsAllowedToCrawl(url, context))
                return false;
        }

        return true;
    }
}
