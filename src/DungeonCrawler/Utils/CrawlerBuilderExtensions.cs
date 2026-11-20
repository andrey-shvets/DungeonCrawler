using DungeonCrawler.Filters;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;

namespace DungeonCrawler.Utils;

public static class CrawlerBuilderExtensions
{
    extension(CrawlerBuilder)
    {
        /// <summary>
        /// Creates a crawler with the standard components. The URL filter allows http and https URLs, only on the whitelisted hosts when any are given,
        /// and not on the blacklisted hosts.
        /// </summary>
        /// <param name="allowedHosts">The whitelisted <c>host</c> or <c>host:port</c> entries; <see langword="null"/> or empty allows every host.</param>
        /// <param name="blockedHosts">The blacklisted <c>host</c> or <c>host:port</c> entries; <see langword="null"/> or empty blocks no host.</param>
        /// <returns>The created crawler.</returns>
        /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
        public static Crawler BuildDefault(IEnumerable<string>? allowedHosts = null, IEnumerable<string>? blockedHosts = null) =>
            CrawlerBuilder.Configure()
                .WithUrlFilter(CreateDefaultUrlFilter([.. allowedHosts ?? []], [.. blockedHosts ?? []]))
                .WithUrlNormalizer(new UrlNormalizer())
                .WithLinkExtractor(new RegexLinkExtractor())
                .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
                .WithProgressHandler(new ConsoleProgressHandler())
                .Build();
    }

    private static CompositeUrlFilter CreateDefaultUrlFilter(IReadOnlyList<string> allowedHosts, IReadOnlyList<string> blockedHosts) =>
        UrlFilterBuilder.Configure().AllowHttpOnly().AllowHosts(allowedHosts).BlockHosts(blockedHosts).Build();
}
