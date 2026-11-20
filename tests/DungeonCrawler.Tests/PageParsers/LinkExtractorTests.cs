using System.Text;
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
    public async Task ExtractAsync_AnchorWithQuotedOrUnquotedHref_ReturnsLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task ExtractAsync_UppercaseTagAndAttribute_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<A HREF="/a">A</A>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task ExtractAsync_AnchorWithAttributesBeforeHref_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a class="nav" id="first" href="/a">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("<a\nhref=\"/a\">A</a>")]
    [Arguments("<a\thref=\"/a\">A</a>")]
    [Arguments("<a href = \"/a\">A</a>")]
    [Arguments("<a href=\r\n\"/a\">A</a>")]
    public async Task ExtractAsync_WhitespaceInsideAnchorTag_ReturnsLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task ExtractAsync_DuplicateAnchors_ReturnsEachOccurrence()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="/a">A</a><a href="/a">A again</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a", "https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("plain text")]
    [Arguments("<p>Paragraph <b>bold</b></p>")]
    public async Task ExtractAsync_HtmlWithoutAnchors_ReturnsNoLinks(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task ExtractAsync_AnchorWithoutHref_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a name="top">Top</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Arguments("""<link rel="stylesheet" href="/style.css">""")]
    [Arguments("""<map name="m"><area shape="rect" coords="0,0,1,1" href="/a"></map>""")]
    public async Task ExtractAsync_HrefOnNonAnchorTag_ReturnsNoLinks(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task ExtractAsync_BaseHrefPresent_ResolvesAgainstPageUrl()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<head><base href="https://example.org/"></head><body><a href="b">B</a></body>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/b"]);
    }

    [Test]
    public async Task ExtractAsync_AttributeNameEndingWithHref_ReturnsValueOfHrefAttribute()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a data-href="/other" href="/a">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("""<a href="/a?x=1&amp;y=2">A</a>""", "https://carlme.example.com/a?x=1&y=2")]
    [Arguments("""<a href="/a&#x2F;b">A</a>""", "https://carlme.example.com/a/b")]
    public async Task ExtractAsync_HrefWithHtmlEntities_ReturnsDecodedLink(string html, string expectedLink)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo([expectedLink]);
    }

    [Test]
    [Arguments("<a href=\" /a \">A</a>")]
    [Arguments("<a href=\"\n\t/a\r\n\">A</a>")]
    public async Task ExtractAsync_HrefWithSurroundingWhitespace_ReturnsTrimmedLink(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    [Arguments("b", "https://carlme.example.com/dir/b")]
    [Arguments("../b", "https://carlme.example.com/b")]
    [Arguments("/b", "https://carlme.example.com/b")]
    [Arguments("?q=2", "https://carlme.example.com/dir/page?q=2")]
    public async Task ExtractAsync_RelativeHref_ResolvesAgainstPageUrl(string href, string expectedLink)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = $"""<a href="{href}">B</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo([expectedLink]);
    }

    [Test]
    public async Task ExtractAsync_FragmentOnlyHref_ReturnsPageUrlWithFragment()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="#top">Top</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/page?x=1#top"]);
    }

    [Test]
    public async Task ExtractAsync_EmptyHref_ReturnsPageUrl()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="">Self</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/dir/page?x=1"]);
    }

    [Test]
    public async Task ExtractAsync_ProtocolRelativeHref_UsesPageScheme()
    {
        var pageUrl = new Uri("http://carlme.example.com/dir/page?x=1");
        var html = """<a href="//example.org/a">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["http://example.org/a"]);
    }

    [Test]
    public async Task ExtractAsync_AbsoluteHrefToOtherHost_ReturnsLinkUnchanged()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="https://example.org/a?q=1">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://example.org/a?q=1"]);
    }

    [Test]
    [Arguments("mailto:a@example.org")]
    [Arguments("tel:+100")]
    [Arguments("javascript:void(0)")]
    [Arguments("data:text/html,hello")]
    [Arguments("ftp://example.org/a")]
    public async Task ExtractAsync_HrefWithNonHttpScheme_ReturnsNoLinks(string href)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = $"""<a href="{href}">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task ExtractAsync_InvalidHref_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a href="http://[bad">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Skip("Links are extracted without an HTML parser, so HTML comments are not recognised")]
    public async Task ExtractAsync_AnchorInsideHtmlComment_ReturnsNoLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<!-- <a href="/a">A</a> -->""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    [Skip("Links are extracted without an HTML parser, so a '>' inside a quoted attribute value ends the tag")]
    public async Task ExtractAsync_GreaterThanSignInEarlierAttributeValue_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");
        var html = """<a title="a>b" href="/a">A</a>""";

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task ExtractAsync_AnchorsAtEveryPositionAroundReadBufferBoundary_ReturnsLinks()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page");
        var anchors = """<a title="t" href="/a">A</a><a href='/b'>B</a><a href=/c>C</a>""";
        string[] expectedLinks = ["https://carlme.example.com/a", "https://carlme.example.com/b", "https://carlme.example.com/c"];
        var failedOffsets = new List<int>();

        for (var offset = 16 * 1024 - anchors.Length - 2; offset <= 16 * 1024 + 2; offset++)
        {
            var links = await ExtractAbsoluteUrisAsync(new string(' ', offset) + anchors, pageUrl);

            if (!links.SequenceEqual(expectedLinks))
                failedOffsets.Add(offset);
        }

        await Assert.That(failedOffsets).IsEmpty();
    }

    [Test]
    public async Task ExtractAsync_HrefLongerThanReadBuffer_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page");
        var path = "/" + new string('a', 40 * 1024);

        var links = await ExtractAbsoluteUrisAsync($"""<a href="{path}">A</a>""", pageUrl);

        await Assert.That(links).IsEquivalentTo([$"https://carlme.example.com{path}"]);
    }

    [Test]
    [Arguments("<a href")]
    [Arguments("<a href=")]
    [Arguments("<a href= ")]
    public async Task ExtractAsync_HtmlEndingInsideHrefAttributeWithoutValue_ReturnsNoLinks(string html)
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page");

        var links = await ExtractAbsoluteUrisAsync(html, pageUrl);

        await Assert.That(links).IsEmpty();
    }

    [Test]
    public async Task ExtractAsync_HtmlEndingInsideUnquotedHrefValue_ReturnsLink()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page");

        var links = await ExtractAbsoluteUrisAsync("<a href=/a", pageUrl);

        await Assert.That(links).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task ExtractAsync_UnsupportedCharset_ThrowsInvalidOperationException()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page");
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes("""<a href="/a">A</a>"""));
        content.Headers.TryAddWithoutValidation("Content-Type", "text/html; charset=x-unknown");

        await Assert.That(async () => { await Extractor.ExtractAsync(content, pageUrl, CancellationToken.None); }).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ExtractAsync_NullContent_ThrowsArgumentNullException()
    {
        var pageUrl = new Uri("https://carlme.example.com/dir/page?x=1");

        await Assert.That(async () => { await Extractor.ExtractAsync(null!, pageUrl, CancellationToken.None); }).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task ExtractAsync_NullPageUrl_ThrowsArgumentNullException()
    {
        using var content = CreateHtmlContent("""<a href="/a">A</a>""");

        await Assert.That(async () => { await Extractor.ExtractAsync(content, null!, CancellationToken.None); }).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task ExtractAsync_RelativePageUrl_ThrowsArgumentException()
    {
        var pageUrl = new Uri("/dir/page", UriKind.Relative);
        using var content = CreateHtmlContent("""<a href="/a">A</a>""");

        await Assert.That(async () => { await Extractor.ExtractAsync(content, pageUrl, CancellationToken.None); }).ThrowsExactly<ArgumentException>();
    }

    /// <summary>
    /// Extracts the links and converts them to strings, so that fragments take part in the comparison (<see cref="Uri.Equals(object?)"/> ignores them).
    /// </summary>
    /// <param name="html">The HTML to extract links from.</param>
    /// <param name="pageUrl">The URL of the page.</param>
    /// <returns>The absolute URIs of the extracted links.</returns>
    private async Task<string[]> ExtractAbsoluteUrisAsync(string html, Uri pageUrl)
    {
        using var content = CreateHtmlContent(html);
        var links = await Extractor.ExtractAsync(content, pageUrl, CancellationToken.None);

        return [.. links.Select(link => link.AbsoluteUri)];
    }

    private static StringContent CreateHtmlContent(string html) => new StringContent(html, Encoding.UTF8, "text/html");
}
