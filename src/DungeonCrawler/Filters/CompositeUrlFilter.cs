using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows a URL when every filter allows it; the filters run in order, and the filters after the first rejecting one are not run.
/// </summary>
public sealed class CompositeUrlFilter : IUrlFilter
{
    internal CompositeUrlFilter(IReadOnlyList<IUrlFilter> filters) => Filters = filters;

    private IReadOnlyList<IUrlFilter> Filters { get; }

    /// <summary>
    /// Checks whether this filter, or a composite filter inside it, has a filter of the given type.
    /// </summary>
    /// <typeparam name="T">The filter type.</typeparam>
    /// <returns><see langword="true"/> when a filter of type <typeparamref name="T"/> is included.</returns>
    internal bool Includes<T>()
        where T : IUrlFilter =>
        Filters.Any(filter => filter is T || filter is CompositeUrlFilter compositeUrlFilter && compositeUrlFilter.Includes<T>());

    /// <inheritdoc/>
    public async ValueTask<bool> IsAllowedToCrawlAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        UrlFilterArguments.Validate(url, context);

        foreach (var filter in Filters)
        {
            if (!await filter.IsAllowedToCrawlAsync(url, context, cancellationToken))
                return false;
        }

        return true;
    }
}
