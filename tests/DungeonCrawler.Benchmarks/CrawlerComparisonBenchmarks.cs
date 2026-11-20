using BenchmarkDotNet.Attributes;
using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;
using DungeonCrawler.TestCore.Sites;
using DungeonCrawler.Utils;

namespace DungeonCrawler.Benchmarks;

/// <summary>
/// Compares <see cref="Crawler"/> with <see cref="DungeonCrawler.SequentialCrawler"/> on the generated test site, served by a local server.
/// </summary>
[MemoryDiagnoser]
public class CrawlerComparisonBenchmarks
{
    private TestWebServer Server { get; set; } = null!;

    private TestSite Site { get; set; } = null!;

    private SequentialCrawler SequentialCrawler { get; set; } = null!;

    private Crawler Crawler { get; set; } = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        // The site is read on each request, so it can be generated once the server's base URL is known.
        Server = await TestWebServer.StartAsync(application => application.MapTestSite(() => Site));
        Site = TestSiteGenerator.Generate(Server.BaseUrl);

        SequentialCrawler = CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new CachingUrlNormalizer())
            .WithLinkExtractor(new ScanningLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck())
            .WithErrorHandler(new ConsoleErrorHandler(TextWriter.Null))
            .BuildSequential();

        Crawler = CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new ConcurrentCachingUrlNormalizer())
            .WithLinkExtractor(new ConcurrentScanningLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck())
            .WithErrorHandler(new ConsoleErrorHandler(TextWriter.Null))
            .Build();

        await EnsureCompleteCrawlAsync(SequentialCrawler.CrawlAsync);
        await EnsureCompleteCrawlAsync(Crawler.CrawlAsync);
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        SequentialCrawler.Dispose();
        Crawler.Dispose();
        await Server.DisposeAsync();
    }

    [Benchmark(Baseline = true)]
    public Task<List<CrawlResult>> SequentialCrawlAsync() => SequentialCrawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);

    [Benchmark]
    public Task<List<CrawlResult>> CrawlAsync() => Crawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);

    /// <summary>
    /// Crawls the site once and fails when the crawl does not return every page, so that an incomplete crawl is not measured.
    /// </summary>
    /// <param name="crawlAsync">The crawl to check.</param>
    /// <returns>A task that completes when the check has passed.</returns>
    private async Task EnsureCompleteCrawlAsync(Func<Uri, CancellationToken, Task<List<CrawlResult>>> crawlAsync)
    {
        var crawledPages = await crawlAsync(Server.BaseUrl, CancellationToken.None);

        if (crawledPages.Count != Site.ExpectedCrawlResultCount)
            throw new InvalidOperationException($"The crawl returned {crawledPages.Count} results; a complete crawl of the test site returns {Site.ExpectedCrawlResultCount}.");
    }
}
