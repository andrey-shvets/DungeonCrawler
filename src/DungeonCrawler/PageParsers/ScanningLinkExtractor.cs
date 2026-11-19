using System.Net;

namespace DungeonCrawler.PageParsers;

/// <summary>
/// Extracts the <c>href</c> values of <c>&lt;a&gt;</c> elements with a hand-written scanner.
/// Resolved links that do not depend on the page path (absolute and root-relative ones) are cached, so each is parsed once.
/// Not safe for concurrent use.
/// </summary>
public sealed class ScanningLinkExtractor : ILinkExtractor
{
    /// <summary>
    /// Gets the resolved absolute http(s) links by href; <see langword="null"/> for an href that is not a valid http(s) link.
    /// </summary>
    private Dictionary<string, Uri?> AbsoluteLinks { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the resolved root-relative and protocol-relative links by page origin (scheme, user info, host and port) and href.
    /// </summary>
    private Dictionary<string, Dictionary<string, Uri?>> RootRelativeLinksByOrigin { get; } = new(StringComparer.Ordinal);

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
    /// Removes all cached links.
    /// </summary>
    public void Clear()
    {
        AbsoluteLinks.Clear();
        RootRelativeLinksByOrigin.Clear();
    }

    private static Uri? Resolve(Uri pageUrl, string href) =>
        Uri.TryCreate(pageUrl, href, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps) ? url : null;

    private static Uri? GetOrResolve(Dictionary<string, Uri?> cache, Uri pageUrl, string href)
    {
        if (!cache.TryGetValue(href, out var url))
        {
            url = Resolve(pageUrl, href);
            cache.Add(href, url);
        }

        return url;
    }

    private static bool IsAbsoluteHttpHref(string href) =>
        href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Finds the next <c>href</c> value of an anchor: <c>&lt;a</c> followed by whitespace, an <c>href</c> attribute before the end of the tag,
    /// <c>=</c> with optional whitespace around it, and a value in double quotes, in single quotes, or up to the next whitespace or <c>&gt;</c>.
    /// Tag and attribute names are case-insensitive.
    /// </summary>
    /// <param name="html">The HTML to search.</param>
    /// <param name="start">The index to search from.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">The index after the match, where the next search starts.</param>
    /// <returns><see langword="true"/> when a value was found.</returns>
    private static bool TryFindNextHref(string html, int start, out int valueStart, out int valueLength, out int end)
    {
        var text = html.AsSpan();

        for (var index = start; index < text.Length; index++)
        {
            var offset = text[index..].IndexOf('<');

            if (offset < 0)
                break;

            index += offset;

            if (IsAnchorStart(text, index) && TryMatchAnchor(text, index, out valueStart, out valueLength, out end))
                return true;
        }

        valueStart = valueLength = end = 0;

        return false;
    }

    private static bool IsAnchorStart(ReadOnlySpan<char> text, int index) =>
        index + 2 < text.Length && (text[index + 1] | 0x20) == 'a' && char.IsWhiteSpace(text[index + 2]);

    /// <summary>
    /// Finds the <c>href</c> attribute of an anchor. Positions after a whitespace inside the tag, before its <c>&gt;</c>, are tried first, nearest first;
    /// the position right after <c>&lt;a</c> and its whitespace is tried last.
    /// </summary>
    /// <param name="text">The HTML.</param>
    /// <param name="anchorStart">The index of <c>&lt;</c>.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">The index after the match.</param>
    /// <returns><see langword="true"/> when the anchor has an <c>href</c> value.</returns>
    private static bool TryMatchAnchor(ReadOnlySpan<char> text, int anchorStart, out int valueStart, out int valueLength, out int end)
    {
        var attributesStart = anchorStart + 3;

        for (var position = attributesStart + 1; position <= text.Length; position++)
        {
            var previous = text[position - 1];

            if (previous == '>')
                break;

            if (char.IsWhiteSpace(previous) && TryMatchHrefAttribute(text, position, out valueStart, out valueLength, out end))
                return true;
        }

        return TryMatchHrefAttribute(text, attributesStart, out valueStart, out valueLength, out end);
    }

    /// <summary>
    /// Matches <c>href\s*=\s*</c> and a value at the given position. A quote without a closing quote starts an unquoted value.
    /// </summary>
    /// <param name="text">The HTML.</param>
    /// <param name="position">The index where <c>href</c> must start.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">The index after the match.</param>
    /// <returns><see langword="true"/> when the attribute matches.</returns>
    private static bool TryMatchHrefAttribute(ReadOnlySpan<char> text, int position, out int valueStart, out int valueLength, out int end)
    {
        valueStart = valueLength = end = 0;

        if (position + 4 > text.Length || !text.Slice(position, 4).Equals("href", StringComparison.OrdinalIgnoreCase))
            return false;

        var equalsSign = SkipWhiteSpace(text, position + 4);

        if (equalsSign >= text.Length || text[equalsSign] != '=')
            return false;

        var value = SkipWhiteSpace(text, equalsSign + 1);

        if (value >= text.Length || text[value] == '>')
            return false;

        var quote = text[value];

        if (quote is '"' or '\'')
        {
            var closingQuote = text[(value + 1)..].IndexOf(quote);

            if (closingQuote >= 0)
            {
                valueStart = value + 1;
                valueLength = closingQuote;
                end = valueStart + closingQuote + 1;

                return true;
            }
        }

        var length = 1;

        while (value + length < text.Length && !char.IsWhiteSpace(text[value + length]) && text[value + length] != '>')
            length++;

        valueStart = value;
        valueLength = length;
        end = value + length;

        return true;
    }

    private static int SkipWhiteSpace(ReadOnlySpan<char> text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;

        return index;
    }

    /// <summary>
    /// Lazily extracts the links, so that the argument checks in <see cref="Extract"/> run when it is called rather than on enumeration.
    /// </summary>
    /// <param name="html">The HTML to extract links from.</param>
    /// <param name="pageUrl">The absolute URL of the page, used to resolve relative links.</param>
    /// <returns>The absolute http(s) links.</returns>
    private IEnumerable<Uri> ExtractLinks(string html, Uri pageUrl)
    {
        Dictionary<string, Uri?>? rootRelativeLinks = null;
        var position = 0;

        while (TryFindNextHref(html, position, out var valueStart, out var valueLength, out var end))
        {
            position = end;
            var href = WebUtility.HtmlDecode(html.Substring(valueStart, valueLength)).Trim();
            Uri? url;

            if (IsAbsoluteHttpHref(href))
            {
                url = GetOrResolve(AbsoluteLinks, pageUrl, href);
            }
            else if (href.StartsWith('/'))
            {
                rootRelativeLinks ??= GetRootRelativeLinks(pageUrl);
                url = GetOrResolve(rootRelativeLinks, pageUrl, href);
            }
            else
            {
                url = Resolve(pageUrl, href);
            }

            if (url is not null)
                yield return url;
        }
    }

    private Dictionary<string, Uri?> GetRootRelativeLinks(Uri pageUrl)
    {
        var origin = pageUrl.GetLeftPart(UriPartial.Authority);

        if (!RootRelativeLinksByOrigin.TryGetValue(origin, out var links))
        {
            links = new Dictionary<string, Uri?>(StringComparer.Ordinal);
            RootRelativeLinksByOrigin.Add(origin, links);
        }

        return links;
    }
}
