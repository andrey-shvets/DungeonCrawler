using DungeonCrawler.Normalizers;

namespace DungeonCrawler.Tests.Normalizers;

public sealed class UrlNormalizerDELETETests
{
    private UrlNormalizer Normalizer { get; } = new UrlNormalizer();

    [Test]
    [Arguments("https://example.com/about#team", "https://example.com/about")]
    [Arguments("HTTPS://EXAMPLE.COM/about", "https://example.com/about")]
    [Arguments("https://example.com:443/about", "https://example.com/about")]
    [Arguments("http://example.com:80/about", "http://example.com/about")]
    [Arguments("https://example.com:8080/about", "https://example.com:8080/about")]
    [Arguments("https://example.com/About", "https://example.com/About")]
    [Arguments("https://example.com/about/", "https://example.com/about/")]
    [Arguments("https://example.com/p?b=2&a=1", "https://example.com/p?b=2&a=1")]
    public async Task Normalize_AppliesNormalizationRules(string url, string expected)
    {
        var normalized = Normalizer.Normalize(new Uri(url));

        await Assert.That(normalized).IsEqualTo(expected);
    }

    [Test]
    [Arguments("http://example.com/about", "https://example.com/about")]
    [Arguments("https://EXAMPLE.com/about", "https://example.com/about")]
    [Arguments("https://example.com/about#team", "https://example.com/about")]
    public async Task ToVisitedKey_SamePage_ReturnsSameKey(string first, string second)
    {
        var firstKey = Normalizer.ToVisitedKey(new Uri(first));
        var secondKey = Normalizer.ToVisitedKey(new Uri(second));

        await Assert.That(firstKey).IsEqualTo(secondKey);
    }

    [Test]
    [Arguments("https://example.com/About", "https://example.com/about")]
    [Arguments("https://example.com/about/", "https://example.com/about")]
    [Arguments("https://example.com/p?a=1", "https://example.com/p?a=2")]
    [Arguments("https://example.com:8080/about", "https://example.com/about")]
    public async Task ToVisitedKey_DifferentPages_ReturnsDifferentKeys(string first, string second)
    {
        var firstKey = Normalizer.ToVisitedKey(new Uri(first));
        var secondKey = Normalizer.ToVisitedKey(new Uri(second));

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }
}
