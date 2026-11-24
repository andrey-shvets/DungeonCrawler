using System.Collections.Concurrent;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;
using DungeonCrawler.Utils;
using NSubstitute;

namespace DungeonCrawler.Tests;

public sealed class CrawlerCompletionTests : CrawlerTestsBase
{
    [Test]
    public async Task CrawlAsync_MoreReachablePagesThanMaxPages_CrawlsAtLeastMaxPages()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/1", """<a href="/2">2</a>""");
            app.MapHtml("/2", """<a href="/3">3</a>""");
            app.MapHtml("/3", """<a href="/4">4</a>""");
            app.MapHtml("/4", """<a href="/5">5</a>""");
            app.MapHtml("/5", "<p>End</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 3);
        var startUrl = server.Url("/1");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Count).IsGreaterThanOrEqualTo(3);
    }

    [Test]
    public async Task CrawlAsync_MaxPagesOfOne_ReturnsAtLeastStartPage()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 1);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).Contains(server.Url("/").AbsoluteUri);
    }

    [Test]
    public async Task CrawlAsync_MaxPagesReachedOnStartPage_DoesNotCrawlQueuedLinks()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/b">B</a>""");
            app.MapHtml("/a", "<p>A</p>");
            app.MapHtml("/b", "<p>B</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), maxPages: 1, configuration: new CrawlerConfiguration { MaxDegreeOfParallelism = 1 });

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_MaxPagesReachedWithUrlsQueued_DoesNotCrawlQueuedUrls()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/b">B</a><a href="/c">C</a>""");
            app.MapHtml("/a", "<p>A</p>");
            app.MapHtml("/b", "<p>B</p>");
            app.MapHtml("/c", "<p>C</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), maxPages: 2, configuration: new CrawlerConfiguration { MaxDegreeOfParallelism = 1 });

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_MaxPagesReachedWhilePageInProgress_FinishesPageInProgress()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/slow">Slow</a>""");
            app.MapHtml("/a", """<a href="/c">C</a>""");
            app.MapDelayedHtml("/slow", TimeSpan.FromMilliseconds(500), "<p>Slow</p>");
            app.MapHtml("/c", "<p>C</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), maxPages: 2, configuration: new CrawlerConfiguration { MaxDegreeOfParallelism = 2 });

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri, server.Url("/slow").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
    }

    [Test]
    public async Task CrawlAsync_FewerReachablePagesThanMaxPages_CrawlsAllReachablePages()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 10);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_CompletionCheckThatReadsErrors_CanStopCrawlAfterError()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/broken">Broken</a><a href="/slow">Slow</a>""");
            app.MapStatusCode("/broken", 404);
            app.MapDelayedHtml("/slow", TimeSpan.FromSeconds(1), """<a href="/after">After</a>""");
            app.MapHtml("/after", "<p>After</p>");
        });
        var brokenUrl = server.Url("/broken");
        var completionCheck = Substitute.For<ICompletionCheck>();
        completionCheck.CheckCompletion(Arg.Any<CrawlContext>())
            .Returns(call => call.Arg<CrawlContext>().Errors.Any(error => error.Url == brokenUrl && error.Exception is HttpRequestException)
                ? CompletionResult.Complete("Broken page")
                : CompletionResult.NotComplete);
        using var crawler = CrawlerBuilder.Configure()
            .WithUrlFilter(CreateUrlFilter(server.BaseUrl, new UrlNormalizer()))
            .WithUrlNormalizer(new UrlNormalizer())
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(completionCheck)
            .WithProgressHandler(ProgressHandler)
            .Build();

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).Contains(brokenUrl.AbsoluteUri);
        await Assert.That(crawledPages.Select(page => page.Url)).DoesNotContain(server.Url("/after").AbsoluteUri);
    }

    [Test]
    public async Task CrawlAsync_SinglePage_NotifiesStartPageAndFinishInOrder()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>No links</p>"));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        Received.InOrder(() =>
        {
            ProgressHandler.OnCrawlStarted(Arg.Is<CrawlContext>(context => context.StartUrl == startUrl));
            ProgressHandler.OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == startUrl), Arg.Any<CrawlContext>());
            ProgressHandler.OnCrawlFinished(Arg.Any<CrawlContext>(), Arg.Any<string>());
        });
    }

    [Test]
    public async Task CrawlAsync_PagesLinkingToEachOther_ReportsPendingUrlsWhileCrawlingAndNoneAtTheFinish()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/b">B</a>""");
            app.MapHtml("/a", """<a href="/">Home</a>""");
            app.MapHtml("/b", """<a href="/">Home</a>""");
        });
        var pendingCounts = new ConcurrentBag<int>();
        ProgressHandler.When(handler => handler.OnPageFetched(Arg.Any<FetchedPage>(), Arg.Any<CrawlContext>()))
            .Do(call => pendingCounts.Add(call.Arg<CrawlContext>().PendingUrlCount));
        using var crawler = CreateCrawler(server.BaseUrl);

        await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        await Assert.That(pendingCounts).All(count => count >= 1);
        ProgressHandler.Received(1).OnCrawlFinished(Arg.Is<CrawlContext>(context => context.PendingUrlCount == 0), Arg.Any<string>());
    }

    [Test]
    public async Task CrawlAsync_EveryReachablePageCrawled_FinishesWithAllPagesCrawledReason()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 10);

        await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        ProgressHandler.Received(1).OnCrawlFinished(Arg.Is<CrawlContext>(context => context.CrawledPages.Count == 2), Crawler.AllPagesCrawledReason);
    }

    [Test]
    public async Task CrawlAsync_CompletionConditionMet_FinishesWithItsDescription()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 1);

        await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        ProgressHandler.Received(1).OnCrawlFinished(Arg.Any<CrawlContext>(), "Page limit reached: 1 pages");
    }
}
