using DungeonCrawler.Normalizers;

namespace DungeonCrawler.Tests.Normalizers;

/// <summary>
/// The normalization rules, checked for every <see cref="IUrlNormalizer"/> implementation.
/// </summary>
/// <param name="normalizer">The implementation under test; a new instance for each test.</param>
[MethodDataSource(nameof(Normalizers))]
public sealed class UrlNormalizerTests(IUrlNormalizer normalizer)
{
    private const string Origin = "https://carlme.example.com";

    private static string[] UnreservedCharacters { get; } = ["%41|A", "%61|a", "%7a|z", "%30|0", "%2D|-", "%2E|.", "%5F|_", "%7E|~", "%7e|~"];

    private static string[] ReservedOrNonAsciiCharacters { get; } = ["%23", "%3F", "%2F", "%25", "%20", "%26", "%3D", "%2B", "%3A", "%40", "%21", "%2C", "%3B", "%0A", "%C3%A9"];

    private IUrlNormalizer Normalizer { get; } = normalizer;

    public static IEnumerable<Func<IUrlNormalizer>> Normalizers()
    {
        yield return () => new UrlNormalizer();
        yield return () => new CachingUrlNormalizer();
    }

    public static IEnumerable<(string Input, string Expected)> EncodedUnreservedCharacterCases() =>
        UnreservedCharacters
            .Select(pair => pair.Split('|'))
            .SelectMany(pair => new[]
            {
                ($"{Origin}/a{pair[0]}b", $"{Origin}/a{pair[1]}b"),
                ($"{Origin}/a?q={pair[0]}b", $"{Origin}/a?q={pair[1]}b"),
            });

    public static IEnumerable<string> EncodedReservedOrNonAsciiCharacterCases() =>
        ReservedOrNonAsciiCharacters.SelectMany(encoded => new[] { $"{Origin}/a{encoded}b", $"{Origin}/a?q={encoded}b" });

