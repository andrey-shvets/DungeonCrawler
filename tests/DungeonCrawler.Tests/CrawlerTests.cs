using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;
using DungeonCrawler.TestCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using TUnit.Assertions.Enums;

namespace DungeonCrawler.Tests;

public sealed class CrawlerTests
{
    [Test]
    public async Task CrawlAsync_FollowsInScopeLinks_AndVisitsEachPageOnce()
    {
        await using var server = await TestWebServer.StartAsync(application => application
            .MapHtml("/", """<a href="/a">a</a><a href="/b">b</a>""")
            .MapHtml("/a", """<a href="/">home</a><a href="/b">b</a>""")
            .MapHtml("/b", """<a href="/a#top">a</a>"""));

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/"), Url(server, "/a"), Url(server, "/b")], CollectionOrdering.Matching);
        await Assert.That(LinksOf(results, Url(server, "/b"))).IsEquivalentTo([Url(server, "/a")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_ListsExternalLinks_ButDoesNotFollowThem()
    {
        await using var server = await TestWebServer.StartAsync(application => application
            .MapHtml("/", """<a href="https://facebook.com/example">fb</a><a href="https://quotes.toscrape.com/">community</a>"""));

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/")], CollectionOrdering.Matching);
        await Assert.That(results[0].Links).IsEquivalentTo(["https://facebook.com/example", "https://quotes.toscrape.com/"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_DuplicateLinksOnPage_AreListedOnce()
    {
        await using var server = await TestWebServer.StartAsync(application => application
            .MapHtml("/", """<a href="/a">a</a><a href="/a#section">a</a><a href="/a">a</a>""")
            .MapHtml("/a", "<p>empty</p>"));

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results[0].Links).IsEquivalentTo([Url(server, "/a")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_NonHtmlPage_IsVisitedWithNoLinks()
    {
        await using var server = await TestWebServer.StartAsync(application =>
        {
            application.MapHtml("/", """<a href="/data.txt">data</a>""");
            application.MapGet("/data.txt", () => Results.Text("""<a href="/hidden">hidden</a>""", "text/plain"));
        });

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/"), Url(server, "/data.txt")], CollectionOrdering.Matching);
        await Assert.That(LinksOf(results, Url(server, "/data.txt"))).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_FailingPage_IsVisitedWithNoLinks_AndCrawlContinues()
    {
        await using var server = await TestWebServer.StartAsync(application =>
        {
            application.MapHtml("/", """<a href="/missing">missing</a><a href="/broken">broken</a><a href="/ok">ok</a>""");
            application.MapGet("/broken", () => Results.StatusCode(StatusCodes.Status500InternalServerError));
            application.MapHtml("/ok", "<p>ok</p>");
        });

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/"), Url(server, "/missing"), Url(server, "/broken"), Url(server, "/ok")], CollectionOrdering.Matching);
        await Assert.That(LinksOf(results, Url(server, "/missing"))).IsEmpty();
        await Assert.That(LinksOf(results, Url(server, "/broken"))).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_TimedOutPage_IsVisitedWithNoLinks()
    {
        await using var server = await TestWebServer.StartAsync(application =>
        {
            application.MapHtml("/", """<a href="/slow">slow</a>""");
            application.MapGet("/slow", async (CancellationToken requestAborted) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), requestAborted);

                return Results.Content("""<a href="/hidden">hidden</a>""", "text/html");
            });
        });

        var results = await CrawlAsync(server.BaseUrl, TimeSpan.FromMilliseconds(300));

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/"), Url(server, "/slow")], CollectionOrdering.Matching);
        await Assert.That(LinksOf(results, Url(server, "/slow"))).IsEmpty();
    }

    [Test]
    public async Task CrawlAsync_RedirectWithinScope_IsFollowed()
    {
        await using var server = await TestWebServer.StartAsync(application =>
        {
            application.MapHtml("/", """<a href="/old">old</a>""");
            application.MapGet("/old", () => Results.Redirect("/new"));
            application.MapHtml("/new", """<a href="/next">next</a>""");
            application.MapHtml("/next", "<p>next</p>");
        });

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/"), Url(server, "/old"), Url(server, "/next")], CollectionOrdering.Matching);
        await Assert.That(LinksOf(results, Url(server, "/old"))).IsEquivalentTo([Url(server, "/next")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_RedirectOutOfScope_IsDiscarded()
    {
        await using var external = await TestWebServer.StartAsync(application => application.MapHtml("/", "<p>external</p>"));
        await using var server = await TestWebServer.StartAsync(application =>
        {
            application.MapHtml("/", """<a href="/away">away</a>""");
            application.MapGet("/away", () => Results.Redirect(external.BaseUrl.AbsoluteUri));
        });

        var results = await CrawlAsync(server.BaseUrl);

        await Assert.That(results.Select(result => result.Url)).IsEquivalentTo([Url(server, "/")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CrawlAsync_StopsAfterHundredPages()
    {
        await using var server = await TestWebServer.StartAsync(application =>
            application.MapGet("/page/{number:int}", (int number) => Results.Content($"""<a href="/page/{number + 1}">next</a>""", "text/html")));

        var results = await CrawlAsync(server.Url("/page/1"));

        await Assert.That(results.Count).IsEqualTo(100);
    }

    private static async Task<List<CrawlResult>> CrawlAsync(Uri startUrl, TimeSpan? timeout = null)
    {
        using var httpClient = new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(5) };
        var crawler = new Crawler(httpClient, new UrlNormalizer(), new LinkExtractor(), new CompletionCheck(), new ErrorHandler());

        return await crawler.CrawlAsync(startUrl, CancellationToken.None);
    }

    private static string Url(TestWebServer server, string path) => server.Url(path).AbsoluteUri;

    private static IReadOnlyList<string> LinksOf(List<CrawlResult> results, string url) => results.Single(result => result.Url == url).Links;
}
