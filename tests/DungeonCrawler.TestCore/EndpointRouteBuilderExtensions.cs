using DungeonCrawler.TestCore.Sites;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DungeonCrawler.TestCore;

public static class EndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps a GET route that responds with the given content.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="content">The response body.</param>
    /// <param name="contentType">The response content type.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapContent(this IEndpointRouteBuilder endpoints, string path, string content, string contentType)
    {
        endpoints.MapGet(path, () => Results.Content(content, contentType));

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that responds with the given body and no <c>Content-Type</c> header.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="body">The response body.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapContentWithoutContentType(this IEndpointRouteBuilder endpoints, string path, string body)
    {
        endpoints.MapGet(path, (HttpContext context) => context.Response.WriteAsync(body));

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that responds with the given body and sends the <c>Content-Type</c> header exactly as given.
    /// Unlike <see cref="MapContent"/>, the value is not validated, so an unsupported charset is kept.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="body">The response body.</param>
    /// <param name="contentType">The <c>Content-Type</c> header value.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapContentWithRawContentType(this IEndpointRouteBuilder endpoints, string path, string body, string contentType)
    {
        endpoints.MapGet(path, (HttpContext context) =>
        {
            context.Response.ContentType = contentType;

            return context.Response.WriteAsync(body);
        });

        return endpoints;
    }

    /// <summary>
    /// Maps a fallback route that serves a generated test site by path and query. URLs the site does not contain get 404.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="getSite">Returns the site to serve. It is called on each request, so the site can be generated after the server has started and its base URL is known.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapTestSite(this IEndpointRouteBuilder endpoints, Func<TestSite> getSite)
    {
        // An explicit catch-all pattern: the default fallback pattern {*path:nonfile} skips paths with a file extension, such as the site's PDF files.
        endpoints.MapFallback("{**path}", async context =>
        {
            if (!getSite().Responses.TryGetValue($"{context.Request.Path}{context.Request.QueryString}", out var response))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;

                return;
            }

            if (response.RedirectLocation is not null)
            {
                context.Response.Redirect(response.RedirectLocation);

                return;
            }

            context.Response.ContentType = response.ContentType;
            context.Response.ContentLength = response.Body.Length;
            await context.Response.Body.WriteAsync(response.Body);
        });

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that responds with the given HTML.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="html">The response body.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapHtml(this IEndpointRouteBuilder endpoints, string path, string html) =>
        endpoints.MapContent(path, html, "text/html");

    /// <summary>
    /// Maps a GET route that responds with an empty body and the given status code.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="statusCode">The response status code.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapStatusCode(this IEndpointRouteBuilder endpoints, string path, int statusCode)
    {
        endpoints.MapGet(path, () => Results.StatusCode(statusCode));

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that redirects to the given location.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="location">The redirect target, relative or absolute.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapRedirect(this IEndpointRouteBuilder endpoints, string path, string location)
    {
        endpoints.MapGet(path, () => Results.Redirect(location));

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that responds with the given HTML after a delay. The delay ends early when the client aborts the request.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="delay">How long to wait before responding.</param>
    /// <param name="html">The response body.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapDelayedHtml(this IEndpointRouteBuilder endpoints, string path, TimeSpan delay, string html)
    {
        endpoints.MapGet(path, async (CancellationToken requestAborted) =>
        {
            await Task.Delay(delay, requestAborted);

            return Results.Content(html, "text/html");
        });

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that sends the HTML headers and the first part of the body, then drops the connection.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="partialHtml">The part of the body sent before the connection is dropped.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapAbortedHtml(this IEndpointRouteBuilder endpoints, string path, string partialHtml)
    {
        endpoints.MapGet(path, async (HttpContext context) =>
        {
            context.Response.ContentType = "text/html";
            context.Response.ContentLength = partialHtml.Length * 10L;
            await context.Response.WriteAsync(partialHtml, context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            context.Abort();
        });

        return endpoints;
    }

    /// <summary>
    /// Maps a GET route that sends the HTML headers and the first part of the body, then waits before sending the rest.
    /// The wait ends early when the client aborts the request.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="path">The route path.</param>
    /// <param name="partialHtml">The part of the body sent before the wait.</param>
    /// <param name="delay">How long to wait before sending the rest of the body.</param>
    /// <returns>The route builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapStalledHtml(this IEndpointRouteBuilder endpoints, string path, string partialHtml, TimeSpan delay)
    {
        endpoints.MapGet(path, async (HttpContext context) =>
        {
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(partialHtml, context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            await Task.Delay(delay, context.RequestAborted);
            await context.Response.WriteAsync("</body></html>", context.RequestAborted);
        });

        return endpoints;
    }
}
