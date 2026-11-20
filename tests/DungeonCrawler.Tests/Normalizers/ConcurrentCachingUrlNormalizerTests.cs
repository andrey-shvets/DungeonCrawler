using DungeonCrawler.Normalizers;

namespace DungeonCrawler.Tests.Normalizers;

/// <summary>
/// The caching behaviour of <see cref="ConcurrentCachingUrlNormalizer"/>. The normalization rules are checked in <see cref="UrlNormalizerTests"/>.
/// </summary>
public sealed class ConcurrentCachingUrlNormalizerTests
{
    private ConcurrentCachingUrlNormalizer Normalizer { get; } = new ConcurrentCachingUrlNormalizer();

    // Uri.AbsoluteUri can return the string the Uri was created from, so the identity tests below create every URL
    // from its own string instance; otherwise equal string literals would share one instance even without a cache.
    private static string NewUrlString => string.Concat("https://carlme.example.com", "/a");

    [Test]
    public async Task Normalize_EqualUrlsFromDifferentInstances_ReturnsCachedResult()
    {
        var firstUrl = new Uri(NewUrlString);
        var secondUrl = new Uri(NewUrlString);

        var first = Normalizer.Normalize(firstUrl);
        var second = Normalizer.Normalize(secondUrl);

        await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    public async Task Normalize_AfterClear_ReturnsNewResult()
    {
        var firstUrl = new Uri(NewUrlString);
        var secondUrl = new Uri(NewUrlString);
        var beforeClear = Normalizer.Normalize(firstUrl);
        Normalizer.Clear();

        var afterClear = Normalizer.Normalize(secondUrl);

        await Assert.That(afterClear).IsEqualTo("https://carlme.example.com/a");
        await Assert.That(afterClear).IsNotSameReferenceAs(beforeClear);
    }
}
