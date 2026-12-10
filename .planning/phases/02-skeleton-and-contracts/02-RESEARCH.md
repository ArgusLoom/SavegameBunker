# Phase 2: Skeleton and contracts - Research

**Researched:** 2026-12-09
**Domain:** .NET 10 solution restructuring (Core/App split, strict build, build-only API bans), cross-cutting contracts (seam, outcomes, clock, cancellation, queue), acceptance-driver skeleton, cross-platform CI
**Confidence:** HIGH for everything measured this session or in `.planning/research/*` (executed on Windows 11 and in `mcr.microsoft.com/dotnet/sdk:10.0` on Ubuntu 24.04); MEDIUM for design recommendations (marked as such); LOW only where tagged `[ASSUMED]`

<user_constraints>
## User Constraints (from MILESTONE-CONTEXT.md)

No `CONTEXT.md` exists for this phase: the owner skipped `/gsd-discuss-phase` on purpose. `.planning/MILESTONE-CONTEXT.md` (all owner decisions made, section 6; external reviews worked in, section 8) is treated as the locked-decision document. The Phase-2-relevant text is copied below verbatim; nothing else in that file is relaxed.

### Locked Decisions

**Owner decisions (section 6) that bind this phase:**

- **OD3**: "Allow build-only analyzer packages (`PrivateAssets=all`, not shipped)? Rewords the rule to "exactly two *shipped* packages"." -> "**Yes** (phase 2, A3)"
- **OD4**: "**New design, preserved knowledge, reused leaves**: new architecture; v1 engine knowledge kept executable in the acceptance suite, the rest in the wiki; proven leaf code copied and adapted"
- **OD11**: "**Yes**: only engine tests ported, leaf reuse, two projects, no event reducer, journal for restore only, two value types, cross-AI review only for phases 2 and 5. **Revised after the review:** v1 stays in `legacy/` with `V1Driver` until the end of phase 5, as the tie-breaker when a v2 test fails"
- **OD13**: "**Ask first.** Then `EnsureBackup`, then the swap. A declined restore writes nothing, so restore never deletes an archive and needs no ownership model for its safety copy (C4)"
- **OD15**: "**No** (C1, C4): a safety copy is an ordinary backup; the restore result names it. v1 names stay readable"
- **OD17**: "**No. Focus on v2.** v1 gets no further investigation or fix for them; v2 closes both by design (C2, D5) and proves it with its own acceptance tests. Phase 1 runs against `v1.0.2`; a ported test that touches either case asserts v2's behaviour, tagged with the decision and skipped against `V1Driver`"
- **OD20**: "**No.** Restore probes readability first and stops before any write, naming the unreadable file; C4's "the partial archive stays" applies to the Backup button only (phases 2, 5)"
- **OD21**: "**`10.0-all`**, so a new SDK feature band cannot break a build nobody touched; A3 changes accordingly (phase 2)"
- **OD22**: "**One exempt file** wrapping `MessageBoxW` by P/Invoke, named in the ban-exemption allowlist test (phases 2, 3)"

**Engineering guardrails (section 2.2) that bind this phase:**

- "**New design, preserved knowledge, reused leaves** (section 6 OD4). *Architecture is new.* Contracts, engine structure, view models and state handling are written in the final design and never shaped by v1. *Proven leaf code is reused, not retyped* (R1): self-contained utilities, data files and XAML are copied and adapted to the new contracts. A leaf never dictates architecture."
- "**v1 stays beside v2 as a reference until the engine is complete** (section 6 OD11). Phase 1 runs while v1 is still in `src/`. Phase 2 moves the v1 app project to `legacy/` (never edited, excluded from the strict-build rules and from the v2 solution's product projects) and deletes `tests/SavegameBunker.Tests` after phase 1 has recorded its inventory and results. The acceptance suite (`tests/SavegameBunker.Acceptance`, created in phase 1) is kept. An architecture test forbids every v2 project from referencing `legacy/`. Phase 5's exit deletes `legacy/` and `V1Driver`. Tag `v1.0.2` remains the reference for every v1 citation."
- **Test status rule, phases 2-5:** "Every acceptance test runs against `V1Driver` and `V2Driver` and is reported in three buckets per driver: passed, pending, failed. Against `V1Driver` every test passes, except those changed by a decision (below), which are skipped there with the decision ID. Against `V2Driver` a test whose slice is not built yet is *pending*: it carries `[Trait("Slice", "backup")]` and the driver reports "not implemented" for that operation, which the test infrastructure turns into a skip with a reason. Failed is never acceptable at a phase exit; pending must be zero for the phase's own slice, and zero overall at phase 5's exit."
- "**Cross-cutting shapes are decided once, in phase 2**: cancellation, clock, typed outcomes, the filesystem seam, the operation queue contract, string ownership and the `V2Driver` skeleton. No later phase retrofits them; this is RETROSPECTIVE lesson 1."
- "Cross-AI plan review (`/gsd-review`) only for the two phases where a wrong design is expensive: phase 2 (contracts) and phase 5 (restore)."

**Workstreams A1-A4, B1-B4, D4 (contract part), R1 (as written in MILESTONE-CONTEXT section 3):**

- **A1** "**Two projects.** `SavegameBunker.Core` (`net10.0`, no Windows or WPF APIs: catalog, paths, planning, archive format, comparison, restore, journal, operation queue) and `SavegameBunker.App` (WPF, view models, views, composition root, and the Windows-only implementations of small Core interfaces such as Known Folders and shell open)."
- **A2** "**Architecture tests for project boundaries** (reflection over assembly references, no package): Core references no `System.Windows*`; no v2 project references `legacy/`. Assembly references cannot tell a permitted read from a forbidden write, so method-level rules live in A3."
- **A3** "**Build strictness and API bans.** `TreatWarningsAsErrors`, `AnalysisLevel=latest-all` (with a curated suppression list)" (superseded by OD21: `10.0-all`) "Banned-API lists per project (BannedApiAnalyzers, allowed by section 6 OD3) ban whole mutating overloads outside the single `IFileOperations` implementation, which is the one place allowed to call them: `File.Move`, `File.Delete`, `File.Replace`, the `File.Write*` family, `Directory.Move`, `Directory.Delete` (both overloads; an analyzer cannot ban only `recursive: true`), `ZipFile.Open`/`CreateFromDirectory` in create mode, plus `DateTime.Now` and `MessageBox` everywhere. View-model rules (no `System.Windows.Threading`/`System.Windows.Data`) use the same per-namespace or symbol-level mechanism, since view models and views share the App assembly. Each rule is proven by a deliberately noncompliant fixture build that must fail."
- **A4** "**CI** on every push to `dev/refactoring` and `main`, and on pull requests. Core tests and the acceptance suite against `V2Driver` on `ubuntu-latest` and `windows-latest` (Windows-only layout generators skip on Linux with a reason); the acceptance suite against `V1Driver` and the App tests on `windows-latest` only."
- **B1** "**Two value types where safety depends on them:** `GameId` (validated slug at construction, so a path can never escape `backupRoot`) and `ArchiveName` (parses and produces timestamp and kind, including the v1 name forms). Paths stay strings with validation at the boundary."
- **B2** "**Typed outcomes.** Services return data (`BackupOutcome { Archive, SkippedPaths, Kind }`, `RestoreOutcome`, error *codes* with parameters), never preformatted sentences and never `out` parameters. Message text is produced only in the App layer."
- **B3** "**Strings owned by the App layer** in a `.resx`."
- **B4** "**`TimeProvider`** (BCL) for every clock read and debounce. Tests use a fake clock instead of polling."
- **D4** "**Cancellation.** `CancellationToken` through every service from phase 2; restore honours it only at stage boundaries, never mid-swap."
- **R1** "Each copied file meets the v2 rules: strict build, typed outcomes, mutations only through `IFileOperations`, comments trimmed to the *why*. OS-dependent parts move behind a Core interface at once: `PathResolver` calls `KnownFolders.SavedGames` directly (`PathResolver.cs:69,145@v1.0.2`); the Known Folders P/Invoke lives in App and Core receives the resolved folder. Windows path semantics (drive letters, UNC) are tested on Windows; Linux `Path` behaviour is no oracle for a Windows catalog. The walk's exclusion logic for overlapping layouts is *not* copied (F1 makes it unnecessary)."

**Contract-defining workstreams the Phase 2 contracts must carry (C2, C4, D1, D3, E1, F1 mechanism):** verbatim in MILESTONE-CONTEXT sections C2, C4, D1, D3, E1 and F1; the parts this research relies on are quoted where used below.

**Process notes (ROADMAP Phase 2, from the roadmapper):** `/gsd-review` cross-AI review is required before execution (mutation inventory, ban-list completeness, `EnsureBackup`/`Snapshot`/`Diff`/queue contracts, `IPathCanonicalizer`). `legacy/` is never edited after the move. Fixture builds live outside the test project directory and outside the `.sln`. The Linux CI job names projects, not the solution. `OperationQueue` is fully implemented in this phase.

### Claude's Discretion

Everything the owner did not decide: the ban-list contents and syntax, which projects carry which ban files, the exemption mechanism, the guard-test designs, the shape of every contract type, sync versus async seam, the fault-wrapper construction, the exact leaf-copy scope, the plan/wave split, and the CI job layout. Section "Open Questions" lists the points where an owner glance is cheap and worthwhile.

### Deferred Ideas (OUT OF SCOPE)

- Everything owned by phases 3-9: catalog logic and the overlap rule (phase 3), manifest/archive writer/verifier/walk/legacy reader (phase 4), restore, journal and recovery (phase 5), design (6), view models and XAML (7-8), release (9). Phase 2 fixes the contracts and fakes they will implement; it implements none of their behaviour except `OperationQueue`.
- v2.1 items: mutation testing (Stryker.NET), SBOM, winget; Ludusavi online known-games source; High Contrast, screen-reader names, Alt access keys (MILESTONE-CONTEXT sections 6 OD7/OD10, 7).
- A DI container, a logging library, a serialization library, an auto-update framework, VSS, a content-addressed store (section 7, "Considered and rejected").
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| ARCH-01 | v1 app project lives in `legacy/` with its own `Directory.Build.props`; `tests/SavegameBunker.Tests` deleted after KNOW-06 | Move inventory (Runtime State Inventory); props layering and `.editorconfig` root isolation; `dotnet msbuild -getProperty` isolation test (Pattern 2, Code Examples) |
| ARCH-02 | Core (`net10.0`, no Windows API) and App (WPF) exist; architecture test on `System.Windows*` and `legacy/` references | Architecture Pattern 5 (csproj-parsing and reference-reflection guards); FixtureGen move |
| ARCH-03 | `TreatWarningsAsErrors` + `AnalysisLevel=10.0-all` for every v2 project with curated per-project suppressions | Strict-build findings; measured cost on Phase 1 test code (rule census); suppression table |
| ARCH-04 | BannedApiAnalyzers bans: mutating file/ZIP APIs, clock/delay, `MessageBox`, view-model namespaces, registry | Ban-list syntax findings; ban categories per project; time bans; registry ban measurement |
| ARCH-05 | Ban guards: entries resolve, default-deny completeness, exemptions allowlist, failing fixtures plus compliant control | Guard designs (reflection ID generator validated against Roslyn, 399-ID universe); fixture-build protocol |
| ARCH-06 | CI on push and PR; Core tests + `V2Driver` suite on both OSes; V1 suite and App tests on Windows | CI layout; Linux-leg measurement (3 failing Phase-1 self-tests); gate extension |
| ARCH-07 | Leaf code copied from `legacy/` and adapted; Known Folders resolved in App, data to Core; overlap-exclusion not copied | Leaf inventory with v1 line facts; `PathResolver` adaptation; `IPathCanonicalizer` |
| ARCH-08 | CLAUDE.md "exactly two shipped packages"; test-only exceptions incl. TimeProvider.Testing; drop stale "no async ZIP overload" sentence | ZIP async API measurement; exact CLAUDE.md lines to change |
| CONT-01 | `GameId` validates slug at construction | v1 `IdSlug` leaf (verbatim rule quoted below) |
| CONT-02 | `ArchiveName` parses/produces timestamp, kind, sequence; own comparer | Archive naming wiki facts; regex quoted below |
| CONT-03 | One `ArchiveEntryPath` validator and one `WindowsPathComparer` (NFC then case-insensitive) | Windows naming rules (Learn), Linux BCL measurements, ICU/InvariantGlobalization hazard |
| CONT-04 | Typed outcomes and error codes with parameters; `.resx` coverage test | Outcome pattern; resx traps (STACK finding 10) |
| CONT-05 | Every clock read, timer, delay through `TimeProvider`; `FakeTimeProvider` | TimeProvider ban list; FakeTimeProvider behaviour; version choice |
| CONT-06 | `CancellationToken` everywhere; cancellation helper to first-class `Cancelled`; cleanup with `CancellationToken.None` | Pattern 6 (cancellation boundary helper) |
| CONT-07 | Progress carries operation id, throttled at producer; synchronous `IProgress` double in Core tests | Pattern 7; `RecordingProgress<T>` already exists in Acceptance |
| CONT-08 | `IFileOperations` complete per reviewed mutation inventory plus shared-read open; fault wrapper with dead state | Mutation inventory table; fault-modes table; sync/async decision |
| CONT-09 | `IPathCanonicalizer`: App `GetFinalPathNameByHandle`; portable implementation for Core tests and `V2Driver` | STACK finding 7 (measured table); portable-implementation contract-test design |
| CONT-10 | `Snapshot`, `Diff`, `EnsureBackup` results, restore continuations; factory-only outcome creation | Contract sketches; OD20 `AllowPartial` choice; exhaustive-switch gate |
| CONT-11 | `OperationQueue` implemented; `EngineServices.Create` the one wiring function | Queue contract and test plan; facade shape |
| CONT-12 | `V2Driver` reports "not implemented" -> `pending:` skip | Driver skeleton; skip-gate extension; vocabulary additions |
</phase_requirements>

