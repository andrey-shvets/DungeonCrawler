namespace DungeonCrawler.Tests;

public sealed class CrawlerTests
{
    [Test]
    public async Task Constructor_CreatesInstance()
    {
        var crawler = new Crawler();

        await Assert.That(crawler).IsNotNull();
    }
}
