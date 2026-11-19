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

**Status: complete**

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
- Testable design: small single-purpose classes.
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
- [x] Build/test verified on the .NET 10 GA SDK 
- [x] User declares Phase 1 complete

### Open Questions / Unresolved

1. **Next phase scope:** to be agreed at the start of the next session. Not planned in advance by design.

---

## Phase 2 — Simple Solution Implementation

**Status: complete.**

### Scope (confirmed)

**Step 1 — Implementation** (then pause for user review):
- Library: `Crawler`, `UrlNormalizer`, `ScopeFilter`, `LinkExtractor`, `CompletionCheck`, `ErrorHandler` (no-op), `CrawlResult` — per Phase 1 requirements.
- `Crawler` receives an `HttpClient` from outside (so tests can control the timeout and target a local server).
- Console host: argument validation, printing results, exit codes.
- Manual smoke run against a public website.

**Step 2 — Tests:**
- New project `tests/DungeonCrawler.TestCore`: shared test code (local Kestrel server via `Microsoft.AspNetCore.App` framework reference), referenced by tests and benchmarks.
- Trial of a local Kestrel server on `127.0.0.1:0` serving test pages per path; user decides afterwards whether to keep this approach.
- The tests in this phase are **temporary**; they will be replaced in future phases.

**Step 3 — Benchmark** (after the Kestrel decision): crawl of a single empty page (no links) served by local Kestrel.

Out of scope: concurrency, new features.

### Decisions

| Decision | Rationale |
|---|---|
| Testing without real websites via a local Kestrel server (accepted after trial) | Exercises real HTTP behaviour (status codes, content type, redirects) without extra production abstractions. Alternatives considered: `IPageRetriever` interface + NSubstitute; fake `HttpMessageHandler`; `HttpListener` (rejected: on Windows uses http.sys, may need admin rights). |
| Shared test project named `DungeonCrawler.TestCore` | `.Testing` too easily confused with `.Tests` |
| External dependencies are minimized to limit complexity, not forbidden | Clarified by user |
| No class fields where avoidable; use private get-only auto-properties | User coding convention (added to `CLAUDE.md` with user authorization) |
| `Crawler` takes its collaborators via constructor (concrete classes, no interfaces); `ScopeFilter` is created per crawl from the start URL | Simplest wiring; the console host composes the objects |
| Library folder layout (namespaces match folders): `Crawler.cs` at the root; `Models/` (CrawlResult), `Filters/` (ScopeFilter), `Normalizers/` (UrlNormalizer), `PageParsers/` (LinkExtractor), `StopConditions/` (CompletionCheck), `ErrorHandlers/` (ErrorHandler) | Each folder will hold future implementations of that component. No interfaces and no renames yet (user decision). Overrides the "flat folder structure" convention in `CLAUDE.md` (`CLAUDE.md` updated with user authorization). |
| Comments describing a type or member: only where needed, as XML doc comments that always include `<summary>` (plus `<param>`/`<returns>`). Other comments inside code are allowed where needed. | User coding convention (added to `CLAUDE.md` with user authorization) |
| The 10 s timeout is set by the caller on the `HttpClient` (console host), not inside `Crawler` | Tests can use their own timeout |

### Progress

- [x] Step 1 — implementation. Build clean except IDE0060 on the no-op `ErrorHandler` (expected for a stub). Smoke run against a public website: 100 pages (stopped by the page limit), ~15 s, no out-of-scope URLs visited, exit code 0. Invalid arguments print usage and exit with 1.
- [x] Step 1 — user review
- [x] Step 2 — `tests/DungeonCrawler.TestCore`: `TestWebServer` (Kestrel on `127.0.0.1:0`, one server per test) and route helpers on `IEndpointRouteBuilder` in `EndpointRouteBuilderExtensions` (`MapContent`, `MapHtml`, `MapStatusCode`, `MapRedirect`, `MapDelayedHtml`).
- [x] Step 2 — temporary tests in `tests/DungeonCrawler.Tests` (55, passing). They will be replaced in future phases; their naming is not final. NSubstitute is not used yet.
- [x] Step 2 — Kestrel decision: user accepted the local Kestrel server approach.
- [x] Step 3 — benchmark: `CrawlerBenchmarks.CrawlEmptyPageAsync` crawls a single empty page on a local Kestrel server (started in `[GlobalSetup]`). Short-job run: ~48 µs mean, ~3.8 KB allocated.
- [x] User declares Phase 2 complete


