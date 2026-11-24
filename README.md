# DungeonCrawler

A concurrent web crawler written in C# (.NET 10). Given a start URL, it crawls every reachable page on the allowed hosts, prints a progress log while it runs and writes each crawled URL with the links found on it to a file.

## Requirements

The crawler meets these requirements:

1. Given a starting URL, the crawler visits each URL it finds on the same domain.
2. It prints each URL visited and a list of the links found on that page.
3. The crawl is limited to one subdomain: a crawl of `https://books.toscrape.com/` visits all pages on that host, but does not follow links to other hosts, such as `toscrape.com` or `quotes.toscrape.com`.
4. The crawl logic is implemented in this project, without a crawling framework. Libraries for things like HTML parsing are allowed.
5. The code is written as production code, with a focus on design: program structure, trade-offs, behaviour, concurrency and test coverage.

## Usage

Prerequisites: the .NET 10 SDK, version 10.0.100 or a later feature band (pinned in `global.json`). No other tools are needed; NuGet packages are restored by the build.

```powershell
dotnet build
```

Publish the console host once, then run the executable:

```powershell
dotnet publish src/DungeonCrawler.Console -c Release -o publish
.\publish\DungeonCrawler.Console.exe <start-url> [--allow <host[:port]>]... [--block <host[:port]>]...
```

Example:

```powershell
.\publish\DungeonCrawler.Console.exe https://books.toscrape.com/ --block quotes.toscrape.com
```

The executable needs the .NET 10 runtime, which the SDK includes. Without publishing, `dotnet run --project src/DungeonCrawler.Console -- <arguments>` runs the same program.

- `<start-url>`: an absolute http or https URL. Its host and port are always on the whitelist.
- `--allow <host[:port]>`: adds a host to the whitelist. Can be repeated.
- `--block <host[:port]>`: adds a host to the blacklist. Can be repeated.

A host entry may include a scheme and a trailing `/` (`https://example.com/`); they are ignored. An entry without a port matches the default port of the URL's scheme, so `example.com` matches `http://example.com/a` and `https://example.com/a`, but not `https://example.com:8443/a`. The host comparison is case-insensitive, and `www.example.com` is a different host from `example.com`.

The crawl stops after **10 minutes**, or earlier when every reachable page has been crawled. There is no page limit.

Output:

- **stderr, while crawling:** the start URL, the whitelist, the blacklist and the time limit; then one line per fetched page with the elapsed time, the number of crawled and pending pages, the URL and its link count or error; then a final line with the reason the crawl finished.
- **File:** `crawl-results-<yyyyMMdd-HHmmss>.txt` in the current directory, with every crawled URL followed by the links found on it.
- **stdout:** one line with the number of pages and links and the path of the file.

Exit code: 0 after a crawl, 1 for invalid arguments.

## Tests

```powershell
dotnet test
```

The tests use TUnit, NSubstitute and Bogus. Unit tests cover each component; the crawler tests run against a local Kestrel server (`DungeonCrawler.TestCore`), including a generated test site with 501 HTML pages, files, redirects and broken links. Two link extractor tests are skipped on purpose. They document the known limitations of extracting links without an HTML parser: an anchor inside an HTML comment, and a `>` inside an earlier quoted attribute value (see Trade-offs).

Code coverage:

```powershell
dotnet test --project tests/DungeonCrawler.Tests --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml
```

## Mutation tests

Stryker.NET is installed as a local tool; the settings are in `tests/DungeonCrawler.Tests/stryker-config.json`.

```powershell
dotnet tool restore
cd tests/DungeonCrawler.Tests
dotnet stryker
```

The HTML report is written to `tests/DungeonCrawler.Tests/StrykerOutput/`.

## Benchmarks

The benchmarks use BenchmarkDotNet and must run in Release:

```powershell
dotnet run -c Release --project tests/DungeonCrawler.Benchmarks -- --filter "*TestSiteCrawlBenchmarks*"
```

`TestSiteCrawlBenchmarks` crawls the generated test site (521 results) from a local server with four component setups. Results are written to `BenchmarkDotNet.Artifacts/`.

Results of one run on a laptop, crawling the test site served by a local server on the same machine. There is no network latency, so the numbers show the CPU and memory cost of the crawler, not the speed of a crawl over the internet.

| Setup | Mean | StdDev | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|---:|
| Default components (`UrlNormalizer`, `RegexLinkExtractor`) | 41.24 ms | 2.82 ms | 1.00 | 108.30 MB | 1.00 |
| `CachingUrlNormalizer` | 37.22 ms | 3.25 ms | 0.91 | 95.70 MB | 0.88 |
| `ScanningLinkExtractor` | 21.66 ms | 2.33 ms | 0.53 | 27.94 MB | 0.26 |
| `CachingUrlNormalizer` and `ScanningLinkExtractor` | 19.12 ms | 0.57 ms | 0.47 | 14.13 MB | 0.13 |

## Project structure

