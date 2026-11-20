using DungeonCrawler.Filters;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class HttpSchemeFilterTests
{
    private HttpSchemeFilter Filter { get; } = new HttpSchemeFilter();

    [Test]
    [Arguments("http://carlme.example.com/a")]
    [Arguments("https://carlme.example.com/a")]
    [Arguments("https://example.org:8080/a")]
    public async Task IsAllowedToCrawl_HttpOrHttpsUrl_ReturnsTrue(string urlString)
    {
        var isAllowed = await Filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    [Arguments("ftp://carlme.example.com/a")]
    [Arguments("ws://carlme.example.com/a")]
    [Arguments("mailto:a@carlme.example.com")]
    [Arguments("file:///C:/a.html")]
    public async Task IsAllowedToCrawl_UrlWithNonHttpScheme_ReturnsFalse(string urlString)
    {
        var isAllowed = await Filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullUrl_ThrowsArgumentNullException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(null!, CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullContext_ThrowsArgumentNullException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), null!, CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_RelativeUrl_ThrowsArgumentException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(new Uri("/a", UriKind.Relative), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentException>();
    }
}