---

## Phase 3 — Testing and Refactoring

**Status: complete.**

### Scope (confirmed)

- No changes to `DungeonCrawler` functionality, except fixes for bugs found during testing.
- Comprehensive tests for the existing classes, one class at a time: Claude proposes test cases, they are discussed, and only approved cases are implemented.
- A fluent builder (working name `CrawlerBuilder`) that creates a `Crawler` with configurable collaborators (dependency injection without a container).

### Workflow (confirmed)

Order: the builder first, then tests class by class.

For each class:
1. Identify the class to handle.
2. Optionally make small non-functional changes to it.
3. Claude proposes test cases; they are discussed.
4. Claude proposes test names; the user gives feedback until the names are agreed.
5. Claude implements the tests.
6. The user fixes the tests or gives specific feedback.
7. Build with code-style enforcement, run all tests, update progress in this section.
8. Move to the next class.

Small refactorings of production code may be done during test implementation when needed.

Bugs exposed by tests are fixed immediately, within the cycle of the class being tested.

The Phase 2 tests are renamed to `<ClassName>DELETETests` (files and classes). They are a reference for the user only: new tests are not based on them, and they are ignored when designing test cases.

### Test Naming

Roy Osherove's convention: `UnitOfWork_StateUnderTest_ExpectedBehavior`. All three parts must be descriptive. Generic outcome names such as `SomeMethod_WithInput_IsSuccessful` or `_IsCorrect` are prohibited.

### Test Data

Tests do not use real hosts. They use generic reserved hosts (e.g. `carlme.example.com`, `example.org`; RFC 2606).

### Test Style

- Objects are not created inside method arguments; each is assigned to a variable first (arrange, blank line, act, blank line, assert).
- Values a test depends on (e.g. the start URL) are visible in the test itself, not hidden behind defaults such as `CrawlContextBuilder.BuildDefault()`. Defaults are used only where the value does not affect the outcome.

### Decisions

