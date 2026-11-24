using DungeonCrawler.Models;
using DungeonCrawler.Utils;

namespace DungeonCrawler.Console;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (!CommandLineOptions.TryParse(args, out var options))
        {
            await System.Console.Error.WriteLineAsync(CommandLineOptions.Usage);

            return 1;
        }

        Crawler crawler;

        try
        {
            crawler = CrawlerBuilder.BuildDefault(options!.AllowedHosts, options.BlockedHosts, new CrawlerConfiguration());
        }
        catch (ArgumentException exception)
        {
            await System.Console.Error.WriteLineAsync(exception.Message);
            await System.Console.Error.WriteLineAsync(CommandLineOptions.Usage);

            return 1;
        }

        using (crawler)
        {
            await WriteSummaryAsync(options);

            var results = await crawler.CrawlAsync(options.StartUrl, CancellationToken.None);
            var resultsPath = Path.GetFullPath($"crawl-results-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

            await WriteResultsAsync(results, resultsPath);
            await System.Console.Out.WriteLineAsync($"{results.Count} pages, {results.Sum(result => result.Links.Count)} links. See {resultsPath}");
        }

        return 0;
    }

    private static async Task WriteResultsAsync(IEnumerable<CrawlResult> results, string path)
    {
        await using var writer = File.CreateText(path);

        foreach (var result in results)
        {
            await writer.WriteLineAsync(result.Url);

            foreach (var link in result.Links)
                await writer.WriteLineAsync($"  {link}");
        }
    }

    private static async Task WriteSummaryAsync(CommandLineOptions options)
    {
        var error = System.Console.Error;

        await error.WriteLineAsync($"Start URL: {options.StartUrl}");
        await error.WriteLineAsync($"Allowed hosts: {string.Join(", ", options.AllowedHosts)}");
        await error.WriteLineAsync($"Blocked hosts: {(options.BlockedHosts.Count == 0 ? "none" : string.Join(", ", options.BlockedHosts))}");
        await error.WriteLineAsync($"Time limit: {CrawlerBuilder.DefaultTimeLimit}");
    }
}
