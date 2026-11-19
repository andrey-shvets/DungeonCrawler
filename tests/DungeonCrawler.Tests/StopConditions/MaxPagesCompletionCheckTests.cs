using DungeonCrawler.Models;
using DungeonCrawler.StopConditions;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.StopConditions;

public sealed class MaxPagesCompletionCheckTests
{
    public static IEnumerable<Func<IReadOnlyList<CrawlResult>>> ThreePagesWithVaryingContentCases()
    {
        yield return () =>
        [
            new CrawlResult("https://carlme.example.com/a", ["https://carlme.example.com/b"]),
            new CrawlResult("https://carlme.example.com/a", ["https://carlme.example.com/b"]),
            new CrawlResult("https://carlme.example.com/a", ["https://carlme.example.com/b"]),
        ];

        yield return () =>
        [
            new CrawlResult("https://carlme.example.com/a", []),
            new CrawlResult("https://carlme.example.com/b", []),
            new CrawlResult("https://carlme.example.com/c", []),
        ];

        yield return () =>
        [
            new CrawlResult("https://example.org/a", ["https://example.org/b"]),
            new CrawlResult("https://example.org/b", ["https://example.org/c"]),
            new CrawlResult("https://example.org/c", ["https://example.org/a"]),
        ];
    }

    [Test]
    public async Task Constructor_WithoutMaxPages_SetsMaxPagesToDefault()
    {
        var completionCheck = new MaxPagesCompletionCheck();

        await Assert.That(completionCheck.MaxPages).IsEqualTo(MaxPagesCompletionCheck.DefaultMaxPages);
    }

    [Test]
    [Arguments(1)]
    [Arguments(50)]
    [Arguments(int.MaxValue)]
    public async Task Constructor_PositiveMaxPages_SetsMaxPages(int maxPages)
    {
        var completionCheck = new MaxPagesCompletionCheck(maxPages);

        await Assert.That(completionCheck.MaxPages).IsEqualTo(maxPages);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(int.MinValue)]
    public async Task Constructor_ZeroOrNegativeMaxPages_ThrowsArgumentOutOfRangeException(int maxPages)
    {
        await Assert.That(() => new MaxPagesCompletionCheck(maxPages)).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(0, 50)]
    [Arguments(49, 50)]
    [Arguments(0, 1)]
    public async Task IsComplete_FewerCrawledPagesThanMaxPages_ReturnsFalse(int crawledPageCount, int maxPages)
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).WithRandomCrawledPages(crawledPageCount).Build();
        var completionCheck = new MaxPagesCompletionCheck(maxPages);

        var isComplete = completionCheck.IsComplete(context);

        await Assert.That(isComplete).IsFalse();
    }

    [Test]
    [Arguments(50, 50)]
    [Arguments(1, 1)]
    public async Task IsComplete_CrawledPagesEqualToMaxPages_ReturnsTrue(int crawledPageCount, int maxPages)
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).WithRandomCrawledPages(crawledPageCount).Build();
        var completionCheck = new MaxPagesCompletionCheck(maxPages);

        var isComplete = completionCheck.IsComplete(context);

        await Assert.That(isComplete).IsTrue();
    }

    [Test]
    public async Task IsComplete_MoreCrawledPagesThanMaxPages_ReturnsTrue()
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).WithRandomCrawledPages(51).Build();
        var completionCheck = new MaxPagesCompletionCheck(50);

        var isComplete = completionCheck.IsComplete(context);

        await Assert.That(isComplete).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(ThreePagesWithVaryingContentCases))]
    public async Task IsComplete_CrawledPagesRegardlessOfContent_CountsEveryPage(IReadOnlyList<CrawlResult> crawledPages)
    {
        var startUrl = new Uri("https://carlme.example.com/");
        var context = CrawlContextBuilder.Configure().WithStartUrl(startUrl).WithCrawledPages(crawledPages).Build();
        var completionCheck = new MaxPagesCompletionCheck(3);

        var isComplete = completionCheck.IsComplete(context);

        await Assert.That(isComplete).IsTrue();
    }

    [Test]
    public async Task IsComplete_NullContext_ThrowsArgumentNullException()
    {
        var completionCheck = new MaxPagesCompletionCheck();

        await Assert.That(() => completionCheck.IsComplete(null!)).ThrowsExactly<ArgumentNullException>();
    }
}
