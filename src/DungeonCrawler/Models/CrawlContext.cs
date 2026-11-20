using System.Collections.Concurrent;
using System.Diagnostics;

namespace DungeonCrawler.Models;

/// <summary>
/// The state of a single crawl, shared with the crawler's components.
/// </summary>
/// <param name="StartUrl">The URL the crawl started from.</param>
/// <param name="CrawledPages">The pages crawled so far, in crawl order; the crawler adds each page as soon as it is processed.</param>
/// <param name="Errors">The pages that failed to load so far, with their errors; the crawler adds each error as soon as it occurs.</param>
/// <param name="VisitedUrls">The normalized URLs that are queued or fetched; the values are not used.</param>
/// <param name="StartTimestamp">The <see cref="Stopwatch.GetTimestamp"/> value at the start of the crawl.</param>
public sealed record CrawlContext(
    Uri StartUrl,
    IReadOnlyCollection<CrawlResult> CrawledPages,
    IReadOnlyCollection<CrawlError> Errors,
    ConcurrentDictionary<string, byte> VisitedUrls,
    long StartTimestamp)
{
    private int _pendingUrlCount;

    /// <summary>
    /// Gets the time elapsed since the start of the crawl.
    /// </summary>
    public TimeSpan Elapsed => Stopwatch.GetElapsedTime(StartTimestamp);

    /// <summary>
    /// Gets the number of URLs that are queued or being processed.
    /// </summary>
    public int PendingUrlCount => Volatile.Read(ref _pendingUrlCount);

    private ConcurrentDictionary<object, object> States { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gets the state that a component keeps for this crawl, creating it on first use.
    /// </summary>
    /// <typeparam name="T">The type of the state.</typeparam>
    /// <param name="owner">The component that owns the state; each instance has its own state.</param>
    /// <param name="create">Creates the state. When called concurrently it can run more than once; only one result is kept.</param>
    /// <returns>The state of <paramref name="owner"/> in this crawl.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="create"/> is <see langword="null"/>.</exception>
    public T GetOrAddState<T>(object owner, Func<T> create)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(create);

        return (T)States.GetOrAdd(owner, static (_, create) => create(), create);
    }

    internal int AddPendingUrl() => Interlocked.Increment(ref _pendingUrlCount);

    internal int RemovePendingUrl() => Interlocked.Decrement(ref _pendingUrlCount);
}