## Project Constraints (from CLAUDE.md)

Treated with the authority of locked decisions. The planner must verify each against the plans.

- **Everything written to disk is English** (code, comments, docs, commit messages, UI strings, `.planning/`).
- **Exactly two NuGet dependencies in the shipping app** (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2); no DI container, logging library, serialization library, auto-update framework; trimming stays off; test-only packages are the exception. (This phase rewords it per OD3/ARCH-08, see below; until the reword lands the analyzer is the one thing the sentence must be amended for.)
- **`SPEC.md` is the public specification**; scope changes revise it with reasoning inline, `docs/DECISIONS.md` alongside. A local `.planning/REQUIREMENTS.md` wins where the two disagree during a milestone; it is never committed (note: CLAUDE.md says "never committed"; the "Planning workflow" section says `.planning/` is now tracked, owner decision 2026-11-17, so the older sentence is itself stale; mention only).
- **The app does not touch the registry.** Nothing reads `InstallLocation` or `UninstallString`. ARCH-04 (amended 2026-12-09) turns this into a ban on `Microsoft.Win32.Registry`/`RegistryKey` in every v2 project.
- **One catalog file** `src/SavegameBunker/games.json` copied to build output (path changes to the v2 App project in phase 3; in phase 2 the v1 copy moves to `legacy/SavegameBunker/games.json` untouched). **The catalog file is the entire configuration** (OD2 revises this in phase 7, not here). **The backup destination is whatever folder the user chose** (OD1 narrows the overlap scope in phase 3, not here; the volume rule stays). Forward slashes valid in every catalog path. Absent and malformed `games.json` differ (seed vs report, never overwrite a hand-edited file).
- **Architecture:** hand-rolled MVVM; `App.OnStartup` is the only composition root; services stateless, no WPF; error contract (services never throw across their boundary, return `OperationResult`-style results); UI boundary through `IDialogService`; threading rules; destructive-operation order (safety backup -> extract to sibling -> remove old -> rename new; OD13 puts the confirmation before the safety backup in v2).
- **Conventions:** classes `sealed` unless there is a reason not to; file-scoped namespaces; XML doc comments on public types and methods explaining *why*, referencing SPEC behaviour.
- **Commands:** `dotnet build SavegameBunker.sln`, `dotnet test SavegameBunker.sln`, `dotnet run --project src/SavegameBunker` (these three command lines and the `games.json` path sentence must be updated by this phase because `src/SavegameBunker` moves).
- **CLAUDE.md sentence to drop (ARCH-08):** "`ZipFile.CreateFromDirectory` has no async overload, so `Task.Run` is the honest wrapper rather than a fake `async` signature." (Threading paragraph). Measured stale on .NET 10, see Standard Stack, finding "ZIP async".
- **The Wiki:** a behaviour change updates its test and its `BHV` entry in the same commit; a v1 test is never deleted without being ported or listed in `docs/wiki/behaviors/unmapped-v1-tests.md`; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes. Phase 2 deletes `tests/SavegameBunker.Tests`: lint must stay clean (the inventory reads the `v1.0.2` tag, so deletion from the working tree does not break it; Phase 1 recorded the results).
- **Planning workflow:** `.planning/` is tracked; code, tests and shipped docs never depend on it.

## Summary

Phase 2 is a restructure-plus-contracts phase with one big structural risk (a move that must keep the Phase 1 acceptance baseline green) and one big design risk (cross-cutting shapes that later phases cannot retrofit). The research found the toolchain behaviour is well understood and measured: BannedApiAnalyzers 5.6.0 does everything the plan needs but silently ignores non-resolving entries and accessor-form (`set_`) property IDs, so the three guards (entries resolve, default-deny completeness, exemptions allowlist) plus nested-`dotnet build` failing fixtures with a compliant control are not optional extras, they are what makes the bans real. `AnalysisLevel=10.0-all` plus `TreatWarningsAsErrors` builds the shipped stack cleanly after a short suppression list; the same setting on the Phase 1 test projects produces about 340 CA1707 (test-name underscores), 70 CA1849, 65 CA1515 and a long tail that needs a one-time cleanup-or-suppress task.