| Decision | Rationale |
|---|---|
| `.editorconfig`: `csharp_style_namespace_declarations = file_scoped:warning` (was `block_scoped:silent`) | Matches the file-scoped namespace convention in `CLAUDE.md` |
| "Sealed by default" applies to `DungeonCrawler` production classes, not to test or benchmark classes | User clarification |
| Interfaces `IUrlNormalizer`, `ILinkExtractor`, `ICompletionCheck`, `IErrorHandler`, `IUrlFilter`, each next to its implementation; `Crawler` depends on the interfaces | Enables the builder and substitution in tests |
| Builder `CrawlerBuilder` in `Utils/` (namespace `DungeonCrawler.Utils`): private constructor, static entry method `Configure()`, fluent `With…` methods returning the builder, `Build()` | Single builder in the project; `Utils` is a deliberate catch-all; `Configure()` does not read as creating a working crawler |
| `Build()` throws `InvalidOperationException` naming the missing component | Missing configuration is invalid object state |
| `CrawlContext` holds the start URL. `Crawler` creates a new context at the start of every `CrawlAsync` and passes it to the filter on each call: `IUrlFilter.IsAllowed(Uri url, CrawlContext context)`. `ScopeFilter` implements `IUrlFilter` | The start URL is given once (to `CrawlAsync`); a crawler stays reusable for any start URL; `IsAllowed` fits both uses (extracted links and the final URL after a redirect) |
| `Crawler` no longer receives an `HttpClient`; it creates its own with the request timeout and implements `IDisposable` to dispose it. Supersedes the Phase 2 decisions on passing `HttpClient` in and setting the timeout in the caller | Tests do not need an injected client (the local Kestrel server is reachable with any client); no ownership ambiguity |
| The request timeout is a named value defined in one place; no magic numbers | User decision |
| Request timeout changed from 10 s to 5 s; a timeout test is written against the 5 s value | User decision: keeps the timeout test reasonably short |
| `Crawler` constructor is `internal`; the builder is the only way to create a `Crawler` | User decision |
| All tracked text files use CRLF line endings; C# files are UTF-8 with BOM | Matches `.editorconfig` (`end_of_line = crlf`, `charset = utf-8-bom`); files had mixed LF/CRLF |
| `UrlNormalizer` accepts only absolute URLs: `ArgumentNullException` for null, `ArgumentException` for a relative URI | Relative links are resolved by `LinkExtractor`, the only component that knows the page URL |
| Bug fix: `UrlNormalizer` uppercases the hex digits of percent-encodings (RFC 3986 §6.2.2.1) | `/a%2fb` and `/a%2Fb` are the same URL but produced different visited keys |
| `ScopeFilter` receives the raw (not normalized) link `Uri` | Current behaviour, kept by user decision |
| `ScopeFilter` guards: `ArgumentNullException` for null URL or context, `ArgumentException` for a relative URL | Same contract as `UrlNormalizer` |
| Bug fix: `ScopeFilter` treats a URL on its scheme's default port and a URL on a non-default port as different sites (`http://host:443` vs `https://host`, `https://host:80` vs `http://host`) | Previously allowed because the port numbers matched; requirement 2: a non-default port is a different site |
| `RegexLinkExtractor` guards: `ArgumentNullException` for null HTML or page URL, `ArgumentException` for a relative page URL; thrown when `Extract` is called, not on enumeration | Same contract as `UrlNormalizer`; the iterator is in a private method so the checks run eagerly |
| Bug fix: `RegexLinkExtractor` matches `href` only as a whole attribute name | `<a data-href="/x" href="/a">` returned `/x`; the regex now requires whitespace before `href` |
| `RegexLinkExtractor` ignores `<base href>`; relative links resolve against the page URL | Phase 1 decision, pinned by a test |
| Known regex limitations kept as skipped tests: anchors inside HTML comments are extracted; a `>` inside an earlier quoted attribute value hides the link | User decision |
| Link order is not tested in `RegexLinkExtractorTests` | Requirement 8 (first-seen order) is produced by `Crawler`; covered in the `Crawler` tests |
| `CrawlContext` references the crawled pages (`IReadOnlyList<CrawlResult> CrawledPages`); `Crawler` adds each page to the list the context references | User decision; components see the crawl state, not derived values |
| `ICompletionCheck.IsComplete(CrawlContext context)` replaces `IsComplete(int visitedPageCount)` | User decision |
| `CompletionCheck` renamed to `MaxPagesCompletionCheck`; the maximum is a constructor parameter (`ArgumentOutOfRangeException` when zero or negative), defaults to `DefaultMaxPages` = 1000, exposed as `MaxPages` | User decision; the Phase 1 100-page limit was not a rule. `BuildDefault()` uses the default, so the console host now stops after 1000 pages |
| Test helper `CrawlContextBuilder`: `WithCrawledPages` and `WithRandomCrawledPages(count[, host])` add to the crawled pages (no override); `Build()` uses an empty list when none were added | User decision |
| Random test data: Bogus (`Internet.UrlWithPath` with the given host, so generated URLs stay on reserved hosts) | User decision |
| Bug fix: `CrawlResult.Url` is the final (post-redirect) URL; a page whose final URL was already visited is discarded | User decision (option a); previously the requested URL was reported and a redirect to a visited page reported that page twice. Requirement 8: each visited URL appears once |
| `Crawler` guards: `ArgumentNullException` for a null start URL, `ArgumentException` for a relative one | Same contract as the other components; previously the calls failed only inside `UrlNormalizer` |
| `CrawlerTests` use a local `TestWebServer` (`127.0.0.1`), a second server on another port as the external site, the real filter, normalizer, extractor and completion check, and an NSubstitute `IErrorHandler` | Substituting URL components would test `Crawler` against hand-written URL behaviour |
| `CrawlerTests` do not check the order of crawled pages; the per-page link order (requirement 8, first-seen order) is still checked | User decision; tests do not depend on the order in which pages are crawled. Link order within a page comes from one pass over that page's HTML |
| `TestWebServer.RequestedPaths` logs every received request (path and query) | Tests check which pages were requested, not only which were returned |
| `Crawler.RequestTimeout` is public | User decision; tests derive delays from it |
| `ErrorHandler` (no-op) replaced by `ConsoleErrorHandler`: writes `{url}: {exception type}: {message}` as one line to a `TextWriter` (parameterless constructor: `Console.Error`); used by `BuildDefault()` | User decision; extends the Phase 3 scope and supersedes Phase 1 requirement 6 "does nothing for now". stderr keeps the results on stdout clean |
| `ConsoleErrorHandler` wraps its writer with `TextWriter.Synchronized` | Concurrent `Handle` calls must not interleave lines |
| `ConsoleErrorHandler` guards: `ArgumentNullException` for null URL or exception, `ArgumentException` for a relative URL | Same contract as the other components |
| Tests collect errors with an NSubstitute `IErrorHandler`; no collecting handler (list, event or channel) in production code | User decision |
| An empty query (`/a?`) is kept, not removed | RFC 3986 §6.2.3 / RFC 9110 §4.2.3 do not license removing an empty query; `/a?` and `/a` are different request targets |
| `With…` methods throw `ArgumentNullException` on null; repeated calls: last value wins | |
| `BuildDefault()` returns a ready `Crawler` with the standard components; it lives in a separate extensions class | User decision |
| External dependencies in production code are a preference, not a rule. Supersedes the Phase 1 non-functional requirement "No external dependencies in production code"; the "Production dependencies" row was removed from the `CLAUDE.md` tech stack | User clarification; consistent with the Phase 2 decision "minimized, not forbidden" |

