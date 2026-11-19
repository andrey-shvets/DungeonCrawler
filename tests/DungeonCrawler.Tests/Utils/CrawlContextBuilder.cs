using DungeonCrawler.Models;

namespace DungeonCrawler.Tests.Utils;

/// <summary>
/// Configures a <see cref="CrawlContext"/> for tests and creates it.
/// </summary>
public sealed class CrawlContextBuilder
{
    private CrawlContextBuilder()
    {
    }

    /// <summary>
    /// Gets the start URL used by <see cref="BuildDefault"/>.
    /// </summary>
    public static Uri DefaultStartUrl { get; } = new Uri("https://carlme.example.com/");

    private Uri? StartUrl { get; set; }

    public static CrawlContextBuilder Configure() => new CrawlContextBuilder();

    /// <summary>
    /// Creates a context with <see cref="DefaultStartUrl"/>.
    /// </summary>
    /// <returns>The created context.</returns>
    public static CrawlContext BuildDefault() => Configure().WithStartUrl(DefaultStartUrl).Build();

    public CrawlContextBuilder WithStartUrl(Uri startUrl)
    {
        ArgumentNullException.ThrowIfNull(startUrl);
        StartUrl = startUrl;

        return this;
    }

    /// <summary>
    /// Creates a context with the configured values.
    /// </summary>
    /// <returns>The created context.</returns>
    /// <exception cref="InvalidOperationException">A value was not configured.</exception>
    public CrawlContext Build() =>
        new CrawlContext(StartUrl ?? throw new InvalidOperationException($"{nameof(StartUrl)} is not configured. Call {nameof(WithStartUrl)} before {nameof(Build)}."));
}
