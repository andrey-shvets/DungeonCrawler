using BenchmarkDotNet.Attributes;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.TestCore;
using DungeonCrawler.TestCore.Sites;
using DungeonCrawler.Utils;

namespace DungeonCrawler.Benchmarks;

/// <summary>
/// Crawls the generated test site, served by a local server, from its home page.
/// </summary>
[MemoryDiagnoser]
public class TestSiteCrawlBenchmarks
{
    private TestWebServer Server { get; set; } = null!;

    private TestSite Site { get; set; } = null!;

    private Crawler DefaultCrawler { get; set; } = null!;

    private UrlNormalizer DefaultUrlNormalizer { get; } = new UrlNormalizer();

    private CachingUrlNormalizer CachingUrlNormalizer { get; } = new CachingUrlNormalizer();

    private Crawler CachingUrlNormalizerCrawler { get; set; } = null!;

    private ScanningLinkExtractor ScanningLinkExtractor { get; } = new ScanningLinkExtractor();

    private Crawler ScanningLinkExtractorCrawler { get; set; } = null!;
    private Crawler OptimizedCrawler { get; set; } = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        // The site is read on each request, so it can be generated once the server's base URL is known.
        Server = await TestWebServer.StartAsync(application => application.MapTestSite(() => Site));
        Site = TestSiteGenerator.Generate(Server.BaseUrl);

        // Progress lines are discarded, so that writing to the console does not affect the measurement.
        DefaultCrawler = CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(DefaultUrlNormalizer))
            .WithUrlNormalizer(DefaultUrlNormalizer)
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(new ConsoleProgressHandler(TextWriter.Null))
            .Build();

        CachingUrlNormalizerCrawler = CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(CachingUrlNormalizer))
            .WithUrlNormalizer(CachingUrlNormalizer)
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(new ConsoleProgressHandler(TextWriter.Null))
            .Build();

        ScanningLinkExtractorCrawler = CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(DefaultUrlNormalizer))
            .WithUrlNormalizer(DefaultUrlNormalizer)
            .WithLinkExtractor(ScanningLinkExtractor)
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(new ConsoleProgressHandler(TextWriter.Null))
            .Build();

        OptimizedCrawler = CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(CachingUrlNormalizer))
            .WithUrlNormalizer(CachingUrlNormalizer)
            .WithLinkExtractor(ScanningLinkExtractor)
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(new ConsoleProgressHandler(TextWriter.Null))
            .Build();

        await EnsureCompleteCrawlAsync(DefaultCrawler);
        await EnsureCompleteCrawlAsync(CachingUrlNormalizerCrawler);
        await EnsureCompleteCrawlAsync(ScanningLinkExtractorCrawler);
        await EnsureCompleteCrawlAsync(OptimizedCrawler);
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        DefaultCrawler.Dispose();
        CachingUrlNormalizerCrawler.Dispose();
        ScanningLinkExtractorCrawler.Dispose();
        await Server.DisposeAsync();
    }

    [Benchmark(Baseline = true)]
    public Task<List<CrawlResult>> CrawlWithDefaultComponentsAsync() => DefaultCrawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);

    /// <summary>
    /// Crawls with <see cref="Normalizers.CachingUrlNormalizer"/> instead of the default normalizer. The cache is cleared first, so every crawl starts with an empty cache.
    /// </summary>
    /// <returns>The crawled pages.</returns>
    [Benchmark]
    public Task<List<CrawlResult>> CrawlWithCachingUrlNormalizerAsync()
    {
        CachingUrlNormalizer.Clear();

        return CachingUrlNormalizerCrawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);
    }

    /// <summary>
    /// Crawls with <see cref="PageParsers.ScanningLinkExtractor"/> instead of the default extractor; the other components are the defaults.
    /// The link cache is cleared first, so every crawl starts with an empty cache.
    /// </summary>
    /// <returns>The crawled pages.</returns>
    [Benchmark]
    public Task<List<CrawlResult>> CrawlWithScanningLinkExtractorAsync()
    {
        ScanningLinkExtractor.Clear();

        return ScanningLinkExtractorCrawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);
    }

    /// <summary>
    /// Crawls with the optimized combination of components.
    /// </summary>
    /// <returns>The crawled pages.</returns>
    [Benchmark]
    public Task<List<CrawlResult>> CrawlWithOptimizedComponentsAsync()
    {
        CachingUrlNormalizer.Clear();
        ScanningLinkExtractor.Clear();

        return OptimizedCrawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);
    }

    /// <summary>
    /// Crawls the site once and fails when the crawl does not return every page, so that an incomplete crawl is not measured.
    /// </summary>
    /// <param name="crawler">The crawler to check.</param>
    /// <returns>A task that completes when the check has passed.</returns>
    private async Task EnsureCompleteCrawlAsync(Crawler crawler)
    {
        var crawledPages = await crawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);

        if (crawledPages.Count != Site.ExpectedCrawlResultCount)
            throw new InvalidOperationException($"The crawl returned {crawledPages.Count} results; a complete crawl of the test site returns {Site.ExpectedCrawlResultCount}.");
    }

    private CompositeUrlFilter CreateUrlFilter(IUrlNormalizer urlNormalizer) =>
        UrlFilterBuilder.Configure().AllowHttpOnly().AllowHosts(Server.BaseUrl.Authority).WithVisitedUrlFilter(urlNormalizer).Build();
}
