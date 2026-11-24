using DungeonCrawler.Models;

namespace DungeonCrawler.Tests.Models;

public sealed class CrawlerConfigurationTests
{
    [Test]
    public async Task New_NoValuesSet_UsesDefaults()
    {
        var configuration = new CrawlerConfiguration();

        await Assert.That(configuration.MaxDegreeOfParallelism).IsEqualTo(Environment.ProcessorCount);
        await Assert.That(configuration.RequestTimeout).IsEqualTo(TimeSpan.FromSeconds(10));
        await Assert.That(configuration.UserAgent).IsEqualTo("DungeonCrawler/0.42");
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task MaxDegreeOfParallelism_LessThanOne_ThrowsArgumentOutOfRangeException(int maxDegreeOfParallelism)
    {
        await Assert.That(() => new CrawlerConfiguration { MaxDegreeOfParallelism = maxDegreeOfParallelism }).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task RequestTimeout_ZeroOrNegative_ThrowsArgumentOutOfRangeException(int seconds)
    {
        await Assert.That(() => new CrawlerConfiguration { RequestTimeout = TimeSpan.FromSeconds(seconds) }).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public async Task UserAgent_EmptyOrWhiteSpace_ThrowsArgumentException(string userAgent)
    {
        await Assert.That(() => new CrawlerConfiguration { UserAgent = userAgent }).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task UserAgent_Null_ThrowsArgumentNullException()
    {
        await Assert.That(() => new CrawlerConfiguration { UserAgent = null! }).ThrowsExactly<ArgumentNullException>();
    }
}
