# DungeonCrawler
New achievement!

## Requirements

The crawler meets these requirements:

1. Given a starting URL, the crawler visits each URL it finds on the same domain.
2. It prints each URL visited and a list of the links found on that page.
3. The crawl is limited to one subdomain: a crawl of `https://books.toscrape.com/` visits all pages on that host, but does not follow links to other hosts, such as `toscrape.com` or `quotes.toscrape.com`.
4. The crawl logic is implemented in this project, without a crawling framework. Libraries for things like HTML parsing are allowed.
5. The code is written as production code, with a focus on design: program structure, trade-offs, behaviour, concurrency and test coverage.

## Trade-offs

Behaviour chosen deliberately, with its cost:

- **Scope.** A link is followed only when its host and port are on the whitelist and not on the blacklist. The console host whitelists the start URL's host and port; `--allow <host[:port]>` adds hosts to the whitelist and `--block <host[:port]>` adds them to the blacklist. An entry without a port matches the default port of the URL's scheme; the host comparison is case-insensitive, and `www.` makes a different host. The scheme does not matter. With `https://books.toscrape.com/` as the start URL, `http://books.toscrape.com/a` and `https://books.toscrape.com:443/a` are followed (443 is the default https port); `https://books.toscrape.com:8443/a` and `https://www.books.toscrape.com/a` are not.
- **Host filtering only.** URLs are allowed or blocked by host and port. More elaborate rules (for example regular expressions over the whole URL) are possible as further filters, but are not implemented.
- **No host limit without a whitelist.** With no allowed hosts configured, the crawl follows links to any host. Chosen so that a crawl does not need a host list every time; a production version should ask the user to confirm a crawl without host limits.
- **http and https are different URLs.** A page reachable through both schemes is fetched and listed once per scheme. Chosen for simplicity.
- **Conservative URL normalization.** The fragment is dropped, the scheme and host are lowercased, the default port is removed and percent-encoding hex digits are uppercased. The path case, a trailing slash and the query are kept, so variants such as `/a` and `/a/` are fetched as different pages.
- **Links.** Only `<a href>` links are extracted; links with schemes other than http(s) (`mailto:`, `tel:`, `javascript:`, …) are skipped; `<base href>` is ignored. The listed links of a page include external links; they are normalized, in no defined order.
- **No HTML parser.** Links are found with a regular expression or a hand-written scanner, not a full HTML parser. Known limitations: an anchor inside an HTML comment is extracted, and a `>` inside an earlier quoted attribute value hides the link.
- **Redirects.** Followed automatically. The final URL is reported; a page whose final URL is out of scope, or already queued or crawled, is discarded.
- **Non-HTML responses.** Listed without links; their bodies are not read.
- **Errors.** A page that fails to load (network error, timeout, 4xx/5xx status, unreadable content such as an unsupported charset) is listed without links and reported in the progress log on stderr; the crawl continues. Any other exception stops the crawl, so bugs are not hidden.
- **Timeout and retries.** 10 s per request, including reading the body; no retries.
- **Time limit.** The console crawl completes after 5 minutes; there is no page limit. The limit is checked after each page, and URLs already queued when it is reached are still crawled.
- **Output.** Results are kept in memory and printed to stdout when the crawl ends. While crawling, a progress log goes to stderr: the start URL, the whitelist, the blacklist and the time limit, one line per fetched page, and a final line with the reason the crawl finished.
- **Politeness.** The `robots.txt` filter is a placeholder: it does not fetch `robots.txt` and allows every URL. No request delay, no depth limit.

