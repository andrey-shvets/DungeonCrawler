using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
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
    private static IProgressHandler MockProgressHandler { get; } = Substitute.For<IProgressHandler>();

    public static IEnumerable<Crawler> CrawlerSource()
    {
        yield return CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new UrlNormalizer())
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(MockProgressHandler)
            .Build();

        yield return CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(new CachingUrlNormalizer())
            .WithLinkExtractor(new ScanningLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(MockProgressHandler)
            .Build();
    }

    [Before(Test)]
    public void ResetMockProgressHandler() => MockProgressHandler.ClearReceivedCalls();

    [Test]
    [MethodDataSource(nameof(CrawlerSource))]
    public async Task CrawlAsync_GeneratedTestSite_ReturnsEveryPageOnceAndReportsEveryBrokenLink(Crawler crawler)
    {
        TestSite? site = null;
        await using var server = await TestWebServer.StartAsync(app => app.MapTestSite(() => site!));
        site = TestSiteGenerator.Generate(server.BaseUrl);

        var crawledPages = await crawler.CrawlAsync(server.BaseUrl, CancellationToken.None);

        // 521 results: 501 HTML pages with links; 10 files and 10 broken links without. Redirects resolve to pages.
        await Assert.That(site.ExpectedCrawlResultCount).IsEqualTo(521);
        await Assert.That(crawledPages.Count).IsEqualTo(521);
        await Assert.That(crawledPages.Select(page => page.Url).Distinct().Count()).IsEqualTo(521);
        await Assert.That(crawledPages.Count(page => page.Links.Count > 0)).IsEqualTo(501);
        await Assert.That(crawledPages.Count(page => page.Links.Count == 0)).IsEqualTo(20);
        MockProgressHandler.ReceivedWithAnyArgs(521).OnPageFetched(default!, default!);
        MockProgressHandler.Received(10).OnPageFetched(Arg.Is<FetchedPage>(page => page.Error != null), Arg.Any<CrawlContext>());

        for (var index = 0; index < 10; index++)
            MockProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == server.Url($"/broken/{index}") && page.Error is HttpRequestException), Arg.Any<CrawlContext>());
    }
}
