using DungeonCrawler.Filters;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.TestCore;
using DungeonCrawler.Tests.Utils;
using DungeonCrawler.Utils;
using NSubstitute;

namespace DungeonCrawler.Tests;

public sealed class CrawlerTests : CrawlerTestsBase
{
    [Test]
    public async Task CrawlAsync_StartPageWithoutLinks_ReturnsOnlyStartPage()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>No links</p>"));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_PagesLinkedInChain_CrawlsEveryPage()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", """<a href="/b">B</a>""");
            app.MapHtml("/b", "<p>End</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri, server.Url("/b").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
    }

    [Test]
    public async Task CrawlAsync_PagesLinkingToEachOther_RequestsEachPageOnce()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/a", """<a href="/b">B</a>""");
            app.MapHtml("/b", """<a href="/a">A</a>""");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/a");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/a", "/b"]);
    }

    [Test]
    public async Task CrawlAsync_PageLinkingToItself_RequestsPageOnce()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", """<a href="/">Home</a>"""));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/"]);
    }

    [Test]
    [Arguments("/a#top")]
    [Arguments("./a")]
    [Arguments("/b/../a")]
    [Arguments("/%61")]
    public async Task CrawlAsync_LinksToSamePageInDifferentForms_RequestsPageOnce(string otherFormOfA)
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", $"""<a href="/a">A</a><a href="{otherFormOfA}">A again</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/", "/a"]);
    }

    [Test]
    public async Task CrawlAsync_LinksDifferingOnlyByPathCase_RequestsEachPath()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">a</a><a href="/A">A</a>""");
            app.MapHtml("/a", "<p>a</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/", "/a", "/A"]);
    }

    [Test]
    public async Task CrawlAsync_LinkToExternalSite_ListsLinkWithoutRequestingIt()
    {
        await using var external = await TestWebServer.StartAsync(app => app.MapHtml("/x", "<p>External</p>"));
        var externalUrl = external.Url("/x");
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", $"""<a href="{externalUrl}">External</a>"""));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages[0].Links).IsEquivalentTo([externalUrl.AbsoluteUri]);
        await Assert.That(external.RequestedPaths).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_PageLinkedFromSeveralPages_RequestsPageOnce()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/b">B</a>""");
            app.MapHtml("/a", """<a href="/c">C</a>""");
            app.MapHtml("/b", """<a href="/c">C</a>""");
            app.MapHtml("/c", "<p>C</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/", "/a", "/b", "/c"]);
    }

    [Test]
    public async Task CrawlAsync_DuplicateLinksOnPage_ListsNormalizedLinkOnce()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a><a href="/a#top">A top</a><a href="/a">A again</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Single(page => page.Url == startUrl.AbsoluteUri).Links).IsEquivalentTo([server.Url("/a").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_RelativeLinks_ListsAbsoluteUrls()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/dir/page", """<a href="b">B</a><a href="../c">C</a>"""));
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 1);
        var startUrl = server.Url("/dir/page");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Single(page => page.Url == startUrl.AbsoluteUri).Links).IsEquivalentTo([server.Url("/dir/b").AbsoluteUri, server.Url("/c").AbsoluteUri]);
    }

    [Test]
    public async Task Build_UrlFilterWithoutVisitedUrlFilter_ThrowsArgumentException()
    {
        var builder = CrawlerBuilder.Configure()
            .WithUrlFilter(UrlFilterBuilder.Configure().AllowHttpOnly().Build())
            .WithUrlNormalizer(new UrlNormalizer())
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().Build())
            .WithProgressHandler(ProgressHandler);

        await Assert.That(builder.Build).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task Build_VisitedUrlFilterAsTheUrlFilter_CreatesCrawler()
    {
        using var crawler = CrawlerBuilder.Configure()
            .WithUrlFilter(new VisitedUrlFilter(new UrlNormalizer()))
            .WithUrlNormalizer(new UrlNormalizer())
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(CompletionCheckBuilder.Configure().Build())
            .WithProgressHandler(ProgressHandler)
            .Build();

        await Assert.That(crawler).IsNotNull();
    }

    [Test]
    public async Task CrawlAsync_StartUrlRejectedByFilter_ReturnsNoPagesAndRequestsNothing()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>Home</p>"));
        using var crawler = CreateCrawler(new Uri("https://carlme.example.com/"));

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        await Assert.That(crawledPages).IsEmpty();
        await Assert.That(server.RequestedPaths).IsEmpty();
        ProgressHandler.Received(1).OnCrawlFinished(Arg.Any<CrawlContext>(), Crawler.StartUrlNotAllowedReason);
    }

    [Test]
    public async Task CrawlAsync_InScopeRedirect_ReturnsFinalUrlWithLinksResolvedAgainstIt()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/old">Old</a>""");
            app.MapRedirect("/old", "/new/");
            app.MapHtml("/new/", """<a href="b">B</a>""");
            app.MapHtml("/new/b", "<p>B</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, server.Url("/new/").AbsoluteUri, server.Url("/new/b").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == server.Url("/new/").AbsoluteUri).Links).IsEquivalentTo([server.Url("/new/b").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_RedirectToExternalSite_DiscardsPage()
    {
        await using var external = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>External</p>"));
        var externalUrl = external.Url("/");
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/away">Away</a>""");
            app.MapRedirect("/away", externalUrl.AbsoluteUri);
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_StartUrlRedirectingToExternalSite_ReturnsNoPages()
    {
        await using var external = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>External</p>"));
        var externalUrl = external.Url("/");
        await using var server = await TestWebServer.StartAsync(app => app.MapRedirect("/", externalUrl.AbsoluteUri));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_RedirectToVisitedPage_DiscardsPage()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/old">Old</a>""");
            app.MapRedirect("/old", "/");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_RedirectToPageWithErrorStatusCode_ReturnsAndReportsFinalUrlOnce()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/old">Old</a><a href="/missing">Missing</a>""");
            app.MapRedirect("/old", "/missing");
            app.MapStatusCode("/missing", 404);
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");
        var missingUrl = server.Url("/missing");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri, missingUrl.AbsoluteUri]);
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.Error != null), Arg.Any<CrawlContext>());
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == missingUrl && page.Error is HttpRequestException), Arg.Any<CrawlContext>());
    }

    [Test]
    public async Task CrawlAsync_SameInstanceCalledTwice_ReturnsIndependentResults()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var firstCrawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);
        var secondCrawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri];
        await Assert.That(firstCrawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(secondCrawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
    }

    [Test]
    public async Task CrawlAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>Home</p>"));
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.That(async () => { await crawler.CrawlAsync(startUrl, cancellationTokenSource.Token); }).Throws<OperationCanceledException>();
        ProgressHandler.DidNotReceive().OnPageFetched(Arg.Is<FetchedPage>(page => page.Error != null), Arg.Any<CrawlContext>());
        ProgressHandler.DidNotReceiveWithAnyArgs().OnCrawlFinished(default!, default!);
    }

    [Test]
    public async Task CrawlAsync_NullStartUrl_ThrowsArgumentNullException()
    {
        var urlNormalizer = Substitute.For<IUrlNormalizer>();
        using var crawler = CreateCrawler(CrawlContextBuilder.DefaultStartUrl, urlNormalizer);

        await Assert.That(async () => { await crawler.CrawlAsync(null!, CancellationToken.None); }).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task CrawlAsync_RelativeStartUrl_ThrowsArgumentException()
    {
        var urlNormalizer = Substitute.For<IUrlNormalizer>();
        using var crawler = CreateCrawler(CrawlContextBuilder.DefaultStartUrl, urlNormalizer);
        var startUrl = new Uri("/", UriKind.Relative);

        await Assert.That(async () => { await crawler.CrawlAsync(startUrl, CancellationToken.None); }).ThrowsExactly<ArgumentException>();
    }
}
