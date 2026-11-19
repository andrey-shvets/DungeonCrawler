using BenchmarkDotNet.Attributes;
using DungeonCrawler.Models;
using DungeonCrawler.TestCore;
using DungeonCrawler.Utils;

namespace DungeonCrawler.Benchmarks;

[MemoryDiagnoser]
public class CrawlerBenchmarks
{
    private TestWebServer Server { get; set; } = null!;

    private Crawler Crawler { get; set; } = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        Server = await TestWebServer.StartAsync(application => application.MapHtml("/", "<html><body></body></html>"));
        Crawler = CrawlerBuilder.BuildDefault();
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        await Server.DisposeAsync();
        Crawler.Dispose();
    }

    [Benchmark]
    public Task<List<CrawlResult>> CrawlEmptyPageAsync() => Crawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);
}
