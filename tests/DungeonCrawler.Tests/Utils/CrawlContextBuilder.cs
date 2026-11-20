using System.Collections.Concurrent;
using System.Diagnostics;
using Bogus;
using DungeonCrawler.Models;

namespace DungeonCrawler.Tests.Utils;

/// <summary>
/// Configures a <see cref="CrawlContext"/> for tests and creates it.
/// </summary>
public sealed class CrawlContextBuilder
{
    private const int MaxRandomLinksPerPage = 5;

    private CrawlContextBuilder()
    {
    }

    /// <summary>
    /// Gets the start URL used by <see cref="BuildDefault"/>.
    /// </summary>
    public static Uri DefaultStartUrl { get; } = new Uri("https://carlme.example.com/");

    private Uri? StartUrl { get; set; }

    private List<CrawlResult> CrawledPages { get; } = [];

    private TimeSpan Elapsed { get; set; }

    public static CrawlContextBuilder Configure() => new CrawlContextBuilder();

    /// <summary>
    /// Creates a context with <see cref="DefaultStartUrl"/> and no crawled pages.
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
    /// Sets the start timestamp so that the context reports at least the given elapsed time.
    /// </summary>
    /// <param name="elapsed">The time elapsed since the start of the crawl; must not be negative.</param>
    /// <returns>This builder.</returns>
    public CrawlContextBuilder WithElapsed(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        Elapsed = elapsed;

        return this;
    }

    /// <summary>
    /// Adds the given pages to the crawled pages. Does not replace pages added by earlier calls to this method or to <see cref="WithRandomCrawledPages(int, string)"/>.
    /// </summary>
    /// <param name="crawledPages">The pages to add, in crawl order.</param>
    /// <returns>This builder.</returns>
    public CrawlContextBuilder WithCrawledPages(IEnumerable<CrawlResult> crawledPages)
    {
        ArgumentNullException.ThrowIfNull(crawledPages);
        CrawledPages.AddRange(crawledPages);

        return this;
    }

    /// <summary>
    /// Adds randomly generated pages on the host of <see cref="DefaultStartUrl"/> to the crawled pages. Does not replace pages added by earlier calls.
    /// </summary>
    /// <param name="count">The number of pages to add.</param>
    /// <returns>This builder.</returns>
    public CrawlContextBuilder WithRandomCrawledPages(int count) => WithRandomCrawledPages(count, DefaultStartUrl.Host);

    /// <summary>
    /// Adds randomly generated https pages to the crawled pages, each with up to five links; the pages and their links are on <paramref name="host"/>.
    /// Does not replace pages added by earlier calls to this method or to <see cref="WithCrawledPages"/>.
    /// </summary>
    /// <param name="count">The number of pages to add; zero adds none.</param>
    /// <param name="host">The host of the generated page URLs and links.</param>
    /// <returns>This builder.</returns>
    public CrawlContextBuilder WithRandomCrawledPages(int count, string host)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        var faker = new Faker();

        for (var index = 0; index < count; index++)
        {
            var url = faker.Internet.UrlWithPath(Uri.UriSchemeHttps, host);
            var links = Enumerable.Range(0, faker.Random.Int(0, MaxRandomLinksPerPage))
                .Select(_ => faker.Internet.UrlWithPath(Uri.UriSchemeHttps, host))
                .ToList();

            CrawledPages.Add(new CrawlResult(url, links));
        }

        return this;
    }

    /// <summary>
    /// Creates a context with the configured values. The crawled pages are empty unless pages were added.
    /// </summary>
    /// <returns>The created context.</returns>
    /// <exception cref="InvalidOperationException">The start URL was not configured.</exception>
    public CrawlContext Build() =>
        new CrawlContext(
            StartUrl ?? throw new InvalidOperationException($"{nameof(StartUrl)} is not configured. Call {nameof(WithStartUrl)} before {nameof(Build)}."),
            [.. CrawledPages],
            [],
            new ConcurrentDictionary<string, byte>(StringComparer.Ordinal),
            Stopwatch.GetTimestamp() - (long)(Elapsed.TotalSeconds * Stopwatch.Frequency));
}
