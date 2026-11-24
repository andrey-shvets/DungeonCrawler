using System.Net;
using System.Net.Sockets;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.TestCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace DungeonCrawler.Tests;

public sealed class CrawlerFetchTests : CrawlerTestsBase
{
    public static IEnumerable<Func<ILinkExtractor>> LinkExtractors()
    {
        yield return () => new RegexLinkExtractor();
        yield return () => new ScanningLinkExtractor();
    }

    [Test]
    public async Task CrawlAsync_AnyPage_SendsConfiguredUserAgent()
    {
        var configuration = new CrawlerConfiguration { UserAgent = "TestCrawler/1.0" };
        string? userAgent = null;
        await using var server = await TestWebServer.StartAsync(app => app.MapGet("/", (HttpContext context) =>
        {
            userAgent = context.Request.Headers.UserAgent;

            return Results.Content("<p>No links</p>", "text/html");
        }));
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), configuration: configuration);
        var startUrl = server.Url("/");

        await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(userAgent).IsEqualTo(configuration.UserAgent);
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
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ProgressHandler.DidNotReceive().OnPageFetched(Arg.Is<FetchedPage>(page => page.Error != null), Arg.Any<CrawlContext>());
    }

    [Test]
    public async Task CrawlAsync_HtmlContentTypeWithCharset_ReturnsPageLinks()
    {
        await using var server = await TestWebServer.StartAsync(app => app.MapContent("/", """<a href="/a">A</a>""", "text/html; charset=utf-8"));
        using var crawler = CreateCrawler(server.BaseUrl, maxPages: 1);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Single(page => page.Url == startUrl.AbsoluteUri).Links).IsEquivalentTo([server.Url("/a").AbsoluteUri]);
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
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");
        var unreadableUrl = server.Url("/unreadable");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, unreadableUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == unreadableUrl.AbsoluteUri).Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == unreadableUrl && page.Error is InvalidOperationException), Arg.Any<CrawlContext>());
    }

    [Test]
    public async Task CrawlAsync_ResponseWithoutContentType_ReturnsPageWithoutLinks()
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapContentWithoutContentType("/", """<a href="/a">A</a>""");
            app.MapHtml("/a", "<p>A</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([server.Url("/").AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ProgressHandler.DidNotReceive().OnPageFetched(Arg.Is<FetchedPage>(page => page.Error != null), Arg.Any<CrawlContext>());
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
        using var crawler = CreateCrawler(server.BaseUrl);
        var startUrl = server.Url("/");
        var brokenUrl = server.Url("/broken");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, brokenUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == brokenUrl.AbsoluteUri).Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == brokenUrl && page.Error is HttpRequestException), Arg.Any<CrawlContext>());
    }

    [Test]
    public async Task CrawlAsync_StartUrlWithoutServer_ReturnsStartPageWithoutLinksAndReportsError()
    {
        var startUrl = new Uri($"http://127.0.0.1:{GetUnusedPort()}/");
        using var crawler = CreateCrawler(startUrl);

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo([startUrl.AbsoluteUri]);
        await Assert.That(crawledPages[0].Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == startUrl && page.Error is HttpRequestException), Arg.Any<CrawlContext>());
    }

    [Test]
    public async Task CrawlAsync_PageSlowerThanRequestTimeout_ReportsTimeoutAndContinuesCrawl()
    {
        var configuration = new CrawlerConfiguration { RequestTimeout = TimeSpan.FromSeconds(1) };
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/slow">Slow</a><a href="/ok">OK</a>""");
            app.MapDelayedHtml("/slow", configuration.RequestTimeout * 2, """<a href="/a">A</a>""");
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), configuration: configuration);
        var startUrl = server.Url("/");
        var slowUrl = server.Url("/slow");

        var crawledPages = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, slowUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == slowUrl.AbsoluteUri).Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == slowUrl && page.Error is TaskCanceledException), Arg.Any<CrawlContext>());
    }

    [Test]
    [MethodDataSource(nameof(LinkExtractors))]
    public async Task CrawlAsync_ConnectionDroppedWhileReadingBody_ReportsErrorAndContinuesCrawl(ILinkExtractor linkExtractor)
    {
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/dropped">Dropped</a><a href="/ok">OK</a>""");
            app.MapAbortedHtml("/dropped", "<html><body><a href=\"/a\">A</a>");
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), linkExtractor: linkExtractor);
        var droppedUrl = server.Url("/dropped");

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, droppedUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == droppedUrl.AbsoluteUri).Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == droppedUrl && page.Error != null), Arg.Any<CrawlContext>());
    }

    [Test]
    [MethodDataSource(nameof(LinkExtractors))]
    public async Task CrawlAsync_BodyStalledLongerThanRequestTimeout_ReportsTimeoutAndContinuesCrawl(ILinkExtractor linkExtractor)
    {
        var configuration = new CrawlerConfiguration { RequestTimeout = TimeSpan.FromSeconds(1) };
        await using var server = await TestWebServer.StartAsync(app =>
        {
            app.MapHtml("/", """<a href="/stalled">Stalled</a><a href="/ok">OK</a>""");
            app.MapStalledHtml("/stalled", "<html><body><a href=\"/a\">A</a>", configuration.RequestTimeout * 2);
            app.MapHtml("/ok", "<p>OK</p>");
        });
        using var crawler = CreateCrawler(server.BaseUrl, new UrlNormalizer(), linkExtractor: linkExtractor, configuration: configuration);
        var stalledUrl = server.Url("/stalled");

        var crawledPages = await crawler.CrawlAsync(server.Url("/"), CancellationToken.None);

        string[] expectedUrls = [server.Url("/").AbsoluteUri, stalledUrl.AbsoluteUri, server.Url("/ok").AbsoluteUri];
        await Assert.That(crawledPages.Select(page => page.Url)).IsEquivalentTo(expectedUrls);
        await Assert.That(crawledPages.Single(page => page.Url == stalledUrl.AbsoluteUri).Links).IsEmpty();
        ProgressHandler.Received(1).OnPageFetched(Arg.Is<FetchedPage>(page => page.FinalUrl == stalledUrl && page.Error is OperationCanceledException), Arg.Any<CrawlContext>());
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
}
