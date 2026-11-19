using BenchmarkDotNet.Attributes;
using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;

namespace DungeonCrawler.Benchmarks;

[MemoryDiagnoser]
public class CrawlerBenchmarks
{
    private HttpClient HttpClient { get; } = new HttpClient();

    private TestWebServer Server { get; set; } = null!;

    private Crawler Crawler { get; set; } = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        Server = await TestWebServer.StartAsync(application => application.MapHtml("/", "<html><body></body></html>"));
        Crawler = new Crawler(HttpClient, new UrlNormalizer(), new LinkExtractor(), new CompletionCheck(), new ErrorHandler());
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        await Server.DisposeAsync();
        HttpClient.Dispose();
    }

    [Benchmark]
    public Task<List<CrawlResult>> CrawlEmptyPageAsync() => Crawler.CrawlAsync(Server.BaseUrl, CancellationToken.None);
}
