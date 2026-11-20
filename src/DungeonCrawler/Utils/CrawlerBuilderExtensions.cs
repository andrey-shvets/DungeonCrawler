using DungeonCrawler.Filters;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.ProgressHandlers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Utils;

public static class CrawlerBuilderExtensions
{
    extension(CrawlerBuilder)
    {
        /// <summary>
        /// Creates a crawler with the standard components.
        /// </summary>
        /// <returns>The created crawler.</returns>
        public static Crawler BuildDefault() =>
            CrawlerBuilder.Configure()
                .WithUrlFilter(new ScopeFilter())
                .WithUrlNormalizer(new UrlNormalizer())
                .WithLinkExtractor(new RegexLinkExtractor())
                .WithCompletionCheck(CompletionCheckBuilder.Configure().CompleteAfterPages(1000).Build())
                .WithProgressHandler(new ConsoleProgressHandler())
                .Build();
    }
}
