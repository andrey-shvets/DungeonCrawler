using System.Net;
using System.Net.Sockets;
using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Filters;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;
using DungeonCrawler.Utils;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace DungeonCrawler.Tests;

public sealed class CrawlerTests
{
    private IErrorHandler ErrorHandler { get; } = Substitute.For<IErrorHandler>();

    [Test]
    public async Task CrawlAsync_StartPageWithoutLinks_ReturnsOnlyStartPage()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", "<p>No links</p>"));
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/a");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/a", "/b"]);
    }

    [Test]
    public async Task CrawlAsync_PageLinkingToItself_RequestsPageOnce()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", """<a href="/">Home</a>"""));
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages[0].Links).IsEquivalentTo([server.Url("/a").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_SeveralLinksOnPage_ListsLinksInFirstSeenOrder()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/", """<a href="/c">C</a><a href="/a">A</a><a href="/b">B</a><a href="/a">A again</a>"""));
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedLinks = [server.Url("/c").AbsoluteUri, server.Url("/a").AbsoluteUri, server.Url("/b").AbsoluteUri];
        await Assert.That(crawledPages[0].Links).IsEquivalentTo(expectedLinks, CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_RelativeLinks_ListsAbsoluteUrls()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapHtml("/dir/page", """<a href="b">B</a><a href="../c">C</a>"""));
        using var crawler = CreateCrawler(maxPages: 1);
        var startUrl = server.Url("/dir/page");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages[0].Links).IsEquivalentTo([server.Url("/dir/b").AbsoluteUri, server.Url("/c").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_MoreReachablePagesThanMaxPages_CrawlsMaxPagesAndRequestsNoMore()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/1", """<a href="/2">2</a>""");
            app.MapHtml("/2", """<a href="/3">3</a>""");
            app.MapHtml("/3", """<a href="/4">4</a>""");
            app.MapHtml("/4", """<a href="/5">5</a>""");
            app.MapHtml("/5", "<p>End</p>");
        });
        using var crawler = CreateCrawler(maxPages: 3);
        var startUrl = server.Url("/1");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Count).IsEqualTo(3);
        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/1", "/2", "/3"]);
    }

    [Test]
    public async Task CrawlAsync_MaxPagesOfOne_ReturnsOnlyStartPage()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(maxPages: 1);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(server.RequestedPaths).IsEquivalentTo(["/"]);
    }

    [Test]
    public async Task CrawlAsync_FewerReachablePagesThanMaxPages_CrawlsAllReachablePages()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(maxPages: 10);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri, server.Url("/a").AbsoluteUri]);
    }

    [Test]
    [Arguments("app/json")]
    [Arguments("text/plain")]
    public async Task CrawlAsync_NonHtmlContentType_ReturnsPageWithoutLinks(string contentType)
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapContent("/", """<a href="/a">A</a>""", contentType);
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ErrorHandler.DidNotReceiveWithAnyArgs().Handle(default!, default!);
    }

    [Test]
    public async Task CrawlAsync_HtmlContentTypeWithCharset_ReturnsPageLinks()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapContent("/", """<a href="/a">A</a>""", "text/html; charset=utf-8"));
        using var crawler = CreateCrawler(maxPages: 1);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages[0].Links).IsEquivalentTo([server.Url("/a").AbsoluteUri]);
    }

    [Test]
    public async Task CrawlAsync_HtmlContentTypeWithUnsupportedCharset_ReportsErrorAndContinuesCrawl()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/unreadable">Unreadable</a><a href="/ok">OK</a>""");
            app.MapContentWithRawContentType("/unreadable", """<a href="/a">A</a>""", "text/html; charset=unsupported");
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");
        var unreadableUrl = server.Url("/unreadable");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, unreadableUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == unreadableUrl.AbsoluteUri).Links).IsEmpty();
        ErrorHandler.Received(1).Handle(unreadableUrl, Arg.Any<InvalidOperationException>());
    }

    [Test]
    public async Task CrawlAsync_ResponseWithoutContentType_ReturnsPageWithoutLinks()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapContentWithoutContentType("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ErrorHandler.DidNotReceiveWithAnyArgs().Handle(default!, default!);
    }

    [Test]
    [Arguments(404)]
    [Arguments(500)]
    public async Task CrawlAsync_PageWithErrorStatusCode_ReportsErrorAndContinuesCrawl(int statusCode)
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/broken">Broken</a><a href="/ok">OK</a>""");
            app.MapStatusCode("/broken", statusCode);
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");
        var brokenUrl = server.Url("/broken");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, brokenUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == brokenUrl.AbsoluteUri).Links).IsEmpty();
        ErrorHandler.Received(1).Handle(brokenUrl, Arg.Any<HttpRequestException>());
    }

    [Test]
    public async Task CrawlAsync_StartUrlWithoutServer_ReturnsStartPageWithoutLinksAndReportsError()
    {
        var startUrl = new Uri($"http://127.0.0.1:{GetUnusedPort()}/");
        using var crawler = CreateCrawler();

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([startUrl.AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ErrorHandler.Received(1).Handle(startUrl, Arg.Any<HttpRequestException>());
    }

    [Test]
    public async Task CrawlAsync_PageSlowerThanRequestTimeout_ReportsTimeoutAndContinuesCrawl()
    {
        var delay = Crawler.RequestTimeout * 2;
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/slow">Slow</a><a href="/ok">OK</a>""");
            app.MapDelayedHtml("/slow", delay, """<a href="/a">A</a>""");
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");
        var slowUrl = server.Url("/slow");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, slowUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == slowUrl.AbsoluteUri).Links).IsEmpty();
        ErrorHandler.Received(1).Handle(slowUrl, Arg.Any<TaskCanceledException>());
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");
        var missingUrl = server.Url("/missing");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri, missingUrl.AbsoluteUri]);
        ErrorHandler.ReceivedWithAnyArgs(1).Handle(default!, default!);
        ErrorHandler.Received(1).Handle(missingUrl, Arg.Any<HttpRequestException>());
    }

    [Test]
    public async Task CrawlAsync_SameInstanceCalledTwice_ReturnsIndependentResults()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler();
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
        using var crawler = CreateCrawler();
        var startUrl = server.Url("/");
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.That(async () => { await crawler.CrawlAsync(startUrl, cancellationTokenSource.Token); }).Throws<OperationCanceledException>();
        ErrorHandler.DidNotReceiveWithAnyArgs().Handle(default!, default!);
    }

    [Test]
    public async Task CrawlAsync_NullStartUrl_ThrowsArgumentNullException()
    {
        var urlNormalizer = Substitute.For<IUrlNormalizer>();
        using var crawler = CreateCrawler(urlNormalizer);

        await Assert.That(async () => { await crawler.CrawlAsync(null!, CancellationToken.None); }).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task CrawlAsync_RelativeStartUrl_ThrowsArgumentException()
    {
        var urlNormalizer = Substitute.For<IUrlNormalizer>();
        using var crawler = CreateCrawler(urlNormalizer);
        var startUrl = new Uri("/", UriKind.Relative);

        await Assert.That(async () => { await crawler.CrawlAsync(startUrl, CancellationToken.None); }).ThrowsExactly<ArgumentException>();
    }

    /// <summary>
    /// Finds a loopback port with no listener, so that requests to it are refused.
    /// </summary>
    /// <returns>The port number.</returns>
    private static int GetUnusedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
    }

    /// <summary>
    /// Creates a crawler with the standard components, the given page limit and the substitute <see cref="ErrorHandler"/>.
    /// </summary>
    /// <param name="maxPages">The number of crawled pages after which the crawl is complete.</param>
    /// <returns>The created crawler.</returns>
    private Crawler CreateCrawler(int maxPages = MaxPagesCompletionCheck.DefaultMaxPages) => CreateCrawler(new UrlNormalizer(), maxPages);

    /// <summary>
    /// Creates a crawler with the given normalizer, the standard other components, the given page limit and the substitute <see cref="ErrorHandler"/>.
    /// </summary>
    /// <param name="urlNormalizer">The URL normalizer.</param>
    /// <param name="maxPages">The number of crawled pages after which the crawl is complete.</param>
    /// <returns>The created crawler.</returns>
    private Crawler CreateCrawler(IUrlNormalizer urlNormalizer, int maxPages = MaxPagesCompletionCheck.DefaultMaxPages) =>
        CrawlerBuilder.Configure()
            .WithUrlFilter(new ScopeFilter())
            .WithUrlNormalizer(urlNormalizer)
            .WithLinkExtractor(new RegexLinkExtractor())
            .WithCompletionCheck(new MaxPagesCompletionCheck(maxPages))
            .WithErrorHandler(ErrorHandler)
            .Build();
}
