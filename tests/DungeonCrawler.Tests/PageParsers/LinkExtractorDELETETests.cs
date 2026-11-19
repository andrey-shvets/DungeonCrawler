using DungeonCrawler.PageParsers;
using TUnit.Assertions.Enums;

namespace DungeonCrawler.Tests.PageParsers;

public sealed class LinkExtractorDELETETests
{
    private static Uri PageUrl { get; } = new Uri("https://example.com/docs/page.html");

    private LinkExtractor Extractor { get; } = new LinkExtractor();

    [Test]
    [Arguments("""<a href="https://other.com/x">x</a>""", "https://other.com/x")]
    [Arguments("""<a href='/single'>x</a>""", "https://example.com/single")]
    [Arguments("""<a href=unquoted>x</a>""", "https://example.com/docs/unquoted")]
    [Arguments("""<a class="nav" href="relative.html">x</a>""", "https://example.com/docs/relative.html")]
    [Arguments("""<A HREF="/upper">x</A>""", "https://example.com/upper")]
    [Arguments("""<a href = "/spaces" >x</a>""", "https://example.com/spaces")]
    [Arguments("""<a href="/search?a=1&amp;b=2">x</a>""", "https://example.com/search?a=1&b=2")]
    [Arguments("""<a href="  /trimmed  ">x</a>""", "https://example.com/trimmed")]
    public async Task Extract_AnchorWithHref_ReturnsAbsoluteUrl(string html, string expected)
    {
        var links = Extractor.Extract(html, PageUrl).Select(link => link.AbsoluteUri);

        await Assert.That(links).IsEquivalentTo([expected], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("""<a href="mailto:me@example.com">x</a>""")]
    [Arguments("""<a href="tel:+441234">x</a>""")]
    [Arguments("""<a href="javascript:void(0)">x</a>""")]
    [Arguments("""<link href="/style.css">""")]
    [Arguments("""<img src="/image.png">""")]
    [Arguments("""<a name="anchor">x</a>""")]
    [Arguments("<p>No links here</p>")]
    [Arguments("")]
    public async Task Extract_NoFollowableAnchor_ReturnsNothing(string html)
    {
        var links = Extractor.Extract(html, PageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task Extract_MultipleAnchors_ReturnsLinksInDocumentOrder()
    {
        const string Html = """<a href="/b">b</a><p><a href="/a">a</a></p><a href="/b">b again</a>""";

        var links = Extractor.Extract(Html, PageUrl).Select(link => link.AbsoluteUri);

        await Assert.That(links).IsEquivalentTo(["https://example.com/b", "https://example.com/a", "https://example.com/b"], CollectionOrdering.Matching);
    }
}
