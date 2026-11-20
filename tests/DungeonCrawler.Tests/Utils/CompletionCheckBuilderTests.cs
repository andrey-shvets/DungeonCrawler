using DungeonCrawler.Models;
using DungeonCrawler.StopConditions;
using DungeonCrawler.Utils;
using NSubstitute;

namespace DungeonCrawler.Tests.Utils;

public sealed class CompletionCheckBuilderTests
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
    [Arguments(0, 50)]
    [Arguments(49, 50)]
    [Arguments(0, 1)]
    public async Task CompleteAfterPages_FewerCrawledPagesThanMaxPages_ReturnsNotComplete(int crawledPageCount, int maxPages)
    {
        var context = CrawlContextBuilder.Configure().WithStartUrl(CrawlContextBuilder.DefaultStartUrl).WithRandomCrawledPages(crawledPageCount).Build();
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterPages(maxPages).Build();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result).IsEqualTo(CompletionResult.NotComplete);
    }

    [Test]
    [Arguments(50, 50)]
    [Arguments(1, 1)]
    [Arguments(51, 50)]
    public async Task CompleteAfterPages_AtLeastMaxPagesCrawled_ReturnsCompleteWithPageLimitDescription(int crawledPageCount, int maxPages)
    {
        var context = CrawlContextBuilder.Configure().WithStartUrl(CrawlContextBuilder.DefaultStartUrl).WithRandomCrawledPages(crawledPageCount).Build();
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterPages(maxPages).Build();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result).IsEqualTo(CompletionResult.Complete($"Page limit reached: {maxPages} pages"));
    }

    [Test]
    [MethodDataSource(nameof(ThreePagesWithVaryingContentCases))]
    public async Task CompleteAfterPages_CrawledPagesRegardlessOfContent_CountsEveryPage(IReadOnlyList<CrawlResult> crawledPages)
    {
        var context = CrawlContextBuilder.Configure().WithStartUrl(CrawlContextBuilder.DefaultStartUrl).WithCrawledPages(crawledPages).Build();
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterPages(3).Build();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result.IsComplete).IsTrue();
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(int.MinValue)]
    public async Task CompleteAfterPages_ZeroOrNegativeMaxPages_ThrowsArgumentOutOfRangeException(int maxPages)
    {
        await Assert.That(() => CompletionCheckBuilder.Configure().CompleteAfterPages(maxPages)).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task CompleteAfterTime_LessTimeElapsedThanLimit_ReturnsNotComplete()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterTime(TimeSpan.FromMinutes(5)).Build();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result).IsEqualTo(CompletionResult.NotComplete);
    }

    [Test]
    public async Task CompleteAfterTime_LimitElapsed_ReturnsCompleteWithTimeLimitDescription()
    {
        var context = CrawlContextBuilder.Configure().WithStartUrl(CrawlContextBuilder.DefaultStartUrl).WithElapsed(TimeSpan.FromMinutes(6)).Build();
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterTime(TimeSpan.FromMinutes(5)).Build();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result).IsEqualTo(CompletionResult.Complete("Time limit exceeded: 00:05:00"));
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task CompleteAfterTime_ZeroOrNegativeLimit_ThrowsArgumentOutOfRangeException(int seconds)
    {
        await Assert.That(() => CompletionCheckBuilder.Configure().CompleteAfterTime(TimeSpan.FromSeconds(seconds))).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task CompleteWhen_PredicateMet_ReturnsCompleteWithGivenDescription()
    {
        var completionCheck = CompletionCheckBuilder.Configure().CompleteWhen("Custom", _ => true).Build();

        var result = completionCheck.CheckCompletion(CrawlContextBuilder.BuildDefault());

        await Assert.That(result).IsEqualTo(CompletionResult.Complete("Custom"));
    }

    [Test]
    public async Task CompleteWhen_NullCheck_ThrowsArgumentNullException()
    {
        await Assert.That(() => CompletionCheckBuilder.Configure().CompleteWhen(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Build_NoChecks_NeverCompletes()
    {
        var completionCheck = CompletionCheckBuilder.Configure().Build();

        var result = completionCheck.CheckCompletion(CrawlContextBuilder.Configure().WithStartUrl(CrawlContextBuilder.DefaultStartUrl).WithRandomCrawledPages(100).Build());

        await Assert.That(result).IsEqualTo(CompletionResult.NotComplete);
    }

    [Test]
    public async Task Build_NoCheckMet_ReturnsNotCompleteAndRunsEveryCheck()
    {
        var first = CreateCheck(CompletionResult.NotComplete);
        var second = CreateCheck(CompletionResult.NotComplete);
        var completionCheck = CompletionCheckBuilder.Configure().CompleteWhen(first).CompleteWhen(second).Build();
        var context = CrawlContextBuilder.BuildDefault();

        var result = completionCheck.CheckCompletion(context);

        await Assert.That(result).IsEqualTo(CompletionResult.NotComplete);
        first.Received(1).CheckCompletion(context);
        second.Received(1).CheckCompletion(context);
    }

    [Test]
    public async Task Build_SeveralChecksMet_ReturnsFirstMetResultAndSkipsLaterChecks()
    {
        var notMet = CreateCheck(CompletionResult.NotComplete);
        var firstMet = CreateCheck(CompletionResult.Complete("First"));
        var secondMet = CreateCheck(CompletionResult.Complete("Second"));
        var completionCheck = CompletionCheckBuilder.Configure().CompleteWhen(notMet).CompleteWhen(firstMet).CompleteWhen(secondMet).Build();

        var result = completionCheck.CheckCompletion(CrawlContextBuilder.BuildDefault());

        await Assert.That(result).IsEqualTo(CompletionResult.Complete("First"));
        secondMet.DidNotReceiveWithAnyArgs().CheckCompletion(default!);
    }

    [Test]
    public async Task Build_ChecksAddedAfterBuild_DoNotChangeBuiltCheck()
    {
        var builder = CompletionCheckBuilder.Configure();
        var completionCheck = builder.Build();

        builder.CompleteWhen("Always", _ => true);

        await Assert.That(completionCheck.CheckCompletion(CrawlContextBuilder.BuildDefault())).IsEqualTo(CompletionResult.NotComplete);
    }

    [Test]
    public async Task Build_NullContext_ThrowsArgumentNullException()
    {
        var completionCheck = CompletionCheckBuilder.Configure().CompleteAfterPages(1).Build();

        await Assert.That(() => completionCheck.CheckCompletion(null!)).ThrowsExactly<ArgumentNullException>();
    }

    private static ICompletionCheck CreateCheck(CompletionResult result)
    {
        var check = Substitute.For<ICompletionCheck>();
        check.CheckCompletion(Arg.Any<CrawlContext>()).Returns(result);

        return check;
    }
}
