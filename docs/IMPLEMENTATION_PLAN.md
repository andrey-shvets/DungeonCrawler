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

**Status: complete.**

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
| `RegexLinkExtractor` optimized in place: the regular expression matches only up to `href=` and the whitespace after it, run with `EnumerateMatches` (no allocation per match); the value (double quotes, single quotes, or up to whitespace or `>`; an unclosed quote starts an unquoted value) is read from the string; a match inside the previous value is skipped; resolved links cached as in `ScanningLinkExtractor`, with `Clear()`; `Extract` returns a list built when it is called. Not safe for concurrent use. Difference from the previous version: when no value follows `href=` (for example `href=>`), other `href` positions in the same tag are no longer tried | User decision (optimize the existing class, not a new one). Reverted by the user after the benchmark: `ScanningLinkExtractor` stayed faster with the same caching |
| `BaselineCrawler`: a temporary copy of `Crawler` (created by the user) to check that the optimized crawler performs better; built with `CrawlerBuilder.BuildBaseline()`. Removed with `BuildBaseline()` and `CrawlerComparisonBenchmarks` once the check was done | User decision |
| `Crawler` improvements, no parallelism: (1) a URL's visited key is added to the set when the URL is queued, so each URL is queued at most once; a redirect to a queued or fetched page is discarded. (2) The visited key of an extracted link is the part of its normalized form after `://` (the `IUrlNormalizer` contract), looked up as a span with `HashSet.GetAlternateLookup<ReadOnlySpan<char>>`; a string is created only for a new URL. `ToVisitedKey` is still used for the start URL and final URLs. (4) Responses are read with `HttpCompletionOption.ResponseHeadersRead`, so bodies of non-HTML and error responses are not buffered | User decision (1, 2, 4). Not chosen: reusing per-page collections (3). Large page strings (5) deferred |
| `IUrlNormalizer.ToVisitedKey(string normalizedUrl)` returns the visited key as a span of a URL returned by `Normalize` (`ArgumentException` without `://`); `Crawler` uses it for extracted links instead of its own helper | User decision: the key format belongs to the normalizer, not the crawler |
| http and https URLs are different URLs; the normalized URL is the identity in the visited check. `IUrlNormalizer.ToVisitedKey` (both overloads), the visited-key cache of `CachingUrlNormalizer`, the span lookup and the key in the crawl queue are removed, with their tests. Supersedes Phase 1 requirement 3 ("treat http and https as the same page") and the visited-key rows above | User decision: trade-off for simplicity (recorded in `CLAUDE.md` and `README.md`) |
| The links of a page are collected in one `HashSet<string>`; `CrawlResult.Links` is `IReadOnlyCollection<string>`; links have no defined order, and the link order test is removed. Supersedes "in first-seen order" in Phase 1 requirement 8 | User decision: a separate list and set were duplication; the order is not required |
| The set of normalized URLs that are queued or fetched is named `visitedUrls` (was `knownUrls`) | User decision: clearer name |
| `README.md` lists the requirements and, separately, the trade-offs | User decision |
| Request timeout 10 s (`Crawler.RequestTimeout`). Supersedes the Phase 3 decision of 5 s; the timeout test now takes about 10 s | User decision |
| Each request sends `User-Agent: DungeonCrawler/1.0` (`Crawler.UserAgent`). Supersedes the Phase 1 assumption "no custom `User-Agent`" | User decision |
| `IUrlFilter.IsAllowed` renamed `IsAllowedToCrawl`; `ScopeFilterTests` names follow | User decision: `IsAllowed` was too generic |
| `README.md` trade-offs edited by the user: sequential crawl, page limit, de-duplication and caching components are not trade-offs; the scope line explains with examples | User decision |
| `ILinkExtractor.ExtractAsync(HttpContent content, Uri pageUrl, CancellationToken)` returns `Task<IReadOnlyList<Uri>>`; the extractor reads the body itself (charset from `Content-Type`). Its contract: `InvalidOperationException` for an unsupported charset, `HttpRequestException`/`IOException` for a read failure. `Extract(string, Uri)` was kept while `BaselineCrawler` existed and then removed; `ExtractAsync` is the only method | User decision (`HttpContent`; `Extract` removed with `BaselineCrawler`) |
| `RegexLinkExtractor.ExtractAsync` reads the content with `ReadAsStringAsync` and extracts as before. `ScanningLinkExtractor.ExtractAsync` decodes the stream in 16 KB reads into a pooled buffer and scans it; an anchor that is not complete at the end of the buffer (no `>` yet, or a quoted value without its closing quote) is kept and scanned again after the next read. No page string is created | User proposal: the regex extractor reads the whole content, the scanner works on the stream |
| `Crawler.FetchPageAsync` extracts the links while the response is open and returns them in `Page`; the redirect check (final URL already known) runs before the body is read; read and extraction failures (`InvalidOperationException`, `HttpRequestException`, `IOException`, timeout) make the page fail to load with no links | User proposal; the response is disposed after extraction, and a discarded redirect no longer reads its body |
| The request timeout is a per-request `CancellationTokenSource` (`CancelAfter(RequestTimeout)`, linked to the caller's token) that also covers reading the body; `HttpClient.Timeout` is infinite. Errors while reading the body (`HttpRequestException`, timeout) make the page fail to load | With `ResponseHeadersRead`, `HttpClient.Timeout` does not cover the body. Follows the exception classification (Reading) |
| Implementations of the same interface are independent of each other: their documentation does not refer to other implementations ("same as …", "as in the regular expression of …") | User decision |
| `TestSiteCrawlTests` runs once per crawler setup (`MethodDataSource` returning the crawlers); the setups share a static NSubstitute `IErrorHandler`, cleared with `ClearReceivedCalls()` in a `[Before(Test)]` hook; the class is `[NotInParallel]` | User design; without the reset the second test also counted the calls of the first and failed |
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
- [x] Performance improvements
  - [x] `CachingUrlNormalizer` (A, B, C). `UrlNormalizerTests`: 168 cases (84 per implementation); `CachingUrlNormalizerTests`: 2 tests after the user's review (identity tests create each URL from its own string instance, because `AbsoluteUri` can return the original string). Benchmark (default job): default components 88.75 ms, 88.77 MB; `CrawlWithCachingUrlNormalizerAsync` 82.94 ms (ratio 0.93), 85.32 MB (ratio 0.96). The share of A, B and C in the gain is not measured separately. Build clean (0 warnings); 291 tests: 289 passed, 2 skipped, 0 failed (after the interface documentation change)
  - [x] `ScanningLinkExtractor` (1, 4). `LinkExtractorTests`: 82 cases (41 per implementation; 4 skipped, the 2 known limitations per implementation); `ScanningLinkExtractorTests`: 2 tests. Equivalence check outside the repository: identical links for all 501 test site pages (31,381 links) and 200,000 random snippets. Benchmark (default job): default components 97.39 ms, 88.78 MB; `CrawlWithCachingUrlNormalizerAsync` 91.53 ms (0.94), 85.32 MB (0.96); `CrawlWithScanningLinkExtractorAsync` 73.01 ms (0.75), 66.62 MB (0.75). Build clean (0 warnings); 334 tests: 330 passed, 4 skipped, 0 failed
  - [x] Extraction alone over the 501 test site pages (Stopwatch, Release, outside the repository): regex extractor 35.6 ms, 23.0 MB; scanner with the cache cleared per page 17.8 ms, 11.6 MB; scanner with the cache across pages 6.4 ms, 4.1 MB; matching only with a compiled regex and `EnumerateMatches` (no values, no `Uri`) 6.8 ms, 0 MB. Regex matching is not the bottleneck; the cost is in `Matches()`/`Groups` allocations and in creating a `Uri` per link
  - [x] `Crawler` (1, 2, 4); `BaselineCrawler` and `BuildBaseline()`; separate benchmark class `CrawlerComparisonBenchmarks` (`BaselineCrawler` as baseline against `Crawler`, both with the default components); `TestSiteCrawlBenchmarks` unchanged. Queue simulation before the change (default components): 8,870 queued URLs for 521 results, 8,339 discarded at dequeue, 37,939 `ToVisitedKey` calls. Two runs (default job): baseline 89.55 / 92.60 ms, `Crawler` 88.61 / 85.20 ms (ratio 0.99 / 0.92); allocated 88.77 → 85.66 MB (0.96–0.97) in both. The time gain is within run-to-run variation (StdDev 3–5 ms); the allocation gain is stable. No new tests: the body-read failure and body-read timeout paths are not covered. Build clean (0 warnings); 335 tests: 331 passed, 4 skipped, 0 failed
  - [x] `IUrlNormalizer.ToVisitedKey(string)` in both normalizers; `Crawler.GetVisitedKey` removed. `UrlNormalizerTests`: 178 cases (3 new tests per implementation). Build clean (0 warnings); 345 tests: 341 passed, 4 skipped, 0 failed
  - [x] Async extraction from `HttpContent`; extraction moved into `FetchPageAsync`. `LinkExtractorTests` switched to `ExtractAsync` (tests renamed `ExtractAsync_…`; null content instead of null HTML); `ScanningLinkExtractorTests`: the 2 cache tests on `ExtractAsync` (a one-byte-per-read test and its helper stream were removed by user decision). Check outside the repository: 50,000 random snippets read in random chunks of 1–7 bytes give the same links as the one-pass scan. Benchmarks (default job): `CrawlerComparisonBenchmarks` baseline 102.70 ms, 88.77 MB; `Crawler` 89.08 ms (0.88), 85.36 MB (0.96), baseline StdDev 12.7 ms. `TestSiteCrawlBenchmarks` (new `Crawler`): default components 85.14 ms, 85.38 MB; `CachingUrlNormalizer` 83.44 ms (0.98), 84.84 MB (0.99); `ScanningLinkExtractor` (streaming) 58.44 ms (0.69), 9.84 MB (0.12), no Gen2 collections (before streaming: 76.35 ms, 63.51 MB). Build clean (0 warnings); 346 tests: 342 passed, 4 skipped, 0 failed
  - [x] Timeout 10 s; `User-Agent` header with test `CrawlAsync_AnyPage_SendsUserAgent`; `README.md` scope and timeout lines. Build clean (0 warnings); 307 tests: 303 passed, 4 skipped, 0 failed (run time 11.8 s, mostly the timeout test)
  - [x] Simplification: visited keys removed (normalized URL is the identity, http and https are different), page links in one `HashSet`, `knownUrls` renamed `visitedUrls`, link order test removed; `README.md` requirements and trade-offs; `CLAUDE.md` Design Trade-offs. `UrlNormalizerTests`: 140 cases. Build clean (0 warnings); 306 tests: 302 passed, 4 skipped, 0 failed
  - [x] `BaselineCrawler`, `BuildBaseline()`, `CrawlerComparisonBenchmarks` and `ILinkExtractor.Extract(string, Uri)` removed. Build clean (0 warnings); 345 tests: 341 passed, 4 skipped, 0 failed
  - [x] `RegexLinkExtractor` optimization tried and reverted by the user (see Decisions); its cache tests and the benchmark's cache clearing were removed with it. Measured before the revert: `LinkExtractorTests` 82 cases pass (4 skipped). Benchmark (default job): default components with the optimized `RegexLinkExtractor` 78.89 ms, 67.38 MB (before: 97.39 ms, 88.78 MB); `CrawlWithCachingUrlNormalizerAsync` 74.91 ms (0.95), 64.19 MB (0.95); `CrawlWithScanningLinkExtractorAsync` 69.96 ms (0.89), 66.62 MB (0.99). Build clean (0 warnings); 337 tests: 333 passed, 4 skipped, 0 failed
- [x] Final benchmark (`TestSiteCrawlBenchmarks`, default job): default components 89.64 ms, 84.69 MB; `CachingUrlNormalizer` 83.20 ms (0.93), 84.16 MB (0.99); `ScanningLinkExtractor` 58.75 ms (0.66), 9.22 MB (0.11); `CachingUrlNormalizer` with `ScanningLinkExtractor` (`CrawlWithOptimizedComponentsAsync`, added by the user) 59.34 ms (0.66), 8.94 MB (0.11); no Gen2 collections with `ScanningLinkExtractor`
- [x] Phase 4 declared complete by the user

### Open Questions

Found in the session start check; not yet discussed:

1. Line endings: the working tree is CRLF, but the repository stores LF (local `core.autocrlf=true`, no `.gitattributes`); `.editorconfig` sets `end_of_line = crlf` only for code and markup files. Phase 3 decision states that all tracked text files use CRLF.
2. Two `CrawlerTests` guard tests use a substitute `IUrlNormalizer`; Phase 3 decision states that `CrawlerTests` use the real components.
3. Resolved at the end of the phase: `CLAUDE.md` updated (Tech Stack, Repository Layout, conventions). Was: `CLAUDE.md` Tech Stack does not list Bogus or the `Microsoft.AspNetCore.App` framework reference; Repository Layout does not list `.editorconfig`, `.gitignore` and `README.md`. `CLAUDE.md` does not yet reflect the `Async` suffix clarification.
4. The Phase 1 decision row "Floating package versions" is superseded only by a Phase 3 Progress entry, not by a Decisions row.
5. `CLAUDE.md` "`CancellationToken` as the last parameter": `TestWebServer.StartAsync` and the BenchmarkDotNet setup and cleanup methods take no token. Unclear whether the rule requires a token or only fixes its position.

### Working Notes

- Build, tests and coverage: as in the Phase 3 Working Notes.
- Benchmarks: `dotnet run -c Release --project tests/DungeonCrawler.Benchmarks -- --filter "*TestSiteCrawlBenchmarks*"`. Results are written to `BenchmarkDotNet.Artifacts/` (ignored by git).
- Test helpers added: `TestSite`, `TestSiteResponse`, `TestSiteGenerator` (`DungeonCrawler.TestCore.Sites`), `MapTestSite`, `MapContentWithRawContentType`.
- Default components (`BuildDefault()`, used by the console host): `ScopeFilter`, `UrlNormalizer`, `RegexLinkExtractor`, `MaxPagesCompletionCheck`, `ConsoleErrorHandler`. `CachingUrlNormalizer` and `ScanningLinkExtractor` are alternatives configured through `CrawlerBuilder`.
- Final state: build clean (0 warnings), 307 tests: 303 passed, 4 skipped, 0 failed.

---

## Phase 5 — Parallel Crawler

**Status: complete.**

### Scope (stated by the user)

- `Crawler` crawls in parallel.
- `SequentialCrawler`: a copy of the Phase 4 `Crawler` (created by the user), used as the baseline in the benchmarks.
- Existing component classes are not changed. Components that need thread safety, or can be improved by running in parallel, get new classes.
- Some components may need an external, shared, thread-safe cache (user assumption).
- First step: thread safety.

### Progress

- [x] Session start check: build clean (0 warnings); 307 tests: 303 passed, 4 skipped, 0 failed; coverage line 92.8%, branch 87.5%
- [x] `SequentialCrawler`: class and constructor renamed (the copy still declared `class Crawler`; CS0101); `CrawlerBuilder.BuildSequential()` added. Build clean (0 warnings); 307 tests: 303 passed, 4 skipped, 0 failed
- [x] Thread-safe components: `ConcurrentCachingUrlNormalizer`, `ConcurrentScanningLinkExtractor` (`ConcurrentDictionary` caches). Added to the data sources of `UrlNormalizerTests` and `LinkExtractorTests` and as a third setup in `TestSiteCrawlTests`; `ConcurrentCachingUrlNormalizerTests` and `ConcurrentScanningLinkExtractorTests`: copies of the cache tests of the existing classes. Build clean (0 warnings); 423 tests: 417 passed, 6 skipped, 0 failed
- [x] Parallel `Crawler`: `Channel<Uri>` (unbounded) read by `Parallel.ForEachAsync` (`MaxDegreeOfParallelism` = `Environment.ProcessorCount`, public static); visited URLs in a `ConcurrentDictionary`; results added under a `Lock` (replaced, see below); pending-URL counter (`Interlocked`, decremented in `finally`) completes the channel at zero; completion check completes the channel. Build clean (0 warnings); 423 tests: 414 passed, 6 skipped, 3 failed (5 runs; one run 2 failed): `CrawlAsync_MoreReachablePagesThanMaxPages_CrawlsMaxPagesAndRequestsNoMore` (4 pages instead of 3), `CrawlAsync_MaxPagesOfOne_ReturnsOnlyStartPage` (2 instead of 1), `TestSiteCrawlTests` with `CachingUrlNormalizer` + `ScanningLinkExtractor` (`ArgumentException`, duplicate key in `CachingUrlNormalizer`)
  - [x] Max-pages tests check at least the maximum (soft limit, user decision): renamed `CrawlAsync_MoreReachablePagesThanMaxPages_CrawlsAtLeastMaxPages` (count ≥ 3) and `CrawlAsync_MaxPagesOfOne_ReturnsAtLeastStartPage` (results contain the start page); request-path assertions removed. 3 runs: 423 tests: 416 passed, 6 skipped, 1 failed (the `TestSiteCrawlTests` setup above)
  - [x] Results in a `ConcurrentQueue<CrawlResult>` instead of a `List` with a `Lock`; `CrawlContext.CrawledPages` is `IReadOnlyCollection<CrawlResult>` (was `IReadOnlyList`); `CrawlAsync` returns a `List` copied from the queue
  - [x] `TestSiteCrawlTests`: the `CachingUrlNormalizer` + `ScanningLinkExtractor` setup runs with `SequentialCrawler` (`SequentialCrawlerSource`, `SequentialCrawlAsync_GeneratedTestSite_…`); both test methods share one body. Build clean (0 warnings); 5 runs: 423 tests: 417 passed, 6 skipped, 0 failed
- [x] Benchmark `CrawlerComparisonBenchmarks`: `SequentialCrawlAsync` (baseline) against `CrawlAsync`, both with the default components (`UrlNormalizer`, `RegexLinkExtractor`), on the generated test site. Default job, Release, .NET 10.0.15, i7-13700HX (24 logical cores, so `MaxDegreeOfParallelism` = 24): `SequentialCrawler` 84.37 ms (StdDev 3.46 ms), 84.69 MB; `Crawler` 35.57 ms (ratio 0.42, StdDev 1.46 ms), 96.44 MB (ratio 1.14); Gen2 per 1000 operations 666.7 → 307.7
- [x] `CrawlerComparisonBenchmarks` setup changed by the user: `SequentialCrawler` with `CachingUrlNormalizer` + `ScanningLinkExtractor`, `Crawler` with `ConcurrentCachingUrlNormalizer` + `ConcurrentScanningLinkExtractor`. Default job: `SequentialCrawler` 59.09 ms (StdDev 2.74 ms), 8.21 MB; `Crawler` 13.44 ms (ratio 0.23, StdDev 0.09 ms), 8.43 MB (ratio 1.03); no Gen2 collections in either

### Decisions

| Decision | Rationale |
|---|---|
| `SequentialCrawler` is created with `CrawlerBuilder.BuildSequential()`, a temporary builder method | User decision |
| New thread-safe components are tested by adding them to the class-level data sources of the existing rule tests (`UrlNormalizerTests`, `LinkExtractorTests`); concurrent use is exercised by the existing integration tests (`TestSiteCrawlTests`), not by separate concurrency tests | User decision |
| The page limit of `MaxPagesCompletionCheck` is not a hard limit; a parallel crawl may return slightly more pages than the maximum. The max-pages tests check at least the maximum | User decision |
| Thread-safe components need new classes only where state is shared: `CachingUrlNormalizer` and `ScanningLinkExtractor` (`Dictionary` caches: check-then-add races and concurrent writes). `ScopeFilter`, `UrlNormalizer`, `RegexLinkExtractor`, `MaxPagesCompletionCheck` and `ConsoleErrorHandler` hold no shared mutable state | Analysis accepted by the user |
| `ConcurrentCachingUrlNormalizer` and `ConcurrentScanningLinkExtractor` are copies of the existing classes in which each `Dictionary` cache is a `ConcurrentDictionary` and each check-then-add is a `GetOrAdd` (factory with a state argument, no closure per call); existing component classes are unchanged. They stay in `Normalizers/` and `PageParsers/` | User decision: separate folder only if needed |
| No cache abstraction: the caches are private concurrent collections inside the components, not injected or shared. Supersedes the `ICache<TKey, TValue>` / `ConcurrentDictionaryCache<TKey, TValue>` component, which was built and removed | User decision: the interface was confusing |
| `Clear()` is kept on the new components | User decision: kept as long as it is thread-safe (`ConcurrentDictionary.Clear`) |
| `Crawler` crawls in parallel: an unbounded `Channel<Uri>` of URLs to crawl, read by `Parallel.ForEachAsync` | User decision. Unbounded because every worker also writes; `Parallel.ForEachAsync` limits concurrency, stops the other workers and rethrows on an unhandled exception, and honours the caller's token |
| The crawl ends when a pending-URL counter (`Interlocked`) reaches zero: incremented before a URL is written, decremented in `finally` after its page is processed. No watchdog timer | User decision. Counting only pages in progress would race with an empty channel; `finally` keeps an exception from leaving the counter above zero; a watchdog would hide bugs and every request is already bounded by `RequestTimeout` |
| The completion check completes the channel; URLs already in it are still crawled | User decision: simplest handling, the limit is soft |
| `Crawler.MaxDegreeOfParallelism` = `Environment.ProcessorCount` (public static) | User decision |
| Results are collected in a `ConcurrentQueue<CrawlResult>`; `CrawlContext.CrawledPages` is `IReadOnlyCollection<CrawlResult>` | User decision: a thread-safe collection instead of a lock. No BCL concurrent collection implements `IReadOnlyList`; the only reader (`MaxPagesCompletionCheck`) uses `Count` |
| Components that are not safe for concurrent use (`CachingUrlNormalizer`, `ScanningLinkExtractor`) run in `TestSiteCrawlTests` only with `SequentialCrawler` | User decision, temporary |

## Phase 6 — Cleanup

**Status: complete.**

### Scope (stated by the user)

Cleanup, based on the user's suggestions, evaluated and decided one by one:
1. Sequential crawling: `SequentialCrawler` and the components that are not safe for concurrent use.
2. Custom completion criteria, and a progress handler that replaces the error handler.
3. URL filters: a composite filter that replaces `ScopeFilter` (scheme, whitelist, blacklist, visited with a Bloom filter, robots.txt placeholder).
4. Comment cleanup.

Implemented one step at a time; after each step the user gives feedback and approves the next.

### Steps

- [x] 1. Phase 6 section in this document
- [x] 2. Remove sequential crawling; rename the `Concurrent*` components
- [x] 3. `CrawlContext`: start timestamp and elapsed time, errors, visited set, `GetOrAddState<T>`
- [x] 4. `FetchedPage`, `IProgressHandler`, `ConsoleProgressHandler`; `IErrorHandler` and `ConsoleErrorHandler` removed
- [x] 5. Completion checks: `CompletionResult`, `CheckCompletion`, predicate, pages and elapsed-time checks, composite, `CompletionCheckBuilder`; `MaxPagesCompletionCheck` removed
- [x] 6. Filters: composite, `UrlFilterBuilder`, scheme, whitelist and blacklist filters; `ScopeFilter` removed; `BuildDefault()` updated
- [x] 7. Visited filter; start URL filtered; final URL filtered only after a redirect
- [x] 8. Bloom filter: tried and removed (user decision)
- [x] 9. Console host: start host whitelisted, 5-minute limit, start-of-crawl summary, `--allow` / `--block`; `README.md` filtering trade-off
- [x] 10. Async filter interface, robots.txt placeholder filter; `README.md` robots.txt trade-off
- [x] 11. Comment cleanup

### Progress

- [x] Session start: Phase 5 declared complete by the user; Phase 6 scope agreed
- [x] Step 2: `SequentialCrawler`, `BuildSequential()`, `CrawlerComparisonBenchmarks`, the non-thread-safe `CachingUrlNormalizer` and `ScanningLinkExtractor` and their tests removed; `ConcurrentCachingUrlNormalizer` and `ConcurrentScanningLinkExtractor` (and their tests) renamed to `CachingUrlNormalizer` and `ScanningLinkExtractor`; `TestSiteCrawlTests` back to one test method with two setups. Build clean (0 warnings); 3 runs: 307 tests: 303 passed, 4 skipped, 0 failed. `TestSiteCrawlBenchmarks` dry run (`--job Dry`): setup check passes for all four setups
- [x] Step 3: `CrawlContext` gains `Errors` (`IReadOnlyCollection<CrawlError>`; new record `CrawlError(Uri Url, Exception Exception)`), `VisitedUrls` (`ConcurrentDictionary<string, byte>`, moved from `CrawlAsync`; `FetchPageAsync` reads it from the context), `StartTimestamp` (`Stopwatch.GetTimestamp()`) with `Elapsed`, and `GetOrAddState<T>` (keyed by owner reference, `ReferenceEqualityComparer`). `Crawler` adds each error to the context. Tests: `CrawlContextTests` (7: state per owner, per context, by reference; argument guards; elapsed time), `CrawlAsync_CompletionCheckThatReadsErrors_CanStopCrawlAfterError` (a completion check that reads `Errors` stops the crawl after a 404; a page behind a slow page is not crawled; replaces a test that inspected the context, by user feedback: test behaviour, not internal state). Build clean (0 warnings); 3 runs: 315 tests: 311 passed, 4 skipped, 0 failed
- [x] Step 4: `Crawler.Page` is the public `Models/FetchedPage`; `IProgressHandler.Handle(FetchedPage, CrawlContext)` is called for each fetched page after it is added to the crawled pages (pages discarded after a redirect are not passed); `ConsoleProgressHandler` (folder `ProgressHandlers/`, writes to `Console.Error` by default, synchronized) writes `<url>: <n> links` or `<url>: <exception type>: <message>`; `IErrorHandler` and `ConsoleErrorHandler` removed; `CrawlerBuilder.WithProgressHandler`. Tests: `ConsoleProgressHandlerTests` (8 tests, 9 cases); `CrawlerTests` and `TestSiteCrawlTests` check the progress handler calls (`TestSiteCrawlTests`: 521 calls, 10 with an error). Three `CrawlerTests` read the start page as `crawledPages[0]`, which a parallel crawl does not guarantee (one failure in 3 runs); they now select the start page by URL. Build clean (0 warnings); 5 runs: 315 tests: 311 passed, 4 skipped, 0 failed
- [x] Step 5: `ICompletionCheck.CheckCompletion(CrawlContext)` returns `CompletionResult(bool IsComplete, string? Description)` (`NotComplete`, `Complete(description)`); `PredicateCompletionCheck(description, predicate)`; `CompositeCompletionCheck` (internal constructor, checks in order, stops at the first met check); `Utils/CompletionCheckBuilder` with `CompleteAfterPages(int)` (description `"<n> pages crawled"`), `CompleteAfterTime(TimeSpan)` (`"<time span> elapsed"`), `CompleteWhen(description, predicate)`, `CompleteWhen(ICompletionCheck)`, `Build()` (no checks: never complete). `MaxPagesCompletionCheck` and its tests removed; `BuildDefault()`, the test and benchmark setups use `CompleteAfterPages(1000)` (same limit as before). `Crawler` keeps the first reason in a local (`Interlocked.CompareExchange`), not used further. Tests: `PredicateCompletionCheckTests` (6 tests, 8 cases), `CompletionCheckBuilderTests` (15 tests, 24 cases; the max-pages cases moved here), `CrawlContextBuilder.WithElapsed`. Build clean (0 warnings); 5 runs: 329 tests: 325 passed, 4 skipped, 0 failed
  - [x] User feedback: `PredicateCompletionCheck` renamed `CustomCompletionCheck`; descriptions `"Page limit reached: <n> pages"` and `"Time limit exceeded: <time span>"`; the completion reason is passed to the progress handler: `IProgressHandler` has `OnCrawlStarted(context)`, `OnPageFetched(page, context)` (was `Handle`) and `OnCrawlFinished(context, reason)`; the reason is the description of the met condition or `Crawler.AllPagesCrawledReason` ("All reachable pages crawled"); `OnCrawlFinished` is not called when the crawl ends with an exception. `ConsoleProgressHandler` writes `Crawl started: <start URL>` and `Crawl finished: <reason>; <n> pages, <m> errors, <hh:mm:ss.fff>`. Tests: 3 new `CrawlerTests` (order of notifications, both finish reasons), finish not called on cancellation, 5 new `ConsoleProgressHandlerTests`. Build clean (0 warnings); 5 runs: 337 tests: 333 passed, 4 skipped, 0 failed
- [x] Step 6: `HttpSchemeFilter`, `AllowedHostsFilter`, `BlockedHostsFilter` (entries `host` or `host:port`, parsed by the internal `HostEntry`; an entry without a port matches the default port of the URL's scheme; host comparison ignores case), `CompositeUrlFilter` (internal constructor; all filters must allow; stops at the first rejection); `Utils/UrlFilterBuilder` with `AllowHttpOnly()`, `AllowHosts(...)`, `BlockHosts(...)`, `Build()` (each call adds one filter; no filters: every URL allowed). `ScopeFilter` and its tests removed. `BuildDefault(allowedHosts, blockedHosts)` (optional; no whitelist when none are given); the console host passes the start URL's authority as the whitelist (user decision, moved forward from step 9). Tests: `HttpSchemeFilterTests`, `AllowedHostsFilterTests` (the `ScopeFilter` host and port cases), `BlockedHostsFilterTests`, `UrlFilterBuilderTests`; `CrawlerTests` whitelist the test server's authority; `TestSiteCrawlTests` takes the component pairs as data and builds the crawler after the server starts. Build clean (0 warnings); 5 runs: 384 tests: 380 passed, 4 skipped, 0 failed. `TestSiteCrawlBenchmarks` dry run: setup check passes for all four setups
  - [x] User feedback: `HostWhitelistFilter` and `HostBlacklistFilter` renamed `AllowedHostsFilter` and `BlockedHostsFilter`; an empty whitelist allows every URL (was: rejects every URL); `BuildDefault()` always adds both host filters; `README.md` trade-off "No host limit without a whitelist". Build clean (0 warnings); 3 runs: 384 tests: 380 passed, 4 skipped, 0 failed
- [x] Step 7: `VisitedUrlFilter(IUrlNormalizer)` (`TryAdd` of the normalized URL to `CrawlContext.VisitedUrls`); `UrlFilterBuilder.WithVisitedUrlFilter(IUrlNormalizer)` puts it after every other filter wherever it is called (a later call replaces the normalizer). `Crawler` no longer touches the visited set: the start URL goes through the filter (rejected: no request, `OnCrawlFinished` with `Crawler.StartUrlNotAllowedReason`, empty result); the final URL is filtered only when its normalized form differs from the requested URL. `BuildDefault()`, the tests and the benchmarks share one normalizer between the crawler and the visited filter. Tests: `VisitedUrlFilterTests` (9 tests, 11 cases), 2 `UrlFilterBuilderTests`, `CrawlAsync_StartUrlRejectedByFilter_ReturnsNoPagesAndRequestsNothing`. Build clean (0 warnings); 5 runs: 398 tests: 394 passed, 4 skipped, 0 failed. `TestSiteCrawlBenchmarks` dry run: setup check passes for all four setups
  - [x] User feedback: `SkipVisited` renamed `WithVisitedUrlFilter`; the visited filter is mandatory: the `Crawler` constructor throws `ArgumentException` when the URL filter is neither a `VisitedUrlFilter` nor a `CompositeUrlFilter` that includes one (`CompositeUrlFilter.Includes<T>()`, internal, searches nested composites). Tests: `Build_UrlFilterWithoutVisitedUrlFilter_ThrowsArgumentException`, `Build_VisitedUrlFilterAsTheUrlFilter_CreatesCrawler`. Build clean (0 warnings); 3 runs: 400 tests: 396 passed, 4 skipped, 0 failed
- [x] Step 8: separate `BloomVisitedUrlFilter` (user decision) next to `VisitedUrlFilter`: internal `BloomFilter` (blocked: all 7 bits of a value in one 64-bit word, added with one `Interlocked.Or`, so at most one concurrent add of a value reports "definitely new"; 16 bits per expected value, word count rounded up to a power of two; FNV-1a 64 and SplitMix64), one per crawl via `GetOrAddState<T>`, default 100,000 expected URLs; definitely new: `TryAdd`; maybe added: lock-free `ContainsKey`, then `TryAdd`. `UrlFilterBuilder.WithBloomVisitedUrlFilter(IUrlNormalizer)`. `VisitedUrlFilterTests` run for both filters (data source; 2 new tests: 5,000 distinct URLs allowed once and rejected on repeat; 8 concurrent workers over 1,000 URLs allow each once). Benchmark `VisitedUrlFilterBenchmarks` (optimized components, caches cleared per crawl; constructor check commented out for the run and restored): `VisitedUrlFilter` 15.38 ms (StdDev 0.46 ms), 12.34 MB; `BloomVisitedUrlFilter` 15.66 ms (ratio 1.02, StdDev 0.40 ms), 14.21 MB (ratio 1.15). After restoring the check: build clean (0 warnings); 3 runs: 415 tests: 411 passed, 4 skipped, 0 failed
  - [x] Bloom filter removed by the user after the benchmark: `BloomFilter`, `BloomVisitedUrlFilter`, `WithBloomVisitedUrlFilter` and `VisitedUrlFilterBenchmarks` deleted; `VisitedUrlFilterTests` back to `VisitedUrlFilter` only (the 2 new tests kept). Build clean (0 warnings); 3 runs: 402 tests: 398 passed, 4 skipped, 0 failed
- [x] Step 9: `CrawlerBuilder.DefaultTimeLimit` (5 minutes, static extension property); `BuildDefault()` completes after it, no page limit. Console host: `CommandLineOptions` (`<start-url> [--allow <host[:port]>]... [--block <host[:port]>]...`; the start URL's authority is always whitelisted); invalid arguments or host entries print the message and the usage and exit with 1; the summary (start URL, allowed hosts, blocked hosts, time limit) goes to stderr before the crawl. `README.md`: Scope rewritten for the whitelist and blacklist, new trade-offs "Host filtering only" and "Time limit", Errors and Output updated for the progress log. Checked by running the console host: argument errors (no arguments, unknown option, invalid host, missing value: usage, exit 1) and a crawl of a 3-page local site with `--block example.org` (summary, progress lines, 404 reported, finish line, results). No automated tests for the console host (no test project for it). Build clean (0 warnings); 3 runs: 402 tests: 398 passed, 4 skipped, 0 failed
- [x] Step 10: `IUrlFilter.IsAllowedToCrawlAsync(Uri, CrawlContext, CancellationToken)` returns `ValueTask<bool>`; the synchronous filters return `ValueTask.FromResult`, `CompositeUrlFilter` awaits each filter, `Crawler` passes the worker token (the caller's token for the start URL). `RobotsTxtFilter` (placeholder): per crawl via `GetOrAddState<T>`, a `ConcurrentDictionary` of `Lazy<Task<RobotsTxtRules>>` per origin (scheme, host, port; `ExecutionAndPublication`), awaited with `WaitAsync(cancellationToken)` because the load is shared; `LoadRulesAsync` returns `RobotsTxtRules.AllowAll` without a request. VSTHRD011 (use `AsyncLazy<T>`) suppressed on the method with a justification: no synchronization context, and `AsyncLazy<T>` needs the Microsoft.VisualStudio.Threading package. `UrlFilterBuilder.WithRobotsTxtFilter()`; `BuildDefault()` adds it before the visited filter. `README.md` Politeness trade-off updated. Tests: filter tests use the async method; `RobotsTxtFilterTests` (5 tests, 7 cases). Build: 2 warnings, IDE0060 on the unused parameters of the placeholder methods (`LoadRulesAsync(origin)`, `RobotsTxtRules.IsAllowed(url)`), left because the code is a stub; 3 runs: 409 tests: 405 passed, 4 skipped, 0 failed. `TestSiteCrawlBenchmarks` dry run: setup check passes for all four setups
- [x] Step 11: comments reviewed in `src` and `tests` (12 inline comments, all XML doc comments; none narrates history). Removed: the result-count comment in `TestSiteCrawlTests` (repeats the class summary), the "decremented in finally" sentence of the pending-counter comment in `Crawler` (restates the code), and the doc comments of `CustomCompletionCheck.Description`, `RobotsTxtRules.AllowAll` / `IsAllowed`, `UrlFilterArguments.Validate` and `RobotsTxtFilter.LoadRulesAsync` (restate the member). Kept: the inline comments that give a reason (request timeout per request, unbounded channel, pending counter, shared robots.txt load, scanner `>` case, test-site generation order, discarded progress lines, catch-all route pattern, string instances in the cache tests). Nothing moved to `CLAUDE.md` or `README.md`. Build: the 2 IDE0060 warnings of step 10; 3 runs: 409 tests: 405 passed, 4 skipped, 0 failed
  - [x] User feedback: comments that describe implementation details are not useful. Removed (user decision): in `Crawler` the request-timeout, unbounded-channel and pending-counter comments; in `RobotsTxtFilter` the shared-load comment; in `ScanningLinkExtractor` the `>` comment; in `TestSiteCrawlBenchmarks` the site-generation and discarded-progress comments. Kept: the catch-all route comment in `EndpointRouteBuilderExtensions` and the string-instance comment in `CachingUrlNormalizerTests`. The review of the XML doc comments was stopped by the user; the step is done

### Decisions

| Decision | Rationale |
|---|---|
| `SequentialCrawler`, `CrawlerBuilder.BuildSequential()`, `CrawlerComparisonBenchmarks` and the components that are not safe for concurrent use (`CachingUrlNormalizer`, `ScanningLinkExtractor`) are removed with their tests. `ConcurrentCachingUrlNormalizer` and `ConcurrentScanningLinkExtractor` are renamed to `CachingUrlNormalizer` and `ScanningLinkExtractor` | User decision. Rejected: moving them to a `Sequential` folder with a namespace check in `Crawler` (checks the location of a type, not its thread safety). Precedent: Phase 4 removed `BaselineCrawler` once its comparison was done |
| `MaxPagesCompletionCheck` is replaced by a custom check (`CustomCompletionCheck`: `Func<CrawlContext, bool>` with a description) and a composite check built with `CompletionCheckBuilder` (`CompleteAfterPages(int)`, `CompleteAfterTime(TimeSpan)`, `CompleteWhen(string description, Func<CrawlContext, bool>)`, `CompleteWhen(ICompletionCheck)`, `Build()`). The first check that triggers completes the crawl; the rest are not run. Checks run sequentially | User decision. A parallel evaluation was rejected: the checks are cheap in-memory comparisons |
| `ICompletionCheck.CheckCompletion(CrawlContext)` returns a `CompletionResult` (completion flag and description). The crawl keeps the first reason (`Interlocked.CompareExchange`) and passes it to `IProgressHandler.OnCrawlFinished`; the return type of `CrawlAsync` does not change | User decision |
| `CrawlContext` gains a start timestamp (`Stopwatch.GetTimestamp()`) with the elapsed time, the errors, the visited set and `GetOrAddState<T>(object owner, Func<T> create)`; no cancellation token | User decision. Per-component state lives in the context, keyed by the component instance, so concurrent `CrawlAsync` calls on one crawler do not share state; rejected: a reset interface on stateful components |
| `IErrorHandler` is replaced by `IProgressHandler` with `OnCrawlStarted(CrawlContext)`, `OnPageFetched(FetchedPage, CrawlContext)` (each fetched page) and `OnCrawlFinished(CrawlContext, string reason)` (not called when the crawl throws); `ConsoleProgressHandler` writes to the console. `Crawler.Page` becomes the public `FetchedPage`; `CrawlResult` does not change | User decision: one handler for logging and errors; errors are not added to the crawl results |
| `ScopeFilter` is replaced by a composite filter built with `UrlFilterBuilder` (`AllowHttpOnly()`, `AllowHosts(...)`, `BlockHosts(...)`, `WithVisitedUrlFilter(IUrlNormalizer)`, `Build()`). Every filter must allow the URL; evaluation stops at the first rejection; the visited filter runs last | User decision |
| Whitelist and blacklist entries match host and port; an entry without a port matches the default port of the scheme. An empty whitelist allows every URL | User decision. Trade-off: no host list is needed for every crawl, but a missing whitelist means no host limit; a production version should ask the user to confirm (recorded in `README.md`) |
| The visited filter is mandatory: the `Crawler` constructor rejects a URL filter that does not include a `VisitedUrlFilter` | User decision: without it a site with cyclic links is crawled endlessly |
| The visited check moves into the visited filter. A Bloom filter variant (`BloomVisitedUrlFilter`, separate class) was benchmarked against it and removed: 15.66 ms vs 15.38 ms, 14.21 MB vs 12.34 MB on the test site | User decision |
| Each URL passes through the filter once: the start URL before it is queued (a rejected start URL is not crawled), each extracted link, and the final URL only when it differs from the requested URL | User decision |
| The filter interface becomes async (`ValueTask<bool>`) for a robots.txt filter. The robots.txt filter is a placeholder: per-host cache of `Lazy<Task<Rules>>`, no fetch, every URL allowed | User decision |
| Default crawler (`BuildDefault(allowedHosts, blockedHosts)`) and console host (`<start-url> [--allow <host[:port]>]... [--block <host[:port]>]...`): the start host is whitelisted, the only completion check is a 5-minute limit (no page limit); the console writes the start URL, whitelist, blacklist and time limit when the crawl starts | User decision |

## Phase 7 — Minor Fixes

**Status: complete.**

### Scope (stated by the user)

1. A host entry given as a URL (`--allow http://books.toscrape.com`) is rejected with a confusing message. Strip the scheme in the code.
2. The progress lines show elapsed time, the number of pages crawled so far and similar figures, without bloating the output.
3. The console host saves the final result to a file; the last message only says to check the file.

### Progress

- [x] Host entries accept a scheme and a trailing `/` (`http://books.toscrape.com`, `https://books.toscrape.com:8443/`); the scheme is stripped, so the entry matches as `host` or `host:port`. An invalid entry gives "'<entry>' is not a valid host. Expected a host with an optional port, for example example.com, example.com:8080 or https://example.com." without the "(Parameter 'entry')" suffix. Tests: 5 new valid cases (scheme, trailing slash, scheme with port), 2 new invalid cases (`https://`, URL with a path). Build: the 2 IDE0060 warnings of the robots.txt placeholder; 2 runs: 415 tests: 411 passed, 4 skipped, 0 failed. Checked in the console host with an `--allow` URL that has a path (message and usage, exit 1)
- [x] Error message examples use generic hosts (`example.com`, `example.com:8080`, `https://example.com`)
- [x] Progress line: `[hh:mm:ss, <n> crawled, <m> pending] <url>: <k> links` (or the error). `CrawlContext.PendingUrlCount` (URLs queued or being processed; the counter moved from a `CrawlAsync` local into the context, changed with internal `AddPendingUrl` / `RemovePendingUrl`; a private field because `Interlocked` needs one). The numbers are a snapshot taken when the line is built; with concurrent workers, lines can be written in a different order than they were built. Console host: results written to `crawl-results-<yyyyMMdd-HHmmss>.txt` in the current directory; stdout gets `<n> pages, <m> links. See <full path>`. `README.md` Output trade-off updated. Tests: `ConsoleProgressHandlerTests` page lines with the prefix and a new test with crawled pages and elapsed time; `CrawlAsync_PagesLinkingToEachOther_ReportsPendingUrlsWhileCrawlingAndNoneAtTheFinish`. Build: the 2 IDE0060 warnings of the robots.txt placeholder; 2 runs: 417 tests: 413 passed, 4 skipped, 0 failed. Checked by running the console host on a 3-page local site (progress lines, finish line, report line, file content)
- [x] `README.md` rewritten (user request): Building (SDK, `dotnet build`), Usage (arguments, host entries, 10-minute limit set by the user, output), Tests (`dotnet test`, coverage), Benchmarks (command and results), Project structure, Design decisions, Trade-offs (only real trade-offs; behaviour details moved to Usage and Design decisions). Benchmark `TestSiteCrawlBenchmarks` (laptop, i7-13700HX, local server): default components 41.24 ms, 108.30 MB; `CachingUrlNormalizer` 37.22 ms (0.91), 95.70 MB; `ScanningLinkExtractor` 21.66 ms (0.53), 27.94 MB; both 19.12 ms (0.47), 14.13 MB. `dotnet build` and the usage line of `dotnet run --project src/DungeonCrawler.Console` checked
### Decisions

| Decision | Rationale |
|---|---|

## Phase 8 — Mutation Testing

**Status: complete.**

### Scope (stated by the user)

- Add mutation testing to the solution, run it and look at the results.
- What to do with the surviving mutants is decided afterwards.

### Progress

- [x] Stryker.NET 5.1.0 as a local tool (`dotnet-tools.json` in the repository root, created by `dotnet new tool-manifest`); `tests/DungeonCrawler.Tests/stryker-config.json` (project `DungeonCrawler.csproj`, test runner `mtp`, reporters html, progress, cleartext); `StrykerOutput/` in `.gitignore`; `README.md` section "Mutation tests". Stryker warns that the MTP runner is in preview. Run 1 (command-line options): 454 mutants; 246 killed, 37 timeout, 50 survived, 19 no coverage, 27 compile errors, 75 ignored (block already covered); score 80.40 %, 3 min 33 s. Run 2 (config file): 240 killed, 47 timeout, 46 survived, same other counts; score 81.53 %, 4 min 8 s. The timeout count differs between runs
- [x] Tests for the reasonable surviving and uncovered mutants (user decision; no new tests for the builders, user decision): `CrawlerTests` connection dropped and body stalled longer than `RequestTimeout` while reading the body, for both link extractors (`TestCore` routes `MapAbortedHtml`, `MapStalledHtml`); `LinkExtractorTests` anchors at every position around the 16 KB read buffer boundary, an `href` longer than the read buffer, HTML ending inside an `href` attribute or an unquoted value, unsupported charset; `ScanningLinkExtractorTests` absolute link cached across origins and cleared by `Clear`; `UrlNormalizerTests` 4 percent-encoding cases; `AllowedHostsFilterTests` the invalid entry is named in the message; new `CompletionResultTests`. Not addressed: exception message texts, reason texts compared with the same property, guards whose next call throws the same exception, the `NEW ACHIEVEMENT!` line, `>=` of the time limit, mutants of the `CachingUrlNormalizer` fast path and the `ScanningLinkExtractor` buffer growth that do not change the result, the builders. 450 tests: 446 passed, 4 skipped, 0 failed (2 runs). Stryker: 274 killed, 34 timeout, 36 survived, 8 no coverage; score 87.50 % (was 80.40 % / 81.53 %)
- [x] `stryker-config.json`: `"ignore-methods": [ "*Exception.ctor" ]` (user decision): the arguments of exception constructors (message texts) are not mutated; the `throw` statements still are. 10 mutants ignored by the method filter. Stryker: 278 killed, 30 timeout, 27 survived, 7 no coverage; score 90.06 %
### Decisions

| Decision | Rationale |
|---|---|
| Stryker.NET 5.1.0 as a local tool with the MTP test runner, configured in `tests/DungeonCrawler.Tests/stryker-config.json` | TUnit runs only on Microsoft.Testing.Platform; the MTP runner of Stryker.NET is in preview |
| Exception constructors are excluded from mutation (`ignore-methods`) | User decision: the tests check exception types, not message texts |
| No new tests for the builders | User decision |

## Phase 9 — Post-development

**Status: in progress.**

### Scope (stated by the user)

- Changes after the mutation testing.

### Progress

- [x] `README.md` trade-off "Redirects followed by `HttpClient`": only the final URL of a redirect is filtered, so requests to the URLs in between, including blocked hosts, are still sent
- [x] `Crawler.FetchLinksFormPageAsync` takes the timeout token (`CancellationToken timeoutToken`) instead of the `CancellationTokenSource`
- [x] `AllowedHostsFilter` and `BlockedHostsFilter` look up hosts in a `HashSet<(string Host, int? Port)>` (`HostEntrySet`, which also parses the entries; `HostEntry` removed) instead of `Entries.Any(...)` (user decision). Benchmark of a full test-site crawl with temporary LINQ filters (`CachingUrlNormalizer`, `ScanningLinkExtractor`): 2 allowed / 10 blocked hosts 12.32 ms, 16.25 MB (LINQ) vs 10.51 ms, 10.63 MB (HashSet); 10 allowed / 100 blocked 12.76 ms, 16.09 MB vs 10.25 ms, 10.73 MB. The temporary filters and the benchmark were removed
- [x] `README.md` design decision "Filters": once the `robots.txt` filter is implemented, it should run after the visited-URL filter, so a link already seen is not matched against the rules again
- [x] The crawl channel carries normalized URL strings (`Channel<string>`); the crawler creates the `Uri` before each fetch, and the redirect check compares with the normalized string instead of normalizing the requested URL again. Benchmark of a full test-site crawl (`ScanningLinkExtractor`) against a temporary copy with the `Uri` channel: `UrlNormalizer` 15.23 ms, 29.30 MB (`Uri`) vs 14.61 ms, 28.64 MB (string); `CachingUrlNormalizer` 9.72 ms, 10.61 MB vs 10.08 ms, 10.79 MB
- [x] Single normalization evaluated and not adopted: the normalized URL passed to the filters (second `IUrlFilter` overload) and reused after the fetch. Benchmark (`CachingUrlNormalizer`, `ScanningLinkExtractor`): 10.29 ms, 10.75 MB (current) vs 10.04 ms, 10.71 MB. The temporary code was removed
- [x] After a completion check is met, URLs dequeued afterwards are not fetched: a stop flag (`isCompleted`, `Volatile`) is set with the completion reason and checked at the start of each item; pages already being fetched are finished. Phase 5 had chosen to crawl the URLs already queued
- [x] `CrawlerConfiguration` (`Models/`) holds `MaxDegreeOfParallelism` (default `Environment.ProcessorCount`, at least 1), `RequestTimeout` (default 10 seconds, positive) and `UserAgent` (not empty); they replace the public statics on `Crawler`. `CrawlerBuilder.WithConfiguration` (default configuration without the call), `BuildDefault(..., configuration)`; the console host passes a configuration, standing in for one read from a configuration service. Tests: `CrawlerConfigurationTests`; `CrawlerTests` with `MaxDegreeOfParallelism` 1 (page limit on the start page, queued URLs not crawled) and 2 (page in progress finished); all three fail without the stop flag. The user-agent and the two timeout tests pass their own configuration to the crawler (custom `UserAgent`; `RequestTimeout` 1 second) and use it in the server setup and the assertions; the test run takes about 3.5 s instead of about 12 s. `README.md` Concurrency, Soft limits and No retries updated. Build: the 2 IDE0060 warnings of the robots.txt placeholder; 461 tests: 457 passed, 4 skipped, 0 failed (3 runs)
- [x] `CrawlerTests` split (user decision): `CrawlerTests` (crawling, links, filters, redirects, arguments; 22 tests), `CrawlerFetchTests` (user agent, content types, error status codes, connection errors, timeouts; 10), `CrawlerCompletionTests` (page limits, completion checks, progress notifications; 11); shared `CrawlerTestsBase` (substitute progress handler, `CreateCrawler`, `CreateUrlFilter`). 461 tests: 457 passed, 4 skipped, 0 failed (2 runs)

### Decisions

| Decision | Rationale |
|---|---|
| Host filters use a `HashSet` lookup instead of LINQ | User decision after the benchmark: a full crawl is 14–17 % faster and allocates about 35 % less |
| Crawl channel carries normalized URL strings | User decision |
| No single normalization | User decision: no measurable gain with `CachingUrlNormalizer`, and the `Crawler` code is more complex |
| After completion, only pages already being fetched are finished; URLs still queued are not crawled. A separate stop flag | User decision |
| Crawler settings in `CrawlerConfiguration`, standing in for a configuration service; `MaxDegreeOfParallelism` is configurable so tests can run with 1 or 2 workers | User decision |
