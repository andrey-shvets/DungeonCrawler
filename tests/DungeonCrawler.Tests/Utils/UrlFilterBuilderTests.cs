using DungeonCrawler.Normalizers;
using DungeonCrawler.Utils;

namespace DungeonCrawler.Tests.Utils;

public sealed class UrlFilterBuilderTests
{
    [Test]
    [Arguments("https://carlme.example.com/a", true)]
    [Arguments("http://carlme.example.com/a", true)]
    [Arguments("ftp://carlme.example.com/a", false)]
    [Arguments("https://example.org/a", false)]
    [Arguments("https://community.carlme.example.com/a", false)]
    public async Task Build_HttpWhitelistAndBlacklist_AllowsOnlyUrlsEveryFilterAllows(string urlString, bool expected)
    {
        var filter = UrlFilterBuilder.Configure()
            .AllowHttpOnly()
            .AllowHosts("carlme.example.com", "community.carlme.example.com")
            .BlockHosts("community.carlme.example.com")
            .Build();

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsEqualTo(expected);
    }

    [Test]
    [Arguments("https://carlme.example.com/a")]
    [Arguments("ftp://example.org/a")]
    public async Task Build_NoFilters_AllowsEveryUrl(string urlString)
    {
        var filter = UrlFilterBuilder.Configure().Build();

        var isAllowed = await filter.IsAllowedToCrawlAsync(new Uri(urlString), CrawlContextBuilder.BuildDefault(), CancellationToken.None);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task Build_FiltersAddedAfterBuild_DoNotChangeBuiltFilter()
    {
        var builder = UrlFilterBuilder.Configure();
        var filter = builder.Build();

        builder.BlockHosts("carlme.example.com");

        await Assert.That(await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).IsTrue();
    }

    [Test]
    public async Task WithVisitedUrlFilter_AddedBeforeOtherFilters_RunsLastSoRejectedUrlsAreNotRecorded()
    {
        var filter = UrlFilterBuilder.Configure()
            .WithVisitedUrlFilter(new UrlNormalizer())
            .BlockHosts("example.org")
            .Build();
        var context = CrawlContextBuilder.BuildDefault();

        var blockedIsAllowed = await filter.IsAllowedToCrawlAsync(new Uri("https://example.org/a"), context, CancellationToken.None);
        var firstIsAllowed = await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), context, CancellationToken.None);
        var secondIsAllowed = await filter.IsAllowedToCrawlAsync(new Uri("https://carlme.example.com/a"), context, CancellationToken.None);

        await Assert.That(blockedIsAllowed).IsFalse();
        await Assert.That(firstIsAllowed).IsTrue();
        await Assert.That(secondIsAllowed).IsFalse();
        await Assert.That(context.VisitedUrls.Keys).IsEquivalentTo(["https://carlme.example.com/a"]);
    }

    [Test]
    public async Task WithVisitedUrlFilter_NullNormalizer_ThrowsArgumentNullException()
    {
        await Assert.That(() => UrlFilterBuilder.Configure().WithVisitedUrlFilter(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task AllowHosts_InvalidEntry_ThrowsArgumentException()
    {
        await Assert.That(() => UrlFilterBuilder.Configure().AllowHosts("carlme.example.com/a")).Throws<ArgumentException>();
    }

    [Test]
    public async Task Build_NullUrl_ThrowsArgumentNullException()
    {
        var filter = UrlFilterBuilder.Configure().AllowHttpOnly().Build();

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(null!, CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Build_RelativeUrl_ThrowsArgumentException()
    {
        var filter = UrlFilterBuilder.Configure().AllowHttpOnly().Build();

        await Assert.That(async () => await filter.IsAllowedToCrawlAsync(new Uri("/a", UriKind.Relative), CrawlContextBuilder.BuildDefault(), CancellationToken.None)).ThrowsExactly<ArgumentException>();
    }
}