### Progress

- [x] Scope agreed
- [x] `.editorconfig` namespace style fixed
- [x] Workflow agreed
- [x] Phase 2 tests renamed to `<ClassName>DELETETests`
- [x] Builder: interfaces extracted, `CrawlContext` added, `ScopeFilter` made stateless, `Crawler` owns its `HttpClient` (5 s timeout exposed as `Crawler.RequestTimeout`), `CrawlerBuilder` + `CrawlerBuilderExtensions.BuildDefault()`; console host, benchmark and `DELETETests` switched to the builder. Build clean (0 warnings), 55 tests pass, smoke run: 100 pages, none out of scope, exit code 0
- [x] `UrlNormalizer`: guards added; 30 tests (84 cases with parameters) in `UrlNormalizerTests`; hex-case bug found and fixed. Reviewed by user
- [x] Test helper `CrawlContextBuilder` (`tests/DungeonCrawler.Tests/Utils/`): `Configure()`, `WithStartUrl`, `Build()`, static `BuildDefault()` with `DefaultStartUrl` = `https://carlme.example.com/`
- [x] `ScopeFilter`: 15 tests (18 cases) in `ScopeFilterTests`; guards added (null URL/context, relative URL); port bug found and fixed. Reviewed by user
- [x] `RegexLinkExtractor` (renamed from `LinkExtractor` by the user): 24 tests (41 cases) in `RegexLinkExtractorTests`, 2 of them skipped as known limitations; eager guards added (null HTML/page URL, relative page URL); `data-href` bug found and fixed
- [x] `MaxPagesCompletionCheck` (renamed from `CompletionCheck`)
  - [x] Refactoring: `CrawlContext.CrawledPages`, `IsComplete(CrawlContext)`, configurable maximum (default 1000), `results` renamed to `crawledPages`, `CrawlContextBuilder` crawled pages with Bogus
  - [x] Tests: 8 tests (17 cases) in `MaxPagesCompletionCheckTests`; no bugs found
