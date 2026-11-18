# Implementation Plan

This document gives a fresh session full context without relying on conversation history. Read together with [`../CLAUDE.md`](../CLAUDE.md).

## Original Requirements

```text
Starting from a URL, the crawler visits every page it can reach on the same host. For each visited page it prints the URL and the links found there. It stays on one subdomain: a crawl of https://books.toscrape.com/ does not follow links to other hosts, such as toscrape.com or quotes.toscrape.com.
The crawl logic is implemented in this project, without a crawling framework. Libraries may be used for tasks such as HTML parsing.
The code is written as production code. The focus is on design: program structure, trade-offs, behaviour, concurrency and test coverage.
```

---

## Phase 1 — Requirements and Planning

**Status: in progress** (awaiting user confirmation of completion).

All items in this section were **confirmed** by the user unless marked as an assumption or open question.

### Functional Requirements

1. **Input.** Console host takes the start URL as `args[0]`. Validated with `Uri.TryCreate` and an http/https scheme check. Invalid input → usage message on stderr, exit code 1. Completed crawl → exit code 0, even if some pages failed.
2. **Scope (dedicated scope-filter class).**
   - Exact host match, **case-insensitive**. No `www` special-casing (`www.books.toscrape.com`, `toscrape.com`, `quotes.toscrape.com` are out of scope).
   - `http` and `https` on the same host are in scope.
   - A non-default port is a different site (out of scope).
3. **URL normalization (dedicated normalizer class).** Used for the visited check and for reported links.
   - Drop fragment.
   - Lowercase scheme and host; remove default port.
   - Treat `http` and `https` as the same page.
   - Keep trailing slash, query string as-is and path case. The visited check is case-insensitive **only** for scheme and host.
4. **Link extraction (dedicated link-extractor class).**
   - Only `<a href>` links. Extracted with `Regex`; values decoded with `WebUtility.HtmlDecode`; resolved to absolute URLs.
   - Non-http(s) schemes (`mailto:`, `tel:`, `javascript:`, `data:`, …) are skipped entirely.
   - `<base href>` is ignored.
5. **Fetching.**
   - Sequential, async (`HttpClient`), one page at a time.
   - Only `text/html` responses are parsed; other content types count as visited with an empty link list.
   - Redirects are auto-followed (default `HttpClient` behaviour); if the final URL is out of scope, the page is discarded.
   - Per-request timeout 10 s via `HttpClient.Timeout`. No retries.
6. **Errors (dedicated error-handler class).** A failed page (4xx/5xx, timeout, network error) never stops the crawl; it appears in results with an empty link list and is passed to the error handler, which **does nothing for now**.
7. **Completion (dedicated completion-check class).** Called at a fixed point — after each page is fully processed. Contains a simple hardcoded rule: stop after 100 pages. The crawl also ends when no unvisited URLs remain.
8. **Output.** The library returns a complete `List<CrawlResult>` after the crawl:
   ```csharp
   public sealed record CrawlResult(string Url, IReadOnlyList<string> Links);
   ```
   `Links` contains **all** links found on the page (internal and external — the requirements restrict what is *followed*, not what is *listed*), normalized, de-duplicated per page, in first-seen order. The console host prints the results.

### Non-Functional Requirements

- **Implement the simplest solution that satisfies the agreed requirements.** This is the overriding principle: no threads, no parallelism, no memory or performance optimizations, no speculative abstractions.
- No external dependencies in production code.
- Testable design: small single-purpose classes; interfaces only where tests need substitution.
- Known limitations are recorded as accepted trade-offs, not silently fixed.
- Tests with TUnit + NSubstitute; benchmarks with BenchmarkDotNet.

### Assumptions

- No `robots.txt` handling, no request delay, no custom `User-Agent`, no depth limit. (Proposed by Claude as an assumption after the limits discussion; not explicitly objected to.)

### Architectural Overview

