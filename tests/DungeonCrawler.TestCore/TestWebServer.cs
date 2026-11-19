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
    private TestWebServer(WebApplication application, Uri baseUrl)
    {
        Application = application;
        BaseUrl = baseUrl;
    }

    public Uri BaseUrl { get; }

    private WebApplication Application { get; }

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
        mapRoutes(application);
        await application.StartAsync();

        var address = application.Urls.Single();

        return new TestWebServer(application, new Uri(address));
    }

    public Uri Url(string path) => new Uri(BaseUrl, path);

    public async ValueTask DisposeAsync()
    {
        await Application.StopAsync();
        await Application.DisposeAsync();
    }
}
