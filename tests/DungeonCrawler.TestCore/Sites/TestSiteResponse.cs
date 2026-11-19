namespace DungeonCrawler.TestCore.Sites;

/// <summary>
/// A response of the generated test site: content or a redirect.
/// </summary>
/// <param name="ContentType">The <c>Content-Type</c> header value; <see langword="null"/> for a redirect.</param>
/// <param name="Body">The response body; empty for a redirect.</param>
/// <param name="RedirectLocation">The redirect target, or <see langword="null"/> when the response is content.</param>
public sealed record TestSiteResponse(string? ContentType, byte[] Body, string? RedirectLocation);
