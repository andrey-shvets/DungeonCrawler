using System.Text;
using DungeonCrawler.PageParsers;

namespace DungeonCrawler.Tests.PageParsers;

/// <summary>
/// The link cache of <see cref="ConcurrentScanningLinkExtractor"/>. The extraction rules are checked in <see cref="LinkExtractorTests"/>.
/// </summary>
public sealed class ConcurrentScanningLinkExtractorTests
{
    private ConcurrentScanningLinkExtractor Extractor { get; } = new ConcurrentScanningLinkExtractor();

    [Test]
    public async Task ExtractAsync_SameRootRelativeLinkOnTwoPages_ReturnsCachedUri()
    {
        var html = """<a href="/a">A</a>""";
        var firstPageUrl = new Uri("https://carlme.example.com/first");
        var secondPageUrl = new Uri("https://carlme.example.com/dir/second");
        using var firstContent = new StringContent(html, Encoding.UTF8, "text/html");
        using var secondContent = new StringContent(html, Encoding.UTF8, "text/html");

        var first = await Extractor.ExtractAsync(firstContent, firstPageUrl, CancellationToken.None);
        var second = await Extractor.ExtractAsync(secondContent, secondPageUrl, CancellationToken.None);

        await Assert.That(second.Single()).IsSameReferenceAs(first.Single());
    }

    [Test]
    public async Task ExtractAsync_AfterClear_ReturnsNewUri()
    {
        var html = """<a href="/a">A</a>""";
        var pageUrl = new Uri("https://carlme.example.com/page");
        using var firstContent = new StringContent(html, Encoding.UTF8, "text/html");
        using var secondContent = new StringContent(html, Encoding.UTF8, "text/html");
        var beforeClear = await Extractor.ExtractAsync(firstContent, pageUrl, CancellationToken.None);
        Extractor.Clear();

        var afterClear = await Extractor.ExtractAsync(secondContent, pageUrl, CancellationToken.None);

        await Assert.That(afterClear.Single().AbsoluteUri).IsEqualTo("https://carlme.example.com/a");
        await Assert.That(afterClear.Single()).IsNotSameReferenceAs(beforeClear.Single());
    }
}
