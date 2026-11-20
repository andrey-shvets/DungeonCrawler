using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Tests.StopConditions;

public sealed class CompletionResultTests
{
    [Test]
    public async Task Complete_Description_ReturnsCompleteResultWithDescription()
    {
        var result = CompletionResult.Complete("Done");

        await Assert.That(result).IsEqualTo(new CompletionResult(true, "Done"));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" ")]
    public async Task Complete_NullEmptyOrWhiteSpaceDescription_ThrowsArgumentException(string? description)
    {
        await Assert.That(() => CompletionResult.Complete(description!)).Throws<ArgumentException>();
    }
}