    [Test]
    [Arguments("https://carlme.example.com/a#frag")]
    [Arguments("https://carlme.example.com/a#")]
    public async Task Normalize_UrlWithFragment_ReturnsUrlWithoutFragment(string urlString)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a");
    }

    [Test]
    public async Task Normalize_UppercaseSchemeAndHost_ReturnsLowercaseSchemeAndHost()
    {
        var url = new Uri("HTTPS://CarlMe.Example.COM/a");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a");
    }

    [Test]
    public async Task Normalize_UppercasePath_KeepsPathCase()
    {
        var url = new Uri("https://carlme.example.com/Path/A");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/Path/A");
    }

    [Test]
    [Arguments("https://carlme.example.com:443/a", "https://carlme.example.com/a")]
    [Arguments("http://carlme.example.com:80/a", "http://carlme.example.com/a")]
    public async Task Normalize_DefaultPortOfScheme_RemovesPort(string urlString, string expected)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(expected);
    }

    [Test]
    [Arguments("https://carlme.example.com:8080/a")]
    [Arguments("http://carlme.example.com:8080/a")]
    public async Task Normalize_NonDefaultPort_KeepsPort(string urlString)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(urlString);
    }

    [Test]
    [Arguments("http://carlme.example.com/a")]
    [Arguments("https://carlme.example.com/a")]
    public async Task Normalize_HttpOrHttpsScheme_KeepsScheme(string urlString)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(urlString);
    }

    [Test]
    public async Task Normalize_PathWithTrailingSlash_KeepsTrailingSlash()
    {
        var url = new Uri("https://carlme.example.com/a/");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a/");
    }

    [Test]
    public async Task Normalize_QueryWithMixedCaseAndUnsortedParameters_KeepsQueryUnchanged()
    {
        var url = new Uri("https://carlme.example.com/a?Q=X&b=2&a=1");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a?Q=X&b=2&a=1");
    }

    [Test]
    public async Task Normalize_EmptyQuery_KeepsQuestionMark()
    {
        var url = new Uri("https://carlme.example.com/a?");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a?");
    }

    [Test]
    public async Task Normalize_UrlWithoutPath_AppendsRootPath()
    {
        var url = new Uri("https://carlme.example.com");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/");
    }

    [Test]
    public async Task Normalize_PathWithDotSegments_RemovesDotSegments()
    {
        var url = new Uri("https://carlme.example.com/a/../b/./c");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/b/c");
    }

    [Test]
    public async Task Normalize_NonAsciiPath_PercentEncodesPath()
    {
        var url = new Uri("https://carlme.example.com/café");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/caf%C3%A9");
    }

    [Test]
    [MethodDataSource(nameof(EncodedUnreservedCharacterCases))]
    public async Task Normalize_PercentEncodedUnreservedCharacter_DecodesCharacter(string urlString, string expected)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(expected);
    }

    [Test]
    [MethodDataSource(nameof(EncodedReservedOrNonAsciiCharacterCases))]
    public async Task Normalize_PercentEncodedReservedOrNonAsciiCharacter_KeepsCharacterEncoded(string urlString)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(urlString);
    }

    [Test]
    [Arguments("https://carlme.example.com/a%2fb", "https://carlme.example.com/a%2Fb")]
    [Arguments("https://carlme.example.com/a?q=%2f", "https://carlme.example.com/a?q=%2F")]
    [Arguments("https://carlme.example.com/caf%c3%a9", "https://carlme.example.com/caf%C3%A9")]
    public async Task Normalize_LowercaseHexInPercentEncoding_UppercasesHexDigits(string urlString, string expected)
    {
        var url = new Uri(urlString);

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo(expected);
    }

    [Test]
    public async Task Normalize_UrlWithUserInfo_RemovesUserInfo()
    {
        var url = new Uri("https://user:pass@carlme.example.com/a");

        var normalized = Normalizer.Normalize(url);

        await Assert.That(normalized).IsEqualTo("https://carlme.example.com/a");
    }

    [Test]
    public async Task Normalize_NullUrl_ThrowsArgumentNullException()
    {
        await Assert.That(() => Normalizer.Normalize(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Normalize_RelativeUrl_ThrowsArgumentException()
    {
        var url = new Uri("/a", UriKind.Relative);

        await Assert.That(() => Normalizer.Normalize(url)).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task ToVisitedKey_UrlsWithDifferentHosts_ReturnsDifferentKeys()
    {
        var firstUrl = new Uri("https://carlme.example.com/a");
        var secondUrl = new Uri("https://example.org/a");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }

    [Test]
    [Arguments("http://carlme.example.com/a", "https://carlme.example.com/a")]
    [Arguments("http://carlme.example.com:8080/a", "https://carlme.example.com:8080/a")]
    public async Task ToVisitedKey_SameUrlWithHttpAndHttpsScheme_ReturnsSameKey(string httpUrlString, string httpsUrlString)
    {
        var httpUrl = new Uri(httpUrlString);
        var httpsUrl = new Uri(httpsUrlString);

        var httpKey = Normalizer.ToVisitedKey(httpUrl);
        var httpsKey = Normalizer.ToVisitedKey(httpsUrl);

        await Assert.That(httpKey).IsEqualTo(httpsKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByFragment_ReturnsSameKey()
    {
        var firstUrl = new Uri("https://carlme.example.com/a#x");
        var secondUrl = new Uri("https://carlme.example.com/a");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByHostCase_ReturnsSameKey()
    {
        var firstUrl = new Uri("https://CARLME.example.com/a");
        var secondUrl = new Uri("https://carlme.example.com/a");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByHexCaseInPercentEncoding_ReturnsSameKey()
    {
        var firstUrl = new Uri("https://carlme.example.com/a%2fb");
        var secondUrl = new Uri("https://carlme.example.com/a%2Fb");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByPathCase_ReturnsDifferentKeys()
    {
        var firstUrl = new Uri("https://carlme.example.com/a");
        var secondUrl = new Uri("https://carlme.example.com/A");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByTrailingSlash_ReturnsDifferentKeys()
    {
        var firstUrl = new Uri("https://carlme.example.com/a");
        var secondUrl = new Uri("https://carlme.example.com/a/");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }

    [Test]
    [Arguments("https://carlme.example.com/a?x=1", "https://carlme.example.com/a?x=2")]
    [Arguments("https://carlme.example.com/a?x=1&y=2", "https://carlme.example.com/a?y=2&x=1")]
    public async Task ToVisitedKey_UrlsDifferingOnlyByQuery_ReturnsDifferentKeys(string firstUrlString, string secondUrlString)
    {
        var firstUrl = new Uri(firstUrlString);
        var secondUrl = new Uri(secondUrlString);

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_UrlsDifferingOnlyByNonDefaultPort_ReturnsDifferentKeys()
    {
        var firstUrl = new Uri("https://carlme.example.com:8080/a");
        var secondUrl = new Uri("https://carlme.example.com:8081/a");

        var firstKey = Normalizer.ToVisitedKey(firstUrl);
        var secondKey = Normalizer.ToVisitedKey(secondUrl);

        await Assert.That(firstKey).IsNotEqualTo(secondKey);
    }

    [Test]
    public async Task ToVisitedKey_HttpOnPort443AndHttpsOnDefaultPort_ReturnsDifferentKeys()
    {
        var httpUrl = new Uri("http://carlme.example.com:443/a");
        var httpsUrl = new Uri("https://carlme.example.com/a");

        var httpKey = Normalizer.ToVisitedKey(httpUrl);
        var httpsKey = Normalizer.ToVisitedKey(httpsUrl);

        await Assert.That(httpKey).IsNotEqualTo(httpsKey);
    }

    [Test]
    public async Task ToVisitedKey_NullUrl_ThrowsArgumentNullException()
    {
        await Assert.That(() => Normalizer.ToVisitedKey(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task ToVisitedKey_RelativeUrl_ThrowsArgumentException()
    {
        var url = new Uri("/a", UriKind.Relative);

        await Assert.That(() => Normalizer.ToVisitedKey(url)).ThrowsExactly<ArgumentException>();
    }
}