- [x] Package versions pinned in all `.csproj` files; `CLAUDE.md` tech stack corrected (`Version="*"` only in `Directory.Build.Props`)
- [x] `CrawlResult.Url` after redirects: decided and fixed in the `Crawler` cycle (final URL reported; redirect to an already visited page discarded)
- [x] `Crawler`: 28 tests (33 cases) in `CrawlerTests`, including a response without `Content-Type` (added after the coverage run); `TestWebServer.RequestedPaths` and `MapContentWithoutContentType` added; guards added (null/relative start URL); redirect bugs found and fixed. Reviewed by user
- [x] Coverage (builder excluded, not under test): line 97.7%, branch 95.3%. Uncovered: `ConsoleErrorHandler` parameterless constructor (`Console.Error`), the `RequestMessage` null fallback in `Crawler.FetchPageAsync` (not reachable with `HttpClient`), one branch of the exception filter. Accepted by the user
- [x] `ConsoleErrorHandler` (replaces the no-op `ErrorHandler`)
  - [x] Implementation; `BuildDefault()` switched to it
  - [x] Tests: 8 tests (9 cases) in `ConsoleErrorHandlerTests`; guards added (null URL/exception, relative URL)
- [x] All `DELETETests` deleted by the user
- [x] Phase 3 declared complete by the user

### Working Notes

- Files: CRLF line endings everywhere; C# files UTF-8 with BOM (`.editorconfig`). Tools that write LF must be followed by a conversion.
- Build: `dotnet build -p:EnforceCodeStyleInBuild=true`. Tests: `dotnet test`. One class: `dotnet test --project tests/DungeonCrawler.Tests -- --treenode-filter "/*/*/<ClassName>/*"`.
- Coverage:
  ```
  dotnet test --project tests/DungeonCrawler.Tests --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml
  reportgenerator -reports:TestResults/coverage.cobertura.xml -targetdir:TestResults/coverage-report "-classfilters:-System.Text.RegularExpressions.Generated*;-DungeonCrawler.Utils.CrawlerBuilder*" "-assemblyfilters:-DungeonCrawler.TestCore" "-reporttypes:Html;TextSummary"
  ```
  The `RegexGenerator.g.cs does not exist` messages are expected (generated source is not on disk).
- Test helpers: `CrawlContextBuilder` (test project, `Utils/`), `TestWebServer` with `RequestedPaths` and the `Map…` route helpers (`DungeonCrawler.TestCore`). Errors are collected in tests with an NSubstitute `IErrorHandler`.
- Final state: build clean (0 warnings), 202 tests: 200 passed, 2 skipped, 0 failed.

---

## Phase 4 — Performance Improvements

**Status: in progress.**

### Scope (confirmed)

- Performance improvements of the existing classes.
- First a benchmark: a test website with multiple pages and links, and a standard benchmark that runs a single scenario against it.
- Then the improvements.
- Requested by the user at the start of the phase: a test and a fix for an in-scope redirect to a page that fails to load; a proposal for replacing the exception filter in `Crawler`.

### Decisions

