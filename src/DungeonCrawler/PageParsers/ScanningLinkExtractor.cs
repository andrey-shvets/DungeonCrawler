using System.Buffers;
using System.Net;
using System.Text;

namespace DungeonCrawler.PageParsers;

/// <summary>
/// Extracts the <c>href</c> values of <c>&lt;a&gt;</c> elements with a hand-written scanner. <see cref="ExtractAsync"/> reads the content
/// as a stream into a pooled buffer, so a page is never held as a single string.
/// Resolved links that do not depend on the page path (absolute and root-relative ones) are cached, so each is parsed once.
/// Not safe for concurrent use.
/// </summary>
public sealed class ScanningLinkExtractor : ILinkExtractor
{
    private const int ReadBufferSize = 16 * 1024;

    private enum ScanResult
    {
        Found,
        NotFound,
        NeedsMoreText,
    }

    /// <summary>
    /// Gets the resolved absolute http(s) links by href; <see langword="null"/> for an href that is not a valid http(s) link.
    /// </summary>
    private Dictionary<string, Uri?> AbsoluteLinks { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the resolved root-relative and protocol-relative links by page origin (scheme, user info, host and port) and href.
    /// </summary>
    private Dictionary<string, Dictionary<string, Uri?>> RootRelativeLinksByOrigin { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public Task<IReadOnlyList<Uri>> ExtractAsync(HttpContent content, Uri pageUrl, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(pageUrl);

        if (!pageUrl.IsAbsoluteUri)
            throw new ArgumentException("URL must be absolute.", nameof(pageUrl));

        return ReadAndExtractLinksAsync(content, pageUrl, cancellationToken);
    }

    /// <summary>
    /// Removes all cached links.
    /// </summary>
    public void Clear()
    {
        AbsoluteLinks.Clear();
        RootRelativeLinksByOrigin.Clear();
    }

    private static Encoding GetEncoding(HttpContent content)
    {
        var charset = content.Headers.ContentType?.CharSet;

        if (string.IsNullOrEmpty(charset))
            return Encoding.UTF8;

        try
        {
            return Encoding.GetEncoding(charset.Trim('"'));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException($"The character set '{charset}' of the content is not supported.", exception);
        }
    }

    /// <summary>
    /// Returns a buffer with room for <paramref name="required"/> more characters after the first <paramref name="length"/> ones.
    /// </summary>
    /// <param name="buffer">The current buffer.</param>
    /// <param name="length">The number of characters in use.</param>
    /// <param name="required">The number of characters to make room for.</param>
    /// <returns>The current buffer, or a larger one with the characters in use copied; the current buffer is then returned to the pool.</returns>
    private static char[] EnsureCapacity(char[] buffer, int length, int required)
    {
        if (buffer.Length - length >= required)
            return buffer;

        var larger = ArrayPool<char>.Shared.Rent(Math.Max(buffer.Length * 2, length + required));
        buffer.AsSpan(0, length).CopyTo(larger);
        ArrayPool<char>.Shared.Return(buffer);

        return larger;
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
    /// <param name="text">The HTML to search.</param>
    /// <param name="start">The index to search from.</param>
    /// <param name="isComplete">Whether <paramref name="text"/> ends where the HTML ends; otherwise an anchor at its end may need more text.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">
    /// After <see cref="ScanResult.Found"/>, the index after the match; after <see cref="ScanResult.NeedsMoreText"/>, the index of the anchor that needs more text;
    /// after <see cref="ScanResult.NotFound"/>, the length of <paramref name="text"/>.
    /// </param>
    /// <returns>The scan result.</returns>
    private static ScanResult FindNextHref(ReadOnlySpan<char> text, int start, bool isComplete, out int valueStart, out int valueLength, out int end)
    {
        valueStart = valueLength = 0;

        for (var index = start; ; index++)
        {
            var offset = text[index..].IndexOf('<');

            if (offset < 0)
                break;

            index += offset;

            if (index + 2 >= text.Length)
            {
                if (isComplete)
                    break;

                end = index;

                return ScanResult.NeedsMoreText;
            }

            if ((text[index + 1] | 0x20) != 'a' || !char.IsWhiteSpace(text[index + 2]))
                continue;

            var result = MatchAnchor(text, index, isComplete, out valueStart, out valueLength, out end);

            if (result == ScanResult.NeedsMoreText)
                end = index;

            if (result != ScanResult.NotFound)
                return result;
        }

        end = text.Length;

        return ScanResult.NotFound;
    }

    /// <summary>
    /// Finds the <c>href</c> attribute of an anchor. Positions after a whitespace inside the tag, before its <c>&gt;</c>, are tried first, nearest first;
    /// the position right after <c>&lt;a</c> and its whitespace is tried last.
    /// </summary>
    /// <param name="text">The HTML.</param>
    /// <param name="anchorStart">The index of <c>&lt;</c>.</param>
    /// <param name="isComplete">Whether <paramref name="text"/> ends where the HTML ends.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">The index after the match.</param>
    /// <returns>The scan result.</returns>
    private static ScanResult MatchAnchor(ReadOnlySpan<char> text, int anchorStart, bool isComplete, out int valueStart, out int valueLength, out int end)
    {
        var attributesStart = anchorStart + 3;
        valueStart = valueLength = end = 0;

        // An attribute name and the start of its value always come before the tag's '>', so with the '>' in the text only a quoted value can need more.
        if (!isComplete && text[attributesStart..].IndexOf('>') < 0)
            return ScanResult.NeedsMoreText;

        for (var position = attributesStart + 1; position <= text.Length; position++)
        {
            var previous = text[position - 1];

            if (previous == '>')
                break;

            if (!char.IsWhiteSpace(previous))
                continue;

            var result = MatchHrefAttribute(text, position, isComplete, out valueStart, out valueLength, out end);

            if (result != ScanResult.NotFound)
                return result;
        }

        return MatchHrefAttribute(text, attributesStart, isComplete, out valueStart, out valueLength, out end);
    }

    /// <summary>
    /// Matches <c>href\s*=\s*</c> and a value at the given position. A quote without a closing quote starts an unquoted value.
    /// </summary>
    /// <param name="text">The HTML.</param>
    /// <param name="position">The index where <c>href</c> must start.</param>
    /// <param name="isComplete">Whether <paramref name="text"/> ends where the HTML ends.</param>
    /// <param name="valueStart">The index of the value.</param>
    /// <param name="valueLength">The length of the value.</param>
    /// <param name="end">The index after the match.</param>
    /// <returns>The scan result.</returns>
    private static ScanResult MatchHrefAttribute(ReadOnlySpan<char> text, int position, bool isComplete, out int valueStart, out int valueLength, out int end)
    {
        valueStart = valueLength = end = 0;

        if (position + 4 > text.Length || !text.Slice(position, 4).Equals("href", StringComparison.OrdinalIgnoreCase))
            return ScanResult.NotFound;

        var equalsSign = SkipWhiteSpace(text, position + 4);

        if (equalsSign >= text.Length || text[equalsSign] != '=')
            return ScanResult.NotFound;

        var value = SkipWhiteSpace(text, equalsSign + 1);

        if (value >= text.Length || text[value] == '>')
            return ScanResult.NotFound;

        var quote = text[value];

        if (quote is '"' or '\'')
        {
            var closingQuote = text[(value + 1)..].IndexOf(quote);

            if (closingQuote >= 0)
            {
                valueStart = value + 1;
                valueLength = closingQuote;
                end = valueStart + closingQuote + 1;

                return ScanResult.Found;
            }

            if (!isComplete)
                return ScanResult.NeedsMoreText;
        }

        var length = 1;

        while (value + length < text.Length && !char.IsWhiteSpace(text[value + length]) && text[value + length] != '>')
            length++;

        valueStart = value;
        valueLength = length;
        end = value + length;

        return ScanResult.Found;
    }

    private static int SkipWhiteSpace(ReadOnlySpan<char> text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;

        return index;
    }

    private async Task<IReadOnlyList<Uri>> ReadAndExtractLinksAsync(HttpContent content, Uri pageUrl, CancellationToken cancellationToken)
    {
        var encoding = GetEncoding(content);
        var decoder = encoding.GetDecoder();
        var rootRelativeLinks = GetRootRelativeLinks(pageUrl);
        var links = new List<Uri>();
        var bytes = ArrayPool<byte>.Shared.Rent(ReadBufferSize);
        var text = ArrayPool<char>.Shared.Rent(encoding.GetMaxCharCount(ReadBufferSize));
        var length = 0;

        try
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken);

            while (true)
            {
                var read = await stream.ReadAsync(bytes.AsMemory(), cancellationToken);
                var isComplete = read == 0;
                text = EnsureCapacity(text, length, encoding.GetMaxCharCount(read));
                length += decoder.GetChars(bytes.AsSpan(0, read), text.AsSpan(length), flush: isComplete);

                var consumed = ExtractLinks(text.AsSpan(0, length), isComplete, pageUrl, rootRelativeLinks, links);

                if (isComplete)
                    return links;

                text.AsSpan(consumed, length - consumed).CopyTo(text);
                length -= consumed;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes);
            ArrayPool<char>.Shared.Return(text);
        }
    }

    /// <summary>
    /// Extracts the links in a part of the HTML.
    /// </summary>
    /// <param name="text">The HTML read so far that has not been scanned yet.</param>
    /// <param name="isComplete">Whether <paramref name="text"/> ends where the HTML ends.</param>
    /// <param name="pageUrl">The absolute URL of the page.</param>
    /// <param name="rootRelativeLinks">The cache of root-relative links for the page's origin.</param>
    /// <param name="links">The list the links are added to.</param>
    /// <returns>The number of characters scanned; the rest is an anchor that needs more text.</returns>
    private int ExtractLinks(ReadOnlySpan<char> text, bool isComplete, Uri pageUrl, Dictionary<string, Uri?> rootRelativeLinks, List<Uri> links)
    {
        var position = 0;

        while (true)
        {
            var result = FindNextHref(text, position, isComplete, out var valueStart, out var valueLength, out var end);

            if (result != ScanResult.Found)
                return end;

            position = end;
            var url = ResolveHref(text.Slice(valueStart, valueLength).ToString(), pageUrl, rootRelativeLinks);

            if (url is not null)
                links.Add(url);
        }
    }

    private Uri? ResolveHref(string value, Uri pageUrl, Dictionary<string, Uri?> rootRelativeLinks)
    {
        var href = WebUtility.HtmlDecode(value).Trim();

        if (IsAbsoluteHttpHref(href))
            return GetOrResolve(AbsoluteLinks, pageUrl, href);

        if (href.StartsWith('/'))
            return GetOrResolve(rootRelativeLinks, pageUrl, href);

        return Resolve(pageUrl, href);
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
