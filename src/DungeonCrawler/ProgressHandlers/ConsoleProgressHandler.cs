using DungeonCrawler.Models;

namespace DungeonCrawler.ProgressHandlers;

/// <summary>
/// Writes one line per fetched page: the URL and the number of links, or the URL, the exception type and the exception message for a page that failed to load.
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
    /// <param name="writer">The writer the lines are written to. Access to it is synchronized, so <see cref="Handle"/> can be called concurrently.</param>
    public ConsoleProgressHandler(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Writer = TextWriter.Synchronized(writer);
    }

    private TextWriter Writer { get; }

    /// <inheritdoc/>
    public void Handle(FetchedPage page, CrawlContext context)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(context);

        var line = page.Error is null
            ? $"{page.FinalUrl}: {page.Links.Count} links"
            : $"{page.FinalUrl}: {page.Error.GetType().Name}: {page.Error.Message}";

        Writer.WriteLine(line);
    }
}
