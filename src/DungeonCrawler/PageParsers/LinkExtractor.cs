using System.Net;
using System.Text.RegularExpressions;

namespace DungeonCrawler.PageParsers;

public sealed partial class LinkExtractor : ILinkExtractor
{
    public IEnumerable<Uri> Extract(string html, Uri pageUrl)
    {
        foreach (Match match in AnchorHrefRegex().Matches(html))
        {
            var href = WebUtility.HtmlDecode(match.Groups["href"].Value).Trim();

            if (Uri.TryCreate(pageUrl, href, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                yield return url;
        }
    }

    [GeneratedRegex("""<a\s[^>]*?href\s*=\s*(?:"(?<href>[^"]*)"|'(?<href>[^']*)'|(?<href>[^\s>]+))""", RegexOptions.IgnoreCase)]
    private static partial Regex AnchorHrefRegex();
}
