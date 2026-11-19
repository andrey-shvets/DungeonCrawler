using System.Net;
using System.Text.RegularExpressions;

namespace DungeonCrawler.PageParsers;

public sealed partial class RegexLinkExtractor : ILinkExtractor
{
    /// <inheritdoc/>
    public IEnumerable<Uri> Extract(string html, Uri pageUrl)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(pageUrl);

        if (!pageUrl.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(pageUrl));

        return ExtractLinks(html, pageUrl);
    }

    /// <summary>
    /// Lazily extracts the links, so that the argument checks in <see cref="Extract"/> run when it is called rather than on enumeration.
    /// </summary>
    /// <param name="html">The HTML to extract links from.</param>
    /// <param name="pageUrl">The absolute URL of the page, used to resolve relative links.</param>
    /// <returns>The absolute http(s) links.</returns>
    private static IEnumerable<Uri> ExtractLinks(string html, Uri pageUrl)
    {
        foreach (Match match in AnchorHrefRegex().Matches(html))
        {
            var href = WebUtility.HtmlDecode(match.Groups["href"].Value).Trim();

            if (Uri.TryCreate(pageUrl, href, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                yield return url;
        }
    }

    [GeneratedRegex("""<a\s(?:[^>]*?\s)?href\s*=\s*(?:"(?<href>[^"]*)"|'(?<href>[^']*)'|(?<href>[^\s>]+))""", RegexOptions.IgnoreCase)]
    private static partial Regex AnchorHrefRegex();
}
