using DungeonCrawler.Models;

namespace DungeonCrawler.ProgressHandlers;

/// <summary>
/// Writes one line when the crawl starts, one per fetched page and one when the crawl finishes.
/// A page line starts with the elapsed time and the numbers of crawled and pending pages, followed by the URL and the number of links,
/// or the URL, the exception type and the exception message for a page that failed to load.
/// </summary>
public sealed class ConsoleProgressHandler : IProgressHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleProgressHandler"/> class that writes to <see cref="Console.Error"/>.
    /// </summary>
    public ConsoleProgressHandler()
        : this(Console.Error)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleProgressHandler"/> class that writes to the given writer.
    /// </summary>
    /// <param name="writer">The writer the lines are written to. Access to it is synchronized, so <see cref="OnPageFetched"/> can be called concurrently.</param>
    public ConsoleProgressHandler(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Writer = TextWriter.Synchronized(writer);
    }

    private TextWriter Writer { get; }

    /// <inheritdoc/>
    public void OnCrawlStarted(CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Writer.WriteLine($"Crawl started: {context.StartUrl}");
    }

    /// <inheritdoc/>
    public void OnPageFetched(FetchedPage page, CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(context);

        var result = page.Error is null
            ? $"{page.Links.Count} links"
            : $"{page.Error.GetType().Name}: {page.Error.Message}";

        Writer.WriteLine($"[{context.Elapsed:hh\\:mm\\:ss}, {context.CrawledPages.Count} crawled, {context.PendingUrlCount} pending] {page.FinalUrl}: {result}");
    }

    /// <inheritdoc/>
    public void OnCrawlFinished(CrawlContext context, string reason)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reason);

        Writer.WriteLine($"NEW ACHIEVEMENT!");
        Writer.WriteLine($"Crawl finished: {reason}; {context.CrawledPages.Count} pages, {context.Errors.Count} errors, {context.Elapsed:hh\\:mm\\:ss\\.fff}");
    }
}