| Decision | Rationale |
|---|---|
| The `Async` suffix convention in `CLAUDE.md` is guidance, not a hard rule, and does not apply to test methods | User clarification |
| The Test Style rule "objects are not created inside method arguments" does not apply to assertions | User clarification |
| Bug fix: after an in-scope redirect to a page that fails to load, the result and the error report use the final URL, and the final URL is marked visited | Phase 3 decision: `CrawlResult.Url` is the final URL. Previously the requested URL was reported and the final URL was not marked visited, so it could be requested, listed and reported again |
| Exception handling in `Crawler`: page failures are classified where they occur. Sending: `HttpRequestException`, or `TaskCanceledException` when the caller's token is not cancelled (timeout). Status: `IsSuccessStatusCode` check; an `HttpRequestException` with the status code is created, not thrown. Reading: `InvalidOperationException` from `ReadAsStringAsync` (unsupported charset). Each makes the page fail to load: listed with no links and reported. Every other exception propagates, including a cancellation requested by the caller | User decision. The previous type filter over the whole fetch stopped the crawl on an unsupported charset, and type alone cannot separate a bad page from a bug. Rejected: catching every exception per page (hides bugs in the components); a continue/stop policy in the error handler (no requirement). Extends Phase 1 requirement 6 with unreadable content |
| An unsupported charset makes the page fail to load; no fallback decoding | Simplest option; part of the approved proposal |
| Benchmark: a single full crawl of a generated test site served by the local `TestWebServer`; no artificial latency; no in-memory `HttpMessageHandler`, no component-level benchmarks | User decision: the benchmark measures the performance of the crawler's algorithms, not the network |
| The test site is generated in code with a fixed seed (`TestSiteGenerator`, `tests/DungeonCrawler.TestCore/Sites/`), so every run serves the same content. Only the port digits in absolute internal links differ between runs | User decision |
| Test site shape: home page, 10 static pages, 10 sections with 4 listing pages each (`/section-N?page=P&sort=date`), 440 articles; 10 PDF files, 10 redirects, 10 broken links. Pages of 20–60 KB with inline style and script, header menu, breadcrumbs and footer; article links root-relative, absolute, relative and with fragments; external, `mailto:`, `tel:` and `javascript:` links. No links inside HTML comments, no `>` inside attribute values, no `https` internal links | Accepted proposal. Constructs on which correct link extractors disagree would make setups crawl different pages; the local server is plain `http` |
| The site is generated after the server has started; `MapTestSite(Func<TestSite>)` reads the site on each request | Absolute internal links need the server's base URL, known only after start |
| The benchmark uses the default components with `ConsoleErrorHandler(TextWriter.Null)` | The site's broken links would otherwise write to the console during the measurement |
| `[GlobalSetup]` crawls once and fails unless the result count equals `TestSite.ExpectedCrawlResultCount` (521) | An incomplete crawl is not measured |
| The optimized normalizer is a new `IUrlNormalizer` implementation next to `UrlNormalizer`; it gets its own benchmark method in `TestSiteCrawlBenchmarks`, compared with the default components (`Baseline = true`) | User decision (new class) |
| `CachingUrlNormalizer`: (A) percent-encoding hex uppercased with a span scan instead of a regex, allocating only when a lowercase hex digit is found; (B) `Uri.AbsoluteUri` used as the result for ASCII http(s) URLs without `@` and `#`, otherwise `GetComponents` as before; (C) results cached by `Uri.OriginalString` in two dictionaries (normalized URL, visited key). Not safe for concurrent use; `Clear()` empties the cache | User decision (A, B, C). Not decided: deriving the visited key from the normalized URL (D). `OriginalString` of a resolved link is the full absolute URL, so it identifies the result |
| The `UrlNormalizerTests` cases run against every `IUrlNormalizer` implementation (class-level `MethodDataSource`); `CachingUrlNormalizerTests` covers the cache only | Same rules for every implementation without copied tests |
| The caching benchmark calls `Clear()` before each crawl | Every crawl starts with an empty cache, as a single real crawl does |
| `ScanningLinkExtractor`: (1) resolved links cached so each distinct link is parsed once per crawl: absolute http(s) hrefs by href, root- and protocol-relative hrefs by page origin (`GetLeftPart(Authority)`) and href; other relative hrefs are not cached; invalid and non-http(s) results are cached as rejected. (4) A hand-written scanner replaces the regular expression and reproduces its matching exactly, including the order in which `href` positions inside a tag are tried. Not safe for concurrent use; `Clear()` empties the cache | User decision (1 and 4; the regex-only options are moot without a regex). A parsing library is not considered: the goal is performance |
| Implementations of the same interface are independent of each other: their documentation does not refer to other implementations ("same as …", "as in the regular expression of …") | User decision |
| `TestSiteCrawlTests` runs once per crawler setup (`MethodDataSource` returning factories of the normalizer and the extractor); the error handler substitute and the crawler are created inside the test | A static substitute shared by the setups kept the calls of the first test, so the second failed; factories also give each test new caches |
| `RegexLinkExtractorTests` renamed to `LinkExtractorTests`; its cases run against every `ILinkExtractor` implementation (class-level `MethodDataSource`); `ScanningLinkExtractorTests` covers the cache only (2 tests) | Same rules for every implementation; the class no longer tests only the regex extractor |
| `CachingUrlNormalizerTests` keeps only `Normalize_EqualUrlsFromDifferentInstances_ReturnsCachedResult` and `Normalize_AfterClear_ReturnsNewResult` | User decision; the user removed the other two |
| The members of `IUrlNormalizer`, `IUrlFilter`, `ILinkExtractor`, `ICompletionCheck` and `IErrorHandler` are documented on the interfaces (summary, parameters, return value, argument exceptions); implementations use `<inheritdoc/>` | User decision: every implementation shares one description. The `CLAUDE.md` doc-comment convention is about not writing `<param>`/`<returns>` without a `<summary>`; `<inheritdoc/>` is in line with it (user clarification) |

