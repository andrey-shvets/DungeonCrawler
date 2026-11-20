using DungeonCrawler.Models;
using DungeonCrawler.StopConditions;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.StopConditions;

public sealed class CustomCompletionCheckTests
{
    [Test]
    public async Task CheckCompletion_PredicateMet_ReturnsCompleteWithDescription()
    {
        var completionCheck = new CustomCompletionCheck("Always", _ => true);

        var result = completionCheck.CheckCompletion(CrawlContextBuilder.BuildDefault());

        await Assert.That(result).IsEqualTo(CompletionResult.Complete("Always"));
    }

    [Test]
    public async Task CheckCompletion_PredicateNotMet_ReturnsNotComplete()
    {
        var completionCheck = new CustomCompletionCheck("Never", _ => false);

        var result = completionCheck.CheckCompletion(CrawlContextBuilder.BuildDefault());

        await Assert.That(result).IsEqualTo(CompletionResult.NotComplete);
    }

    [Test]
    public async Task CheckCompletion_AnyContext_PassesContextToPredicate()
    {
        CrawlContext? received = null;
        var completionCheck = new CustomCompletionCheck("Capture", context =>
        {
            received = context;

            return false;
        });
        var context = CrawlContextBuilder.BuildDefault();

        completionCheck.CheckCompletion(context);

        await Assert.That(received).IsSameReferenceAs(context);
    }

    [Test]
    public async Task CheckCompletion_NullContext_ThrowsArgumentNullException()
    {
        var completionCheck = new CustomCompletionCheck("Always", _ => true);

        await Assert.That(() => completionCheck.CheckCompletion(null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" ")]
    public async Task Constructor_NullEmptyOrWhiteSpaceDescription_ThrowsArgumentException(string? description)
    {
        await Assert.That(() => new CustomCompletionCheck(description!, _ => true)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Constructor_NullPredicate_ThrowsArgumentNullException()
    {
        await Assert.That(() => new CustomCompletionCheck("Always", null!)).ThrowsExactly<ArgumentNullException>();
    }
}
