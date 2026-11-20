using DungeonCrawler.Filters;
using DungeonCrawler.Normalizers;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class VisitedUrlFilterTests
{
    private VisitedUrlFilter Filter { get; } = new VisitedUrlFilter(new UrlNormalizer());

    [Test]
    public async Task IsAllowedToCrawl_FirstCheck_ReturnsTrueAndAddsNormalizedUrl()
    {
        var context = CrawlContextBuilder.BuildDefault();

        var isAllowed = await Filter.IsAllowedToCrawlAsync(new Uri("https://CARLME.example.com/a#top"), context, CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
        await Assert.That(context.VisitedUrls.Keys).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task IsAllowedToCrawl_SameUrlTwice_ReturnsFalseTheSecondTime()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var url = new Uri("https://carlme.example.com/a");
        await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None);

        var isAllowed = await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    [Arguments("https://carlme.example.com/a#top")]
    [Arguments("https://CARLME.EXAMPLE.COM/a")]
    [Arguments("https://carlme.example.com:443/a")]
    public async Task IsAllowedToCrawl_OtherFormOfVisitedUrl_ReturnsFalse(string otherForm)
    {
        var context = CrawlContextBuilder.BuildDefault();
        await Filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), context, CancellationToken.None);

        var isAllowed = await Filter.IsAllowedToCrawlAsync(new Uri(otherForm), context, CancellationToken.None);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_SameUrlInAnotherCrawl_ReturnsTrue()
    {
        var url = new Uri("https://carlme.example.com/a");
        await Filter.IsAllowedToCrawlAsync(url, CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        var isAllowed = await Filter.IsAllowedToCrawlAsync(url, CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_ConcurrentChecksOfSameUrl_ReturnsTrueOnce()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var url = new Uri("https://carlme.example.com/a");

        var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(async () => await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None))));

        await Assert.That(results.Count(isAllowed => isAllowed)).IsEqualTo(1);
    }

    [Test]
    public async Task Constructor_NullNormalizer_ThrowsArgumentNullException()
    {
        await Assert.That(() => new VisitedUrlFilter(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_ManyDistinctUrls_AllowsEachOnceAndRejectsEachRepeat()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var urls = Enumerable.Range(0, 5000).Select(number => new Uri($"https://carlme.example.com/page/{number}")).ToList();

        var firstResults = new List<bool>();
        var secondResults = new List<bool>();

        foreach (var url in urls)
            firstResults.Add(await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None));

        foreach (var url in urls)
            secondResults.Add(await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None));

        await Assert.That(firstResults).All(isAllowed => isAllowed);
        await Assert.That(secondResults).All(isAllowed => !isAllowed);
    }

    [Test]
    public async Task IsAllowedToCrawl_ConcurrentChecksOfManyUrls_AllowsEachUrlOnce()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var urls = Enumerable.Range(0, 1000).Select(number => new Uri($"https://carlme.example.com/page/{number}")).ToList();

        async Task<int> CountAllowedAsync()
        {
            var count = 0;

            foreach (var url in urls)
            {
                if (await Filter.IsAllowedToCrawlAsync(url, context, CancellationToken.None))
                    count++;
            }

            return count;
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(CountAllowedAsync)));

        await Assert.That(results.Sum()).IsEqualTo(urls.Count);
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
