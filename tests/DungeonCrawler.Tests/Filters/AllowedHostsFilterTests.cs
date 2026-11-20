using DungeonCrawler.Filters;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class AllowedHostsFilterTests
{
    [Test]
    [Arguments("carlme.example.com", "https://carlme.example.com/a")]
    [Arguments("carlme.example.com", "http://carlme.example.com/a")]
    [Arguments("CARLME.example.com", "https://carlme.example.com/a")]
    [Arguments("carlme.example.com", "https://CARLME.EXAMPLE.COM/a")]
    [Arguments("carlme.example.com:8080", "https://carlme.example.com:8080/a")]
    [Arguments("carlme.example.com:8080", "http://carlme.example.com:8080/a")]
    [Arguments("carlme.example.com:443", "https://carlme.example.com/a")]
    [Arguments("127.0.0.1:5000", "http://127.0.0.1:5000/a")]
    [Arguments("[::1]:5000", "http://[::1]:5000/a")]
    [Arguments("https://carlme.example.com", "https://carlme.example.com/a")]
    [Arguments("http://carlme.example.com", "https://carlme.example.com/a")]
    [Arguments("https://carlme.example.com/", "https://carlme.example.com/a")]
    [Arguments("http://carlme.example.com:8080", "http://carlme.example.com:8080/a")]
    public async Task IsAllowedToCrawl_UrlOnWhitelistedHostAndPort_ReturnsTrue(string entry, string urlString)
    {
        var filter = new AllowedHostsFilter([entry]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    [Arguments("carlme.example.com", "https://example.org/a")]
    [Arguments("carlme.example.com", "https://www.carlme.example.com/a")]
    [Arguments("carlme.example.com", "https://example.com/a")]
    [Arguments("carlme.example.com", "https://carlme.example.com:8080/a")]
    [Arguments("carlme.example.com", "http://carlme.example.com:443/a")]
    [Arguments("carlme.example.com", "https://carlme.example.com:80/a")]
    [Arguments("carlme.example.com:8080", "https://carlme.example.com/a")]
    [Arguments("carlme.example.com:8080", "https://carlme.example.com:8081/a")]
    public async Task IsAllowedToCrawl_UrlNotOnWhitelistedHostAndPort_ReturnsFalse(string entry, string urlString)
    {
        var filter = new AllowedHostsFilter([entry]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    [Arguments("https://carlme.example.com/a")]
    [Arguments("https://example.org/b")]
    public async Task IsAllowedToCrawl_SeveralEntries_AllowsUrlOnAnyOfThem(string urlString)
    {
        var filter = new AllowedHostsFilter(["carlme.example.com", "example.org"]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_NoEntries_ReturnsTrue()
    {
        var filter = new AllowedHostsFilter([]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    [Arguments("https://")]
    [Arguments("https://carlme.example.com/a")]
    [Arguments("carlme.example.com/a")]
    [Arguments("user@carlme.example.com")]
    [Arguments("carlme.example.com:port")]
    public async Task Constructor_InvalidEntry_ThrowsArgumentException(string entry)
    {
        await Assert.That(() => new AllowedHostsFilter([entry])).Throws<ArgumentException>();
    }

    [Test]
    public async Task Constructor_InvalidEntry_NamesTheEntryInTheMessage()
    {
        var exception = await Assert.That(() => new AllowedHostsFilter(["carlme.example.com/a"])).Throws<ArgumentException>();

        await Assert.That(exception!.Message).Contains("'carlme.example.com/a'");
    }

    [Test]
    public async Task Constructor_NullHosts_ThrowsArgumentNullException()
    {
        await Assert.That(() => new AllowedHostsFilter(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullUrl_ThrowsArgumentNullException()
    {
        var filter = new AllowedHostsFilter(["carlme.example.com"]);

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(null!, CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullContext_ThrowsArgumentNullException()
    {
        var filter = new AllowedHostsFilter(["carlme.example.com"]);

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), null!, CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_RelativeUrl_ThrowsArgumentException()
    {
        var filter = new AllowedHostsFilter(["carlme.example.com"]);

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(new Uri("/a", UriKind.Relative), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentException>();
    }
}
