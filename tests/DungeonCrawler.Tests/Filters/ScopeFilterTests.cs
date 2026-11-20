using DungeonCrawler.Filters;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Filters;

public sealed class ScopeFilterTests
{
    private ScopeFilter Filter { get; } = new ScopeFilter();

    [Test]
    public async Task IsAllowedToCrawl_UrlWithSameSchemeAndHostAsStartUrl_ReturnsTrue()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_HttpUrlWithHttpsStartUrlOnDefaultPorts_ReturnsTrue()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("http://carlme.example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_HttpsUrlWithHttpStartUrlOnDefaultPorts_ReturnsTrue()
    {
        var startUrl = new Uri("http://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlWithSameNonDefaultPortAsStartUrl_ReturnsTrue()
    {
        var startUrl = new Uri("https://carlme.example.com:8080/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com:8080/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsTrue();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlWithDifferentHost_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://example.org/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlOnSubdomainOfStartHost_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://www.carlme.example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlOnParentDomainOfStartHost_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlWithNonDefaultPortAndStartUrlWithDefaultPort_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com:8080/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlWithDefaultPortAndStartUrlWithNonDefaultPort_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com:8080/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_UrlWithDifferentNonDefaultPortThanStartUrl_ReturnsFalse()
    {
        var startUrl = new Uri("https://carlme.example.com:8080/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri("https://carlme.example.com:8081/a");

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    [Arguments("ftp://carlme.example.com/a")]
    [Arguments("ws://carlme.example.com/a")]
    [Arguments("mailto:a@carlme.example.com")]
    public async Task IsAllowedToCrawl_UrlWithNonHttpScheme_ReturnsFalse(string urlString)
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri(urlString);

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    [Arguments("http://carlme.example.com:443/a", "https://carlme.example.com/")]
    [Arguments("https://carlme.example.com:80/a", "http://carlme.example.com/")]
    public async Task IsAllowedToCrawl_UrlOnOtherSchemesDefaultPort_ReturnsFalse(string urlString, string startUrlString)
    {
        var startUrl = new Uri(startUrlString);
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).Build();
        var url = new Uri(urlString);

        var isAllowed = Filter.IsAllowedToCrawl(url, context);

        await Assert.That(isAllowed).IsFalse();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullUrl_ThrowsArgumentNullException()
    {
        var context = CrawlContextBuilder.BuildDefault();

        await Assert.That(() => Filter.IsAllowedToCrawl(null!, context)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_NullContext_ThrowsArgumentNullException()
    {
        var url = new Uri("https://carlme.example.com/a");

        await Assert.That(() => Filter.IsAllowedToCrawl(url, null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task IsAllowedToCrawl_RelativeUrl_ThrowsArgumentException()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var url = new Uri("/a", UriKind.Relative);

        await Assert.That(() => Filter.IsAllowedToCrawl(url, context)).ThrowsExactly<ArgumentException>();
    }
}
