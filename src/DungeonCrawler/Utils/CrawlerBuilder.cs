using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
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
    private IErrorHandler? ErrorHandler { get; set; }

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

    public CrawlerBuilder WithErrorHandler(IErrorHandler errorHandler)
    {
        ArgumentNullException.ThrowIfNull(errorHandler);
        ErrorHandler = errorHandler;

        return this;
    }

    /// <summary>
    /// Creates a crawler with the configured components.
    /// </summary>
    /// <returns>The created crawler.</returns>
    /// <exception cref="InvalidOperationException">A component was not configured.</exception>
    public Crawler Build() =>
        new Crawler(
            UrlFilter ?? throw NotConfigured(nameof(UrlFilter)),
            UrlNormalizer ?? throw NotConfigured(nameof(UrlNormalizer)),
            LinkExtractor ?? throw NotConfigured(nameof(LinkExtractor)),
            CompletionCheck ?? throw NotConfigured(nameof(CompletionCheck)),
            ErrorHandler ?? throw NotConfigured(nameof(ErrorHandler)));

    /// <summary>
    /// Creates a sequential crawler with the configured components.
    /// </summary>
    /// <returns>The created crawler.</returns>
    /// <exception cref="InvalidOperationException">A component was not configured.</exception>
    public SequentialCrawler BuildSequential() =>
        new SequentialCrawler(
            UrlFilter ?? throw NotConfigured(nameof(UrlFilter)),
            UrlNormalizer ?? throw NotConfigured(nameof(UrlNormalizer)),
            LinkExtractor ?? throw NotConfigured(nameof(LinkExtractor)),
            CompletionCheck ?? throw NotConfigured(nameof(CompletionCheck)),
            ErrorHandler ?? throw NotConfigured(nameof(ErrorHandler)));

    private static InvalidOperationException NotConfigured(string component) =>
        new InvalidOperationException($"{component} is not configured. Call With{component} before {nameof(Build)}.");
}
