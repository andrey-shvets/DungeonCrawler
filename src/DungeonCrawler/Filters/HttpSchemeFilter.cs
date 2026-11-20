using DungeonCrawler.Models;

namespace DungeonCrawler.Filters;

/// <summary>
/// Allows http and https URLs.
/// </summary>
public sealed class HttpSchemeFilter : IUrlFilter
{
    /// <inheritdoc/>
    public ValueTask<bool> IsAllowedToCrawlAsync(Uri url, CrawlContext context, CancellationToken cancellationToken)
    {
        UrlFilterArguments.Validate(url, context);

        return ValueTask.FromResult(url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
    }
}
