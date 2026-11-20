using System.Collections.Concurrent;
using System.Diagnostics;
using DungeonCrawler.Models;
using DungeonCrawler.Tests.Utils;

namespace DungeonCrawler.Tests.Models;

public sealed class CrawlContextTests
{
    [Test]
    public async Task GetOrAddState_SameOwner_ReturnsSameStateAndCreatesItOnce()
    {
        var context = CrawlContextBuilder.BuildDefault();
        var owner = new object();
        var createCount = 0;

        var first = context.GetOrAddState(owner, () => new List<int> { ++createCount });
        var second = context.GetOrAddState(owner, () => new List<int> { ++createCount });

        await Assert.That(second).IsSameReferenceAs(first);
        await Assert.That(createCount).IsEqualTo(1);
    }

    [Test]
    public async Task GetOrAddState_DifferentOwners_ReturnsSeparateStates()
    {
        var context = CrawlContextBuilder.BuildDefault();

        var first = context.GetOrAddState(new object(), () => new List<int>());
        var second = context.GetOrAddState(new object(), () => new List<int>());

        await Assert.That(second).IsNotSameReferenceAs(first);
    }

    [Test]
    public async Task GetOrAddState_EqualOwnersThatAreDifferentInstances_ReturnsSeparateStates()
    {
        var context = CrawlContextBuilder.BuildDefault();

        var first = context.GetOrAddState(new Uri("https://carlme.example.com/"), () => new List<int>());
        var second = context.GetOrAddState(new Uri("https://carlme.example.com/"), () => new List<int>());

        await Assert.That(second).IsNotSameReferenceAs(first);
    }

    [Test]
    public async Task GetOrAddState_SameOwnerInDifferentContexts_ReturnsSeparateStates()
    {
        var owner = new object();

        var first = CrawlContextBuilder.BuildDefault().GetOrAddState(owner, () => new List<int>());
        var second = CrawlContextBuilder.BuildDefault().GetOrAddState(owner, () => new List<int>());

        await Assert.That(second).IsNotSameReferenceAs(first);
    }

    [Test]
    public async Task GetOrAddState_NullOwner_ThrowsArgumentNullException()
    {
        var context = CrawlContextBuilder.BuildDefault();

        await Assert.That(() => context.GetOrAddState(null!, () => new List<int>())).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task GetOrAddState_NullCreate_ThrowsArgumentNullException()
    {
        var context = CrawlContextBuilder.BuildDefault();

        await Assert.That(() => context.GetOrAddState<List<int>>(new object(), null!)).ThrowsExactly<ArgumentNullException>();
    }

    [Test]
    public async Task Elapsed_StartTimestampInThePast_ReturnsAtLeastTheTimeSinceThen()
    {
        var startTimestamp = Stopwatch.GetTimestamp() - Stopwatch.Frequency * 60;
        var context = new CrawlContext(CrawlContextBuilder.DefaultStartUrl, [], [], new ConcurrentDictionary<string, byte>(), startTimestamp);

        await Assert.That(context.Elapsed).IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(60));
    }
}
