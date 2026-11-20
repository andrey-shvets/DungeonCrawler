using DungeonCrawler.Models;

namespace DungeonCrawler.ProgressHandlers;

/// <summary>
/// Writes one line when the crawl starts, one per fetched page and one when the crawl finishes.
/// A page line has the URL and the number of links, or the URL, the exception type and the exception message for a page that failed to load.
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

        var line = page.Error is null
            ? $"{page.FinalUrl}: {page.Links.Count} links"
            : $"{page.FinalUrl}: {page.Error.GetType().Name}: {page.Error.Message}";

        Writer.WriteLine(line);
    }

    /// <inheritdoc/>
    public void OnCrawlFinished(CrawlContext context, string reason)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reason);

        Writer.WriteLine($"Crawl finished: {reason}; {context.CrawledPages.Count} pages, {context.Errors.Count} errors, {context.Elapsed:hh\\:mm\\:ss\\.fff}");
    }
}
