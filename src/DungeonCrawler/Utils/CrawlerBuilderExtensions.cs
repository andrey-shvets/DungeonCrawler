using DungeonCrawler.Models;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;

namespace DungeonCrawler.Utils;

public static class CrawlerBuilderExtensions
{
    extension(CrawlerBuilder)
    {
        /// <summary>
        /// Gets the time after which a crawler created by <see cref="BuildDefault"/> completes the crawl.
        /// </summary>
        public static TimeSpan DefaultTimeLimit => TimeSpan.FromMinutes(10);

        /// <summary>
        /// Creates a crawler with the standard components. The URL filter allows http and https URLs, only on the whitelisted hosts when any are given,
        /// and not on the blacklisted hosts. The crawl completes after <see cref="DefaultTimeLimit"/>; there is no page limit.
        /// </summary>
        /// <param name="allowedHosts">The whitelisted <c>host</c> or <c>host:port</c> entries; <see langword="null"/> or empty allows every host.</param>
        /// <param name="blockedHosts">The blacklisted <c>host</c> or <c>host:port</c> entries; <see langword="null"/> or empty blocks no host.</param>
        /// <param name="configuration">The crawler settings; <see langword="null"/> uses the default <see cref="CrawlerConfiguration"/>.</param>
        /// <returns>The created crawler.</returns>
        /// <exception cref="ArgumentException">An entry is empty or is not a host with an optional port.</exception>
        public static Crawler BuildDefault(IEnumerable<string>? allowedHosts = null, IEnumerable<string>? blockedHosts = null, CrawlerConfiguration? configuration = null)
        {
            var urlNormalizer = new UrlNormalizer();
            var urlFilter = UrlFilterBuilder.Configure()
                .AllowHttpOnly()
                .AllowHosts(allowedHosts ?? [])
                .BlockHosts(blockedHosts ?? [])
                .WithRobotsTxtFilter()
                .WithVisitedUrlFilter(urlNormalizer)
                .Build();

            return CrawlerBuilder.Configure()
                .WithUrlFilter(urlFilter)
                .WithUrlNormalizer(urlNormalizer)
                .WithLinkExtractor(new RegexLinkExtractor())
                .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterTime(CrawlerBuilder.DefaultTimeLimit).Build())
                .WithProgressHandler(new ConsoleProgressHandler())
                .WithConfiguration(configuration ?? new CrawlerConfiguration())
                .Build();
        }
    }
}
