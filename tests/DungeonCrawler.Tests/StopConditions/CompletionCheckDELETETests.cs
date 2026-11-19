using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Tests.StopConditions;

public sealed class CompletionCheckDELETETests
{
    [Test]
    [Arguments(0, false)]
    [Arguments(99, false)]
    [Arguments(100, true)]
    [Arguments(101, true)]
    public async Task IsComplete_ReturnsTrueFromHundredPages(int visitedPageCount, bool expected)
    {
        var isComplete = new CompletionCheck().IsComplete(visitedPageCount);

        await Assert.That(isComplete).IsEqualTo(expected);
    }
}
