using DungeonCrawler.Filters;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class RobotsTxtFilterTests
{
    private RobotsTxtFilter Filter { get; } = new RobotsTxtFilter();

    [Test]
    [Arguments("https://carlme.example.com/a")]
    [Arguments("http://carlme.example.com:8080/private/page")]
    [Arguments("https://example.org/")]
    public async Task IsAllowedToCrawlAsync_AnyUrl_ReturnsTrue(string urlString)
    {
        var isAllowed = await Filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawlAsync_ConcurrentChecksOnSeveralOrigins_ReturnsTrueForEach()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var urls = Enumerable.Range(0, 100).Select(number => new Uri($"https://host{number % 5}.example.com/{number}")).ToList();

        var results = await Task.WhenAll(urls.Select(url => Task.Run(async () => await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None))));

        await Assert.That(results).All(isAllowed => isAllowed);
    }

    [Test]
    public async Task IsAllowedToCrawlAsync_NullUrl_ThrowsArgumentNullException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(null!, CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawlAsync_NullContext_ThrowsArgumentNullException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), null!, CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawlAsync_RelativeUrl_ThrowsArgumentException()
    {
        await Assert.That(async () => await Filter.IsAllowedToCrawlAsync(new Uri("/a", UriKind.Relative), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentException>();
    }
}
