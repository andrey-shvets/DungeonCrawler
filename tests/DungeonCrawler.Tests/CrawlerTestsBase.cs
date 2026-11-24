using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.Utils;
using NSubstitute;

namespace DungeonCrawler.Tests;

/// <summary>
/// The substitute progress handler and the crawler factory shared by the crawler tests.
/// </summary>
public abstract class CrawlerTestsBase
{
    protected const int DefaultMaxPages = 1000;

    protected IProgressHandler ProgressHandler { get; } = Substitute.For<IProgressHandler>();

    /// <summary>
    /// Creates a crawler with the standard components, the given page limit and the substitute <see cref="ProgressHandler"/>.
    /// The URL filter allows http and https URLs on the host and port of <paramref name="allowedUrl"/>.
    /// </summary>
    /// <param name="allowedUrl">A URL on the host and port to crawl.</param>
    /// <param name="maxPages">The number of crawled pages after which the crawl is complete.</param>
    /// <returns>The created crawler.</returns>
    protected Crawler CreateCrawler(Uri allowedUrl, int maxPages = DefaultMaxPages) => CreateCrawler(allowedUrl, new UrlNormalizer(), maxPages);

    /// <summary>
    /// Creates a crawler with the given normalizer, the standard other components, the given page limit and the substitute <see cref="ProgressHandler"/>.
    /// The URL filter allows http and https URLs on the host and port of <paramref name="allowedUrl"/>.
    /// </summary>
    /// <param name="allowedUrl">A URL on the host and port to crawl.</param>
    /// <param name="urlNormalizer">The URL normalizer.</param>
    /// <param name="maxPages">The number of crawled pages after which the crawl is complete.</param>
    /// <param name="linkExtractor">The link extractor; <see langword="null"/> uses <see cref="RegexLinkExtractor"/>.</param>
    /// <param name="configuration">The crawler settings; <see langword="null"/> uses the default <see cref="CrawlerConfiguration"/>.</param>
    /// <returns>The created crawler.</returns>
    protected Crawler CreateCrawler(Uri allowedUrl, IUrlNormalizer urlNormalizer, int maxPages = DefaultMaxPages, ILinkExtractor? linkExtractor = null, CrawlerConfiguration? configuration = null) =>
        CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(allowedUrl, urlNormalizer))
            .WithUrlNormalizer(urlNormalizer)
            .WithLinkExtractor(linkExtractor ?? new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(maxPages).Build())
            .WithProgressHandler(ProgressHandler)
            .WithConfiguration(configuration ?? new CrawlerConfiguration())
            .Build();

    protected static IUrlFilter CreateUrlFilter(Uri allowedUrl, IUrlNormalizer urlNormalizer) =>
        UrlFilterBuilder.Configure().AllowHttpOnly().AllowHosts(allowedUrl.Authority).WithVisitedUrlFilter(urlNormalizer).Build();
}
