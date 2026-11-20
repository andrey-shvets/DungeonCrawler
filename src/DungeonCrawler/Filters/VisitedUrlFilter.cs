using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows a URL the first time it is checked in a crawl and adds its normalized form to <see cref="CrawlContext.VisitedUrls"/>;
/// rejects it when its normalized form is already there.
/// </summary>
public sealed class VisitedUrlFilter : IUrlFilter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VisitedUrlFilter"/> class.
    /// </summary>
    /// <param name="urlNormalizer">The normalizer that gives the visited key of a URL; the same one the crawler uses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="urlNormalizer"/> is <see langword="null"/>.</exception>
    public VisitedUrlFilter(IUrlNormalizer urlNormalizer)
    {
        ArgumentNullException.ThrowIfNull(urlNormalizer);
        UrlNormalizer = urlNormalizer;
    }

    private IUrlNormalizer UrlNormalizer { get; }

    /// <inheritdoc/>
    public ValueTask<bool> IsAllowedToCrawlAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        UrlFilterArguments.Validate(url, context);

        return ValueTask.FromResult(context.VisitedUrls.TryAdd(UrlNormalizer.Normalize(url), 0));
    }
}
