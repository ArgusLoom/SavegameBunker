# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Working guidelines

Derived from [Andrej Karpathy's observations](https://x.com/karpathy/status/2015883857489522876)
on LLM coding pitfalls (MIT, via `andrej-karpathy-skills`). These bias toward caution over speed —
for trivial tasks, use judgment.

### 1. Think before coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them — don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

### 2. Simplicity first

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

### 3. Surgical changes

**Touch only what you must. Clean up only your own mess.**

- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it — don't delete it.
- Remove imports/variables/functions that YOUR changes made unused; leave pre-existing dead code alone.

The test: every changed line should trace directly to the user's request.

### 4. Goal-driven execution

**Define success criteria. Loop until verified.**

- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multi-step tasks, state a brief plan as `[step] → verify: [check]`. Strong success criteria let
you loop independently; weak criteria ("make it work") require constant clarification.

## Commands

```powershell
dotnet build SavegameBunker.sln                          # build
dotnet test SavegameBunker.sln                           # run the xUnit suite
dotnet run --project src/SavegameBunker.App                 # run the app
dotnet run --project src/SavegameBunker.App -- D:\retro.json  # run it against another games list
```

The v1 app is not in the tree. Its code is at the tag `v1.0.2`, which is never moved or deleted.

The app and the App tests run on Windows only (`net10.0-windows` + WPF). `dotnet build` also
works on Linux/macOS, because `Directory.Build.props` sets `EnableWindowsTargeting` — that checks
the compile, including XAML, but `dotnet run` still needs Windows. The Core tests and the V2 acceptance
suite are portable and also run on Linux (locally through `pwsh -NoProfile -File scripts/test-linux-leg.ps1`,
which runs them in the .NET SDK container). CI (`.github/workflows/test.yml`) runs on every push to
`dev/refactoring` and `main` and on pull requests to `main`, with the Core tests and the V2 acceptance
suite on `ubuntu-latest` and `windows-latest` and the App tests on `windows-latest`, and
`release.yml` calls it first, so a tag never ships while the suite is red. The test host has no
`SynchronizationContext`, so `Progress<T>` reports land on the thread pool and can arrive late —
assert settled state with `WaitForAsync`, not a snapshot right after a command finishes. `global.json` pins the
.NET 10 LTS SDK so a build does not silently pick up whichever other SDK (8/9/11) is also installed.

A `v*` tag releases through `release.yml`. The shipped exe is `SavegameBunker.exe`, one self-contained file.
Source files are checked out with LF (`.gitattributes`), because the line endings of multi-line string
literals reach the exe; the fixtures of the acceptance suite are never normalised. The download carries
`LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`, which the workflow puts together from `build/notices/` and the
license files of the restored packages: a new package or runtime pack needs its place in that step.

## Hard constraints

These constraints describe the app in `src/`. The `OD` numbers name owner decisions, listed in
`docs/DECISIONS.md`.

- **Exactly two shipped packages.** `src/SavegameBunker.App` carries exactly two shipped
  `PackageReference`s — WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2 — and no third; `src/SavegameBunker.Core`
  ships none. No DI container, no logging library, no serialization library, no auto-update framework.
  Trimming stays off. There are two exceptions. Build-only analyzers referenced with `PrivateAssets="all"`
  (BannedApiAnalyzers, OD3) never reach the output, because a ban list is enforced at compile time and
  ships nothing. Test-only packages (xUnit, Microsoft.NET.Test.Sdk, Microsoft.Extensions.TimeProvider.Testing)
  stay out of the shipped app. The rule protects control-flow readability, which a theme dictionary and a
  source generator do not threaten.
- **`SPEC.md` is the public specification.** Scope changes revise it, carrying the reasoning
  inline in the relevant section, and `docs/DECISIONS.md` is updated alongside when a design
  decision changes. During an active milestone the requirements file of the planning folder (see
  *Planning workflow*) holds that milestone's contract and wins where the two disagree.
- **The app does not touch the registry.** Launching, uninstalling and installation detection are
  deliberately out of scope; nothing reads `InstallLocation` or `UninstallString`. Do not add them back
  — every action is deliberately independent of whether a game is installed.
- **One catalog file, and none ships.** The app reads `games.json` beside the exe when no path is given on
  the command line. Where none is there, it writes the commented template `CatalogFile.SeedTemplate`. The
  download holds no `games.json`, so unzipping over an older folder never overwrites the user's list.
- **The catalog file is the configuration.** It holds `backupRoot` next to the games, and the
  .exe takes a catalog path on the command line (falling back to `games.json` beside itself).
  `backupRoot` is catalog-level, not machine-level, and stays in the catalog. Relative `backupRoot`
  resolves next to the catalog file. `%LOCALAPPDATA%\SavegameBunker\settings.json` holds machine-level
  preferences only: window state, the last catalog as a "Reopen" offer, `logLevel` (OD2, OD23, APP-09). A
  setting never chooses which catalog loads.
- **The backup destination is whatever folder the user chose, including one on the save data's own
  volume.** The chosen folder is honoured without comment — no warning fires, by design; see SPEC.md's *Backup destination* section for the reasoning. There must be
  no code path that refuses, redirects or silently relocates a backup based on where it points.
  `DriveType.Removable` is not a rule anywhere — external SSDs report as `Fixed`; volume type only
  picks a starting folder for the picker.
  One layout is refused (OD1, CAT-03): the backup root, a game's archive folder and a save folder must not
  be equal to, inside, or contain one another, compared on resolved paths. The volume rule above holds
  beside it: same volume is still fine.
- **Forward slashes are valid separators in every path in the catalog** and are the form the seeded
  template shows, because doubled backslashes are JSON's one real hand-editing hazard.
- **Absent and malformed `games.json` are different.** Absent → write a commented template and start
  empty. Malformed → report the error and leave the file untouched. Never overwrite a file the user
  may have hand-edited.

## Architecture (`src/`)

Two projects, one real boundary. `SavegameBunker.Core` (`net10.0`, no Windows or WPF API) holds the
engine; `SavegameBunker.App` (WPF) holds views, view models, `.resx` strings and the Windows-only
implementations of small Core interfaces (`WindowsPathCanonicalizer`, `KnownFolders`).

- **Wiring:** `EngineServices.Create(...)` is the one wiring function. App (`AppComposition`), the
  acceptance `V2Driver` and Core integration tests all build the engine through it. No DI container.
- **Disk mutations** go only through `IFileOperations`; `PhysicalFileOperations` is its one
  implementation. BannedApiAnalyzers enforce this, with the lists in `build/BannedSymbols.*.txt`.
  The same lists ban wall-clock reads (use `TimeProvider`), the registry, and `MessageBox` outside
  `StartupErrorBox`.
- **Outcomes:** services return typed results and `ErrorCode`s with parameters, never sentences.
  Text comes only from App's `Strings.resx`.
- **State:** `OperationQueue` is a single-slot runner; its current item is the UI state.
- **Restore order (OD13):** ask first, then `EnsureBackup`, then extract to a
  staging sibling, move the live folder aside, move the new one in, prove by content that the safety
  copy holds the aside folder, rename the aside folder to trash, and delete it;
  without that proof the aside folder stays and is named in the result.
  The swap runs at the resolved target of a linked save folder. A write-once journal is flushed
  after `EnsureBackup` and before the first restore mutation. The order stays load-bearing.

App architecture (Phase 7, PA-25):

- **App layers:** Views hold XAML and view-only code-behind; ViewModels name no WPF type (`ViewModelBoundaryTests`, BHV-UI-101); `Infrastructure` is the one folder that may name the dispatcher and other Windows types.
- **Commands:** `CommandGate` is the only command factory; a command that starts work asks `Gate.CanStart`, and every command raises its state again on each change of the queue. The queue stays single-slot and its current item is the UI state.
- **Dialogs:** one dialog at a time through the dialog host; nothing starts behind an open dialog (BHV-UI-235); a second question of the window (the close question) goes through `YieldingDialogs`.
- **Threads:** never read the disk on the UI thread, not even one folder; use the pattern of `ShellViewModel.ListThen` (thread pool, then one UI turn that re-checks catalog, version and `Gate.CanStart`).
- **Texts:** only from `Strings.resx`; a text that no decision worded is a marked draft listed in `docs/UI-SPEC.md` section 16. A failure goes to `StatusText` (red), a neutral message to the `Snackbar`.
- **Settings and log:** `settings.json` (`windowState`, `lastCatalog`, `logLevel`) never chooses which catalog loads and is never written when it does not parse; the log (`logs/savegamebunker.log`, 1 MB, 5 files) holds ids, paths, counts and codes, never file contents.
- **App tests:** wait for a state, never for a time; a view test asserts what the window shows; never assert a shown size above 1000 x 500; format expected dates and numbers with the app's own formatter (CI runs in en-US).

The engine slices were built in phases 3–5 and have all landed (2026-12-16): `V2Driver` reports no
slice "not implemented" any more, and `scripts/skip-allowance.json` allows no `pending:` skip.

## Conventions that differ from defaults

- **Everything written to disk is English** — code, comments, documentation, commit messages, UI
  strings, and the planning files. This holds regardless of the language the conversation
  is being held in; a German chat does not produce German files.
- Classes are `sealed` unless there is a reason not to be; file-scoped namespaces everywhere.
- XML doc comments on public types/methods, explaining *why*, referencing SPEC behaviour.

## Planning workflow

Planning is driven by GSD in a `.planning/` directory. From after v2.0.0 on it is local only and
git-ignored (owner decision 2026-12-29); up to that release it is still tracked. No tracked file may
depend on it: code, tests, shipped docs and the wiki must make sense without it. It holds:

- `.planning/ROADMAP.md` — milestone history and the active milestone, if any
- `.planning/STATE.md` — current position, carried-in concerns and triaged defects (Blockers)
- `.planning/REQUIREMENTS.md` — the contract of the active milestone
- `.planning/WISHLIST.md` — unordered pool of deferred ideas and accepted limitations worth
  revisiting; explicitly not a roadmap and not a commitment

Anything a reader of the public repository needs belongs in tracked files instead: behaviour in
`SPEC.md`, design reasoning in `docs/DECISIONS.md`, the window in `docs/UI-SPEC.md`, knowledge in
`docs/wiki/`, shipped changes in `CHANGELOG.md`, user-facing limitations in `README.md`.

## The Wiki

The project's accumulated knowledge lives in `docs/wiki/`. It is secondary to the code, the tests,
`SPEC.md` and `docs/DECISIONS.md`, and never overrides them.

- Read `docs/wiki/index.md` first on any question about behaviour or design.
- A behaviour change updates its test and its `BHV` entry in the same commit.
- The list of v1 tests stays complete: each one is ported or listed in
  `docs/wiki/behaviors/unmapped-v1-tests.md`. The tests themselves are at the tag `v1.0.2`.
- Run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes.
- The full rules (layout, frontmatter, page types, operations, lint) are in
  [`docs/wiki/about.md`](docs/wiki/about.md).
