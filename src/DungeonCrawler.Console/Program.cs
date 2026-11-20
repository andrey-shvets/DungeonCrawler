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
            crawler = CrawlerBuilder.BuildDefault(options!.AllowedHosts, options.BlockedHosts);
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

            foreach (var result in results)
            {
                await System.Console.Out.WriteLineAsync(result.Url);

                foreach (var link in result.Links)
                    await System.Console.Out.WriteLineAsync($"  {link}");
            }
        }

        return 0;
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
