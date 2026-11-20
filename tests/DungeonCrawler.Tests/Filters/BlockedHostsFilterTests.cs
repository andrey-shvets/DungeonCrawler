using DungeonCrawler.Filters;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class BlockedHostsFilterTests
{
    [Test]
    [Arguments("community.example.com", "https://community.example.com/a")]
    [Arguments("community.example.com", "http://COMMUNITY.example.com/a")]
    [Arguments("community.example.com:8080", "https://community.example.com:8080/a")]
    [Arguments("https://community.example.com", "https://community.example.com/a")]
    public async Task IsAllowedToCrawl_UrlOnBlacklistedHostAndPort_ReturnsFalse(string entry, string urlString)
    {
        var filter = new BlockedHostsFilter([entry]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    [Arguments("community.example.com", "https://carlme.example.com/a")]
    [Arguments("community.example.com", "https://community.example.com:8080/a")]
    [Arguments("community.example.com:8080", "https://community.example.com/a")]
    [Arguments("example.com", "https://community.example.com/a")]
    public async Task IsAllowedToCrawl_UrlNotOnBlacklistedHostAndPort_ReturnsTrue(string entry, string urlString)
    {
        var filter = new BlockedHostsFilter([entry]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_NoEntries_ReturnsTrue()
    {
        var filter = new BlockedHostsFilter([]);

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    [Arguments("")]
    [Arguments("https://community.example.com/a")]
    [Arguments("community.example.com/a")]
    public async Task Constructor_InvalidEntry_ThrowsArgumentException(string entry)
    {
        await Assert.That(() => new BlockedHostsFilter([entry])).Throws<ArgumentException>();
    }

    [Test]
    public async Task Constructor_NullHosts_ThrowsArgumentNullException()
    {
        await Assert.That(() => new BlockedHostsFilter(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullUrl_ThrowsArgumentNullException()
    {
        var filter = new BlockedHostsFilter(["community.example.com"]);

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(null!, CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_RelativeUrl_ThrowsArgumentException()
    {
        var filter = new BlockedHostsFilter(["community.example.com"]);

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(new Uri("/a", UriKind.Relative), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentException>();
    }
}
