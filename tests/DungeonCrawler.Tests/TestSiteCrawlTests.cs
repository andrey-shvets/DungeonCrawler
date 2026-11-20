using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;
using DungeonCrawler.TestCore.Sites;
using DungeonCrawler.Utils;
using NSubstitute;

namespace DungeonCrawler.Tests;

/// <summary>
/// Crawls the generated test site with each crawler setup. The site has 501 HTML pages, 10 files, 10 redirects and 10 broken links.
/// </summary>
[NotInParallel]
public sealed class TestSiteCrawlTests
{
    private static IErrorHandler MockErrorHandler { get; } = Substitute.For<IErrorHandler>();

    public static IEnumerable<Crawler> CrawlerSource()
    {
        yield return CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new UrlNormalizer())
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck())
            .WithErrorHandler(MockErrorHandler)
            .Build();

        yield return CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new ConcurrentCachingUrlNormalizer())
            .WithLinkExtractor(new ConcurrentScanningLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck())
            .WithErrorHandler(MockErrorHandler)
            .Build();
    }

    // CachingUrlNormalizer and ScanningLinkExtractor are not safe for concurrent use, so they run only with the sequential crawler.
    public static IEnumerable<SequentialCrawler> SequentialCrawlerSource()
    {
        yield return CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new CachingUrlNormalizer())
            .WithLinkExtractor(new ScanningLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck())
            .WithErrorHandler(MockErrorHandler)
            .BuildSequential();
    }

    [Before(Test)]
    public void ResetMockErrorHandler() => MockErrorHandler.ClearReceivedCalls();

    [Test]
    [MethodDataSource(nameof(CrawlerSource))]
    public async Task CrawlAsync_GeneratedTestSite_ReturnsEveryPageOnceAndReportsEveryBrokenLink(Crawler crawler) =>
        await CrawlGeneratedTestSiteAndCheckResultsAsync(crawler.CrawlAsync);

    [Test]
    [MethodDataSource(nameof(SequentialCrawlerSource))]
    public async Task SequentialCrawlAsync_GeneratedTestSite_ReturnsEveryPageOnceAndReportsEveryBrokenLink(SequentialCrawler crawler) =>
        await CrawlGeneratedTestSiteAndCheckResultsAsync(crawler.CrawlAsync);

    private static async Task CrawlGeneratedTestSiteAndCheckResultsAsync(Func<Uri, CancellationToken, Task<List<CrawlResult>>> crawlAsync)
    {
        TestSite? site = null;
        await using var server = await TestWebServer.StartAsync(app => app.MapTestSite(() => site!));
        site = TestSiteGenerator.Generate(server.BaseUrl);

        var crawledPages = await crawlAsync(server.BaseUrl, CancellationToken.None);

        // 521 results: 501 HTML pages with links; 10 files and 10 broken links without. Redirects resolve to pages.
        await Assert.That(site.ExpectedCrawlResultCount).IsEqualTo(521);
        await Assert.That(crawledPages.Count).IsEqualTo(521);
        await Assert.That(crawledPages.Select(page => page.Url).Distinct().Count()).IsEqualTo(521);
        await Assert.That(crawledPages.Count(page => page.Links.Count > 0)).IsEqualTo(501);
        await Assert.That(crawledPages.Count(page => page.Links.Count == 0)).IsEqualTo(20);
        MockErrorHandler.ReceivedWithAnyArgs(10).Handle(default!, default!);

        for (var index = 0; index < 10; index++)
            MockErrorHandler.Received(1).Handle(server.Url($"/broken/{index}"), Arg.Any<HttpRequestException>());
    }
}