Constraints:
- Library + thin console host in separate projects (`src/DungeonCrawler`, `src/DungeonCrawler.Console`). The library returns a complete `List<CrawlResult>` after the crawl; the console only validates input and prints.
- Strictly sequential crawl (one page at a time, async I/O awaited in sequence).
- Tests in `tests/DungeonCrawler.Tests`, benchmarks in `tests/DungeonCrawler.Benchmarks`.

```
DungeonCrawler.Console  ──►  DungeonCrawler (library)
  args/validation/print        Crawler                 – sequential loop over a queue + visited set
                               UrlNormalizer           – normalization rules (req. 3)
                               ScopeFilter             – same-host rule (req. 2)
                               LinkExtractor           – regex <a href> extraction (req. 4)
                               CompletionCheck         – stop condition (req. 7)
                               ErrorHandler            – no-op for now (req. 6)
                               CrawlResult             – result record (req. 8)
```

Crawl loop (conceptual): dequeue URL → skip if visited → fetch → if final URL out of scope, discard → if HTML, extract and normalize links → add `CrawlResult` → enqueue in-scope unvisited links → completion check.

Class names above are working names; final naming is agreed when implemented.

### Design Decisions and Rationale / Trade-offs

| Decision | Rationale | Accepted trade-off |
|---|---|---|
| Sequential crawl, no concurrency | Simplest solution | No concurrency; crawl is slow on large sites. Recorded deliberately. |
| Async I/O, awaited sequentially | Idiomatic `HttpClient`; cancellation/timeouts; threading analyzers | None significant |
| Regex link extraction, no HTML parser | No external dependencies | Fragile: unquoted attributes, `href` in comments/scripts, odd whitespace. Isolated in its own class so it can be replaced. |
| Return full `List<CrawlResult>` | Simplest API | No streaming output; all results held in memory |
| Conservative normalization | Avoid merging distinct pages | Occasional duplicate fetch (e.g. trailing-slash variants) |
| Hardcoded 100-page limit | Simplest safety net | Not configurable |
| Floating package versions (`*`) | User preference | Builds not reproducible; analyzer updates can change output without a commit |
| Warnings not treated as errors | User preference | Analyzer findings are advisory only |
| StyleCop documentation rules SA1600, SA1601, SA1602, SA1633 disabled in `.editorconfig` | No mandatory XML docs | Public API may be undocumented |
| `global.json` sets `"test": { "runner": "Microsoft.Testing.Platform" }` | TUnit requires Microsoft.Testing.Platform; enables plain `dotnet test` | None |
| `coverlet.collector` removed from `Directory.Build.Props`; `Microsoft.Testing.Extensions.CodeCoverage` added to the test project | coverlet is incompatible with TUnit (Microsoft.Testing.Platform); it was also applied to every project | None |

### Phase 1 Deliverables

- `CLAUDE.md`, `docs/IMPLEMENTATION_PLAN.md`.
- `global.json` (.NET 10 SDK pin).
- Solution structure: `src/DungeonCrawler` (library with an empty `Crawler` stub), `src/DungeonCrawler.Console` (stub host), `tests/DungeonCrawler.Tests` (single stub test that creates a `Crawler`), `tests/DungeonCrawler.Benchmarks` (stub benchmark that creates a `Crawler`).
- `.editorconfig`: StyleCop documentation rules disabled.
- `src/DungeonCrawler.Console`: stub console host (`Main` returns 0), references the library.
- `.editorconfig`: `using` placement outside namespace (IDE0065) raised to warning.
- No crawler functionality implemented.

### Progress

- [x] Requirements and design discovery
- [x] Tech stack agreed
- [x] Documentation written
- [x] Stub projects, test and benchmark created
- [ ] Build/test verified on the .NET 10 GA SDK (user to install)
- [ ] User declares Phase 1 complete

### Open Questions / Unresolved

1. **Next phase scope:** to be agreed at the start of the next session. Not planned in advance by design.
