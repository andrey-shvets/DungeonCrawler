using DungeonCrawler.PageParsers;

namespace DungeonCrawler.Tests.PageParsers;

/// <summary>
/// The link extraction rules, checked for every <see cref="ILinkExtractor"/> implementation.
/// </summary>
/// <param name="extractor">The implementation under test; a new instance for each test.</param>
[MethodDataSource(nameof(Extractors))]
public sealed class LinkExtractorTests(ILinkExtractor extractor)
{
    private ILinkExtractor Extractor { get; } = extractor;

    public static IEnumerable<Func<ILinkExtractor>> Extractors()
    {
        yield return () => new RegexLinkExtractor();
        yield return () => new ScanningLinkExtractor();
    }

    [Test]
    [Arguments("""<a href="/a">A</a>""")]
    [Arguments("""<a href='/a'>A</a>""")]
    [Arguments("""<a href=/a>A</a>""")]
    public async Task Extract_AnchorWithQuotedOrUnquotedHref_ReturnsLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task Extract_UppercaseTagAndAttribute_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<A HREF="/a">A</A>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task Extract_AnchorWithAttributesBeforeHref_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a class="nav" id="first" href="/a">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("<a\nhref=\"/a\">A</a>")]
    [Arguments("<a\thref=\"/a\">A</a>")]
    [Arguments("<a href = \"/a\">A</a>")]
    [Arguments("<a href=\r\n\"/a\">A</a>")]
    public async Task Extract_WhitespaceInsideAnchorTag_ReturnsLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task Extract_DuplicateAnchors_ReturnsEachOccurrence()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="/a">A</a><a href="/a">A again</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a", "https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("plain text")]
    [Arguments("<p>Paragraph <b>bold</b></p>")]
    public async Task Extract_HtmlWithoutAnchors_ReturnsNoLinks(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task Extract_AnchorWithoutHref_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a name="top">Top</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Arguments("""<link rel="stylesheet" href="/style.css">""")]
    [Arguments("""<map name="m"><area shape="rect" coords="0,0,1,1" href="/a"></map>""")]
    public async Task Extract_HrefOnNonAnchorTag_ReturnsNoLinks(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task Extract_BaseHrefPresent_ResolvesAgainstPageUrl()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<head><base href="https://example.org/"></head><body><a href="b">B</a></body>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/b"]);
    }

    [Test]
    public async Task Extract_AttributeNameEndingWithHref_ReturnsValueOfHrefAttribute()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a data-href="/other" href="/a">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("""<a href="/a?x=1&amp;y=2">A</a>""", "https://carlme.example.com/a?x=1&y=2")]
    [Arguments("""<a href="/a&#x2F;b">A</a>""", "https://carlme.example.com/a/b")]
    public async Task Extract_HrefWithHtmlEntities_ReturnsDecodedLink(string html, string expectedLink)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo([expectedLink]);
    }

    [Test]
    [Arguments("<a href=\" /a \">A</a>")]
    [Arguments("<a href=\"\n\t/a\r\n\">A</a>")]
    public async Task Extract_HrefWithSurroundingWhitespace_ReturnsTrimmedLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("b", "https://carlme.example.com/dir/b")]
    [Arguments("../b", "https://carlme.example.com/b")]
    [Arguments("/b", "https://carlme.example.com/b")]
    [Arguments("?q=2", "https://carlme.example.com/dir/page?q=2")]
    public async Task Extract_RelativeHref_ResolvesAgainstPageUrl(string href, string expectedLink)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = $"""<a href="{href}">B</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo([expectedLink]);
    }

    [Test]
    public async Task Extract_FragmentOnlyHref_ReturnsPageUrlWithFragment()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="#top">Top</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/page?x=1#top"]);
    }

    [Test]
    public async Task Extract_EmptyHref_ReturnsPageUrl()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="">Self</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/page?x=1"]);
    }

    [Test]
    public async Task Extract_ProtocolRelativeHref_UsesPageScheme()
    {
        var pageUrl = new Uri("http://carlme.example.com/dir/page?x=1");
        var html = """<a href="//example.org/a">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["http://example.org/a"]);
    }

    [Test]
    public async Task Extract_AbsoluteHrefToOtherHost_ReturnsLinkUnchanged()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="https://example.org/a?q=1">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://example.org/a?q=1"]);
    }

    [Test]
    [Arguments("mailto:a@example.org")]
    [Arguments("tel:+100")]
    [Arguments("javascript:void(0)")]
    [Arguments("data:text/html,hello")]
    [Arguments("ftp://example.org/a")]
    public async Task Extract_HrefWithNonHttpScheme_ReturnsNoLinks(string href)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = $"""<a href="{href}">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task Extract_InvalidHref_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="http://[bad">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Skip("Regex extraction does not recognise HTML comments")]
    public async Task Extract_AnchorInsideHtmlComment_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<!-- <a href="/a">A</a> -->""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Skip("Regex extraction does not recognise '>' inside quoted attribute values")]
    public async Task Extract_GreaterThanSignInEarlierAttributeValue_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a title="a>b" href="/a">A</a>""";

        var links = ExtractAbsoluteUris(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task Extract_NullHtml_ThrowsArgumentNullException()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        await Assert.That(() => Extractor.Extract(null!, pageUrl)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Extract_NullPageUrl_ThrowsArgumentNullException()
    {
        var html = """<a href="/a">A</a>""";

        await Assert.That(() => Extractor.Extract(html, null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Extract_RelativePageUrl_ThrowsArgumentException()
    {
        var pageUrl = new Uri("/dir/page", UriKind.Relative);
        var html = """<a href="/a">A</a>""";

        await Assert.That(() => Extractor.Extract(html, pageUrl)).ThrowsExactly<ArgumentException>();
    }

    /// <summary>
    /// Extracts the links and converts them to strings, so that fragments take part in the comparison (<see cref="Uri.Equals(object?)"/> ignores them).
    /// </summary>
    /// <param name="html">The HTML to extract links from.</param>
    /// <param name="pageUrl">The URL of the page.</param>
    /// <returns>The absolute URIs of the extracted links.</returns>
    private string[] ExtractAbsoluteUris(string html, Uri pageUrl) =>
        [.. Extractor.Extract(html, pageUrl).Select(link => link.AbsoluteUri)];
}