Three findings change the plan relative to the milestone text. First, **the existing Phase 1 `Acceptance` project does not pass on Linux today**: three of its own self-tests fail on `ubuntu-latest`-equivalent Linux (measured: "Failed: 3, Passed: 46, Skipped: 8, Total: 57"), because they assert Windows file-sharing and ACL behaviour. ARCH-06 cannot be met until those are platform-gated, and the Windows-literal Paths contract tests (backslashes, drive letters, UNC) cannot pass on Linux against a host-semantics resolver, so they need a new `windows-paths` platform capability (consistent with R1: "Windows path semantics ... are tested on Windows"). Second, **NFC normalization is a silent no-op under `InvariantGlobalization`** (measured: `NFD->NFC equals NFC: False` and `IsNormalized(NFC) of NFD: True` with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`), so `WindowsPathComparer` needs a canary test and an explicit `InvariantGlobalization=false`. Third, **the skip gate has no notion of which driver a `pending:` skip belongs to**: `scripts/check-test-skips.ps1` accepts a pending skip from any class and counts only `_V1` results, so a Linux job (which has no V1 results) and a V2-coverage floor need new parameters, and `pending:` must be restricted to `_V2` classes.

The recommended shape is: tracer first (move v1, create the four new projects, one path test passing on `V2Driver` through `EngineServices.Create` on both OSes), then strict build and ban proofs before any engine code, then value types and cross-cutting shapes, the `IFileOperations` seam with an async hand-written fault decorator, leaf copies, the Snapshot/Diff/EnsureBackup/RestorePlan contracts with factory-only outcomes, the fully implemented single-slot `OperationQueue`, and finally the `V2Driver` skeleton with CI and gate changes, ending in the required `/gsd-review` gate.

**Primary recommendation:** Build the tracer (move + skeleton + one Paths test green on `V2Driver` on Linux and Windows) as plan 1, put strict build and the three ban guards plus failing fixtures second and before any engine type exists, and decide the seam as an async `IFileOperations` with a hand-written counting decorator guarded by reflection; treat the Windows-literal Paths tests as a `platform: windows-paths` skip on Linux.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Value types (`GameId`, `ArchiveName`, `ArchiveEntryPath`, `WindowsPathComparer`) | Core | - | Pure, portable, used by backup, restore and tests on Linux |
| Typed outcomes, error codes, `Cancelled` mapping | Core | - | Services return data; no text (B2) |
| Message text for error codes (`.resx`, `Messages.Describe`) | App | - | B3: strings owned by App; coverage test lives in App.Tests (Windows) |
| `IFileOperations` interface, fault decorator, harness | Core (interface) / Core.Tests (decorator, harness) | - | Seam is a Core contract; fault injection is test infrastructure |
| `PhysicalFileOperations` (the one mutation implementation) | Core | - | Portable (`System.IO`); the only file allowed to call banned APIs; runs on Linux CI |
| `KnownFolderValues` data, `SHGetKnownFolderPath` P/Invoke | App (P/Invoke) | Core (receives data) | R1: Core never calls `Environment.GetFolderPath` |
| `IPathCanonicalizer` | Core (interface, portable impl) | App (Windows impl via `GetFinalPathNameByHandle`) | Windows API cannot live in Core |
| `PathResolver`, `PathCompare`, `IdSlug`->`GameId` | Core | - | Leaf copy; instance over `KnownFolderValues` |
| `Snapshot`, `Diff`, `EnsureBackup` results, `RestorePlan` (types) | Core | - | Contracts fixed now, logic in phases 4-5 |
| Engine facades (`ICatalogService`, `IBackupEngine`, `IStatusEngine`, `IRestoreEngine`), `EngineServices.Create` | Core | - | One wiring function used by App, `V2Driver`, Core tests |
| `OperationQueue` (single-slot runner, observer) | Core | App (observer bridge, phase 7) | Thread-agnostic, Linux-testable |
| `TimeProvider` consumption | Core | App (`TimeProvider.System` passed from `OnStartup`) | B4; bans enforce it |
| Single instance, pre-window `MessageBoxW` | App | - | OD22 exempt file; phase 3 uses it, phase 2 only fixes the rule |
| `V2Driver`, contract subclasses `*_V2`, pending helper | Test project `Acceptance` (net10.0) | - | Tests reference Core only; never App |
| Architecture/ban guards | Core.Tests (Linux-capable) | App.Tests (App-assembly checks) | Reflection and csproj parsing run on both OSes |

## Standard Stack

### Core (in-box, no package)

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| .NET SDK / TFM | SDK `10.0.400` pin, `rollForward: latestFeature`; `net10.0` (Core, tests), `net10.0-windows` (App, App.Tests, Acceptance.V1) | Build | [VERIFIED: global.json:2-3] `"version": "10.0.400"`, `"rollForward": "latestFeature"`; installed SDKs include 10.0.405 and 11.0.101, so the pin decides |
| `TimeProvider` (BCL) | .NET 8+ | Every clock read, timer, delay | [CITED: .planning/research/STACK.md section 3, measured] `FakeTimeProvider.Advance` fires timers and completes `Task.Delay` synchronously |
| `System.Text.Json`, `System.IO.Compression`, `IncrementalHash`, `Mutex` | in shared framework | later phases; Phase 2 defines types only | zero shipped packages added |
| `kernel32!CreateFileW` + `GetFinalPathNameByHandleW` via `[DllImport]` | OS | `IPathCanonicalizer` Windows implementation (App) | [CITED: STACK.md finding 7, measured Windows 11] `ResolveLinkTarget` is blind to links mid-path, case, 8.3 and `subst` |

### Build-only analyzer

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | 5.6.0 | RS0030/RS0031 symbol bans | Core and App; `PrivateAssets="all"`; build-only (OD3). [VERIFIED: nuget flat-container index, read 2026-12-09, latest stable `"5.6.0"`; MIT, developmentDependency per STACK.md] |

### Supporting (test-only)

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `xunit.v3.mtp-off` | 4.0.4 | Test framework with classic VSTest `dotnet test` | all new test projects; already used by Acceptance and Acceptance.V1 [VERIFIED: tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj: `<PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />`] |
| `xunit.runner.visualstudio` | 4.0.2 | VSTest adapter | same csproj: `Version="4.0.2"` |
| `Microsoft.NET.Test.Sdk` | 18.12.0 | Test host | same csproj: `Version="18.12.0"` (nuget now lists 18.13.0; stay on 18.12.0 for consistency with Phase 1, a Dependabot concern) |
| `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | `FakeTimeProvider` | Core.Tests, App.Tests, Acceptance (V2Driver needs a controllable clock). nuget lists 11.1.0 as newest; 10.x line newest is 10.11.1 [VERIFIED: nuget flat-container index 2026-12-09 `"10.11.1"`]. Stay on 10.x to match the .NET 10 LTS |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `10.0-all` | `latest-all` | rejected by OD21 |
| BannedApiAnalyzers | Custom Roslyn analyzer project; or reflection/IL-scan architecture tests only | BannedApiAnalyzers is the only mechanism owner approved (OD3). IL scans do not give compile-time feedback and miss method groups; keep the analyzer, add reflection guards for its blind spots |
| Hand-written counting decorator for `IFileOperations` | `DispatchProxy` | Recommended decorator: explicit, debuggable, async-return handling is trivial, a reflection guard proves it covers every interface member. `DispatchProxy` needs a public interface type and returns `object`, awkward for `Task` results. [ASSUMED design judgement, see A4] |
| Core hosts `Acceptance` references | App hosts V2 wiring | Tests must run on Linux, so Acceptance references Core only; never App |

**Installation (per project):**
```xml
<!-- Core and App, build-only -->
<PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="5.6.0" PrivateAssets="all" />
<!-- every test project (already in Acceptance*) -->
<PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
<PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
<!-- only where time is faked -->
<PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.11.1" />
```

**Version verification:** nuget flat-container index read 2026-12-09 (`curl https://api.nuget.org/v3-flatcontainer/<id>/index.json`): BannedApiAnalyzers newest `5.6.0`; `xunit.v3.mtp-off` newest `4.0.4`; `xunit.runner.visualstudio` newest `4.0.2`; `Microsoft.NET.Test.Sdk` newest `18.13.0` (project uses `18.12.0`); `Microsoft.Extensions.TimeProvider.Testing` newest `11.1.0`, newest 10.x `10.11.1`.

### Key measured findings the stack rests on (all executed; Windows 11 and Ubuntu 24.04 container, SDK 10.0.404/10.0.405)

**BannedApiAnalyzers behaviour** [CITED: .planning/research/STACK.md finding 1, measured 2026-12-08; re-confirmed this session for the accessor-form case]:

- The analyzer picks `AdditionalFiles` by file name `BannedSymbols.txt` / `BannedSymbols.*.txt` from any directory; a differently named file (measured: `common-bans.txt`) is silently ignored.
- An entry with no parameter list matches nothing when the method has parameters (`M:System.IO.Directory.Delete` did not flag `Directory.Delete("a")`). Every overload needs its own full doc-comment ID. An entry that resolves to nothing is silently ignored (no diagnostic); duplicates are RS0031.
- .NET 10 added overloads and the compiler picks them (`File.WriteAllBytes("a", [])` bound to `ReadOnlySpan<byte>`); the whole `ZipFile.*Async` family exists.
- Method groups and delegates are caught; property bans work (`P:System.DateTime.Now`); type and namespace bans fire at the use site (a bare `using` is not flagged); argument values cannot be banned.
- **Accessor-form IDs for property setters are silently ignored** [VERIFIED: measured this session in the ban-spike; prior research had listed accessor IDs as "the failing fixture decides"]. Property setters (for example `FileSystemInfo.LastWriteTime`) must be banned with the property ID `P:...`, which bans the getter too, or the type be banned wholesale; the default-deny guard must therefore classify properties, not accessors.
- Per-file exemption works through `.editorconfig` sections (`[PhysicalFileOperations.cs]` and `[{Views,Infrastructure}/**.cs]` both worked); generated code is analysed unless `dotnet_banned_api_analyzer.exclude_generated_code = true` is set in a `.globalconfig`.

**Reflection ID generator validated against Roslyn** [VERIFIED: scratch spike `id-spike/Program.cs` and `id-spike/ids.txt`, 399 IDs for `File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileSystemInfo`, `FileStream`, `ZipFile`, `ZipFileExtensions`, `ZipArchive`, `ZipArchiveEntry`, `Path`]: IDs generated by reflection (~40 lines: `M:Type.Name(ParamTypeIds)`, `#ctor`, ``` ``n ``` for generic methods, `@` for by-ref) were cross-checked against Roslyn's `DocumentationCommentId.CreateDeclarationId` for the same symbols; they agreed. Of the 399, 61 contain `Async` (for example `M:System.IO.Compression.ZipFile.CreateFromDirectoryAsync(System.String,System.String,System.Threading.CancellationToken)`).

**ZIP async (ARCH-08)** [VERIFIED: ids.txt lines containing `ZipFile.OpenReadAsync`, `ZipFile.OpenAsync`, `ZipFile.CreateFromDirectoryAsync`, `ZipFile.ExtractToDirectoryAsync`; STACK.md finding 5 lists `ZipArchive.CreateAsync`, `ZipArchiveEntry.OpenAsync`, `ZipFileExtensions.*Async`]: .NET 10 has async ZIP APIs with `CancellationToken` parameters. The CLAUDE.md sentence "ZipFile.CreateFromDirectory has no async overload" is stale on .NET 10. The behaviour of these APIs was confirmed to exist, not exercised; phase 4 decides sync-with-`Task.Run` versus async entry loops (cancellation at entry granularity, D4).

**Normalization and Windows names on Linux** [VERIFIED: executed this session in `mcr.microsoft.com/dotnet/sdk:10.0`, Ubuntu 24.04.5 LTS, SDK 10.0.404; output pasted]:

```
--- default (ICU present)
IsNormalized(NFC) of NFD: False
NFD->NFC equals NFC: True
OrdinalIgnoreCase e-acute vs E-acute: True
OrdinalIgnoreCase ss vs sharp-s: False
InvalidFileNameChars count: 2
GetFullPath(C:\a\b) = /w/C:\a\b
IsPathRooted(C:x) = False
Combine(base, C:x) = /base/C:x
--- DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
IsNormalized(NFC) of NFD: True
NFD->NFC equals NFC: False
```

Consequences: (1) with ICU, NFC then `OrdinalIgnoreCase` works on Linux; under `InvariantGlobalization` normalization silently does nothing, so `WindowsPathComparer` would treat NFC and NFD as different names with no error. (2) `Path.GetInvalidFileNameChars()` returns 2 characters on Linux (Windows returns 41), so `ArchiveEntryPath` must carry its own hard-coded Windows rule set and never call `Path.GetInvalidFileNameChars`. (3) `C:x`, `C:\a\b`, backslashes are ordinary characters on Linux, so Windows-literal assertions cannot be oracle-tested there.

**Windows naming rules** [CITED: learn.microsoft.com/en-us/windows/win32/fileio/naming-a-file, fetched 2026-12-09, page updated 2025-04-11]: reserved characters `< > : " / \ | ? *`; "Integer value zero"; characters 1 through 31; reserved names "CON, PRN, AUX, NUL, COM1, COM2, COM3, COM4, COM5, COM6, COM7, COM8, COM9, COM¹, COM², COM³, LPT1, LPT2, LPT3, LPT4, LPT5, LPT6, LPT7, LPT8, LPT9, LPT¹, LPT², and LPT³", "Also avoid these names followed immediately by an extension; for example, NUL.txt and NUL.tar.gz are both equivalent to NUL"; "Do not end a file or directory name with a space or a period"; the superscript digits are treated as digits by Windows and are reserved in every directory. Not on that page but needed for the validator: `COM0`/`LPT0` and `CONIN$`/`CONOUT$` are not in the list quoted above (the v1 `IdSlug` set also stops at COM1-9/LPT1-9); whether to add them is a conservative choice recorded as A6.

### Package Legitimacy Audit

> `gsd-tools query package-legitimacy check` accepts only `<npm|pypi|crates>` (measured this session: "Usage: ... <npm|pypi|crates>"), so it cannot check NuGet packages. The seam gap is recorded here. Status below rests on the nuget.org flat-container/registration metadata read this session plus the fact that every package is in `.planning/research/STACK.md` from official docs (xunit.net, Microsoft Learn, dotnet/roslyn).

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | NuGet | multi-year (versions through 5.6.0) | very high (Microsoft Roslyn analyzers) | github.com/dotnet/roslyn-analyzers (dotnet/roslyn) | OK (manual; [CITED: BannedApiAnalyzers.Help.md in dotnet/roslyn]) | Approved, build-only, `PrivateAssets=all` |
| `xunit.v3.mtp-off`, `xunit.runner.visualstudio` | NuGet | multi-year | very high | github.com/xunit/xunit | OK (manual) | Approved; already in the repo since Phase 1 |
| `Microsoft.NET.Test.Sdk` | NuGet | multi-year | very high | github.com/microsoft/vstest | OK (manual) | Approved; already in the repo |
| `Microsoft.Extensions.TimeProvider.Testing` | NuGet | since .NET 8 | high | github.com/dotnet/extensions | OK (manual) | Approved, test-only |

**Packages removed due to SLOP verdict:** none (the NuGet seam could not run; no package was discovered via WebSearch).
**Packages flagged SUS:** none. Because the seam could not return `OK`, the strict reading of the package-name provenance rule gives these names `[CITED]`, not `[VERIFIED: npm registry]`; all five are named in official documentation and already restore in this repository (the three xunit/test-SDK ones since Phase 1), so no `checkpoint:human-verify` is requested, except for `Microsoft.Extensions.TimeProvider.Testing` and `BannedApiAnalyzers`, which are new to the repo: the planner should add one confirmation line to the `/gsd-review` package (A1).

## Architecture Patterns

### System Architecture Diagram

```
                         ┌───────────────────────── dotnet build (strict: 10.0-all, TWAE) ──────────────────────────┐
                         │  BannedApiAnalyzers (RS0030) reads build/BannedSymbols*.txt  ── fails on any ban hit     │
                         └──────────────────────────────────────────────────────────────────────────────────────────┘

 Acceptance contracts (engine-neutral, Phase 1)            Core (net10.0, Linux+Windows)                       App (net10.0-windows)
 ┌──────────────────────────┐                      ┌────────────────────────────────────────┐          ┌──────────────────────────┐
 │ PathsContract_V2 ...     │   IEngineDriver      │ EngineServices.Create(                 │          │ App.OnStartup (only      │
 │ (concrete subclasses)    │──► V2Driver ────────►│   KnownFolderValues, AppLocations,     │◄─────────│  composition root)       │
 │ + PathsContract_V1 (Win) │                      │   IFileOperations, IPathCanonicalizer, │          │  - SHGetKnownFolderPath  │
 └──────────────────────────┘                      │   TimeProvider)                        │          │  - GetFinalPathNameBy... │
        │ pending: slice=X op=Y                    │   ├─ PathResolver / GameId / names     │          │  - MessageBoxW (OD22)    │
        ▼ (Assert.Skip)                            │   ├─ ICatalogService  (shape only)     │          │  - Messages (.resx)      │
 scripts/check-test-skips.ps1                      │   ├─ IBackupEngine    (shape only)     │          └──────────────────────────┘
 (vocabulary + allowance + V2 floor)               │   ├─ IStatusEngine    (shape only)     │
                                                   │   ├─ IRestoreEngine   (shape only)     │
 Core.Tests                                        │   └─ OperationQueue   (implemented)    │
 ┌─────────────────────────────────┐               └─────────────┬──────────────────────────┘
 │ FaultInjectingFileOperations    │  wraps                      │ every mutation
 │ (counts [Mutating], dead state) │◄───────── IFileOperations ◄─┘ (async; reads pass through uncounted)
 │ architecture + ban guards       │                             │
 └─────────────────────────────────┘               ┌─────────────▼──────────┐
                                                   │ PhysicalFileOperations │  the ONE exempt file (RS0030 = none)
                                                   │ (retry on sharing viol)│  P/Invoke inventory test lists the rest
                                                   └────────────────────────┘
```

### Recommended Project Structure

```
SavegameBunker.sln
Directory.Build.props              # repo-wide, NON-strict: EnableWindowsTargeting only
global.json  .gitattributes  .editorconfig(root=true, formatting only)
build/BannedSymbols.Mutations.txt  BannedSymbols.Time.txt  BannedSymbols.Registry.txt  BannedSymbols.Ui.txt ...
src/
  Directory.Build.props            # imports root, then strict props (TWAE, 10.0-all)
  .editorconfig                    # root=false; analyzer severities; RS0030=error; the exemption sections
  SavegameBunker.Core/             # net10.0; Io/ Paths/ Names/ Outcomes/ Contracts/ Queue/ Engine/
  SavegameBunker.App/              # net10.0-windows WPF; Platform/ Properties/Strings.resx
tests/
  Directory.Build.props  .editorconfig        # strict + test suppression list
  SavegameBunker.Core.Tests/       # net10.0 (architecture + ban guards, seam, harness, queue)
  SavegameBunker.App.Tests/        # net10.0-windows
  SavegameBunker.Acceptance/       # net10.0 (+ V2Driver, *_V2 classes, references Core)
  SavegameBunker.Acceptance.V1/    # net10.0-windows (references legacy)
  fixtures/api-bans/{Violating,Compliant}/   # NOT in the sln, NOT inside any test project dir
legacy/
  Directory.Build.props            # chained to ROOT only (no strict props live at the root)
  .editorconfig                    # root = true (blocks inheritance)
  SavegameBunker/  SavegameBunker.FixtureGen/   # git mv, frozen
```

### Pattern 1: Props layering so strictness cannot reach `legacy/` (and cannot silently vanish)

**What:** MSBuild uses the nearest `Directory.Build.props` walking upward and stops at the first one; it does not merge. Today the repo has exactly one, at the root (measured `dotnet msbuild ... -getProperty` result below). Put only the non-strict `EnableWindowsTargeting` at the root, put strictness in `src/Directory.Build.props` and `tests/Directory.Build.props`, each importing the root with `GetPathOfFileAbove`, and give `legacy/` its own file chained to the root only. Then `legacy/` is isolated by construction and the planner can prove it with a test.
**When to use:** ARCH-01 and ARCH-03.
**Evidence:** `dotnet msbuild src/SavegameBunker/SavegameBunker.csproj -getProperty:EnableWindowsTargeting -getProperty:TreatWarningsAsErrors` printed `"EnableWindowsTargeting": "true", "TreatWarningsAsErrors": "false"` [VERIFIED: executed this session, SDK 10.0.405]. `-getProperty` works, so the isolation test can be `dotnet msbuild legacy/SavegameBunker/SavegameBunker.csproj -getProperty:TreatWarningsAsErrors -getProperty:AnalysisLevel` asserting `false` and empty, run from Core.Tests.
**Example:**
```xml
<!-- src/Directory.Build.props (tests/Directory.Build.props is the same plus nothing else) -->
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
  <PropertyGroup>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>10.0-all</AnalysisLevel>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true'">
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>
</Project>
<!-- legacy/Directory.Build.props -->
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
</Project>
```
Source: [CITED: .planning/research/STACK.md "Installation" section: "`Directory.Build.props` lookup stops at the first file found walking up ... chain it explicitly with `GetPathOfFileAbove`"]. Note `GetPathOfFileAbove` called with a start directory one level up is the documented idiom; the planner should verify the exact relative-start expression with `-getProperty` in Wave 1 (A5).

`.editorconfig` has the same "closest wins, `root = true` stops" semantics: `legacy/.editorconfig` with `root = true` isolates v1 even if a future repo-root `.editorconfig` gains analyzer severities; `src/.editorconfig` and `tests/.editorconfig` carry the analyzer sections. The repo has no `.editorconfig` today [VERIFIED: `ls -a` of repo root this session, no `.editorconfig`].

### Pattern 2: Tracer-first skeleton

**What:** Before any engine code, one Paths test (recommended `Forward_and_back_slashes_resolve_identically`, BHV-PATHS-001, **but it is Windows-literal, see Pitfall 1**: for the tracer use a host-neutral test or the forward-slash-only theory) passes on `V2Driver` through the real wiring on both OSes, with the skip gate and `Core -> Acceptance` reference proven in CI.
**Why:** it forces the project graph, the `V2Driver` construction through `EngineServices.Create`, the Linux job, the gate extension and `InternalsVisibleTo`/visibility decisions to be right once, before 15 types depend on them.

### Pattern 3: Contracts public, implementations internal

Core exposes `public` contracts (`EngineServices`, facade interfaces, outcome records, value types, `IFileOperations`, `IPathCanonicalizer`, `OperationQueue`) and keeps implementations `internal sealed`, with `InternalsVisibleTo("SavegameBunker.Core.Tests")` only. `Acceptance` (V2Driver) sees only the public surface, which is exactly the property the acceptance suite is meant to have. [ASSUMED design recommendation, A7] CA1515 (types can be internal) is suppressed only in App.

### Pattern 4: `IFileOperations` shape (the single seam)

Recommended contract (async; every counted member marked; one uncounted read member required by CONT-08):

| Member | Counted? | Used by (phase) | Notes |
|--------|----------|-----------------|-------|
| `CreateDirectory(path)` | yes | backup, restore, journals dir (4,5) | idempotent |
| `WriteNew(path, bytes)` | yes | catalog seed (3) | fails if exists (never overwrite a hand-edited catalog) |
| `WriteDurable(path, bytes)` | yes | journal (5), temp file for catalog/settings write (3,7) | create/truncate, write, `Flush(true)` |
| `ReplaceFile(temp, target)` | yes | catalog (3), settings (7) | `File.Replace` semantics |
| `PublishNew(from, to)` | yes | backup publish (4) | file move, fails if `to` exists |
| `MoveDirectory(from, to)` | yes | restore aside / in (5) | bounded retry on sharing violation only (RST-12, D5), delays via `TimeProvider` |
| `DeleteFile(path)` / `DeleteDirectory(path)` | yes | stale staging, cleanup, picker delete (4,5,8) | directory delete clears read-only attributes, never follows reparse points (RST-12) |
| `CreateArchive(staging, ArchivePayload, progress, ct)` | yes (one call) | `ArchiveWriter` (4) | mechanical ZIP writing only; manifest bytes produced from what was packed (BAK-02) via a callback in the payload |
| `ExtractArchive(archive, destDir, ExtractionPlan, progress, ct)` | yes (one call) | restore staging (5) | never extracts `.savegamebunker/`; applies manifest mtimes |
| `CopyNew(from, to)` | yes | archive relocation (7) | fails if exists |
| `AppendLine(path, text)` | yes | file log (7) | logger receives the unwrapped instance |
| `OpenSharedRead(path)` | **no** | walk, verifier, hashing (4) | `FileShare.ReadWrite | FileShare.Delete`; CONT-08 puts it on the seam because the writable-stream bans also catch shared-read opens |

Rules: every member carries exactly one of `[Mutating]` / `[ReadOnly]` (own attribute); a reflection guard asserts both that every member is marked and that the decorator forwards and counts each `[Mutating]` member. This is the mutation inventory the `/gsd-review` must check against phases 3-8 (catalog seed/write, backup staging/publish/cleanup, restore, journal write/delete, relocation copy, archive delete, settings write, log append). [CITED: .planning/research/ARCHITECTURE.md section 4.1, extended with `WriteNew` and `OpenSharedRead`]

**Sync versus async (decision for the plan):** make every member `Task`/`ValueTask`-returning. Reason: the bounded retry on a sharing violation needs a delay, `Thread.Sleep` is banned, and `Task.Delay(TimeSpan, TimeProvider, ct)` is async; `CreateArchive`/`ExtractArchive` take `CancellationToken` and `IProgress` anyway. Sync members wrapped in `Task.CompletedTask` cost nothing. [ASSUMED, A4]

### Pattern 5: Fault wrapper (call-index injection with a dead state)

[CITED: ARCHITECTURE.md section 4.3, retained] `FaultInjectingFileOperations(IFileOperations inner, FaultPlan plan)` in `Core.Tests`, a hand-written decorator with a `CallLog` (method + paths):

| Mode | Simulates | Behaviour |
|------|-----------|-----------|
| `FailBefore(n)` | ordinary I/O error, process alive | throw `IOException` instead of calling inner |
| `CrashAfter(n)` | kill after call n returned | call inner, then enter dead state |
| `Tear(n)` | torn write | call inner, truncate the produced file/folder partially, then dead |
| `CancelAfter(n)` | user cancel at a boundary | call inner, then cancel the test's `CancellationTokenSource` |

The dead state is load-bearing: after a crash fault every later call throws `SimulatedCrash`, so the engine's own catch-all and rollback cannot touch the disk and the directory is exactly what a killed process would leave. A harness helper loops `n = 1, 2, 3 ...` until the operation completes without hitting the fault, asserting an oracle after each run; its own self-test runs on a trivial operation so the dead-state behaviour is proven before real engine code depends on it (plan order item). The wrapper counts only `[Mutating]` members; `OpenSharedRead` passes through. The logger gets the unwrapped instance so log appends never shift indices.

### Pattern 6: Cancellation boundary helper (CONT-06)

One static helper `Cancellable.Run(ct, Func<CancellationToken, Task<T>> body, Func<T> onCancelled)` (name free) that catches `OperationCanceledException` whose token is the caller's and returns the operation's first-class `Cancelled` outcome. Rules: services never throw across their boundary; cleanup after cancellation runs with `CancellationToken.None`; restore checks the token only at stage boundaries. [CITED: ARCHITECTURE.md section 10 phase 2 item 4; MILESTONE-CONTEXT D4]. The App-side consequence: an exception escaping an `AsyncRelayCommand` surfaces on the UI thread, so handlers must not throw (CLAUDE.md, Threading).

### Pattern 7: Progress (CONT-07)

`OperationProgress` record carries `OperationId`, phase, bytes done/total, and throughput inputs; producers throttle (by `TimeProvider` timestamp, so tests control it); consumers ignore reports whose id is not current. Core tests use a synchronous recording `IProgress<T>`: the framework `Progress<T>` posts to the thread pool in a test host without a `SynchronizationContext` and arrives late (CLAUDE.md note). `RecordingProgress<T>` already exists in the acceptance project (`tests/SavegameBunker.Acceptance/World/RecordingProgress.cs`: "Records progress reports on the calling thread"); move or link it, do not rewrite it.

### Pattern 8: Contract sketches (shape only; logic is phases 4-5)

[CITED: ARCHITECTURE.md sections 5.1, 5.2, 6.1, 7.1, 9; OD20 decision added by this research]

```csharp
public sealed record Snapshot(string Root, Presence Presence, ImmutableArray<FileEntry> Files,
    ImmutableArray<string> EmptyDirectories, ImmutableArray<UnreadablePath> Unreadable);   // Unreadable is data; "access denied" is never "empty"
public static class Diff { public static DiffResult Compare(Snapshot baseline, Snapshot live, DiffOptions o); } // pure; one WindowsPathComparer

public abstract record EnsureBackupResult   // sealed-record union, private ctors, factory methods only
{   // Created | Reused | Partial | NothingToProtect | Failed(code, params)  incl. Failed(AllUnreadable)
    public static EnsureBackupResult Created(ArchiveRef a) ...   // a fake cannot fabricate Reused without an archive
}
public sealed record EnsureBackupOptions(bool AllowReuse, bool AllowPartial);
```

**OD20 as a contract field:** `EnsureBackupOptions.AllowPartial` is `true` for the Backup button and `false` for restore's safety copy; restore additionally probes readability first and stops before any write, naming the file. This makes "C4: the partial archive stays applies to the Backup button only" a parameter, not a convention. [ASSUMED mapping of OD20 onto the record, A8; the decision text itself is locked.]

Restore's gate lives in one place: `result switch { Created or Reused or NothingToProtect => Continue, _ => Stop }`; with `TreatWarningsAsErrors` an added case without handling is a build error (exhaustive `switch` expression over a sealed hierarchy; confirm with a fixture in the plan).

`RestorePlan` (operation id, save folder, staging and aside folder names, safety archive) is a record fixed now; phase 5 adds the journal and the recovery table. Facade interfaces (`ICatalogService`, `IBackupEngine`, `IStatusEngine`, `IRestoreEngine`) get their member lists now, every method taking `CancellationToken`, returning typed outcomes, and never throwing.

### Pattern 9: `OperationQueue` (CONT-11, fully implemented)

[CITED: ARCHITECTURE.md section 7.1] A single-slot runner, not a FIFO: `Current` (immutable state with a monotonically increasing `Version`), `TryStart(OperationRequest)` (rejected with `Busy` when a user operation runs), `CancelCurrent()`, `Drained`, and an `IOperationObserver` (`StateChanged`, `GameCompleted`) called from any thread, serialised, in order. Kinds: `StatusSweep` (background class) and user operations `Scan`, `Backup`, `Restore`, `BulkBackup`, `BulkRestore`, `Recovery`, `CatalogWrite`. A user operation pre-empts a running sweep (cooperative cancel, re-queued after). A bulk run is one operation with a current-game field and an `AwaitingConfirmation(gameId)` state; per-game confirmation is an awaitable callback, never `GetResult()` on a worker thread. `cancelRequested` is state; a restore past its boundary reports `Finishing`. Core tests are deterministic: `TaskCompletionSource` gates, a recording observer, `FakeTimeProvider`; no UI thread, no sleeps.

### Pattern 10: Architecture and guard tests (reflection and csproj parsing, no package)

All in `Core.Tests`, locating the repo by walking up from `AppContext.BaseDirectory` to `global.json` [CITED: STACK.md finding 12]:

1. Core references no `System.Windows*`/`PresentationFramework`/`PresentationCore`/`WindowsBase`; also parse `Core.csproj`: `TargetFramework` without `-windows`, no `UseWPF`, no `ProjectReference` to App (compiler metadata lists only assemblies actually used, so assert on text too).
2. No v2 csproj has a `ProjectReference` under `legacy/` except `Acceptance.V1`.
3. Shipped-package set: `PackageReference`s without `PrivateAssets="all"` in `src/**/*.csproj` equal `{WPF-UI, CommunityToolkit.Mvvm}`.
4. Ban-list guards: (a) every non-comment line of every `BannedSymbols*.txt` is in the reflection-generated ID universe; (b) default-deny: every public ctor/method/property of `File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileSystemInfo`, `FileStream`, `ZipFile`, `ZipFileExtensions`, `ZipArchive`, `ZipArchiveEntry` (and `StreamWriter`, `Path.GetTempFileName`) is in a read-only allowlist or in a ban list, so a future SDK overload fails the test instead of slipping through; (c) exemptions: parse every `.editorconfig` under `src/` and `tests/`, collect sections that set `RS0030.severity` to `none`, assert they equal the allowlist; (d) P/Invoke inventory: scan v2 sources for `DllImport`/`LibraryImport`/`extern` and assert (file, entry point) pairs equal an allowlist (`SHGetKnownFolderPath`, `CreateFileW`, `GetFinalPathNameByHandleW`, `MessageBoxW`), because P/Invoke bypasses every symbol ban (`MoveFileExW`, `DeleteFileW` would be invisible to the analyzer).
5. Conventions: every non-abstract, non-static class in Core is `sealed`.
6. Seam guard: every `IFileOperations` member is `[Mutating]` or `[ReadOnly]`; the decorator implements and counts each `[Mutating]` one.
7. `.resx` coverage (App.Tests, Windows): every error-code enum member has a `Strings` entry and no entry is unused (STACK finding 10; the class must be `public`, checked-in `PublicResXFileCodeGenerator` designer, `NeutralLanguage` en).
8. Contract completeness for `_V2`: mirror `ContractCompletenessTests` (below) for exactly one `<Contract>_V2` subclass per contract.

### Pattern 11: Failing-fixture proofs (nested `dotnet build`)

[CITED: STACK.md finding 1; measured on Windows and Linux] An xUnit test starts `dotnet build <fixture>.csproj --nologo -v:q` as a child process and asserts exit code `!= 0`, `error RS0030` and the banned symbol text, then builds `Compliant` and asserts exit code `0` (the control proves the failure came from the ban, not from a broken fixture). Rules: fixtures **outside** any test project directory (the default `Compile` glob would otherwise compile the violation into the test itself) and out of the `.sln`; one violating line per rule, asserting `File.cs(line` plus the symbol so removing one list entry fails the test; one fixture per syntax category (member without parameters, member with parameters, method group, property get, property set via property ID, type, namespace, constructor, generic if any, time APIs, registry type, `MessageBox`, the exempt-file positive control that compiles cleanly); the fixture imports the same `BannedSymbols*.txt` and the same `.editorconfig` sections as the real project but not the exemption section. The fixture directory needs its own `Directory.Build.props` (not `tests/`'s, whose test-noise suppressions would mask analyzer behaviour) that imports the root and sets the Core-equivalent strict properties. Cost: both builds together about 3-4 seconds warm. The first run restores packages, so CI must have restored before the test runs, or the fixture build needs network (the existing nuget cache step covers it).

### Anti-Patterns to Avoid

- **Entry without parameter list** (`M:System.IO.Directory.Delete`): matches nothing; generate IDs by reflection.
- **Banning accessors** (`M:...set_LastWriteTime(...)`): silently ignored; ban `P:` IDs.
- **A seam of only mutations plus ad hoc `File.Open` reads in Core**: the writable-stream bans (`File.Open*`, `File.OpenHandle`, `FileStream` ctors) also catch shared-read opens, so reads must be on the seam (CONT-08) or Phase 4 will suppress a ban.
- **Putting strict props at the repo root**: `legacy/` would need to opt out; keep strictness in `src/` and `tests/` props.
- **Letting a test project reference App**: Linux cannot run it (App is `net10.0-windows`); `Acceptance` references Core only.
- **Multi-targeting `Acceptance`** (ARCHITECTURE.md suggestion): superseded by the actual Phase 1 split (`Acceptance` net10.0, `Acceptance.V1` net10.0-windows); keep the split.
- **Comparing paths with host `Path` behaviour** for Windows catalogs; **sorting archive names as strings**.
- **A single `Write` of everything into the seam test** or a generic step executor (rejected, MILESTONE-CONTEXT section 7).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Fake clock with timers | Own `TimeProvider` subclass | `FakeTimeProvider` (test-only package) | `ITimer` semantics and `Task.Delay` integration are the hard part; measured behaviour exact at the due time |
| Symbol bans | Custom analyzer or text scans | BannedApiAnalyzers + the three guards | OD3; text scans miss method groups and overloads |
| Documentation-comment IDs for the ban list | Hand-typed IDs | Reflection generator (validated against Roslyn) | silent no-match on typos; .NET 10 adds overloads |
| Resolving junction/`subst`/8.3/case | `ResolveLinkTarget`, `Path.GetFullPath` | `GetFinalPathNameByHandle` in App behind `IPathCanonicalizer` | measured blind spots of `LinkTarget` |
| Unicode normalization | Manual NFC tables | `string.Normalize(NormalizationForm.FormC)` plus an ICU canary test | works with ICU; silent no-op under InvariantGlobalization |
| Windows device-name/char rules | `Path.GetInvalidFileNameChars()` | One hard-coded `ArchiveEntryPath` validator | 2 chars on Linux vs 41 on Windows |
| Skip classification | Ad hoc `Skip=` strings | `scripts/check-test-skips.ps1` vocabulary | closed vocabulary already enforced in CI |
| Package for architecture tests | NetArchTest / ArchUnitNET | reflection + `System.Xml.Linq` csproj parsing | rules are assembly-, project- or file-level; the analyzer does method level |
| State machine beside the queue, generic step executor | custom | single-slot `OperationQueue` | rejected in MILESTONE-CONTEXT section 7 |

**Key insight:** every "mechanical" rule in this phase fails silently if mis-specified (a misnamed ban file, a typo'd ID, an unmarked mutator, an exemption added in a second file, an NFC no-op). The deliverable is not the rule but the proof that the rule fires.

## Runtime State Inventory

> Phase 2 moves `src/SavegameBunker` to `legacy/` and deletes `tests/SavegameBunker.Tests`. A grep finds files, not runtime state; each category is answered explicitly.

| Category | Items Found | Action Required |
|----------|-------------|-----------------|
| Stored data | None. The app stores no database keys; `games.json` and user archives are user data not keyed by a project path. The Acceptance fixtures (`tests/SavegameBunker.Acceptance/Fixtures/**`, SHA-256 manifest) do not mention project paths in their bytes. | none (verified by `grep -rln "src/SavegameBunker"` over `.github`, `scripts`, `*.csproj`, `*.sln`, `*.props`, `CLAUDE.md`, `README.md`: no data store) |
| Live service config | None. No external service holds the path. GitHub branch protection or required-check names (not in git) may name job ids from `test.yml`: renaming the job `test` to e.g. `test-windows` changes the check name. | owner check in the repository settings before renaming jobs [ASSUMED: unknown, A9]; safest: keep a job named `test` for Windows |
| OS-registered state | None for the app (it is not installed). Developer machines: `.vs/` (untracked) caches solution paths; stale `bin/`/`obj/` of the old `src/SavegameBunker` location remain on disk (untracked, git-ignored `bin/`, `obj/` at `.gitignore:2-3`). | none beyond a clean build; mention `git clean`-free removal of stale `src/SavegameBunker/bin|obj` is optional |
| Secrets/env vars | None; CI uses no secrets for build/test. `GITHUB_ACTIONS` drives `ContinuousIntegrationBuild`. | none |
| Build artifacts / installed packages | (1) `.github/workflows/test.yml` line 51 and `release.yml` line 57 cache keys hash `src/SavegameBunker/SavegameBunker.csproj`; `release.yml` line 80 reads `<Version>` from it and line 104 publishes it. (2) `SavegameBunker.sln` project entry `src\SavegameBunker\SavegameBunker.csproj`. (3) `tests/SavegameBunker.Acceptance.V1/...csproj` line 20, `tests/SavegameBunker.FixtureGen/...csproj` line 20 and `tests/SavegameBunker.Tests/...csproj` line 19 reference `..\..\src\SavegameBunker\SavegameBunker.csproj`. (4) CLAUDE.md lines 60, 61, 75, 87 and README.md lines 178, 204 name `src/SavegameBunker`. (5) `.temp/*.ps1` local scratch scripts (untracked) reference `src\SavegameBunker\bin\...`. (6) `wiki-lint.yml` path filters mention `src/**` (still valid: v2 lives there). | code edits only (no data migration): repoint 3 csproj references, the sln entry, 3 workflow lines, CLAUDE.md and README commands; leave `.temp/` alone |

**Wiki and lint:** wiki citations of v1 code use `path@v1.0.2` and are checked against the tag with `git ls-tree` (`scripts/lint-wiki.ps1:442`, `$tagSourceForm = '^[\w./-]+(#L\d+(-L\d+)?)?@v1\.0\.2$'` at line 71), and no wiki page links to `src/` or `tests/` by relative Markdown link (grep of `docs/wiki` for `](../src/` and `](../tests/` this session: no hits). Moving the project therefore does not break lint. 61 wiki pages mention `src/SavegameBunker` in prose or tag citations; these are historical and stay.

## Common Pitfalls

### Pitfall 1: The Paths contract is Windows-literal; Linux cannot be an oracle
**What goes wrong:** On Linux the V2 resolver (host `Path` semantics, a copy of v1) resolves `%DOCUMENTS%\The Witcher 3` to `<documents>\The Witcher 3` with a literal backslash while the contract expects `Path.Combine(documents, "The Witcher 3")`. Tests with drive letters (`@"D:\SomeGame\saves"`, `@"C:\somewhere\else"`), UNC (`@"\\server\share\saves"`) fail the same way. Measured: `GetFullPath(C:\a\b) = /w/C:\a\b`, `IsPathRooted(C:x) = False` on Linux.
**Why it happens:** `PathsContract` was ported from v1 tests that only ever ran on Windows (`tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs` lines 182, 287, 403-404, 419 contain `C:\`, `D:\`, `\\server\share`).
**How to avoid:** Add a `windows-paths` capability to `PlatformCapabilities` in `scripts/test-vocabulary.psd1` (currently `@('symlink', 'junction', 'deny-acl', 'file-lock', 'cloud-placeholder', 'known-folder')`, line 8) and have each Windows-literal Paths test skip with `platform: windows-paths <detail>` on non-Windows (the file already uses this idiom: `Assert.Skip("platform: known-folder Documents does not resolve on this machine")`, PathsContract.cs:564). Rule of thumb for classification: any backslash, drive letter or UNC literal in the test or its template argument. The 7 BHV-IDS tests and forward-slash tests stay live on Linux. This is the R1 rule applied, not a loophole; the Windows leg proves every test.
**Warning signs:** a Linux V2 run with failures in `PathsContract_V2` that pass on Windows.

### Pitfall 2: Phase 1's own self-tests fail on Linux
**What goes wrong:** `dotnet test tests/SavegameBunker.Acceptance -c Release` on Linux: "Failed: 3, Passed: 46, Skipped: 8, Total: 57" [VERIFIED: executed this session in `mcr.microsoft.com/dotnet/sdk:10.0`]. Failing: `LayoutGeneratorSelfTests.A_generator_that_changes_a_folder_by_path_refuses_one_outside_a_temp_root` ("PlatformNotSupportedException : Deny ACEs are only built on Windows."), `LayoutGeneratorSelfTests.WriterOpenFile_refuses_a_reader_that_shares_only_read_as_v1_does_and_admits_one_that_shares_writes` ("No exception was thrown" where `IOException` was expected) and `TempRootSelfTests.Dispose_records_a_held_file_as_a_leftover_instead_of_throwing` (empty collection). The sharing tests encode Windows share-mode semantics.
**How to avoid:** a Wave 1 task gates these three behind `platform:` skips (`file-lock`, `deny-acl` or the new `windows-paths`-style capability; a Windows-only guard via `OperatingSystem.IsWindows()` returning the `Capabilities.Reason(...)` form). Fixture integrity passed on Linux, so the byte-exact corpus is fine.
**Warning signs:** the Linux job red on its first run.

### Pitfall 3: Misnamed or unresolved ban entries look like "no bans"
**What goes wrong:** (see Standard Stack, measured): a list file not named `BannedSymbols*.txt` is ignored; an ID that resolves to nothing is ignored; an accessor ID is ignored.
**How to avoid:** guards 4a-4c plus fixtures. **Warning signs:** a fixture that compiles when it should not.

### Pitfall 4: Fixture builds that compile into the test project or inherit the wrong props
**What goes wrong:** a fixture under a test project dir is globbed in; a fixture under `tests/` inherits `tests/Directory.Build.props` (test-noise suppressions) and `tests/.editorconfig`.
**How to avoid:** `tests/fixtures/api-bans/` has its own `Directory.Build.props` and `.editorconfig` (`root = true`) replicating Core's analyzer setup; exclude from the sln; assert a positive control builds.

### Pitfall 5: ICU absent -> NFC no-op
**What goes wrong:** `ubuntu-latest` normally has ICU, but a container image with `InvariantGlobalization` (or `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`) makes `Normalize` return the input unchanged with no exception [VERIFIED: measured above].
**How to avoid:** set `<InvariantGlobalization>false</InvariantGlobalization>` explicitly in Core and test projects, and add a canary test (`"e\u0301".Normalize(FormC) == "\u00e9"`) that fails loudly; the unit tests of `WindowsPathComparer` already exercise it, but the canary names the cause. Whether the GitHub `ubuntu-latest` image ships ICU is [ASSUMED], A10 (the SDK container did).

### Pitfall 6: `V2Driver` pending skip happens after arrange
**What goes wrong:** a contract builds a `TestWorld` (creating directories under a temp root) before its first driver call, then `Assert.Skip` throws mid-test; the world's cleanup must still run. xUnit v3 `Assert.Skip` throws a dedicated exception that the framework converts into a skipped result; `IAsyncLifetime.DisposeAsync` and `using` blocks still run.
**How to avoid:** `Pending.Op(Slice, "op")` is the only way V2Driver reports unimplemented; its format is exactly `pending: slice=<Slice> op=<Operation>` because the gate regex is `^pending: slice=(\w+) op=\w+$` (check-test-skips.ps1:178): operation names must be `\w+` (no dots, no spaces).

### Pitfall 7: The skip gate cannot tell drivers apart
**What goes wrong:** the gate accepts a `pending:` skip in any class (it validates only the slice) and counts only `_V1` results: `$isV1 = $class.EndsWith('_V1', ...)` (line 136), `-MinV1Results` (line 38). A Linux run has zero `_V1` results, so `-MinV1Results 1` would fail it; a V1 class accidentally reporting `pending:` would pass the gate.
**How to avoid:** extend the script: (a) `pending:` allowed only in classes ending `_V2` (mirror of the decision rule at lines 160-161); (b) `-MinV2Results` floor; (c) Linux job passes only `-MinV2Results`, Windows passes both; (d) self-test fixtures under `scripts/fixtures/check-test-skips/` for each new rule (existing fixtures: `bad-pending-over-allowance`, `good-pending-allowed-slice`, ... follow that pattern) and `skip-allowance.json` (`{ "pendingAllowedSlices": [] }`) set to the unbuilt slices (`Catalog`, `Backup`, `Status`, `Scan`, `Restore`), shrinking each phase (`Paths` never pending; the `Slice` enum is `Paths, Catalog, Backup, Status, Scan, Restore` [VERIFIED: IEngineDriver.cs:11-18]).

### Pitfall 8: Restructure breaks the Phase 1 baseline silently
**What goes wrong:** after the move, `Acceptance.V1` builds against the old path, or a stale `bin/obj` hides a broken reference.
**How to avoid:** the first plan's verify step is `dotnet build SavegameBunker.sln` clean plus `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` green plus `pwsh scripts/check-test-skips.ps1 -MinV1Results 1` green, run from a fresh clone state (or after deleting `bin`/`obj` of moved projects).

### Pitfall 9: Strict build on test projects floods with noise
**What goes wrong:** measured on `Acceptance`+`Acceptance.V1` with `AnalysisLevel=10.0-all` (warnings only, tests paths; the build log prints each line twice, so halve the counts): CA1707 340 (underscores in test names), CA1849 70 (sync file calls in async tests), CA1515 65, CA1307 20, CA2007 17, CA1062 15, then CA1812, CA1034, CA1032, CA1031, CA2000, CA1822, CA1816, CA1716 (a handful each). [VERIFIED: executed this session, `dotnet build tests/SavegameBunker.Acceptance.V1 -p:AnalysisLevel=10.0-all -p:TreatWarningsAsErrors=false`, filtered to `tests\` paths]
**How to avoid:** `tests/.editorconfig` suppresses CA1707, CA1515, CA2007, CA1062 for tests (naming and library-API rules that do not apply to test code); decide per rule for CA1849/CA1307/CA1031/CA2000/CA1812/CA1034/CA1032/CA1822/CA1816/CA1716 whether to fix or suppress with a one-line reason; budget a dedicated task. Test code is held to TreatWarningsAsErrors too (ARCH-03 "every v2 project").

### Pitfall 10: ZIP entry time is not the manifest time
`ZipArchive.CreateEntry` reads the wall clock for the default entry time (measured, STACK.md): the writer must always set `LastWriteTime`, and Phase 2's seam doc for `CreateArchive` must say so. Not Phase 2 code, but the `ArchivePayload` contract must carry the time to set.

### Pitfall 11: Intermittent v1 test blocks CI
`MainViewModelBusyTests.Two_overlapping_row_backups_keep_the_window_gated_until_the_last_one_finishes` (STATE.md open concern) lives in `tests/SavegameBunker.Tests`, which this phase deletes; the concern ends with the deletion. Until the deletion lands, a red CI with only this failure is a re-run.

## Code Examples

### Ban-file wiring (Core and App)
```xml
<!-- src/SavegameBunker.Core/SavegameBunker.Core.csproj -->
<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="5.6.0" PrivateAssets="all" />
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)../../build/BannedSymbols.Mutations.txt" />
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)../../build/BannedSymbols.Time.txt" />
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)../../build/BannedSymbols.Registry.txt" />
</ItemGroup>
```
Source: [CITED: STACK.md finding 1: "`BannedSymbols.txt` and `BannedSymbols.*.txt`, from any directory"; file names must match that pattern]. App additionally gets `BannedSymbols.Ui.txt` (`N:System.Windows.Threading`, `N:System.Windows.Data`, `T:System.Windows.MessageBox`). Test projects get only `BannedSymbols.Registry.txt` (registry ban "in every v2 project without exception", ARCH-04); they legitimately call the mutating APIs to build layouts.

### Ban entries (syntax categories)
```
# BannedSymbols.Mutations.txt  (generated by reflection, one full ID per overload)
M:System.IO.Directory.Delete(System.String)                         ;Use IFileOperations
M:System.IO.Directory.Delete(System.String,System.Boolean)          ;Use IFileOperations
M:System.IO.Compression.ZipFile.CreateFromDirectoryAsync(System.String,System.String,System.Threading.CancellationToken) ;Use IFileOperations
P:System.IO.FileSystemInfo.LastWriteTime                            ;property ID, never the set_ accessor
T:System.IO.FileStream                                              ;type ban; reads go through IFileOperations.OpenSharedRead
# BannedSymbols.Time.txt
P:System.DateTime.Now ; P:System.DateTime.UtcNow ; P:System.DateTime.Today
P:System.DateTimeOffset.Now ; P:System.DateTimeOffset.UtcNow
M:System.Threading.Tasks.Task.Delay(System.TimeSpan) ... (each overload without a TimeProvider)
M:System.Threading.Thread.Sleep(System.Int32) ...
M:System.Diagnostics.Stopwatch.GetTimestamp ... M:System.Diagnostics.Stopwatch.StartNew
# BannedSymbols.Registry.txt
T:Microsoft.Win32.Registry
T:Microsoft.Win32.RegistryKey
```
(one entry per line with `;message`; real files are generated, the above shows categories). Registry-ban measurement: a project referencing `Microsoft.Win32.Registry.CurrentUser` got an assembly reference to `Microsoft.Win32.Registry`, and a project without it listed only `System.Runtime`, `System.Console` [VERIFIED: executed this session, net10.0-windows scratch project]. A second layer is therefore available and cheap: an architecture test asserting no v2 assembly references `Microsoft.Win32.Registry` (reflection over `GetReferencedAssemblies()`), covering `Registry.GetValue`-style calls the symbol ban might miss through unusual members.

### `.editorconfig` severities and the single exemption
```ini
# src/.editorconfig
[*.cs]
dotnet_diagnostic.RS0030.severity = error
[SavegameBunker.Core/Io/PhysicalFileOperations.cs]
dotnet_diagnostic.RS0030.severity = none
[SavegameBunker.App/{Views,Infrastructure}/**.cs]
dotnet_diagnostic.RS0030.severity = none
```
Source: [CITED: STACK.md "Installation": `.editorconfig` section globs verified]. Note the App `Views`/`Infrastructure` exemption turns off **all** RS0030 there, including the mutation bans, so it is a second member of the exemption allowlist with an architecture rule that App folders `Views`/`Infrastructure` may not call mutation APIs (or: split the Ui list so the exemption only disables the Ui ban list; RS0030 is a single rule id, so the split is not possible with one analyzer; handle via the "App does not call mutation APIs at all" source scan, see Open Question B). **OD22's `MessageBoxW` wrapper uses P/Invoke, not `System.Windows.MessageBox`, so it needs no RS0030 exemption at all; it is named in the P/Invoke inventory allowlist instead.** [ASSUMED interpretation, A3]

### Pending skip helper for `V2Driver`
```csharp
// tests/SavegameBunker.Acceptance/Driver/Pending.cs (shape)
internal static class Pending
{
    public static T Op<T>(Slice slice, string op) { Assert.Skip($"pending: slice={slice} op={op}"); throw new UnreachableException(); }
}
```
`Assert.Skip` is xUnit v3 (`xunit.v3.mtp-off` 4.0.4). The exact format matches the gate regex `^pending: slice=(\w+) op=\w+$` [VERIFIED: scripts/check-test-skips.ps1:178]. `Slice` renders as `Paths`/`Catalog`/... via `ToString()`.

### Contract completeness for `_V2` (mirror)
```csharp
// V1 form to mirror: ContractCompletenessTests.FindProblems(contracts, candidates) in tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs
// "every public abstract contract needs exactly one <Contract>_V1 subclass in this assembly and at least one test"
// V2: the same with suffix _V2 and the Acceptance assembly as the candidate set.
```
Generalise `FindProblems` with a suffix parameter and move it to the `Acceptance` assembly, rather than copying it, since both suffix checks then share one tested implementation (and the guard's own self-tests, lines `A_contract_without_a_v1_subclass_is_reported` etc., carry over).

### Isolation test for `legacy/`
```csharp
// Core.Tests: run "dotnet msbuild legacy/SavegameBunker/SavegameBunker.csproj -getProperty:TreatWarningsAsErrors -getProperty:AnalysisLevel"
// assert TreatWarningsAsErrors == "false" and AnalysisLevel is empty/absent.
```
[VERIFIED: `-getProperty` output format measured this session, see Pattern 1]. Runs on Windows only if the legacy project needs the Windows targeting pack (set `EnableWindowsTargeting` is in the root props, so it also evaluates on Linux).

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| `ZipFile.CreateFromDirectory` has no async overload; wrap in `Task.Run` | `ZipFile.*Async` family, `ZipArchive.CreateAsync`, `ZipArchiveEntry.OpenAsync` with `CancellationToken` | .NET 10 [VERIFIED: ids.txt 61 Async entries] | CLAUDE.md sentence stale (ARCH-08); CA1849 under `10.0-all` points at them; phase 4 decides |
| xunit 2.9.3 + SkippableFact | `xunit.v3.mtp-off` 4.0.4 with `Assert.Skip` | Phase 1 | `pending:` skips are native |
| `latest-all` | `10.0-all` | OD21 | feature-band bumps cannot break the build |
| Hand-rolled clock interface | `TimeProvider` (.NET 8+) | .NET 8 | `FakeTimeProvider` replaces polling |
| Default `xunit.v3` (MTP v2) | `xunit.v3.mtp-off` | .NET 10 SDK refuses VSTest under MTP | keep `mtp-off` until no VSTest project remains (v2.1) |

**Deprecated/outdated:** `Environment.GetFolderPath`/`GetEnvironmentVariable`/`ExpandEnvironmentVariables`/`AppContext.BaseDirectory` in Core (R1/ARCHITECTURE 8.1: banned in Core so Linux paths never leak in); `DateTime.Now`; `MessageBox`.

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | The five NuGet packages are legitimate and current (the `package-legitimacy` seam does not support NuGet; verdict is manual, based on official docs and registry metadata) | Package Legitimacy Audit | A typosquat would ship build-only code; low (all already named in official docs/research, three already restore) |
| A2 | The `Views`/`Infrastructure` `.editorconfig` exemption (RS0030 = none) can stay without letting App mutation APIs through; mitigated by a source scan | Code Examples | Mutations hidden in App views bypass the seam; owner/reviewer to confirm approach (Open Question B) |
| A3 | OD22 is satisfied by a P/Invoke `MessageBoxW` wrapper file named in the P/Invoke inventory allowlist (no RS0030 exemption needed, because it does not touch `System.Windows.MessageBox`) | Code Examples, Pattern 10 | If the owner meant an RS0030 exemption entry, the allowlist test needs one more row; trivial |
| A4 | Async seam with a hand-written counting decorator (reflection-guarded) beats `DispatchProxy` | Pattern 4/5 | A different shape would be re-done in phase 4/5; reviewable in `/gsd-review` |
| A5 | The exact `GetPathOfFileAbove` relative-start expression for the chained `legacy/` props is correct as written | Pattern 1 | Props not chained; caught by the `-getProperty` isolation test in Wave 1 |
| A6 | Adding `COM0`, `LPT0`, `CONIN$`, `CONOUT$` to the reserved-name set is the conservative choice (the Learn page quoted lists COM1-9/LPT1-9 and superscripts only) | Standard Stack | Over-rejecting an archive entry named `COM0` (harmless) vs under-rejecting; owner could prefer the exact page list |
| A7 | Core types public, implementations internal with `InternalsVisibleTo(Core.Tests)` only | Pattern 3 | If `V2Driver` needs an internal, visibility is widened later; low |
| A8 | OD20 maps onto an `EnsureBackupOptions.AllowPartial` field | Pattern 8 | The `/gsd-review` may prefer a separate method; contract-level rename only |
| A9 | Required-status-check names in GitHub branch protection (not in git) may depend on the `test` job id | Runtime State Inventory | Renaming the job could leave a required check pending; keep the Windows job named `test` |
| A10 | The GitHub `ubuntu-latest` image ships ICU, so NFC works there (the SDK container did) | Pitfall 5 | Comparer silently weak on CI; mitigated by `InvariantGlobalization=false` and the canary |
| A11 | Moving `tests/SavegameBunker.FixtureGen` to `legacy/SavegameBunker.FixtureGen` is acceptable (it only runs with v1; ARCH-02 allows only `Acceptance.V1` to reference `legacy/`) | Project Structure, Open Question C | Owner may prefer a named exception instead; wiki prose and the Fixtures README mention the old path |
| A12 | The tracer should use a Paths test that is host-neutral (the first theory is forward-slash only) | Pattern 2 | Tracer fails on Linux for a reason unrelated to the plumbing |
| A13 | `Core` exposes a public `Paths` member on `EngineServices` (not in ARCHITECTURE.md section 9's four-interface list) so the Paths slice has a route through `EngineServices.Create` | Pattern 8 | Alternative: V2Driver news `PathResolver` directly, which breaks "one wiring function" for the Paths slice |

## Open Questions (RESOLVED)

1. **A. Windows-literal Paths tests on the Linux leg**
   - What we know: R1 says Linux `Path` is no oracle; measured proof above; 36 Paths tests of which an estimated 15-20 contain backslash/drive/UNC literals (not counted exactly).
   - What's unclear: exact classification, and whether the owner wants any Linux assertion of Windows semantics.
   - Recommendation: `platform: windows-paths` skips on Linux (above). The Windows leg proves all. No further Windows-semantic model in Core.
   - RESOLVED: recommendation adopted in plan 02-15 (Task 2 classifies the tests exactly).

2. **B. Which projects get which ban files, and "v2 project" scope**
   - What we know: ARCH-04 registry ban applies "in every v2 project without exception"; mutation/time/`MessageBox`/UI bans are meant for Core and App.
   - Recommendation: registry ban in Core, App, Core.Tests, App.Tests, Acceptance, Acceptance.V1; mutation and time bans only in Core and App; UI bans in App only; `legacy/` and its moved FixtureGen get none. The App `Views`/`Infrastructure` exemption plus a source scan "no mutation API in App at all" closes the gap A2.
   - RESOLVED: recommendation adopted in plan 02-03 (per-project ban wiring).

3. **C. FixtureGen**: move into `legacy/` (recommended, honours ARCH-02's letter) or keep with a named exception. Owner glance (cheap).
   - RESOLVED: move into `legacy/`, adopted in plan 02-14 (A11); the named-exception alternative stays open to `/gsd-review`.

4. **D. Seam read member**: confirm `OpenSharedRead` on `IFileOperations` as an uncounted `[ReadOnly]` member (CONT-08 says it is on the interface; ARCHITECTURE.md argued reads stay off it). RESOLVED by CONT-08 text and carried into plan 02-08; flagged because it changes the counting rule.

5. **E. `ArchivePayload` and manifest production inside `CreateArchive`**: the exempt file must stay mechanical while BAK-02 requires the manifest to describe the bytes actually packed. Proposed: the payload carries per-entry openers and a callback that builds the manifest bytes from the packed (length, SHA-256) results. Review in `/gsd-review`; phase 4 implements.
   - RESOLVED: payload-callback design adopted in plan 02-08 (seam contract); phase 4 implements the callback.

6. **F. TimeProvider.Testing version**: 10.11.1 (recommended, matches LTS) versus 11.1.0 (newest). Cosmetic.
   - RESOLVED: 10.11.1, adopted in plan 02-02.

7. **G. Leaf-copy scope in this phase**: copy `PathResolver`, `PathCompare`, `IdSlug` (-> `GameId`) now (needed by the Paths slice and Phase 2 exit); defer `DirectoryWalk`/`ReparseFile` rules, `known-games.json`, the wiki-URL builder, size/elapsed formatters, icons and styles to the phases that consume them (4, 7, 8) unless a plan wants them as copy-only tasks. ARCH-07 lists all of them; `ROADMAP` Phase 2 success criterion lists only "engine-side leaves". Recommendation: copy only the engine-side leaves that have a consumer in Phase 2 plus those needed by `V2Driver`; record the rest as "copy when first consumed" in the plan.
   - RESOLVED: plans 02-07, 02-09 and 02-10 copy the leaves ARCH-07 lists for this phase (plan 02-09: known-games table and wiki-URL builder with their leaf-copy tests); their scope is fixed by those plans' `files_modified`.

8. **H. Wiki lint effect**: none expected (tag-based citations); verify with `pwsh scripts/lint-wiki.ps1` at the end of Wave 1.
   - RESOLVED: the lint run is an automated check in plans 02-04, 02-13, 02-14 and 02-15.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK | build/test | yes | 10.0.405 (also 8.0.428, 9.0.321, 11.0.101); `global.json` pins `10.0.400` `latestFeature` | - |
| Docker | Linux-leg measurement and local reproduction of the Linux job | yes | 29.10.1 | `ubuntu-latest` CI only |
| `mcr.microsoft.com/dotnet/sdk:10.0` | Linux leg | yes (pulled) | SDK 10.0.404, Ubuntu 24.04.5 LTS | - |
| PowerShell 7 | `scripts/*.ps1` | yes | 7.7.1 | - |
| git | move (`git mv`), lint (`git ls-tree v1.0.2`) | yes | 2.56.1 | - |
| NuGet (nuget.org) | restore of new analyzer and test packages | yes (flat-container reachable) | - | - |
| Windows runner (`windows-latest`) | V1/App tests, layout generators | CI only | - | - |

**Missing dependencies with no fallback:** none. **Note:** the Docker SDK image has ICU; it is not byte-identical to `ubuntu-latest`, so one Linux CI run is the real proof.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xunit.v3.mtp-off 4.0.4 (VSTest via `Microsoft.NET.Test.Sdk` 18.12.0, `xunit.runner.visualstudio` 4.0.2); PowerShell scripts with self-tests |
| Config file | none per project (props only); `global.json` pins the SDK; Wave 1 adds `tests/Directory.Build.props` and `tests/.editorconfig` |
| Quick run command | `dotnet test tests/SavegameBunker.Core.Tests -c Release` (Linux-capable) |
| Full suite command | Windows: `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults` then `pwsh scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` and `pwsh scripts/lint-wiki.ps1`; Linux: `dotnet test tests/SavegameBunker.Core.Tests` and `dotnet test tests/SavegameBunker.Acceptance` (named projects, never the solution), then the gate with `-MinV2Results 1` |

### Phase Requirements -> Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| ARCH-01 | `legacy/` props isolate strictness; old Tests project gone | architecture (msbuild `-getProperty`) | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Architecture"` | Wave 0 |
| ARCH-02 | Core references no Windows API; nothing references `legacy/` except Acceptance.V1 | architecture | same filter | Wave 0 |
| ARCH-03 | Strict props apply to every v2 csproj | architecture (`-getProperty` or csproj parse) | same filter | Wave 0 |
| ARCH-04 | Each ban category fails a build | fixture build | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~BanFixtures"` | Wave 0 |
| ARCH-05 | Entries resolve; default-deny; exemption and P/Invoke allowlists; fixtures + control | unit + fixture | `... --filter "FullyQualifiedName~BanGuards"` | Wave 0 |
| ARCH-06 | CI definition: jobs, names, gate flags | script/config test + first CI run | `pwsh scripts/test-scripts.ps1` (skip-gate self-tests) and the workflow run | partial (gate self-tests exist) |
| ARCH-07 | Leaf copies obey rules; `PathResolver` instance over `KnownFolderValues` | unit + Paths contract on V2 | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~PathsContract_V2"` | Wave 0 |
| ARCH-08 | CLAUDE.md wording | script grep in a docs test (or manual `/gsd-verify-work`) | manual: diff review | manual-only (docs) |
| CONT-01 | `GameId` rejects unsafe/reserved ids; escape-proof | unit | `... --filter "FullyQualifiedName~GameIdTests"` | Wave 0 |
| CONT-02 | `ArchiveName` round-trips v1/v2 names; ordering | unit (fixtures from `Fixtures/archives/v1`, original names in the Fixtures README) | `... ~ArchiveNameTests` | Wave 0 |
| CONT-03 | Entry-path validator and comparer (incl. NFC canary, Windows reserved names) | unit (Linux and Windows) | `... ~ArchiveEntryPathTests` / `~WindowsPathComparerTests` | Wave 0 |
| CONT-04 | Every error code has a `.resx` string | App test (Windows) | `dotnet test tests/SavegameBunker.App.Tests --filter "FullyQualifiedName~ResxCoverage"` | Wave 0 |
| CONT-05 | No wall-clock API; fake clock works | fixture (ban) + unit | `... ~TimeProviderTests` | Wave 0 |
| CONT-06 | Cancellation maps to `Cancelled`; cleanup runs with `None` | unit | `... ~CancellationTests` | Wave 0 |
| CONT-07 | Throttled progress with operation id | unit with synchronous `IProgress` | `... ~ProgressTests` | Wave 0 |
| CONT-08 | Seam members marked; decorator counts, injects, dead state; harness terminates | unit + reflection | `... ~FileOperationsSeamTests` / `~FaultInjectionTests` | Wave 0 |
| CONT-09 | Canonicalizer contract (portable impl runs; Windows impl runs the same abstract class on App.Tests) | contract tests | `... ~PathCanonicalizerContract` | Wave 0 |
| CONT-10 | Result types factory-only; exhaustive switch gate | unit + compile fixture | `... ~EnsureBackupResultTests` | Wave 0 |
| CONT-11 | Queue: busy rejection, sweep pre-emption, cancel, ordered observer, bulk confirmation | deterministic unit | `... ~OperationQueueTests` | Wave 0 |
| CONT-12 | V2Driver reports `pending:` per operation; Paths slice passes; none failed | acceptance + gate | `dotnet test tests/SavegameBunker.Acceptance -c Release` then the gate | Wave 0 |

### Sampling Rate
- **Per task commit:** the task's filtered `dotnet test` command above (under 30 seconds except `BanFixtures`, about 4-8 seconds warm per build pair) plus `pwsh scripts/lint-wiki.ps1` when tests or wiki changed.
- **Per wave merge:** the full Windows suite command, gate and lint; the Linux commands in Docker (`mcr.microsoft.com/dotnet/sdk:10.0`) for any wave touching Core, Core.Tests or Acceptance.
- **Phase gate:** full suite green (V1Driver all pass; V2Driver Paths passed, all other slices pending with reason, none failed); gate green; lint clean; `/gsd-review` verdicts addressed.

### Wave 0 Gaps
- [ ] `tests/SavegameBunker.Core.Tests/` (project, architecture tests, ban guards, seam/fault harness, value types, queue)
- [ ] `tests/SavegameBunker.App.Tests/` (resx coverage, Windows canonicalizer contract run)
- [ ] `tests/fixtures/api-bans/{Violating,Compliant}/` with own `Directory.Build.props`/`.editorconfig`
- [ ] `tests/Directory.Build.props`, `tests/.editorconfig` (test suppression list); `src/Directory.Build.props`, `src/.editorconfig`; `build/BannedSymbols.*.txt`
- [ ] `scripts/check-test-skips.ps1`: `_V2`-only pending rule, `-MinV2Results`; new self-test fixtures; `scripts/test-vocabulary.psd1`: `windows-paths` capability; `scripts/skip-allowance.json`: unbuilt slices
- [ ] `tests/SavegameBunker.Acceptance/Driver/V2Driver*.cs`, `Pending.cs`, `*_V2` classes, `_V2` completeness guard
- [ ] Platform-gating of the 3 Linux-failing Phase 1 self-tests (Pitfall 2)
- [ ] Framework install: none new (packages listed above); Docker for local Linux reproduction

## Security Domain

`security_enforcement` is not set to `false` in `.planning/config.json` (the file has no such key), so the section applies.

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | single-user local desktop app |
| V3 Session Management | no | - |
| V4 Access Control | yes (filesystem) | mutations only through `IFileOperations`; the bans and the P/Invoke inventory enforce it; `GameId` keeps paths under `backupRoot` |
| V5 Input Validation | yes | `GameId` slug (v1 rule: lowercase letters, digits, hyphen; reserved device names rejected), `ArchiveEntryPath` (Windows rules, `..`, `C:x`, `\\`, trailing dot/space), manifest validation (phase 4/5) |
| V6 Cryptography | yes (later) | SHA-256 via `IncrementalHash`/`SHA256.HashDataAsync`; never hand-rolled; used from phase 4 |
| V12 Files and Resources | yes | zip-slip containment and size limits stay (v1 rules, phase 5); extraction never uses `ExtractToDirectory` (RST-03) |
| V14 Configuration | yes | analyzers build-only, `PrivateAssets=all`; no package flows into the shipped app |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Path traversal via hand-edited game id (`..`, separators) | Tampering | `GameId` validated at construction; no raw `string` id reaches path building |
| Zip-slip / Windows-reserved entry names / NFC-NFD and case collisions in archives | Tampering | one `ArchiveEntryPath` validator and `WindowsPathComparer`, both exercised by the committed crafted fixtures (`archives/crafted/{case-pair,empty,hostile-names,nfc-nfd}.zip`) |
| P/Invoke or reflection bypassing the mutation bans | Elevation / Tampering | P/Invoke inventory allowlist (the analyzer cannot see P/Invoke); registry ban plus assembly-reference test |
| Supply chain: new build-only analyzer and test packages | Spoofing | pinned versions, `PrivateAssets=all`, Dependabot grouping already covers NuGet (`.github/dependabot.yml`); confirmation line in `/gsd-review` |
| Fixture build or nested `dotnet build` executes untrusted MSBuild | Elevation | fixtures are in-repo, reviewed files; CI runs with `contents: read`; never build downloaded content |
| Silent loss of a safety rule (bans misconfigured) | Repudiation of protection | the three guards plus failing fixtures with a compliant control |

## Suggested Plan and Wave Breakdown (tracer-first)

Sequential dependencies noted; plans within a wave are independent unless stated. Wave numbers are advice; the planner owns the final split. The project's GSD config has `use_worktrees: true`, `parallelization: 4`; execution notes in memory say execute-phase degrades to sequential on `dev/refactoring`, so write plans that are correct in sequence.

**Wave 1 (sequential, blocks everything): Plan 02-01 "Move, skeleton, tracer"** (ARCH-01, ARCH-02 partly, CONT-12 partly)
- `git mv src/SavegameBunker legacy/SavegameBunker` (and `tests/SavegameBunker.FixtureGen` to `legacy/SavegameBunker.FixtureGen`, A11); delete `tests/SavegameBunker.Tests` and its sln entry; create `legacy/Directory.Build.props` (chained to root) and `legacy/.editorconfig` (`root = true`); split root props (non-strict) and add `src/` and `tests/` props; repoint the sln, `Acceptance.V1` csproj, workflow cache keys and `release.yml` paths; update CLAUDE.md command lines and README commands.
- Create `Core` (net10.0), `App` (net10.0-windows, empty `OnStartup` only), `Core.Tests`, `App.Tests`; add them to the sln.
- Tracer: minimal `EngineServices.Create(...)` exposing `Paths`; `V2Driver` with only the Paths slice live (an unimplemented-everything driver otherwise, using `Pending.Op`); one host-neutral Paths test passes as `PathsContract_V2` on Windows and in Docker Linux.
- Gate/CI changes needed by the tracer: `_V2` pending rule, `-MinV2Results`, vocabulary `windows-paths`, allowance for unbuilt slices; platform-gate the 3 Linux-failing self-tests.
- Verify: `dotnet build SavegameBunker.sln` clean; `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` and the gate (V1 results at least 1) green; Linux Docker run of Core.Tests and Acceptance green; `pwsh scripts/lint-wiki.ps1` clean; `pwsh scripts/test-scripts.ps1` green.

**Wave 2: Plan 02-02 "Strict build, bans, proofs, architecture guards"** (ARCH-02, ARCH-03, ARCH-04, ARCH-05, ARCH-08)
- `TreatWarningsAsErrors`/`10.0-all` for every v2 project with suppression lists (Core/App from STACK.md table; tests from the Pitfall 9 census); `build/BannedSymbols.*.txt` generated by reflection; exemption sections; the guards (entries resolve, default-deny, exemptions allowlist, P/Invoke inventory, assembly-reference tests); failing fixtures plus control; the `legacy/` isolation test. Do this before any engine type exists (ARCHITECTURE.md section 10 item 3). CLAUDE.md edits (shipped-packages wording per OD3 with TimeProvider.Testing and BannedApiAnalyzers named, drop the stale ZIP sentence).

**Wave 3 (parallel-safe, different folders):**
- **Plan 02-03 "Value types and cross-cutting shapes"** (CONT-01..07): `GameId`, `ArchiveName`, `ArchiveEntryPath`, `WindowsPathComparer` (+ICU canary, `InvariantGlobalization=false`), outcome/error-code shapes with parameters, `Cancellable` helper, `OperationProgress` with id and producer throttle, `TimeProvider` conventions; App `.resx` + coverage test scaffold.
- **Plan 02-04 "IFileOperations, physical implementation, fault harness"** (CONT-08): mutation inventory table committed under the phase directory for review; `PhysicalFileOperations` (the one exempt file, bounded retry with `TimeProvider` delays); `FaultInjectingFileOperations` with dead state and `CallLog`; generic harness plus its self-test on a trivial operation.

**Wave 4 (parallel-safe after Wave 3):**
- **Plan 02-05 "Known folders, canonicalizer, leaf copies"** (CONT-09, ARCH-07): `KnownFolderValues` and `AppLocations` data, `IPathCanonicalizer` (portable implementation in Core, Windows implementation in App with the shared abstract contract test), `PathResolver` instance over `KnownFolderValues` with typed outcomes (v1 returns formatted strings and uses `out`: both go), `PathCompare`, `IdSlug`->`GameId`; flip the full Paths contract live (Windows leg all, Linux leg with `windows-paths` skips).
- **Plan 02-06 "Domain contracts"** (CONT-10): `Snapshot`, `Diff` types, manifest shape, `EnsureBackupOptions/Result` with factory-only creation, `RestorePlan`, facade interfaces; exhaustive-switch fixture.

**Wave 5:**
- **Plan 02-07 "OperationQueue and wiring"** (CONT-11): the queue, observer, deterministic tests; `EngineServices.Create` final signature wiring everything (one function used by App stub, V2Driver, Core integration tests).
- **Plan 02-08 "V2Driver skeleton, CI, gate"** (CONT-12, ARCH-06): all slices report `pending:` per operation with names that satisfy `\w+`; `_V2` completeness guard; CI jobs (Windows job keeps the name `test`; add Linux job naming `tests/SavegameBunker.Core.Tests` and `tests/SavegameBunker.Acceptance`; both run the gate with the right floors; push trigger includes `main` as ARCH-06 states); `skip-allowance.json`; phase exit check.

**Wave 6 (gate): Plan 02-09 "`/gsd-review` package"**: assemble the review input (mutation inventory vs phases 3-8, ban-list completeness, `EnsureBackup`/`Snapshot`/`Diff`/queue contracts, `IPathCanonicalizer`, package confirmation), run `/gsd-review`, record dispositions; update REQUIREMENTS traceability and ROADMAP only after the review.

## Sources

### Primary (HIGH confidence)
- Executed this session: `dotnet test tests/SavegameBunker.Acceptance` in `mcr.microsoft.com/dotnet/sdk:10.0` (Ubuntu 24.04.5 LTS, SDK 10.0.404): 3 failed / 46 passed / 8 skipped; normalization/path behaviour with and without `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`; `dotnet msbuild -getProperty` on `src/SavegameBunker/SavegameBunker.csproj` (SDK 10.0.405); registry assembly-reference probe on `net10.0-windows`; strictness census `dotnet build tests/SavegameBunker.Acceptance.V1 -p:AnalysisLevel=10.0-all`.
- Repository files read this session: `.planning/MILESTONE-CONTEXT.md`, `.planning/REQUIREMENTS.md`, `.planning/research/{STACK,ARCHITECTURE}.md`, `tests/SavegameBunker.Acceptance/**` (driver interfaces, contracts, csproj), `tests/SavegameBunker.Acceptance.V1/**`, `scripts/check-test-skips.ps1`, `scripts/test-vocabulary.psd1`, `scripts/skip-allowance.json`, `scripts/lint-wiki.ps1`, `.github/workflows/{test,wiki-lint,release}.yml`, `Directory.Build.props`, `global.json`, `.gitattributes`, `src/SavegameBunker/Services/{PathResolver,IdSlug}.cs`.
- NuGet flat-container index (`api.nuget.org/v3-flatcontainer`), read 2026-12-09.
- Windows naming rules: https://learn.microsoft.com/en-us/windows/win32/fileio/naming-a-file (fetched 2026-12-09).

### Secondary (MEDIUM confidence)
- `.planning/research/STACK.md` findings 1-12 (measured 2026-12-08; BannedApiAnalyzers help, Learn analysis docs, xunit docs cited there).
- Scratch spikes (not in the repo): `ban-spike`, `id-spike` (399-ID universe, Roslyn cross-check), `norm-spike` under the session scratchpad.

### Tertiary (LOW confidence)
- None used as authority. Items tagged `[ASSUMED]` in the Assumptions Log.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, versions read from the registry this session; analyzer behaviour measured.
- Architecture: MEDIUM-HIGH, structure is the owner's decision (HIGH); seam/queue/contract shapes are design recommendations that `/gsd-review` exists to challenge.
- Pitfalls: HIGH, most are measured here (Linux failures, NFC, strictness census, gate behaviour read from the script).

**Research date:** 2026-12-09
**Valid until:** 2026-12-23 (14 days; SDK 10.0.4xx band and package versions move; re-read the nuget index before pinning)
