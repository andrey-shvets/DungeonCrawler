using DungeonCrawler.Filters;

namespace DungeonCrawler.Tests.Filters;

public sealed class ScopeFilterTests
{
    private ScopeFilter Filter { get; } = new ScopeFilter(new Uri("https://books.toscrape.com/"));

    [Test]
    [Arguments("https://books.toscrape.com/about")]
    [Arguments("https://BOOKS.ToScrape.com/about")]
    [Arguments("http://books.toscrape.com/about")]
    [Arguments("https://books.toscrape.com:443/about")]
    public async Task IsInScope_SameSite_ReturnsTrue(string url)
    {
        var isInScope = Filter.IsInScope(new Uri(url));

        await Assert.That(isInScope).IsTrue();
    }

    [Test]
    [Arguments("https://toscrape.com/")]
    [Arguments("https://quotes.toscrape.com/")]
    [Arguments("https://www.books.toscrape.com/")]
    [Arguments("https://facebook.com/")]
    [Arguments("https://books.toscrape.com:8080/")]
    [Arguments("ftp://books.toscrape.com/")]
    public async Task IsInScope_OtherSite_ReturnsFalse(string url)
    {
        var isInScope = Filter.IsInScope(new Uri(url));

        await Assert.That(isInScope).IsFalse();
    }
}