### Progress

- [x] Session start check: build clean (0 warnings); 202 tests: 200 passed, 2 skipped, 0 failed; coverage line 97.7%, branch 95.3%
- [x] Scope agreed
- [x] Redirect to a page that fails to load: test `CrawlAsync_RedirectToPageWithErrorStatusCode_ReturnsAndReportsFinalUrlOnce` (failed before the fix). Fix in `Crawler`: `Page` carries the error; the error handler is called after the visited check, so a redirect to an already visited failed page is discarded without a second report. The test checks results and error reports, not request counts: the request count of the final URL depends on crawl order. Build clean (0 warnings); 203 tests: 201 passed, 2 skipped, 0 failed
- [x] Exception handling in `Crawler` (option B of the proposal): test `CrawlAsync_HtmlContentTypeWithUnsupportedCharset_ReportsErrorAndContinuesCrawl` (failed before the change: the `InvalidOperationException` escaped `CrawlAsync`); `TestCore` route helper `MapContentWithRawContentType`, because `MapContent` (`Results.Content`) drops an unsupported charset and sends `text/html`. The status error message has the same text as `EnsureSuccessStatusCode` (checked with `ConsoleErrorHandler` output). Build clean (0 warnings); 204 tests: 202 passed, 2 skipped, 0 failed; coverage line 97.9%, branch 96.8% (uncovered: `ConsoleErrorHandler` parameterless constructor, the `RequestMessage` null fallback in `Crawler.FetchPageAsync`)
- [x] Benchmark: test website. `TestSite`, `TestSiteResponse`, `TestSiteGenerator` (`tests/DungeonCrawler.TestCore/Sites/`) and the route helper `MapTestSite`. 521 responses: 501 HTML pages (17.8 MB; average 36.3 KB, 18.8–58.0 KB), 10 files, 10 redirects; 63 http(s) links per page on average (25–77). Two generations produce identical content
- [x] Benchmark: `TestSiteCrawlBenchmarks.CrawlWithDefaultComponentsAsync` (default job, Release, .NET 10.0.15): mean 96.93 ms, error 1.92 ms, StdDev 4.57 ms; allocated 88.77 MB per operation; GC per 1000 operations: Gen0 5000, Gen1 2000, Gen2 500; run time 20 s. Measured after the `MapTestSite` fix below (the first run, 95.40 ms, was taken while the files returned 404). The allocation figure probably includes the in-process server (a prototype measured 84 MB per crawl across all threads). `CrawlerBenchmarks.CrawlEmptyPageAsync` unchanged. Build clean (0 warnings); 204 tests: 202 passed, 2 skipped, 0 failed
- [x] `TestSiteCrawlTests.CrawlAsync_GeneratedTestSite_ReturnsEveryPageOnceAndReportsEveryBrokenLink`: one crawl of the generated site with the default components and an NSubstitute `IErrorHandler`; checks 521 results, each URL once, 501 pages with links and 20 without, exactly the 10 broken links reported. One test, because every check uses the same crawl (user decision). Bug found and fixed: `MapTestSite` used `MapFallback(RequestDelegate)`, whose default pattern `{*path:nonfile}` skips paths with a file extension, so the 10 PDF files returned 404; now `MapFallback("{**path}", …)`. Build clean (0 warnings); 205 tests: 203 passed, 2 skipped, 0 failed
- [ ] Performance improvements
  - [x] `CachingUrlNormalizer` (A, B, C). `UrlNormalizerTests`: 168 cases (84 per implementation); `CachingUrlNormalizerTests`: 2 tests after the user's review (identity tests create each URL from its own string instance, because `AbsoluteUri` can return the original string). Benchmark (default job): default components 88.75 ms, 88.77 MB; `CrawlWithCachingUrlNormalizerAsync` 82.94 ms (ratio 0.93), 85.32 MB (ratio 0.96). The share of A, B and C in the gain is not measured separately. Build clean (0 warnings); 291 tests: 289 passed, 2 skipped, 0 failed (after the interface documentation change)
  - [x] `ScanningLinkExtractor` (1, 4). `LinkExtractorTests`: 82 cases (41 per implementation; 4 skipped, the 2 known limitations per implementation); `ScanningLinkExtractorTests`: 2 tests. Equivalence check outside the repository: identical links for all 501 test site pages (31,381 links) and 200,000 random snippets. Benchmark (default job): default components 97.39 ms, 88.78 MB; `CrawlWithCachingUrlNormalizerAsync` 91.53 ms (0.94), 85.32 MB (0.96); `CrawlWithScanningLinkExtractorAsync` 73.01 ms (0.75), 66.62 MB (0.75). Build clean (0 warnings); 334 tests: 330 passed, 4 skipped, 0 failed
  - [x] Extraction alone over the 501 test site pages (Stopwatch, Release, outside the repository): regex extractor 35.6 ms, 23.0 MB; scanner with the cache cleared per page 17.8 ms, 11.6 MB; scanner with the cache across pages 6.4 ms, 4.1 MB; matching only with a compiled regex and `EnumerateMatches` (no values, no `Uri`) 6.8 ms, 0 MB. Regex matching is not the bottleneck; the cost is in `Matches()`/`Groups` allocations and in creating a `Uri` per link

### Open Questions

Found in the session start check; not yet discussed:

1. Line endings: the working tree is CRLF, but the repository stores LF (local `core.autocrlf=true`, no `.gitattributes`); `.editorconfig` sets `end_of_line = crlf` only for code and markup files. Phase 3 decision states that all tracked text files use CRLF.
2. Two `CrawlerTests` guard tests use a substitute `IUrlNormalizer`; Phase 3 decision states that `CrawlerTests` use the real components.
3. `CLAUDE.md` Tech Stack does not list Bogus or the `Microsoft.AspNetCore.App` framework reference; Repository Layout does not list `.editorconfig`, `.gitignore` and `README.md`. `CLAUDE.md` does not yet reflect the `Async` suffix clarification.
4. The Phase 1 decision row "Floating package versions" is superseded only by a Phase 3 Progress entry, not by a Decisions row.
5. `CLAUDE.md` "`CancellationToken` as the last parameter": `TestWebServer.StartAsync` and the BenchmarkDotNet setup and cleanup methods take no token. Unclear whether the rule requires a token or only fixes its position.
