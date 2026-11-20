using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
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

    public static IEnumerable<Func<(IUrlNormalizer UrlNormalizer, ILinkExtractor LinkExtractor)>> ComponentSource()
    {
        yield return () => (new UrlNormalizer(), new RegexLinkExtractor());
        yield return () => (new CachingUrlNormalizer(), new ScanningLinkExtractor());
    }

    [Before(Test)]
    public void ResetMockProgressHandler() => MockProgressHandler.ClearReceivedCalls();

    [Test]
    [MethodDataSource(nameof(ComponentSource))]
    public async Task CrawlAsync_GeneratedTestSite_ReturnsEveryPageOnceAndReportsEveryBrokenLink(IUrlNormalizer urlNormalizer, ILinkExtractor linkExtractor)
    {
        TestSite? site = null;
        await using var server = await TestWebServer.StartAsync(app => app.MapTestSite(() => site!));
        site = TestSiteGenerator.Generate(server.BaseUrl);
        using var crawler = CrawlerBuilder.Configure()
            .WithUrlFilter(UrlFilterBuilder.Configure().AllowHttpOnly().AllowHosts(server.BaseUrl.Authority).WithVisitedUrlFilter(urlNormalizer).Build())
            .WithUrlNormalizer(urlNormalizer)
            .WithLinkExtractor(linkExtractor)
            .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
            .WithProgressHandler(MockProgressHandler)
            .Build();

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