```
DungeonCrawler.slnx
global.json                       SDK pin
Directory.Build.Props             shared build settings and analyzers
.editorconfig                     code style
src/
  DungeonCrawler/                 the crawler library
    Crawler.cs                    the parallel crawl loop
    Filters/                      URL filters: scheme, allowed and blocked hosts, robots.txt, visited URLs, composite
    Models/                       crawler configuration, crawl context, crawl results, fetched pages, errors
    Normalizers/                  URL normalization (plain and caching)
    PageParsers/                  link extraction (regular expression and hand-written scanner)
    ProgressHandlers/             progress notifications (console)
    StopConditions/               completion checks (custom condition, composite)
    Utils/                        builders for the crawler, the filters and the completion checks; the default crawler
  DungeonCrawler.Console/         command-line host
tests/
  DungeonCrawler.Tests/           unit and integration tests
  DungeonCrawler.TestCore/        local test web server and the generated test site
  DungeonCrawler.Benchmarks/      BenchmarkDotNet benchmarks
docs/                             implementation plan and decision log
```

## Design decisions

- **Components behind interfaces.** `Crawler` depends on five interfaces: `IUrlFilter`, `IUrlNormalizer`, `ILinkExtractor`, `ICompletionCheck` and `IProgressHandler`. `CrawlerBuilder` assembles a crawler from them; `CrawlerBuilder.BuildDefault()` gives the configuration the console host uses. Every component can be replaced or tested on its own.
- **Concurrency.** URLs to crawl go into an unbounded `Channel<string>`, which `Parallel.ForEachAsync` reads with up to `MaxDegreeOfParallelism` pages in progress. `CrawlerConfiguration` holds the crawler settings: `MaxDegreeOfParallelism` (default `Environment.ProcessorCount`), `RequestTimeout` and `UserAgent`. A counter of pending URLs (queued or being processed) ends the crawl when it reaches zero. The shared components are thread-safe.
- **Per-crawl state in the context.** `CrawlContext` holds the crawled pages, the errors, the visited URLs, the elapsed time and the state components keep per crawl (`GetOrAddState<T>`). No crawl state is stored in the crawler or its components (the caches of the optimized normalizer and extractor hold results that are the same for every crawl), so one crawler can run several crawls at once.
- **Filters.** A composite filter allows a URL only when every filter allows it. The visited-URL filter always runs last and is mandatory: the crawler refuses a filter without it, because without it a site with cyclic links is crawled endlessly. Each URL is filtered once: the start URL, each extracted link, and the final URL after a redirect. Once the `robots.txt` filter is implemented, it should run after the visited-URL filter, so a link already seen is not matched against the rules again.
- **Completion checks.** A composite check completes the crawl when any check is met (page limit, time limit, custom condition, etc); the reason is reported to the progress handler.
- **Error handling.** A page that fails to load (network error, timeout, 4xx/5xx status, unreadable content) is listed without links and reported; the crawl continues. Any other exception stops the crawl, so bugs are not hidden.
- **Two implementations of the hot paths.** `UrlNormalizer` and `RegexLinkExtractor` are simple; `CachingUrlNormalizer` and `ScanningLinkExtractor` are optimized (caching, streaming without holding a page as one string). Both pass the same rule tests; the benchmarks compare them.

## Trade-offs

Behaviour chosen deliberately, with its cost:

- **Soft limits.** Completion checks run after each page. Pages already being fetched when a limit is reached are still finished, so a crawl can go slightly over a page or time limit.
- **No host limit without a whitelist.** With no allowed hosts configured, the crawl follows links to any host. Chosen so that a crawl does not need a host list every time; a production version should ask the user to confirm a crawl without host limits.
- **Host filtering only.** URLs are allowed or blocked by host and port. More elaborate rules (for example regular expressions over the whole URL) are possible as further filters, but are not implemented.
- **http and https are different URLs.** A page reachable through both schemes is fetched and listed once per scheme. Chosen for simplicity.
- **Conservative URL normalization.** The fragment is dropped, the scheme and host are lowercased, the default port is removed and percent-encoding hex digits are uppercased. The path case, a trailing slash and the query are kept, so variants such as `/a` and `/a/` are fetched as different pages.
- **No HTML parser.** Only `<a href>` links are extracted, with a regular expression or a hand-written scanner. Known limitations: an anchor inside an HTML comment is extracted, a `>` inside an earlier quoted attribute value hides the link, and `<base href>` is ignored.
- **No retries.** Each request has a timeout (`RequestTimeout`, 10 seconds by default), including reading the body; a failed request is not retried.
- **Results in memory.** Results are kept in memory: memory grows with the site.
- **Politeness.** The `robots.txt` filter is a placeholder: it does not fetch `robots.txt` and allows every URL. There is no request delay and no depth limit.
- **Redirects followed by `HttpClient`.** Only the final URL of a redirect is filtered, so requests to the URLs in between, including blocked hosts, are still sent. Filtering each step would need the crawler to follow redirects itself.
