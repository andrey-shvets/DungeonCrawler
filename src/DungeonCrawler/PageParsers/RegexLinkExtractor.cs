using System.Net;
using System.Text.RegularExpressions;

namespace DungeonCrawler.PageParsers;

public sealed partial class RegexLinkExtractor : ILinkExtractor
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<Uri>> ExtractAsync(HttpContent content, Uri pageUrl, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(pageUrl);

        if (!pageUrl.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(pageUrl));

        return ReadAndExtractLinksAsync(content, pageUrl, cancellationToken);
    }

    private static async Task<IReadOnlyList<Uri>> ReadAndExtractLinksAsync(HttpContent content, Uri pageUrl, CancellationToken cancellationToken)
    {
        var html = await content.ReadAsStringAsync(cancellationToken);
        var links = new List<Uri>();

        foreach (Match match in AnchorHrefRegex().Matches(html))
        {
            var href = WebUtility.HtmlDecode(match.Groups["href"].Value).Trim();

            if (Uri.TryCreate(pageUrl, href, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                links.Add(url);
        }

        return links;
    }

    [GeneratedRegex("""<a\s(?:[^>]*?\s)?href\s*=\s*(?:"(?<href>[^"]*)"|'(?<href>[^']*)'|(?<href>[^\s>]+))""", RegexOptions.IgnoreCase)]
    private static partial Regex AnchorHrefRegex();
}
