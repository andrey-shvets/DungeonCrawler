using DungeonCrawler.ErrorHandlers;
using DungeonCrawler.Normalizers;
using DungeonCrawler.PageParsers;
using DungeonCrawler.StopConditions;

namespace DungeonCrawler.Console;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length != 1 || !TryParseStartUrl(args[0], out var startUrl))
        {
            await System.Console.Error.WriteLineAsync("Usage: DungeonCrawler.Console <start-url>  (absolute http or https URL)");

            return 1;
        }

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var crawler = new Crawler(httpClient, new UrlNormalizer(), new LinkExtractor(), new CompletionCheck(), new ErrorHandler());

        var results = await crawler.CrawlAsync(startUrl, CancellationToken.None);

        foreach (var result in results)
        {
            await System.Console.Out.WriteLineAsync(result.Url);

            foreach (var link in result.Links)
                await System.Console.Out.WriteLineAsync($"  {link}");
        }

        return 0;
    }

    private static bool TryParseStartUrl(string value, out Uri startUrl) =>
        Uri.TryCreate(value, UriKind.Absolute, out startUrl!)
        && (startUrl.Scheme == Uri.UriSchemeHttp || startUrl.Scheme == Uri.UriSchemeHttps);
}
