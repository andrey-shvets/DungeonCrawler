# CLAUDE.md

Persistent instructions for Claude sessions working on this repository.

## Project Purpose

A web crawler written in C# as a practice exercise. The requirements, architecture and all design decisions live in [`docs/IMPLEMENTATION_PLAN.md`](docs/IMPLEMENTATION_PLAN.md).

## Tech Stack

| Area | Choice |
|---|---|
| Target framework | `net10.0` (LTS) |
| C# version | SDK default (C# 14) |
| SDK pin | `global.json`: `10.0.100`, `rollForward: latestFeature` |
| Nullable / implicit usings | Enabled |
| HTTP | `System.Net.Http.HttpClient` |
| HTML link extraction | `System.Text.RegularExpressions.Regex` |
| Test framework | **TUnit** (not xUnit, not NUnit) |
| Assertions | TUnit built-in assertions |
| Mocking | NSubstitute |
| Code coverage | Microsoft.Testing.Extensions.CodeCoverage (test project) |
| Benchmarks | BenchmarkDotNet |
| Analyzers | StyleCop.Analyzers, Microsoft.VisualStudio.Threading.Analyzers (`Directory.Build.Props`) |
| Package versions | Exact versions in `.csproj` files; `Version="*"` only in `Directory.Build.Props` |

## Repository Layout

```
CLAUDE.md
global.json
Directory.Build.Props
DungeonCrawler.slnx
docs/                             ← Claude-related documents (other than this file)
src/                              ← production projects
tests/                            ← test and benchmark projects
```

## Coding Conventions

- Follow `.editorconfig`; it is the authority on code style (e.g. `var` everywhere).
- One class per file; group classes into folders by component type, with namespaces matching folders.
- No class fields where avoidable; use private get-only auto-properties.
- Comments describing a type or member: only where needed, as XML doc comments that always include `<summary>` (plus `<param>`/`<returns>`). Other comments inside code are allowed where needed.
- File-scoped namespaces; `using` directives outside (before) the namespace declaration.
- Classes `sealed` by default.
- Async methods: `Async` suffix, `CancellationToken` as the last parameter.
- After each significant change, and before considering work finished, build and review all warnings and IDE messages (including code-style messages). Fix them where it makes sense; leave ones that only fire because code is still a stub.
- Do not mention phases anywhere in code, project files or config (including comments). Phases belong only in `.md` files.

## Development Workflow and Phase Rules

- Work is split into phases, each in a fresh Claude CLI session.
- **At the start of every session:** read `CLAUDE.md` and `docs/IMPLEMENTATION_PLAN.md`, establish the current phase, its scope, progress and outstanding work. Do not assume a previous phase is complete because a new session started.
- **Phase scope is agreed with the user at the start of that phase.** Do not propose, plan or guess future phases in advance.
- **Only the user declares a phase complete.** When the agreed scope is done, summarize and ask explicitly. Never start the next phase on your own.
- **Completed-phase documentation is immutable** in both `CLAUDE.md` and `docs/IMPLEMENTATION_PLAN.md`: do not modify, rewrite, reorganize, remove or reformat it. The only exception is explicit user authorization naming the phase and the permitted change. If you find an error in it, report it and ask.
- New phases are documented in new sections. The current unfinished phase may be updated freely.
- Scope control: do not implement future-phase functionality, expand scope, or make significant decisions without discussing with the user.
- Ask clarifying questions one at a time.
