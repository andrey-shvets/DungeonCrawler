using DungeonCrawler.PageParsers;

namespace DungeonCrawler.Tests.PageParsers;

/// <summary>
/// The link cache of <see cref="ScanningLinkExtractor"/>. The extraction rules are checked in <see cref="LinkExtractorTests"/>.
/// </summary>
public sealed class ScanningLinkExtractorTests
{
    private ScanningLinkExtractor Extractor { get; } = new ScanningLinkExtractor();

    [Test]
    public async Task Extract_SameRootRelativeLinkOnTwoPages_ReturnsCachedUri()
    {
        var html = """<a href="/a">A</a>""";
        var firstPageUrl = new Uri("https://carlme.example.com/first");
        var secondPageUrl = new Uri("https://carlme.example.com/dir/second");

        var first = Extractor.Extract(html, firstPageUrl).Single();
        var second = Extractor.Extract(html, secondPageUrl).Single();

        await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    public async Task Extract_AfterClear_ReturnsNewUri()
    {
        var html = """<a href="/a">A</a>""";
        var pageUrl = new Uri("https://carlme.example.com/page");
        var beforeClear = Extractor.Extract(html, pageUrl).Single();
        Extractor.Clear();

        var afterClear = Extractor.Extract(html, pageUrl).Single();

        await Assert.That(afterClear.AbsoluteUri).IsEqualTo("https://carlme.example.com/a");
        await Assert.That(afterClear).IsNotSameReferenceAs(beforeClear);
    }
}
