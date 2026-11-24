using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Utils;

/// <summary>
/// Configures the components of a <see cref="Crawler"/> and creates it.
/// </summary>
public sealed class CrawlerBuilder
{
    private IUrlFilter? UrlFilter { get; set; }
    private IUrlNormalizer? UrlNormalizer { get; set; }
    private ILinkExtractor? LinkExtractor { get; set; }
    private ICompletionCheck? CompletionCheck { get; set; }
    private IProgressHandler? ProgressHandler { get; set; }
    private CrawlerConfiguration Configuration { get; set; } = new CrawlerConfiguration();

    public static CrawlerBuilder Configure() => new CrawlerBuilder();

    private CrawlerBuilder()
    {
    }

    public CrawlerBuilder WithUrlFilter(IUrlFilter urlFilter)
    {
        ArgumentNullException.ThrowIfNull(urlFilter);
        UrlFilter = urlFilter;

        return this;
    }

    public CrawlerBuilder WithUrlNormalizer(IUrlNormalizer urlNormalizer)
    {
        ArgumentNullException.ThrowIfNull(urlNormalizer);
        UrlNormalizer = urlNormalizer;

        return this;
    }

    public CrawlerBuilder WithLinkExtractor(ILinkExtractor linkExtractor)
    {
        ArgumentNullException.ThrowIfNull(linkExtractor);
        LinkExtractor = linkExtractor;

        return this;
    }

    public CrawlerBuilder WithCompletionCheck(ICompletionCheck completionCheck)
    {
        ArgumentNullException.ThrowIfNull(completionCheck);
        CompletionCheck = completionCheck;

        return this;
    }

    public CrawlerBuilder WithProgressHandler(IProgressHandler progressHandler)
    {
        ArgumentNullException.ThrowIfNull(progressHandler);
        ProgressHandler = progressHandler;

        return this;
    }

    /// <summary>
    /// Sets the crawler settings. Without this call, the default <see cref="CrawlerConfiguration"/> is used.
    /// </summary>
    /// <param name="configuration">The crawler settings.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configuration"/> is <see langword="null"/>.</exception>
    public CrawlerBuilder WithConfiguration(CrawlerConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        Configuration = configuration;

        return this;
    }

    /// <summary>
    /// Creates a crawler with the configured components.
    /// </summary>
    /// <returns>The created crawler.</returns>
    /// <exception cref="InvalidOperationException">A component was not configured.</exception>
    /// <exception cref="ArgumentException">The URL filter does not include a <see cref="VisitedUrlFilter"/>.</exception>
    public Crawler Build() =>
        new Crawler(
            UrlFilter ?? throw NotConfigured(nameof(UrlFilter)),
            UrlNormalizer ?? throw NotConfigured(nameof(UrlNormalizer)),
            LinkExtractor ?? throw NotConfigured(nameof(LinkExtractor)),
            CompletionCheck ?? throw NotConfigured(nameof(CompletionCheck)),
            ProgressHandler ?? throw NotConfigured(nameof(ProgressHandler)),
            Configuration);

    private static InvalidOperationException NotConfigured(string component) =>
        new InvalidOperationException($"{component} is not configured. Call With{component} before {nameof(Build)}.");
}
