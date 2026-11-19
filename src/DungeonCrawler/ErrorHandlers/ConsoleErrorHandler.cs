namespace DungeonCrawler.ErrorHandlers;

/// <summary>
/// Writes each error as one line: the URL, the exception type and the exception message.
/// </summary>
public sealed class ConsoleErrorHandler : IErrorHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleErrorHandler"/> class that writes to <see cref="Console.Error"/>.
    /// </summary>
    public ConsoleErrorHandler()
        : this(Console.Error)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleErrorHandler"/> class that writes to the given writer.
    /// </summary>
    /// <param name="writer">The writer the errors are written to. Access to it is synchronized, so <see cref="Handle"/> can be called concurrently.</param>
    public ConsoleErrorHandler(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Writer = TextWriter.Synchronized(writer);
    }

    private TextWriter Writer { get; }

    /// <inheritdoc/>
    public void Handle(Uri url, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(exception);

        if (!url.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(url));

        Writer.WriteLine($"{url}: {exception.GetType().Name}: {exception.Message}");
    }
}
