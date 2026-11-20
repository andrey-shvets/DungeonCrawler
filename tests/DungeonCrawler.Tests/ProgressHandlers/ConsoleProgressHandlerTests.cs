using DungeonCrawler.Models;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.ProgressHandlers;

public sealed class ConsoleProgressHandlerTests
{
    public static IEnumerable<Func<(Exception Exception, string ExpectedTypeName)>> ExceptionTypeCases()
    {
        yield return () => (new HttpRequestException("Request failed"), "HttpRequestException");
        yield return () => (new TaskCanceledException("Request failed"), "TaskCanceledException");
    }

    [Test]
    public async Task OnPageFetched_LoadedPage_WritesLineWithUrlAndLinkCount()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [new Uri("https://carlme.example.com/b"), new Uri("https://carlme.example.com/c")]);

        handler.OnPageFetched(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo(["[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/a: 2 links"]);
    }

    [Test]
    public async Task OnPageFetched_FailedPage_WritesLineWithUrlExceptionTypeAndMessage()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var exception = new HttpRequestException("Response status code does not indicate success: 404 (Not Found).");
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [], exception);

        handler.OnPageFetched(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo(["[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/a: HttpRequestException: Response status code does not indicate success: 404 (Not Found)."]);
    }

    [Test]
    [MethodDataSource(nameof(ExceptionTypeCases))]
    public async Task OnPageFetched_DifferentExceptionTypes_WritesExceptionTypeName(Exception exception, string expectedTypeName)
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [], exception);

        handler.OnPageFetched(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo([$"[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/a: {expectedTypeName}: Request failed"]);
    }

    [Test]
    public async Task OnPageFetched_SeveralPages_WritesOneLinePerPage()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.BuildDefault();

        handler.OnPageFetched(new FetchedPage(new Uri("https://carlme.example.com/a"), []), context);
        handler.OnPageFetched(new FetchedPage(new Uri("https://carlme.example.com/b"), [], new HttpRequestException("Request failed")), context);
        handler.OnPageFetched(new FetchedPage(new Uri("https://example.org/c"), [new Uri("https://example.org/d")]), context);

        string[] expectedLines =
        [
            "[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/a: 0 links",
            "[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/b: HttpRequestException: Request failed",
            "[00:00:00, 0 crawled, 0 pending] https://example.org/c: 1 links",
        ];
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task OnPageFetched_ConcurrentCalls_WritesEveryLineComplete()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.BuildDefault();
        var pages = Enumerable.Range(1, 10).Select(number => new FetchedPage(new Uri($"https://carlme.example.com/{number}"), [])).ToList();

        await Task.WhenAll(pages.Select(page => Task.Run(() => handler.OnPageFetched(page, context))));

        var expectedLines = Enumerable.Range(1, 10).Select(number => $"[00:00:00, 0 crawled, 0 pending] https://carlme.example.com/{number}: 0 links");
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task Constructor_NullWriter_ThrowsArgumentNullException()
    {
        await Assert.That(() => new ConsoleProgressHandler(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task OnPageFetched_NullPage_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        await Assert.That(() => handler.OnPageFetched(null!, CrawlContextBuilder.BuildDefault())).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task OnPageFetched_NullContext_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), []);

        await Assert.That(() => handler.OnPageFetched(page, null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task OnPageFetched_ContextWithCrawledPagesAndElapsedTime_WritesThemBeforeTheUrl()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.Configure()
            .WithStartUrl(CrawlContextBuilder.DefaultStartUrl)
            .WithRandomCrawledPages(152)
            .WithElapsed(TimeSpan.FromMinutes(83))
            .Build();

        handler.OnPageFetched(new FetchedPage(new Uri("https://carlme.example.com/a"), []), context);

        await Assert.That(ReadLines(writer).Single()).StartsWith("[01:23:");
        await Assert.That(ReadLines(writer).Single()).EndsWith(", 152 crawled, 0 pending] https://carlme.example.com/a: 0 links");
    }

    [Test]
    public async Task OnCrawlStarted_AnyContext_WritesLineWithStartUrl()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        handler.OnCrawlStarted(CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo([$"Crawl started: {CrawlContextBuilder.DefaultStartUrl}"]);
    }

    [Test]
    public async Task OnCrawlFinished_AnyContext_WritesLineWithReasonPageCountErrorCountAndElapsedTime()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.Configure()
            .WithStartUrl(CrawlContextBuilder.DefaultStartUrl)
            .WithRandomCrawledPages(3)
            .WithElapsed(TimeSpan.FromHours(2))
            .Build();

        handler.OnCrawlFinished(context, "Page limit reached: 3 pages");

        await Assert.That(ReadLines(writer).Last()).StartsWith("Crawl finished: Page limit reached: 3 pages; 3 pages, 0 errors, 02:00:");
    }

    [Test]
    public async Task OnCrawlStarted_NullContext_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        await Assert.That(() => handler.OnCrawlStarted(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task OnCrawlFinished_NullContext_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        await Assert.That(() => handler.OnCrawlFinished(null!, "Done")).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task OnCrawlFinished_NullReason_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        await Assert.That(() => handler.OnCrawlFinished(CrawlContextBuilder.BuildDefault(), null!)).ThrowsExactly<ArgumentNullException>();
    }

    private static string[] ReadLines(StringWriter writer) =>
        writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
}
