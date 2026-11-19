using DungeonCrawler.ErrorHandlers;

namespace DungeonCrawler.Tests.ErrorHandlers;

public sealed class ConsoleErrorHandlerTests
{
    public static IEnumerable<Func<(Exception Exception, string ExpectedTypeName)>> ExceptionTypeCases()
    {
        yield return () => (new HttpRequestException("Request failed"), "HttpRequestException");
        yield return () => (new TaskCanceledException("Request failed"), "TaskCanceledException");
    }

    [Test]
    public async Task Handle_SingleError_WritesLineWithUrlExceptionTypeAndMessage()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var url = new Uri("https://carlme.example.com/a");
        var exception = new HttpRequestException("Response status code does not indicate success: 404 (Not Found).");

        handler.Handle(url, exception);

        await Assert.That(ReadLines(writer)).IsEquivalentTo(["https://carlme.example.com/a: HttpRequestException: Response status code does not indicate success: 404 (Not Found)."]);
    }

    [Test]
    [MethodDataSource(nameof(ExceptionTypeCases))]
    public async Task Handle_DifferentExceptionTypes_WritesExceptionTypeName(Exception exception, string expectedTypeName)
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var url = new Uri("https://carlme.example.com/a");

        handler.Handle(url, exception);

        await Assert.That(ReadLines(writer)).IsEquivalentTo([$"https://carlme.example.com/a: {expectedTypeName}: Request failed"]);
    }

    [Test]
    public async Task Handle_SeveralErrors_WritesOneLinePerError()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var firstUrl = new Uri("https://carlme.example.com/a");
        var secondUrl = new Uri("https://carlme.example.com/b");
        var thirdUrl = new Uri("https://example.org/c");
        var exception = new HttpRequestException("Request failed");

        handler.Handle(firstUrl, exception);
        handler.Handle(secondUrl, exception);
        handler.Handle(thirdUrl, exception);

        string[] expectedLines =
        [
            "https://carlme.example.com/a: HttpRequestException: Request failed",
            "https://carlme.example.com/b: HttpRequestException: Request failed",
            "https://example.org/c: HttpRequestException: Request failed",
        ];
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task Handle_ConcurrentCalls_WritesEveryLineComplete()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var urls = Enumerable.Range(1, 10).Select(number => new Uri($"https://carlme.example.com/{number}")).ToList();
        var exception = new HttpRequestException("Request failed");

        await Task.WhenAll(urls.Select(url => Task.Run(() => handler.Handle(url, exception))));

        var expectedLines = Enumerable.Range(1, 10).Select(number => $"https://carlme.example.com/{number}: HttpRequestException: Request failed");
        await Assert.That(ReadLines(writer)).IsEquivalentTo(expectedLines);
    }

    [Test]
    public async Task Constructor_NullWriter_ThrowsArgumentNullException()
    {
        await Assert.That(() => new ConsoleErrorHandler(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Handle_NullUrl_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var exception = new HttpRequestException("Request failed");

        await Assert.That(() => handler.Handle(null!, exception)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Handle_NullException_ThrowsArgumentNullException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var url = new Uri("https://carlme.example.com/a");

        await Assert.That(() => handler.Handle(url, null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Handle_RelativeUrl_ThrowsArgumentException()
    {
        using var writer = new StringWriter();
        var handler = new ConsoleErrorHandler(writer);
        var url = new Uri("/a", UriKind.Relative);
        var exception = new HttpRequestException("Request failed");

        await Assert.That(() => handler.Handle(url, exception)).ThrowsExactly<ArgumentException>();
    }

    private static string[] ReadLines(StringWriter writer) =>
        writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
}
