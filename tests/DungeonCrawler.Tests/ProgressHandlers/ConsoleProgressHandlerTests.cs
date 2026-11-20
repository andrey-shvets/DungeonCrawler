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
    public async Task Handle_LoadedPage_WritesLineWithUrlAndLinkCount()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [new Uri("https://carlme.example.com/b"), new Uri("https://carlme.example.com/c")]);

        handler.Handle(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo(["https://carlme.example.com/a: 2 links"]);
    }

    [Test]
    public async Task Handle_FailedPage_WritesLineWithUrlExceptionTypeAndMessage()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var exception = new HttpRequestException("Response status code does not indicate success: 404 (Not Found).");
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [], exception);

        handler.Handle(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo(["https://carlme.example.com/a: HttpRequestException: Response status code does not indicate success: 404 (Not Found)."]);
    }

    [Test]
    [MethodDataSource(nameof(ExceptionTypeCases))]
    public async Task Handle_DifferentExceptionTypes_WritesExceptionTypeName(Exception exception, string expectedTypeName)
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), [], exception);

        handler.Handle(page, CrawlContextBuilder.BuildDefault());

        await Assert.That(ReadLines(writer)).IsEquivalentTo([$"https://carlme.example.com/a: {expectedTypeName}: Request failed"]);
    }

    [Test]
    public async Task Handle_SeveralPages_WritesOneLinePerPage()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.BuildDefault();

        handler.Handle(new FetchedPage(new Uri("https://carlme.example.com/a"), []), context);
        handler.Handle(new FetchedPage(new Uri("https://carlme.example.com/b"), [], new HttpRequestException("Request failed")), context);
        handler.Handle(new FetchedPage(new Uri("https://example.org/c"), [new Uri("https://example.org/d")]), context);

        string[] expectedLines =
        [
            "https://carlme.example.com/a: 0 links",
            "https://carlme.example.com/b: HttpRequestException: Request failed",
            "https://example.org/c: 1 links",
        ];
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task Handle_ConcurrentCalls_WritesEveryLineComplete()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var context = CrawlContextBuilder.BuildDefault();
        var pages = Enumerable.Range(1, 10).Select(number => new FetchedPage(new Uri($"https://carlme.example.com/{number}"), [])).ToList();

        await Task.WhenAll(pages.Select(page => Task.Run(() => handler.Handle(page, context))));

        var expectedLines = Enumerable.Range(1, 10).Select(number => $"https://carlme.example.com/{number}: 0 links");
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task Constructor_NullWriter_ThrowsArgumentNullException()
    {
        await Assert.That(() => new ConsoleProgressHandler(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Handle_NullPage_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);

        await Assert.That(() => handler.Handle(null!, CrawlContextBuilder.BuildDefault())).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Handle_NullContext_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleProgressHandler(writer);
        var page = new FetchedPage(new Uri("https://carlme.example.com/a"), []);

        await Assert.That(() => handler.Handle(page, null!)).ThrowsExactly<ArgumentNullException>();
    }

    private static string[] ReadLines(StringWriter writer) =>
        writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
}
