using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace DungeonCrawler.TestCore;

/// <summary>
/// A Kestrel server on a free loopback port, serving the routes configured by the caller.
/// </summary>
public sealed class TestWebServer : IAsyncDisposable
{
    private TestWebServer(WebApplication application, Uri baseUrl, ConcurrentQueue<string> requestedPaths)
    {
        Application = application;
        BaseUrl = baseUrl;
        RequestLog = requestedPaths;
    }

    public Uri BaseUrl { get; }

    /// <summary>
    /// Gets the path and query of every request the server received, in arrival order.
    /// </summary>
    public IReadOnlyCollection<string> RequestedPaths => RequestLog;

    private WebApplication Application { get; }

    private ConcurrentQueue<string> RequestLog { get; }

    /// <summary>
    /// Starts a server on <c>127.0.0.1</c> with a port chosen by the operating system.
    /// </summary>
    /// <param name="mapRoutes">Maps the routes the server responds to.</param>
    /// <returns>The started server.</returns>
    public static async Task<TestWebServer> StartAsync(Action<WebApplication> mapRoutes)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();

        var application = builder.Build();
        var requestedPaths = new ConcurrentQueue<string>();

        application.Use(async (context, next) =>
        {
            requestedPaths.Enqueue($"{context.Request.Path}{context.Request.QueryString}");
            await next(context);
        });

        mapRoutes(application);
        await application.StartAsync();

        var address = application.Urls.Single();

        return new TestWebServer(application, new Uri(address), requestedPaths);
    }

    public Uri Url(string path) => new Uri(BaseUrl, path);

    public async ValueTask DisposeAsync()
    {
        await Application.StopAsync();
        await Application.DisposeAsync();
    }
}
