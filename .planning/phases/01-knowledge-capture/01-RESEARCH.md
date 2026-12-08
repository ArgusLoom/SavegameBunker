# Phase 1: Knowledge capture - Research

**Researched:** 2026-12-08
**Domain:** Test infrastructure (xUnit v3 acceptance suite, driver seam, fixtures), wiki and lint tooling (PowerShell), CI gates, Windows filesystem layout generators. No product code is written; the only v1 edit is one `InternalsVisibleTo` line.
**Confidence:** HIGH for the xUnit/TRX mechanics, the v1 inventory and the driver derivation (all executed or read this session). MEDIUM for `windows-latest` capabilities (not run on a runner). LOW for the OneDrive placeholder generator (spike failed, see Pitfall 9).

<user_constraints>
## User Constraints (from CONTEXT.md)

No CONTEXT.md exists for this phase. The user planned without discuss-phase because `.planning/ROADMAP.md`, `.planning/REQUIREMENTS.md` and `.planning/WIKI-SCHEMA.md` already lock the decisions. They are treated as locked.

### Locked Decisions (verbatim from ROADMAP.md Phase 1 "Process" and Goal)
- "No plan review. Research: standard, apart from an xUnit spike settled before the first port (`xunit.v3.mtp-off` for new projects; the v1 project stays on 2.9.3 until Phase 2 deletes it)."
- "The `InternalsVisibleTo` line is the only v1 edit and lands before the move. Exit gate: lint clean; suite green on `V1Driver`; every v1 test ported or listed; every inventory entry linked."
- "Pending-reason vocabulary (`pending:` / `decision:` / `platform:`) is fixed here. Decisions that change a test: OD1, OD8, OD12, OD13, OD17 (tagged `[Trait("Decision", "ODn")]`, skipped against `V1Driver`)."
- Goal: "Everything v1 knows and everything needed to prove it is captured as a wiki and an executable acceptance suite proven green against v1 at `v1.0.2`, before any v1 code moves or any v2 code exists."
- Two acceptance projects: `tests/SavegameBunker.Acceptance` (net10.0, xunit.v3.mtp-off) and `tests/SavegameBunker.Acceptance.V1` (net10.0-windows) (KNOW-03). The multi-target single project is the recorded fallback only (research/SUMMARY.md row "1 (acceptance project shape)").
- Wiki layout, frontmatter, page types, lint rules and the nine-step ingest order are fixed by `.planning/WIKI-SCHEMA.md` (OD9 "Yes").
- Parallelism: `parallelization: 4`, `use_worktrees: true` (`.planning/config.json`).

### Claude's Discretion (areas this research recommends on; the planner decides)
- The `pending:` allowance value (recommended: 0).
- Concrete `IEngineDriver` slice signatures.
- Test-by-test port or unmapped triage, and the reason vocabulary of `unmapped-v1-tests.md`.
- How the v1 inventory and its results are recorded.
- Generator mechanics and capability probes.
- Workflow file split and trigger changes.

### Deferred Ideas (OUT OF SCOPE)
- High Contrast, screen-reader support, Alt access keys (inventory entries marked "deferred" only).
- `V2Driver` and anything in `src/SavegameBunker.Core` (Phase 2).
- Mutation testing, SBOM, winget (v2.1).
- Fixing or reproducing the two suspected v1 defects (OD17).
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| KNOW-01 | `docs/wiki/` per WIKI-SCHEMA, every claim cites `@v1.0.2`, a commit or a document | Wiki structure, ID area ownership, ingest order for parallel worktrees (Architecture, Plan decomposition) |
| KNOW-02 | `scripts/lint-wiki.ps1` in CI on `ubuntu-latest`, fails on unresolved ID / unknown test ID | Keystone script base read (90 lines); extraction regex proven to give 676 distinct keys; checkout needs `fetch-depth: 0`; pwsh preinstalled |
| KNOW-03 | Two acceptance projects; tests only via slice interfaces with confirm callback and warning list | Cross-assembly abstract-contract inheritance executed (spike); slice signatures derived from v1 code |
| KNOW-04 | Every engine-pinning v1 test ported with `Behavior` trait, green on `V1Driver`; decision-changed tests tagged and skipped | Test triage table; OD-to-test mapping; trait-driven automatic skip executed (spike) |
| KNOW-05 | `V1Driver` derives outcomes from result fields and filesystem state; known-message map fails on unknown text; table reviewed | v1 `OperationResult` shape and 35 construction sites inventoried; message-map design |
| KNOW-06 | Full v1 inventory and results recorded; every unported test listed with reason | 676 methods / 782 results / 782 passed executed at HEAD (src and tests identical to the tag); reproducible extraction script proven |
| KNOW-07 | Fixture corpus, `.gitattributes` binary marking before first fixture | `.gitattributes` current content read; commit-order rule; generator recipe for static archives |
| KNOW-08 | Layout generators with capability probes turning into `platform:` skips | Per-layout API table; probes executed locally (deny ACL true, symlink fails 0x80070522) |
| KNOW-09 | Pending-skip CI gate parsing results | TRX skip reason location verified (`Output/ErrorInfo/Message`); allowance recommendation |
| KNOW-10 | Feature inventory (deferred marks) and v2 UI acceptance script by function | Sources located (SPEC.md, UAT files in the tag, Views, user guide); entry format |
</phase_requirements>

## Project Constraints (from CLAUDE.md)

- Everything written to disk is English (code, comments, docs, commit messages, `.planning/` contents), whatever the chat language.
- Exactly two shipping NuGet packages in `src/SavegameBunker/SavegameBunker.csproj` (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2). Test-only packages (xUnit) are the explicit exception, so `xunit.v3.mtp-off`, `xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk` in test projects are allowed. No new package may enter `src/SavegameBunker`.
- The app never touches the registry. Fixture and probe code must not read `InstallLocation` or `UninstallString` either.
- Classes `sealed` unless there is a reason; file-scoped namespaces everywhere; XML doc comments on public types explaining why. Apply to new test-infrastructure code.
- Surgical changes: v1 gets exactly one edit (`InternalsVisibleTo`). Do not touch v1 code or the v1 test project (it is deleted in Phase 2, after the inventory is recorded).
- `SPEC.md` is the public spec; the wiki links to it and never copies it. `.planning/REQUIREMENTS.md` wins over SPEC during the milestone.
- `.planning/` is tracked, but code, tests and shipped docs must never depend on it. Consequence for the wiki: it may cite `.planning/` files only as historical sources (WIKI-SCHEMA section 1).
- CI facts: `windows-latest` runs the suite; the test host has no `SynchronizationContext`, so `Progress<T>` reports arrive late (use a synchronous `IProgress<T>` double in acceptance tests); `global.json` pins SDK 10.0.400 with `rollForward: latestFeature`.
- Absent vs malformed catalog, forward slashes valid in all catalog paths, and the backup destination honoured on any volume are v1 behaviours the suite must pin (they are SPEC hard constraints).

## Summary

Phase 1 builds three artefacts that must agree: a wiki (`docs/wiki/`, schema-driven, linted), an acceptance suite (abstract contract classes in a net10.0 project, concrete `_V1` subclasses plus `V1Driver` in a net10.0-windows project), and a fixture corpus with layout generators. A fourth artefact, the CI gates (wiki lint on ubuntu, Windows suite, pending-skip gate), is what makes the other three enforceable. Everything is test and documentation infrastructure; the product code does not change except one `InternalsVisibleTo` line.

The riskiest assumptions were measured instead of assumed. (1) `xunit.v3.mtp-off` 4.0.4 with `xunit.runner.visualstudio` 4.0.2 and `Microsoft.NET.Test.Sdk` 18.12.0 builds and runs on SDK 10.0.404 in a plain `net10.0` project and in a `net10.0-windows` project that inherits abstract `[Fact]` classes from the first project across assemblies; `Assert.Skip`, `[Fact(Skip=...)]`, `[Fact(SkipUnless=...)]` and `Assert.SkipUnless` all work, and the TRX records each skip as `outcome="NotExecuted"` with the reason verbatim at `Output/ErrorInfo/Message`, which is exactly what the KNOW-09 gate needs. (2) A `[Trait("Decision","OD13")]` can skip itself automatically on the legacy driver from `IAsyncLifetime.InitializeAsync` by reading `TestContext.Current.TestCase.Traits`, so the tag and the skip cannot drift apart. (3) The v1 baseline is 676 `[Fact]`/`[Theory]` methods that expand to 782 results, all passed, and a pure-PowerShell extractor over `git show v1.0.2:<file>` yields the same 676 distinct `Class.Method` keys, which the lint can use as its source of truth. (4) The ACL and file-symlink APIs compile and run from a plain `net10.0` project, so the layout generators can live in `Acceptance` behind `OperatingSystem.IsWindows()` probes; on the dev machine the deny-ACL probe returns true and the symlink probe fails with `0x80070522`, i.e. a clean `platform:` skip.

Two things need owner or planner attention. The ROADMAP's list of decisions that change tests (OD1, OD8, OD12, OD13, OD17) omits OD15 (no `-pre-restore` suffix) and OD20 (restore probes readability before writing), and several v1 restore tests assert exactly those behaviours. And the OneDrive placeholder generator is unproven: `CfRegisterSyncRoot` succeeded unpackaged on Windows 11, but `CfCreatePlaceholders` returned `0x8007017C` in every variant tried, so the plan should time-box a spike and keep the skip-with-reason path as the shipped fallback.

**Primary recommendation:** Build Wave 0 serially (`.gitattributes` first, then `InternalsVisibleTo`, project scaffolds, driver interfaces, trait-driven skip base class, lint skeleton with CI, skip gate with its own self-test fixtures), then fan out per slice in parallel worktrees (one `V1Driver.<Slice>.cs` partial, one contract file, one wiki area per agent), and close with the exit-gate pass that flips the lint warnings to errors and deletes `.planning/WIKI-SCHEMA.md`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Behaviour specification (contract tests) | Acceptance (net10.0 test project) | Wiki index entries | Tests are the spec; the wiki only links (WIKI-SCHEMA section 5) |
| Mapping v1 results to neutral outcomes | Acceptance.V1 (`V1Driver`, `V1MessageMap`) | Wiki mapping page | The only place v1 knowledge is encoded; must not leak into contract tests |
| Fixture layouts that cannot live in git | Acceptance (generators, net10.0 + Windows guards) | Capability probes to `platform:` skips | Needed by both drivers; Windows API calls guarded |
| Static fixtures (archives, catalogs) | Git (`.gitattributes` binary) | Generator script for provenance | Autocrlf corrupts zips and byte-compared catalogs (M-03) |
| Wiki integrity (IDs, links, citations) | `scripts/lint-wiki.ps1` on ubuntu CI | Local pwsh | Runs outside xUnit so tests never depend on docs (WIKI-SCHEMA section 7) |
| Skip vocabulary enforcement | `scripts/check-test-skips.ps1` on the Windows job | Per-phase allowance file | A skip is green in CI; only a gate makes it visible (P-08) |
| v1 baseline recording | Wiki (`behaviors/`) + script | TRX archived once | Survives deletion of `tests/SavegameBunker.Tests` in Phase 2 |
| Capability detection | Test fixtures (probe results) | CI diagnostic step | Missing privilege must be a visible skip, never a silent pass |

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| `xunit.v3.mtp-off` | 4.0.4 | Test framework for both new projects, VSTest-compatible `dotnet test` | `Assert.Skip` and `SkipUnless` built in; default `xunit.v3` (MTP v2) breaks classic `dotnet test` on the .NET 10 SDK [CITED: .planning/research/STACK.md section 9, reproduced in the spike below] |
| `xunit.runner.visualstudio` | 4.0.2 | VSTest adapter | Required with `mtp-off`; v1 project stays on 4.0.1 |
| `Microsoft.NET.Test.Sdk` | 18.12.0 | Test host | Same version v1 already uses [VERIFIED: tests/SavegameBunker.Tests/SavegameBunker.Tests.csproj, `<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />`] |
| PowerShell 7 (`pwsh`) | 7.x | `lint-wiki.ps1`, skip gate, inventory script | Keystone's lint is a pwsh script; pwsh is preinstalled on GitHub-hosted runners [CITED: github.com/actions/runner-images Ubuntu2404-Readme lists PowerShell 7.6.10] |

**Executed spike (this session, SDK 10.0.404, Windows 11):** one `net10.0` Exe project with the three packages above and an abstract `BackupContract` holding `[Fact]`, `[Theory]`, `[Fact(Skip=...)]`, `[Fact(SkipUnless=nameof(X), Skip=...)]`, `Assert.Skip` and `Assert.SkipUnless`; a concrete subclass in the same project and one in a second `net10.0-windows` + `UseWPF` Exe project that references the first. Results: `Passed: 1, Skipped: 6` on the first; `Passed: 2, Skipped: 5` on the second (only the subclass of the second assembly ran, the referenced assembly's concrete classes were not discovered). [VERIFIED: executed, `dotnet test` output]

### Supporting
| Library / tool | Version | Purpose | When to Use |
|----------------|---------|---------|-------------|
| `System.Security.AccessControl` ACL extension methods (in the shared framework) | net10.0 | Deny-ACL generator | Compiles and runs from plain `net10.0` with `[SupportedOSPlatform("windows")]`; executed: `DirectoryInfo.GetAccessControl/SetAccessControl` worked and `deny=True` [VERIFIED: executed] |
| `cmd /c mklink /J` or `FSCTL_SET_REPARSE_POINT` | Windows | Junction generator | No privilege needed; v1 helper already uses it [VERIFIED: tests/SavegameBunker.Tests/TestFileSystem.cs, `mklink /J`] |
| `cldapi.dll` Cloud Files API | Windows 10 1709+ | OneDrive placeholder generator (optional) | Only after a time-boxed spike succeeds (Pitfall 9) |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Two projects (`Acceptance` + `Acceptance.V1`) | One project multi-targeting `net10.0;net10.0-windows` with `V1_DRIVER` | Works (STACK.md section 9) but double-counts V2 on Windows and phase 5 would edit files; locked decision is two projects |
| `xunit.v3.mtp-off` | `xunit` 2.9.3 + `Xunit.SkippableFact` | Adds a third-party package and keeps a frozen framework; only if the spike fails (it did not) |
| Pester for script tests | Plain pwsh self-test script with fixture folders | Pester is preinstalled on runners, but plain fixtures need nothing locally; recommended: plain |
| `ConvertFrom-Yaml` for frontmatter | Hand-rolled flat `key: value` and `- item` parser | No YAML module in default pwsh; Keystone already hand-parses; the schema's frontmatter is flat plus two lists |

**Installation (both new test projects):**
```xml
<PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
<PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
<!-- both projects: <OutputType>Exe</OutputType> (required by xunit.v3); Acceptance.V1: <UseWPF>true</UseWPF> as v1.Tests has -->
```

**Version verification:** NuGet flat-container read this session: `xunit.v3.mtp-off` latest stable 4.0.4, `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.12.0, `xunit` last 2.9.3 [VERIFIED: api.nuget.org/v3-flatcontainer, 2026-12-08]. Nuspec authors for `xunit.v3.mtp-off` and the runner: `jnewkirk,bradwilson`, repository github.com/xunit/xunit; Search API shows owner `xunit`, verified, about 3.0M downloads for `xunit.v3.mtp-off`. [VERIFIED: nuget.org search API]

## Package Legitimacy Audit

The `package-legitimacy` seam supports only `npm|pypi|crates`; a `--ecosystem nuget` call fails with "Usage: gsd-tools package-legitimacy check --ecosystem <npm|pypi|crates>". So the seam verdict is unavailable for these packages, and by the package-name rule they cannot be tagged `[VERIFIED: npm registry]`. They are tagged `[CITED]` from the registry metadata and the official xunit.net documentation named in STACK.md. All three are test-only, `PrivateAssets` irrelevant (test projects are not shipped), and two of them (`Microsoft.NET.Test.Sdk` 18.12.0, `xunit.runner.visualstudio` family) are already in use by the existing v1 test project.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| xunit.v3.mtp-off | NuGet | first listed 2025-11 | ~3.0M total | github.com/xunit/xunit | seam n/a; registry owner `xunit`, verified | Approved, `[CITED]`; planner adds no human-verify checkpoint (same publisher as the already-used `xunit` family) |
| xunit.runner.visualstudio | NuGet | years | very high | github.com/xunit/visualstudio.xunit | seam n/a | Approved (already used at 4.0.1) |
| Microsoft.NET.Test.Sdk | NuGet | years | very high | github.com/microsoft/vstest | seam n/a | Approved (already used at 18.12.0) |

**Packages removed due to [SLOP] verdict:** none (seam unavailable for NuGet).
**Packages flagged as suspicious [SUS]:** none.
No `postinstall` check applies (NuGet has no install scripts for these package types).

## Architecture Patterns

### System Architecture Diagram

```
                       git tag v1.0.2 (frozen)                       docs/wiki/ (ingest, lint-checked)
                              |  git show / git grep                       ^                |
                              v                                            | links          | index.md, log.md
  scripts/inventory-v1-tests.ps1 --> 676 Class.Method keys                 | (Test: lines)  v
                              |                                  +---------+--------------------+
                              +--------------------------------> | scripts/lint-wiki.ps1        |  ubuntu-latest job
                                                                 | frontmatter, links, IDs,     |  (push + PR, paths:
   tests/SavegameBunker.Acceptance (net10.0)                     | Ported-from / unmapped,      |   docs/wiki/**, tests/**)
   +-------------------------------------------+   static scan   | Trait <-> Test: both ways    |
   | Contracts/*Contract.cs  (public abstract, |  ------------>  +------------------------------+
   |   [Fact]/[Theory] + Behavior/Slice/        |
   |   Decision traits; DecisionSkip base)      |
   | Driver/ IEngineDriver + 6 slice ifaces +   |
   |   neutral records (no v1/v2 types)         |         tests/SavegameBunker.Acceptance.V1 (net10.0-windows)
   | World/ TempRoot, WorldBuilder, ZipBuilder  |         +--------------------------------------------+
   | Layouts/ generators + capability probes    | <------ | V1Driver.<Slice>.cs  (partial class)       |
   | Fixtures/ static zips + catalogs (binary)  |  ref    | V1MessageMap (known text -> code, throws)  |
   +-------------------------------------------+         | *_V1 subclasses (one per contract)         |
              |                                            | V1MessageMapTests, completeness test       |
              | (Phase 2 adds V2Driver + *_V2 here)        +----------------------+---------------------+
              v                                                                   | project ref + IVT
   Layouts self-tests (platform: skips on Linux)                                  v
                                                                   src/SavegameBunker (v1, unchanged
   dotnet test (windows-latest) --logger trx --> TestResults/*.trx          except 1 IVT line)
              |
              v
   scripts/check-test-skips.ps1  -- reads NotExecuted + Output/ErrorInfo/Message
      fails: pending beyond allowance | unknown prefix | zero tests ran | decision on non-_V1 class
```

### Recommended Project Structure
```
.gitattributes                         # FIRST commit of the phase: *.zip binary, fixtures -text
.github/workflows/
  wiki-lint.yml                        # ubuntu-latest, fetch-depth 0, paths: docs/wiki/**, tests/**, scripts/**
  test.yml                             # + push: dev/refactoring, trx logger, skip-gate step
scripts/
  lint-wiki.ps1                        # Keystone base + extensions (section 7 of the schema)
  check-test-skips.ps1                 # KNOW-09 gate
  inventory-v1-tests.ps1               # tag -> Class.Method keys (+ optional TRX merge)
  test-scripts.ps1                     # self-test: runs lint and gate against scripts/fixtures/*
  fixtures/                            # good/bad wiki trees, synthetic TRX files
  skip-allowance.json                  # { "pendingAllowedSlices": [] } for phase 1
docs/wiki/                             # index.md log.md about.md invariants/ behaviors/ concepts/ pitfalls/ cases/ sources/
tests/SavegameBunker.Acceptance/       # net10.0, OutputType Exe
  Contracts/  Driver/  World/  Layouts/  Fixtures/  LayoutSelfTests/
tests/SavegameBunker.Acceptance.V1/    # net10.0-windows, UseWPF, OutputType Exe
  V1Driver.cs V1Driver.Paths.cs ... V1MessageMap.cs  *_V1.cs  V1MessageMapTests.cs
```

### Pattern 1: Abstract contract class, one-line concrete subclass per driver
**What:** Every contract class is `public abstract`, holds all `[Fact]`/`[Theory]` bodies and an abstract `CreateDriver()`. `Acceptance.V1` adds `public sealed class X_V1 : XContract`. xUnit discovers inherited tests on the concrete subclass across assemblies. [VERIFIED: executed spike]
**When to use:** all engine tests. Class name suffix `_V1` / `_V2` is the driver bucket the gate reports.
**Failure mode to guard:** an abstract contract with no concrete subclass runs nowhere and stays green. Add a completeness test in `Acceptance.V1` that enumerates public abstract contract classes in the Acceptance assembly and asserts each has a non-abstract subclass in the V1 assembly, and that the executed V1 test count equals the contract test count.
**Example (verified shape):**
```csharp
// Source: executed spike, SDK 10.0.404, xunit.v3.mtp-off 4.0.4
public abstract class BackupContract : IAsyncLifetime
{
    protected abstract IEngineDriver CreateDriver();
    protected abstract bool IsLegacy { get; }
    // ...
}
public sealed class BackupContract_V1 : BackupContract { /* CreateDriver => new V1Driver(...) ; IsLegacy => true */ }
```

### Pattern 2: Trait-driven automatic skip (tag and skip cannot drift)
**What:** The base class reads the test's own traits in `InitializeAsync` and skips on the legacy driver when a `Decision` trait is present. Executed: `AutoSkip_V1.Changed_by_decision [SKIP] decision:OD13` while `AutoSkip_V2` ran the body and `Plain` passed on both. [VERIFIED: executed spike]
```csharp
public ValueTask InitializeAsync()
{
    var traits = TestContext.Current.TestCase?.Traits;
    if (IsLegacy && traits is not null && traits.TryGetValue("Decision", out var ids) && ids.Count > 0)
        Assert.Skip("decision:" + ids.First());   // IReadOnlyCollection<string>, no indexer
    return ValueTask.CompletedTask;
}
```
This replaces ARCHITECTURE.md's per-test `driver.SkipOnLegacy("OD1")` first statement and its second text-scan check. `DisposeAsync` still ran (temp worlds get cleaned).

### Pattern 3: Reason vocabulary is a closed contract
Reasons are plain strings carried in `Message`. Fixed here: `pending: slice=<Slice> op=<Operation>`, `decision:OD<n>`, `platform: <capability> <detail>`. Nothing else is accepted (gate regex `^(pending|decision|platform):`). In Phase 1 `pending:` is never produced (no `V2Driver`); the prefix exists so the gate is complete before Phase 2.

### Pattern 4: Driver speaks in user-visible outcomes only
No internals in tests; internals only inside `V1Driver` (that is why the IVT line exists). Set-based assertions only (no entry order, compression level, archive byte size, ZIP times, `-N` numbering). One `NextBackupMomentAsync()` on the driver hides the clock difference (v1 has no clock seam; a real wait to the next whole second on `V1Driver`). [CITED: .planning/research/PITFALLS.md P-22]

### Pattern 5: Capability probe returns a reason or null
```csharp
public static class Capabilities
{
    public static string? SymlinkUnavailable(string dir) { /* try File.CreateSymbolicLink; on IOException(HResult 0x80070522) return "platform: symlink privilege not held"; */ }
    public static string? DenyAclUnavailable(string dir) { /* apply deny ACE, confirm enumeration throws, else "platform: deny ACE not enforced" */ }
}
// in a test or fixture: if (Capabilities.X(dir) is { } why) Assert.Skip(why);
```
v1's helpers `TryDenyAccess`, `TryCreateJunction`, `TryCreateFileSymlink` return false and the 32 v1 call sites silently `return` (pass) [VERIFIED: grep count 32 of `TryDenyAccess|TryCreateJunction|TryCreateFileSymlink` outside TestFileSystem.cs; example BackupServiceTests.cs:435-436 `if (!TestFileSystem.TryDenyAccess(saveDir)) return;`]. The port must turn every such silent return into `Assert.Skip("platform: ...")`.

### Anti-Patterns to Avoid
- **Silent capability return** (see above): a pass that proved nothing.
- **Message-text parsing in `V1Driver`** outside the known-message map. Derive from `Success`, `Cancelled`, `HasWarning`, the archive path and its suffix, skipped paths, and the filesystem.
- **Tests referencing `SavegameBunker.*` types or `using` them**: enforce by a lint rule over `tests/SavegameBunker.Acceptance/Contracts/**` (and `World`, `Layouts`) because in Phase 2 the Acceptance project will also hold `V2Driver` that references Core. In Phase 1 the compiler already forbids it (net10.0 cannot reference the net10.0-windows v1 app).
- **`Thread.Sleep(1100)` or `Task.Delay` in tests** for archive-name uniqueness: use `NextBackupMomentAsync()`.
- **Recursive delete through a junction in cleanup**: delete the link itself non-recursively first.

### Pattern 6: V1Driver result mapping (KNOW-05)
Derive in this order: (1) exceptions are failures of the test, never mapped; (2) `OperationResult.Cancelled` gives `Declined`/`Cancelled`; (3) `Success` plus `HasWarning` plus the returned archive path (`-partial`, `-pre-restore` suffix) plus the internal overload's `skippedPaths` give `Created`/`Partial`; (4) filesystem state decides everything v1 does not report (archive exists, no `*.tmp`, restore siblings gone); (5) only failures that carry no structured signal go through `V1MessageMap`: an exact-or-pattern table of known v1 messages to `FailureCode`, throwing `UnmappedV1MessageException` on anything else. Known sites: 35 `OperationResult.Fail/Ok/OkWithWarning/Cancel` constructions (BackupService 18, RestoreService 13, GameCatalog 4) [VERIFIED: `grep -cE` over the three files, this session]. Catalog problems and path errors are prose strings (`"path is empty"`, `unresolved variable {x} in "{template}"`, `"{template}" is not an absolute path`, `"{template}" is not a usable path: {ex.Message}`) [VERIFIED: src/SavegameBunker/Services/PathResolver.cs:47,93,111,117] and the catalog problem texts built in `GameCatalog.Validate`; they need the same table. Messages built with `Strings.Format("str_...")` should be matched by resolving the key through v1's own `Strings.Get`, not by copying literal text. Unit-test `V1MessageMap` with captured v1 outputs (each table row exercised against a real v1 call) so the mapping is not untested code. [CITED: .planning/research/PITFALLS.md P-22]

## IEngineDriver: concrete slice signatures derived from v1

Derived from `src/SavegameBunker/Services/*.cs` and `Models/*.cs` read this session; the owner is the test project (neutral records, never v1/v2 types). The `catalogPath` + `gameId` addressing mirrors ARCHITECTURE.md section 3.2 and keeps fixtures purely on disk.

```csharp
public enum DriverKind { V1, V2 }
public enum Slice { Paths, Catalog, Backup, Status, Scan, Restore }

public interface IEngineDriver : IPathsDriver, ICatalogDriver, IBackupDriver, IStatusDriver, IScanDriver, IRestoreDriver
{
    DriverKind Kind { get; }
    KnownFolderValues Folders { get; }     // V1: real machine values (v1 calls Environment/SHGetKnownFolderPath directly); V2: synthetic
    Task NextBackupMomentAsync();          // V1: wait to the next whole second; V2: advance a fake clock
}

// Paths  <- PathResolver.TryResolve(template, baseDir, out path, out error) / ToTemplate; IdSlug.IsSafe / Derive; PathCompare.IsSameOrInside (internal -> IVT)
public interface IPathsDriver
{
    PathResolution Resolve(string? template, string? baseDir);              // (Ok, Path?, PathFailure? Kind, string? Subject)
    string ToTemplate(string absolutePath);
    bool IsSafeId(string id);
    string DeriveId(string displayName);
    bool IsSameOrInside(string candidate, string parent);                   // pure rule only; OD1's resolved-path overlap is a Phase 3 contract
}

// Catalog <- GameCatalog.LoadAsync/SaveAsync(path, catalog, stamp)/ResolvePath/TryResolveBackupRoot; CatalogLoad record
public interface ICatalogDriver
{
    Task<CatalogLoadResult> LoadAsync(string catalogPath);                  // (Seeded, FatalKind?, Games[], BackupRootTemplate?, Problems[(ProblemKind, Subject)], LoadStamp opaque)
    Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp);   // stamp opaque: V1 wraps LastWriteTimeUtc, V2 wraps bytes
    string ResolveCatalogPath(IReadOnlyList<string> args, string appBaseDir);
    bool TryResolveBackupRoot(CatalogLoadResult load, out string path);     // V2 shape may differ; planner may fold into LoadAsync
}

// Backup <- BackupService.Backup (3 overloads, internal one returns skippedPaths), ListBackups/TryListBackups, DeleteArchive, IsBackupRootReachable
public interface IBackupDriver
{
    Task<BackupOutcome> BackupAsync(string catalogPath, string gameId, BackupRequest request,   // request: AllowReuse (default true), progress sink
                                    IProgress<long>? progress = null, CancellationToken ct = default);
    Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId);                  // (Readable, ArchiveInfo[] newest-first)
    Task<DeleteOutcome> DeleteArchiveAsync(string archivePath);
    bool IsBackupRootReachable(string catalogPath);
}

// Status <- SaveStatusScanner.Scan + BackupComparer.Compare + BulkRunRules.NeedsBackup (internal)
public interface IStatusDriver
{
    Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, RestoredMarker? restored = null);  // SaveKind, FileCount, TotalBytes, Oversized, SkippedPaths, ComparisonKind, NewestTakenAt
    bool NeedsBackup(ComparisonKind kind);
}

// Scan <- KnownGamesScanner.Scan(table, catalogGames) and SharedTemplates
public interface IScanDriver
{
    ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog);      // Hits, SkippedShared, SkippedAlreadyKnown
}

// Restore <- RestoreService.Restore(game, backupRoot, archivePath, confirm, progress) ; RestorePrompt(SaveDir, SafetyBackupPath)
public interface IRestoreDriver
{
    Task<RestoreOutcome> RestoreAsync(string catalogPath, string gameId, string archivePath,
                                      Func<PromptInfo, bool> confirm,            // synchronous in the driver; V2 adapts to its async callback
                                      IProgress<int>? progress = null, CancellationToken ct = default);
}

public enum OutcomeKind { Created, Partial, NothingToProtect, Reused, Failed, Cancelled, Declined, Restored, Deleted }   // Reused/NothingToProtect never produced by V1 except as noted
public enum ArchiveNameKind { Plain, Partial, PreRestore }
public sealed record BackupOutcome(OutcomeKind Kind, string? ArchivePath, ArchiveNameKind NameKind,
    IReadOnlyList<string> SkippedPaths, IReadOnlyList<DriverWarning> Warnings, FailureCode? Failure,
    IReadOnlyList<PromptRecord> Prompts);            // what confirm() was asked and answered; Declined and NoOp can never look alike
public sealed record DriverWarning(WarningKind Kind, string? Path);
```

Facts the signatures rest on (verbatim quotes, files read this session):
- `OperationResult`: `public sealed record OperationResult(bool Success, string Message, bool Cancelled = false, bool HasWarning = false)` [VERIFIED: src/SavegameBunker/Models/OperationResult.cs:17].
- `RestorePrompt`: `public sealed record RestorePrompt(string SaveDir, string? SafetyBackupPath);` [VERIFIED: src/SavegameBunker/Models/RestorePrompt.cs:13].
- `BackupComparisonKind` members: `Checking`, `UpToDate`, `SavesChangedSinceBackup`, `NeverBackedUp`, `LastBackupPartial`, `NoSaveData`, `BackupFolderNotAvailable` [VERIFIED: src/SavegameBunker/Models/BackupComparison.cs:9,12,15,18,24,27,30]. `SaveStatusKind` members: `Checking`, `Found`, `NoSaves`, `PathError` [VERIFIED: src/SavegameBunker/Models/SaveStatus.cs:9,12,15,18].
- `BulkRunRules.NeedsBackup(BackupComparisonKind kind) => kind is BackupComparisonKind.SavesChangedSinceBackup or BackupComparisonKind.NeverBackedUp or BackupComparisonKind.LastBackupPartial;` [VERIFIED: src/SavegameBunker/ViewModels/BulkRunRules.cs:30-32]. It is `internal static` in `ViewModels`, hence the IVT.
- v1 restore order: `progress?.Report(1)` (RestoreService.cs:98), safety backup via `_backup.Backup(game, backupRoot, "-pre-restore", out safetyPath, out var safetySkipped)` (:107), `if (!confirm(new RestorePrompt(saveDir, safetyPath)))` (:125), `progress?.Report(2)` (:138), `ZipFile.ExtractToDirectory(archivePath, tempDir, overwriteFiles: false)` (:144), `progress?.Report(3)` (:168), `Directory.Move(saveDir, oldAsideDir)` (:180), `Directory.Move(tempDir, saveDir)` (:199). So v1 writes the safety archive before asking (OD13 reverses this). [VERIFIED: src/SavegameBunker/Services/RestoreService.cs]
- Constants a port may pin: `internal const int MaxArchiveEntries = 100_000;` and `internal const long MaxArchiveUncompressedBytes = 32L * 1024 * 1024 * 1024;` [VERIFIED: RestoreService.cs:24,27]; `internal const string PartialSuffix = "-partial";` [VERIFIED: BackupService.cs:40]; `private const int MaxRenameRetries = 100;` [VERIFIED: BackupService.cs:37]. Tests must not assert these as numbers through the driver unless the contract is named in the wiki (cite the constant, WIKI-SCHEMA section 8).

Driver review checklist (P-22): no internals in tests, outcomes only, set-based assertions, one time method, no method added for a v2-only feature (journal, `EnsureBackup` classes). Count decision-tagged tests; a rising count means v2 diverges faster than the wiki records.

## v1 test triage (676 methods, 782 results)

Counts: attribute scan per file at the tag sums to 676 [VERIFIED: `git grep -cE '^\s*\[(Fact|Theory)' v1.0.2 -- tests` summed], equal to the 676 distinct `TestMethod` names in the TRX and to the 676 distinct keys from the PowerShell extractor. Theory rows expand 676 to 782 results. Distribution (top files): BackupServiceTests 79, MainViewModelRestoreTests 46, RestoreServiceTests 37, AddGameDialogViewModelTests 37, MainViewModelTests 34, GameCatalogTests 31, MainViewModelBulkTests 30, PathResolverTests 26, MainViewModelBusyTests 25, GameRowViewModelTests 23, RestorePickerViewModelTests 22, KnownGamesScannerTests 22, KnownGamesCatalogTests 20, BackupComparerTests 18, then 30 smaller files [VERIFIED: per-file counts, this session].

| Group | Files (methods) | Proposed disposition | Slice |
|-------|-----------------|----------------------|-------|
| Engine, port | BackupServiceTests (79, minus about 10 impl-detail), RestoreServiceTests (37), GameCatalogTests (31), PathResolverTests (26), BackupComparerTests (18), SaveStatusScannerTests (14), KnownGamesScannerTests (22), IdSlugTests (8), PathCompareTests (3), `BulkRunRulesTests.NeedsBackup_*` (1 theory) | Port with `Behavior` trait; about 235 to 240 candidates | Paths, Catalog, Backup, Status, Scan, Restore |
| Impl detail inside engine files | `DescribeVerificationFailure_*` (4), `TryGetAvailableFreeSpace_*` (6), `ComputeSaveDataSize_*` (9), `ExceedsArchiveLimits_*` (3), `CleanStaleRestoreTemp_*`, `Backup_with_a_suffix_*`, `FormatSkippedList_*` | Unmapped with reason `impl-detail` unless the observable behaviour is reachable through a driver result (size figures via `Status.TotalBytes`; legacy names via static fixtures) | none |
| Pure leaf helpers (R1, copied in Phase 2) | KnownGamesCatalogTests (20), ElapsedFormatTests (15), DriveHintsTests (11), HelpPathTests (8), DropFolderTests (6), WikiUrlTests (4), RelativeTimeConverterTests (9), StringsTests (9), ResourceKeyTests (2), CrashReportTests (8), ShellOpenTests (5), DirectoryWalkTests (3) | Unmapped with reason `leaf-copy: re-tested with the leaf in Phase 2 (ARCH-07)`; the tag keeps the source | none |
| Cross-cutting | ServiceContractTests (3: "public surface is exactly the cases", "returns instead of throwing on hostile input", "leaves the same service instance working") | Planner decision: port the hostile-input one as a driver-wide contract, list the other two as `impl-detail` | all |
| View models and coordinators | MainViewModel* (about 133), GameRowViewModelTests (23), AddGameDialogViewModelTests (37), AddGameFlowTests (1), RestorePickerViewModelTests (22), ScanWindowViewModelTests (14), ScanHitRowViewModelTests (2), ChangeSaveFolderDialogViewModelTests (8), AboutDialogViewModelTests (3), BulkBackupCoordinatorTests (12), RowActionsCoordinatorTests (9), StatusSweepCoordinatorTests (7), StartupUnsecuredPromptTests (12), CatalogSessionTests (8), rest of BulkRunRulesTests (9) | Not ported (WIKI-SCHEMA ingest step 3). Each row gets a page (pitfall, prose block or inventory entry). Whole-class rows `Class.*` with an expected count that the lint checks against the tag | none |

**Recommendation for the lint and the unmapped page:** allow a `Class.*` row in `unmapped-v1-tests.md` with a `count` column; the lint expands it against the extractor and errors if the count differs. This keeps about 420 view-model rows maintainable and still names every test (the schema's "named" rule is met by the class row because the lint resolves it per method).

### Tests changed by decisions (Where OD1, OD8, OD12, OD13, OD17 are defined)
Definitions: `.planning/MILESTONE-CONTEXT.md` section 6 table (OD1 overlap forbidden, OD8 always skip-if-unchanged with "Back up anyway", OD12 reserved manifest path `.savegamebunker/`, OD13 ask before the safety backup, OD17 the two suspected v1 defects are fixed by v2 design only). [VERIFIED: MILESTONE-CONTEXT.md lines 549, 556, 560, 561, 565]

Candidate tests by decision (names verbatim from the files at the tag; line = line of the `public` declaration read this session; the planner confirms each by reading the body):

| Decision | Candidate tests (all `BackupServiceTests` / `RestoreServiceTests`) |
|----------|---------------------------------------------------------------------|
| OD1 overlap | `A_backup_folder_inside_or_equal_to_the_save_folder_is_honoured_and_never_archived` (777), `A_backup_root_equal_to_a_shared_save_folder_packs_no_other_games_archive_dir` (802), `A_save_folder_holding_only_the_backup_folder_fails_and_writes_no_archive` (832), `A_backup_root_inside_the_save_folder_still_succeeds_and_packs_no_archives` (864), the block at 1289-1610 (`A_save_folder_inside_the_backup_folder_is_archived_with_all_its_subfolders`, `A_save_folder_that_is_its_own_archive_folder_never_packs_earlier_archives`, `The_status_scan_leaves_out_a_backup_folder_inside_the_save_folder`, `The_status_scan_surfaces_subfolders_pruned_because_the_save_folder_is_the_backup_folder`, ...); restore: `Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder` (236), `A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore` (903), `A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore` (925), refusal tests 803-877. Not changed: `Backup_accepts_a_destination_on_the_save_data_own_volume` (137) because the volume rule is untouched (MILESTONE-CONTEXT OD1 row). |
| OD8 skip-if-unchanged | `Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive` (372), `Backup_survives_a_final_rename_collision_by_suffixing_the_archive` (570), `Backup_one_name_below_the_rename_retry_limit_still_succeeds_as_the_last_suffix` (1240), `Backup_at_the_rename_retry_limit_reports_the_limit_not_a_generic_disk_error` (1263), `Restoring_the_same_archive_twice_succeeds_twice_with_two_distinct_safety_backups_and_identical_final_contents` (357). Pattern: port with `BackupRequest(AllowReuse: false)` ("Back up anyway") so they are decision-free on both drivers, and add one new OD8-tagged test for the default skip. |
| OD12 manifest | Tests that assert the exact entry set of an archive: `Backup_writes_a_verified_archive_with_nested_files_and_leaves_no_tmp_behind` (185), `Backup_preserves_each_entrys_source_last_write_time` (1063), `Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService`. Assert "game files present at the archive root" as a set (superset-tolerant, ignoring `.savegamebunker/`) so they stay decision-free; tag only a test that pins the absence of extra entries. |
| OD13 ask first | `Confirm_is_invoked_once_with_a_safety_backup_already_on_disk_and_save_dir_still_pre_restore` (177), `Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind` (209: v1 deletes the safety archive on decline), `Restore_writes_a_pre_restore_safety_backup_before_swapping_in_the_restored_contents` (128), `Safety_backup_failure_aborts_before_confirm_and_leaves_the_save_directory_untouched` (257), `Restore_aborts_when_the_safety_backup_could_not_read_every_file` (104), `A_restore_cancelled_at_the_confirmation_reports_step_one_and_no_further_step` (679). The test callback inspects the archive folder at prompt time (ARCHITECTURE.md 3.2 rule 3). |
| OD17 | No v1 test exists; write two new tests (unreadable subfolder with the only files is not "nothing to protect"; link save folder swap at the target), tagged OD17 and skipped on V1. The v1 test `Backup_reports_a_save_folder_it_cannot_list_separately_from_an_empty_one` (429) pins the top-level case v1 handles and stays decision-free; the defect lives in `ReparseFile.HasAnyFile` (`catch (Exception ex) when (FileSystemFault.Is(ex)) { continue; }`, ReparseFile.cs:44-76) and `Directory.Move(saveDir, oldAsideDir)` on a link (RestoreService.cs:180). [VERIFIED: files read] |

**Decision IDs not in the ROADMAP list but touching tests (flag to planner, Open Question 1):** OD15 (new archives carry no `-pre-restore`; tests at 128, 357 and `Backup_with_a_suffix_writes_a_suffixed_archive_that_ListBackups_still_returns` at 757) and OD20 (restore probes readability and stops before writing; test at 104). Recommended handling: tag them with the decision that actually changes them (OD13 covers the order; OD15 and OD20 need their own IDs) and let the gate accept `decision:OD<n>` for any `n` in a list kept in one constant, so the gate and the tags cannot diverge.

## Layout generators and capability probes (KNOW-08)

| Layout | API / mechanism | Privilege | Probe (returns `platform:` reason) | `windows-latest` |
|--------|-----------------|-----------|------------------------------------|------------------|
| Directory junction | `cmd /c mklink /J` (v1 helper) or `FSCTL_SET_REPARSE_POINT` | none | create, then `new DirectoryInfo(link).LinkTarget is not null`; NTFS/ReFS only | Expected to work [ASSUMED: runner temp is NTFS]. Always create inside the temp root and assert it |
| File symlink | `File.CreateSymbolicLink` | `SeCreateSymbolicLinkPrivilege` (elevated or Developer Mode) | catch `IOException` with HResult `0x80070522` ("A required privilege is not held by the client") | Likely works if the runner is elevated [ASSUMED]; add a CI diagnostic step printing `whoami /groups` and the probe result |
| Save folder that is itself a link | junction variant always; directory-symlink variant behind the symlink probe | none / privilege | as above | junction variant yes |
| Locked file | `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)` held by the fixture (`IDisposable`) | none | none needed | yes |
| Writer-open file | `FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete` | none | none | yes. v1 opens sources with `File.OpenRead` (`FileShare.Read`) so this case conflicts in v1 (P-09): a v2-only expectation with no decision ID today, so do not port a test that depends on it in Phase 1 |
| Transient sharing violation | background holder releasing on an event (not on a timer) so tests are deterministic | none | none | yes. v1 has no retry; self-test the generator only |
| Denied ACL | `DirectoryInfo.GetAccessControl/SetAccessControl` with a Deny ACE for the current SID on `ListDirectory | Read`, inherit container+object | needs WRITE_DAC on the folder (owner) | after adding the rule, confirm `Directory.EnumerateFiles` throws `UnauthorizedAccessException`, else `platform: deny ACE not enforced` | probe decides; elevated token without enabled `SeBackupPrivilege` still honours the deny [ASSUMED] |
| Deny-read subfolder only (parent readable, all files under the denied child) | same, applied to the child | none | same | probe decides |
| Empty subfolders | `Directory.CreateDirectory` | none | none | yes |
| Overlapping backup folder | directory arithmetic: backup root equal to, inside, containing, sibling-with-prefix (`Backup` vs `Backups`) of the save folder | none | none | yes. Phase 1 builds the layouts and v1 tests pin v1's (OD1-changed) behaviour |
| OneDrive placeholder | Cloud Files API `CfRegisterSyncRoot` + `CfCreatePlaceholders` (cldapi.dll) | none observed | see Pitfall 9 | unknown; skip with `platform: Cloud Files placeholder could not be created` is the fallback |

Executed probe on the dev machine (non-elevated Windows 11, NTFS temp): `role=user deny=True symlink fail: IOException 0x80070522 ... fs=NTFS` [VERIFIED: executed]. Cleanup must reset ACLs first (v1's `RemoveDenyRules` recurses level by level), unlink junctions non-recursively, clear read-only bits, retry deletes three times, and refuse to delete any path that does not start with the test root. Put a start-of-run sweeper for `sbk-*` older than one day. [CITED: .planning/research/PITFALLS.md P-16]

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Dynamic test skip | An exception type or return-early convention | `Assert.Skip` / `Assert.SkipUnless` / `[Fact(SkipUnless=...)]` | Built into xunit.v3; reasons land in TRX verbatim [VERIFIED: executed] |
| Per-test decision skip | `driver.SkipOnLegacy()` call plus text scan | Trait-driven skip in `InitializeAsync` | Tag and skip cannot drift [VERIFIED: executed] |
| Test result parsing | A VSTest adapter or logger | TRX XML read with `[xml]` | One XPath: `UnitTestResult[@outcome='NotExecuted']/Output/ErrorInfo/Message` [VERIFIED: TRX read] |
| v1 test list | Hand-maintained list | `git show v1.0.2:<file>` regex extractor (676 keys, proven) | The tag is immutable |
| YAML frontmatter | A YAML library | Flat `key: value` and `- item` parser as Keystone does | No default pwsh YAML module; schema is flat |
| ZIP fixtures | Hand-crafted bytes | `System.IO.Compression.ZipArchive` in a generator run once and committed | Needed for NFC/NFD and case-pair entries v1 cannot write on NTFS |
| Junction creation | Custom P/Invoke | `mklink /J` already proven in v1's helper | No privilege, one line |
| Wiki rendering/search | A site generator | Plain markdown, relative links | Schema decision (Obsidian optional) |

**Key insight:** every mechanism this phase needs already exists in the BCL, xunit.v3, git or v1's own helpers. The only hand-written code is glue that must be reviewed by hand: `V1MessageMap`, the lint, the gate.

## Common Pitfalls

### Pitfall 1: Fixtures mangled by `autocrlf` before they are protected
**What goes wrong:** the repo has `* text=auto` and the listed patterns only [VERIFIED: .gitattributes read: `* text=auto`, `*.cs text diff=csharp`, `*.csproj text`, `*.sln text eol=crlf`, `*.xaml text`, `*.json text`, `*.md text`, `*.manifest text`]. A committed `.zip` is probably detected as binary, but catalogs under fixtures are `*.json text` and CAT-05 compares bytes.
**How to avoid:** the first commit of the phase adds `*.zip binary` and `tests/SavegameBunker.Acceptance/Fixtures/** -text` and nothing else; a fixture-integrity test hashes every static fixture against a checked-in `fixtures.sha256` so a Windows checkout that rewrites line endings fails loudly. Commit order is checkable: `git log --diff-filter=A --format=%h -- .gitattributes` must precede the first file under `Fixtures/`.
**Warning signs:** a catalog fixture whose byte length differs between Windows and Linux checkouts.

### Pitfall 2: A green suite that ran nothing
**What goes wrong:** an abstract contract with no `_V1` subclass, or a gate that finds zero TRX files, reports "0 failed".
**How to avoid:** completeness test (subclass exists per contract, executed count equals contract count); the gate fails on zero results, and prints passed/pending/decision/platform per driver class.

### Pitfall 3: Silent no-op capability returns in the port
**What goes wrong:** 32 v1 call sites `return` when a probe fails (see Pattern 5), so a ported test becomes a pass that tested nothing.
**How to avoid:** a lint over `tests/**` that flags `return;` directly after a capability probe is hard; instead make the probe API return a reason and have only `Assert.Skip` consume it, and ban `TestFileSystem`-style `bool` helpers in the new projects.

### Pitfall 4: Decision-tagged tests multiply or drift
**How to avoid:** automatic trait-driven skip (Pattern 2); report decision count in the CI summary; keep the allowed ID list in one constant shared by gate and lint.

### Pitfall 5: V1MessageMap becomes the specification
**How to avoid:** keep it tiny, key it on `Strings` keys, unit-test every row against a captured real v1 call, and hand-review the table against the v1 service code (an explicit task and a wiki page listing every row with its source line at the tag).

### Pitfall 6: Lint cannot see the tag in CI
**What goes wrong:** the lint reads `git show v1.0.2:...`; a shallow checkout has no tag.
**How to avoid:** `actions/checkout` with `fetch-depth: 0` (fetches all history and tags) [CITED: actions/checkout README]; the lint fails with a clear message when `git rev-parse v1.0.2` fails, and the tag must never move (WIKI-SCHEMA section 2).

### Pitfall 7: Parallel worktrees collide
**What goes wrong:** four agents edit `index.md`, `log.md`, the solution file and shared driver files.
**How to avoid:** schema rule: agents return index and log lines, the coordinator merges once per batch; one `V1Driver.<Slice>.cs` partial per slice; one contract file per slice; behaviour ID area prefixes owned per agent (the lint reports duplicate IDs); `.sln` edited only in Wave 0.

### Pitfall 8: Real-filesystem parallelism and Windows path length
**How to avoid:** unique short `sbk-<guid8>` roots under `%TEMP%`; no `DisableTestParallelization` as a flake fix; the generators never reuse a root across tests; set mtimes explicitly instead of `Task.Delay` for distinct timestamps.

### Pitfall 9: OneDrive placeholder generator is unproven
**What went wrong in the spike (executed):** `CfRegisterSyncRoot` returned `0x00000000` for an unpackaged console app on Windows 11 (build 26300), `CfConnectSyncRoot` with an empty callback table returned 0, but `CfCreatePlaceholders` returned `0x8007017C` with `processed=0` for flags 0, 1, 2 and 3, with and without the connection, so no file appeared. Struct layout was checked by hand but not against a header. [VERIFIED: executed, `dotnet run`]
**Plan:** time-box the placeholder spike (one hour) against the Microsoft Cloud Files samples; keep the P-10 fake-attribute classification test (a plain file reported as dehydrated by a test double) for Phase 4. If the spike fails, the shipped generator is a probe that returns `platform: Cloud Files placeholder could not be created on this machine` and KNOW-08's "builds its layout or skips" is met by the skip. [ASSUMED: that this satisfies the requirement text; confirm with the owner if a real placeholder is mandatory]
**What v1 depends on:** `ReparseFile.IsSymlink` relies on `FileInfo.LinkTarget`, which is non-null only for real symlinks, so a placeholder (reparse-flagged, no link target) is real content (ReparseFile.cs:19-30, doc comment). [VERIFIED: file read]

### Pitfall 10: Test-project strictness arrives in Phase 2
**What goes wrong:** ARCH-03 applies `TreatWarningsAsErrors` and `AnalysisLevel=10.0-all` to every v2 project including these test projects, with a per-project suppression list.
**How to avoid:** write Phase 1 code warning-free at default analysis, `Nullable` enabled, `sealed` classes, file-scoped namespaces, pass `TestContext.Current.CancellationToken` where xUnit1051 asks; Phase 2 then only curates suppressions.

## Code Examples

### TRX skip extraction (verified shape)
```powershell
# Source: executed spike; TRX schema http://microsoft.com/schemas/VisualStudio/TeamTest/2010
[xml]$t = Get-Content $trx
$ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }
$skips = Select-Xml -Xml $t -Namespace $ns -XPath "//t:UnitTestResult[@outcome='NotExecuted']" |
  ForEach-Object { [pscustomobject]@{ Test = $_.Node.testName; Reason = $_.Node.Output.ErrorInfo.Message } }
# Reason is the Assert.Skip / Skip= string verbatim, e.g. "decision:OD1", "platform: not linux", "pending: slice=Backup op=BackupAsync"
```
Gate rules: fail when `Reason` does not match `^(pending|decision|platform):`; fail when the count of `pending:` exceeds the allowance for the slice named in `slice=`; fail when `decision:` appears on a test whose class name does not end `_V1`; fail when total results are zero; print counts per class suffix and prefix to `$GITHUB_STEP_SUMMARY`.

### v1 test-key extraction (verified: 676 total, 676 distinct)
```powershell
# Source: executed this session against tag v1.0.2
foreach ($f in (git ls-tree -r v1.0.2 --name-only | Where-Object { $_ -like 'tests/SavegameBunker.Tests/*.cs' })) {
  $cls = $null; $pending = $false
  foreach ($l in (git show "v1.0.2:$f")) {
    if ($l -match '^\s*(?:public|internal|private)?\s*(?:sealed\s+|static\s+|abstract\s+)*(?:partial\s+)?class\s+(\w+)') { $cls = $Matches[1] }
    if ($l -match '^\s*\[(Fact|Theory)\b') { $pending = $true; continue }
    if ($pending -and $l -match '^\s*(?:public|internal)\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(') { "$cls.$($Matches[1])"; $pending = $false }
  }
}
```
Caveat: the last-seen `class` wins, so a nested helper class declared before later facts in the same file would mis-key them; the 676-distinct result shows it does not occur at the tag, and the TRX `className` check (676 distinct `className.name`) is the cross-check to repeat in the inventory script.

### Reproducible baseline run
```powershell
# Source: executed this session at HEAD 7a8f9bf, whose src/ and tests/ equal v1.0.2 (git diff v1.0.2 HEAD -- src tests is empty; only workflows and .planning differ)
dotnet test tests/SavegameBunker.Tests -c Release --logger "trx;LogFileName=v1.trx" --results-directory <dir>
# Result: Passed! - Failed: 0, Passed: 782, Skipped: 0, Total: 782, Duration: 5 s (SDK 10.0.404, Windows 11)
```
For the recorded baseline, run once from `git worktree add <path> v1.0.2` so the result is attributable to the tag itself, then store the compact per-method outcome list (Class, Method, results, outcome) in the wiki; the 782-row TRX is large and not needed in git.

### Contract + Layout probe usage
```csharp
[Fact, Trait("Behavior", "BHV-BACKUP-0xx"), Trait("Slice", "Backup")]
public async Task Backup_skips_a_save_folder_it_cannot_list_and_names_the_path()
{
    using var world = World.Create();
    var saves = world.SaveFolder("game-a", ("ok.dat", "x"), ("locked/hidden.dat", "y"));
    if (Layouts.DenyRead(Path.Combine(saves, "locked")) is { } why) Assert.Skip(why);   // "platform: deny ACE not enforced"
    var driver = CreateDriver();
    var outcome = await driver.BackupAsync(world.CatalogPath, "game-a", new BackupRequest());
    Assert.Equal(OutcomeKind.Partial, outcome.Kind);
    Assert.Contains(outcome.SkippedPaths, p => p.Equals("locked", StringComparison.OrdinalIgnoreCase));
}
```

## CI changes

1. **`.github/workflows/wiki-lint.yml` (new, ubuntu-latest).** Triggers: `push` to `dev/refactoring` and `main`, and `pull_request`, with `paths: docs/wiki/**, tests/**, scripts/lint-wiki.ps1, .github/workflows/wiki-lint.yml`. Steps: checkout pinned by SHA with `fetch-depth: 0` (existing workflows pin by SHA and use `permissions: contents: read`; follow that), `shell: pwsh` run `./scripts/lint-wiki.ps1`, then `./scripts/test-scripts.ps1` (lint and gate self-tests). Keystone's job is the template (`/c/Dev/Keystone/.github/workflows/wiki-lint.yml`: `paths` filter, `runs-on: ubuntu-latest`, `shell: pwsh`).
2. **`.github/workflows/test.yml` (edit).** Today it triggers on `pull_request: branches [main]`, `workflow_call` and `workflow_dispatch` [VERIFIED: file read]. Add `push: branches: [dev/refactoring]` so Phase 1 runs on the branch where the work lands (ARCH-06 later widens it). Change the Test step to `dotnet test SavegameBunker.sln -c Release --no-build --logger "trx" --results-directory TestResults`, add the new projects to the sln, then a `shell: pwsh` step `./scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json`. `release.yml` calls this workflow via `workflow_call`; the added step must not fail a v1.0.x hotfix build from `main`, where the acceptance projects do not exist (the gate treats "no acceptance TRX" as a failure only when the allowance file demands acceptance, or run the gate only if the projects are present).
3. **Optional Linux acceptance job** (`dotnet test tests/SavegameBunker.Acceptance`): in Phase 1 it runs only generator self-tests, which exercises the `platform:` path and the gate on Linux. Not required by the success criteria; ARCH-06 owns the matrix.
4. **Diagnostic step** on the Windows job printing elevation (`whoami /groups`) and the capability probe summary, so a runner image change that turns tests into `platform:` skips is visible. Consider a per-reason ceiling on `platform:` skips for `windows-latest` in the allowance file.
5. **Pending-skip allowance.** Phase 1: zero. There is no `V2Driver` yet, so a `pending:` skip can only mean an unbuilt slice. Store the allowance in a committed `scripts/skip-allowance.json` (`{ "pendingAllowedSlices": [] }`); Phase 2 changes it to the unbuilt slices, so each phase exit shows up as a reviewed diff. [ASSUMED: the planner may prefer a numeric `-MaxPending`; both satisfy KNOW-09]

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| xUnit v2 + `Xunit.SkippableFact` | xunit.v3 `Assert.Skip` | v3 4.x | No third-party package; skip works from any helper |
| Default `xunit.v3` (MTP v2) | `xunit.v3.mtp-off` while the repo uses `dotnet test <sln>` | .NET 10 SDK | Default package errors on classic `dotnet test` until `global.json` selects MTP [CITED: STACK.md section 9] |
| Per-test `SkipOnLegacy` | Trait-driven skip in the base class | this research | Removes drift |

**Deprecated/outdated:** `Xunit.SkippableFact` (not needed); `Task.Delay` for archive-name uniqueness (use `NextBackupMomentAsync`).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `windows-latest` is elevated so `File.CreateSymbolicLink` works there | Layout generators | Symlink tests become `platform:` skips on CI; the probe makes it safe, only coverage drops |
| A2 | An elevated token without enabled `SeBackupPrivilege` still honours a deny-read ACE for enumeration | Layout generators | Deny-ACL tests skip on CI; same fallback |
| A3 | The `windows-latest` temp folder is NTFS (junctions work) | Layout generators | Junction tests skip with a reason |
| A4 | A `platform:` skip satisfies KNOW-08 for the OneDrive placeholder when the Cloud Files spike fails | Pitfall 9 | Owner may require a real placeholder; scope grows |
| A5 | The skip allowance is best expressed as per-slice list in a committed file | CI changes | Planner may prefer a number; trivial change |
| A6 | `.NET File.CreateSymbolicLink` passes the unprivileged-create flag, so Developer Mode machines can create symlinks | Layout generators | Probe returns a skip on those machines; coverage only |
| A7 | `actions/checkout` with `fetch-depth: 0` also fetches tags | Pitfall 6 | Lint cannot read the tag; fix by `fetch-tags: true` |
| A8 | Unmapped class-level rows (`Class.*` plus count) are acceptable to the owner as "named" tests | v1 test triage | Lint would need per-method rows (about 420 lines) |

## Open Questions

1. **Which decision IDs may tag tests in Phase 1?**
   - What we know: ROADMAP lists OD1, OD8, OD12, OD13, OD17. v1 tests 104, 128, 357, 757 assert behaviour OD15 and OD20 change.
   - What's unclear: whether the owner wants OD15/OD20 added to the list or those tests folded under OD13.
   - Recommendation: add OD15 and OD20 to the accepted list (one constant, used by the gate and the lint) and record the extension in the wiki log and ROADMAP process line.
2. **Writer-open file behaviour (P-09).**
   - What we know: v1 opens sources with `FileShare.Read`; v2 will use shared read; no decision ID covers the change.
   - What's unclear: whether a Phase 1 test for it exists.
   - Recommendation: build the generator, do not port a dependent test; record the v1 behaviour as a pitfall and let Phase 4 add a v2 test with its own decision tag if the owner assigns one.
3. **OneDrive placeholder: is a real placeholder mandatory?** Recommendation: time-box a spike; accept the skip fallback (A4).
4. **Where do the 20 `KnownGamesCatalogTests` and the other leaf tests live?** Recommendation: unmapped with reason `leaf-copy`, copied with the leaf in Phase 2; confirm that is acceptable for KNOW-06's "ported or listed".
5. **Should the v1 inventory include per-method results in git?** Recommendation: compact CSV-like page under `docs/wiki/behaviors/` (about 676 lines) plus summary counts; the TRX itself is not committed.
6. **Do the tri-state/resolved-path overlap semantics belong to a Phase 1 `Paths` test?** `PathCompare.IsSameOrInside` is a pure prefix rule; OD1's resolved-path rule (CAT-03/04) is Phase 3. Recommendation: port only the pure rule now and keep it off the OD1 tag.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK | build, test | yes | 10.0.404 pinned via `global.json` (8.0.428, 9.0.321, 11.0.100 also installed) | none needed |
| PowerShell 7 | lint, gate, inventory scripts | yes (local) | 7.7.0 | Windows PowerShell 5 lacks `[IO.Path]::GetRelativePath` ergonomics; require pwsh |
| git + tag `v1.0.2` | lint, inventory | yes | tag object `1b2fc374a5e47e8fd33fe4b38a604734274b9f3b`, commit-ish resolves; HEAD 7a8f9bf | none; tag must never move |
| NuGet access | restore of xunit.v3 packages | yes | packages restored in spike | none |
| `pwsh` on `ubuntu-latest` | lint job | yes [CITED: runner-images readme] | 7.6.x listed for 24.04; `ubuntu-latest` may already be 26.04 (Nov 2026 migration noted) | `pwsh --version` step prints the actual version |
| `windows-latest` elevation / symlink privilege | generators | unknown | not measured | probes turn gaps into `platform:` skips |
| Cloud Files API (`cldapi.dll`) | placeholder generator | partially: register works, placeholder creation failed | Windows 11 build 26300 | skip with reason (Pitfall 9) |
| Keystone `scripts/lint-wiki.ps1` | lint base | yes, `C:/Dev/Keystone/scripts/lint-wiki.ps1` (90 lines) | read this session | copy and extend |

**Missing dependencies with no fallback:** none.
**Missing dependencies with fallback:** OneDrive placeholder (skip), symlink privilege on CI (skip).

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xunit.v3.mtp-off 4.0.4 (new projects); xunit 2.9.3 (v1 project, untouched until Phase 2) |
| Config file | none; project files only. `Acceptance` and `Acceptance.V1` are `OutputType Exe` |
| Quick run command | `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --filter "FullyQualifiedName~<Contract>_V1"` and `pwsh scripts/lint-wiki.ps1` |
| Full suite command | `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults` then `pwsh scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json` and `pwsh scripts/lint-wiki.ps1` |

### Phase Requirements to Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| KNOW-01 | Wiki pages satisfy schema; claims carry citations | lint | `pwsh scripts/lint-wiki.ps1` | Wave 0 |
| KNOW-02 | Lint fails on unresolved ID / unknown test ID | script self-test | `pwsh scripts/test-scripts.ps1` (bad fixtures must exit 1) | Wave 0 |
| KNOW-03 | Contracts reach only slice interfaces; every contract has a `_V1` subclass | unit (reflection) + lint rule over `Contracts/` | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~Completeness"` | Wave 0 |
| KNOW-04 | Ported tests pass on V1Driver; decision-tagged ones skip with `decision:ODn` | acceptance | `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` | Wave 1 |
| KNOW-05 | Message map known rows map; unknown text fails | unit | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~V1MessageMapTests"` | Wave 1 |
| KNOW-06 | Inventory matches the tag; every method ported or listed | lint (extractor vs pages) | `pwsh scripts/lint-wiki.ps1` | Wave 0 (script), Wave 2 (content) |
| KNOW-07 | Fixtures binary-marked; hashes stable on checkout | unit + git check | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~FixtureIntegrity"` | Wave 0 |
| KNOW-08 | Each generator builds its layout or skips with `platform:` | acceptance self-tests | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~LayoutSelfTests"` | Wave 1 |
| KNOW-09 | Gate fails on excess pending, unknown prefix, zero tests | script self-test with synthetic TRX | `pwsh scripts/test-scripts.ps1` | Wave 0 |
| KNOW-10 | Every inventory entry linked; UI script covers each | lint (link check) + review | `pwsh scripts/lint-wiki.ps1` | Wave 2 |

### Sampling Rate
- **Per task commit:** the task's quick command (lint for wiki tasks; the slice's `_V1` filter for port tasks).
- **Per wave merge:** full suite command above.
- **Phase gate:** full suite green, lint clean with the three schema warnings promoted to errors, gate green with zero `pending:`, before `/gsd-verify-work`.

### Wave 0 Gaps
- [ ] `.gitattributes` binary rules (first commit) and `.gitignore` entry for `.obsidian/` (schema section 3; not present today)
- [ ] `tests/SavegameBunker.Acceptance` and `tests/SavegameBunker.Acceptance.V1` projects, added to `SavegameBunker.sln`
- [ ] `InternalsVisibleTo Include="SavegameBunker.Acceptance.V1"` next to the existing line at `src/SavegameBunker/SavegameBunker.csproj:93` (the only v1 edit)
- [ ] Driver interfaces and records, `World`/`TempRoot`, capability probes, trait-driven skip base class, completeness test
- [ ] `scripts/lint-wiki.ps1`, `check-test-skips.ps1`, `inventory-v1-tests.ps1`, `test-scripts.ps1` with `scripts/fixtures/` good and bad cases
- [ ] `docs/wiki/` skeleton (`index.md`, `log.md`, `about.md`), CLAUDE.md "The Wiki" section
- [ ] Workflow changes (`wiki-lint.yml`, `test.yml`)

## Security Domain

Applicable at low weight: this phase ships no product code. `security_enforcement` is absent in `.planning/config.json` (treated as enabled), so the relevant categories are listed.

### Applicable ASVS Categories
| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | none (no accounts) |
| V3 Session Management | no | none |
| V4 Access Control | partial | Deny-ACL fixtures change permissions on temp folders only; cleanup resets ACLs; never touch paths outside the test root |
| V5 Input Validation | yes | Hostile entry names (`CON`, `a.`, `a `, `C:x`, `..\x`, `a:b`) are built in memory and handed to the engine under test; the harness itself must never extract an archive with `ExtractToDirectory`; the lint treats wiki text as data and must not execute it |
| V6 Cryptography | no | none (SHA-256 is Phase 4) |
| V12 Files and Resources | yes | Junction/symlink fixtures only inside the temp root; delete links non-recursively; refuse deletes outside the root |
| V14 Configuration (CI) | yes | New workflows pin actions by SHA like the existing ones, `permissions: contents: read`, no `${{ }}` interpolation of untrusted input into `run:` |

### Known Threat Patterns for this stack
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Recursive delete following a junction out of the temp root | Tampering / Information loss | Guarded `TempRoot.Delete`: assert prefix, unlink reparse points first |
| Zip-slip from fixture archives with `..\x` entries | Tampering | Never extract fixtures in the harness; only the engine under test opens them |
| Workflow script injection via branch name or test names | Elevation | Pass values through `env:` and quote; the gate reads files, not event fields |
| Typosquatted test packages | Supply chain | Exact versions pinned; same publisher as already-used `xunit` family |
| Lint executing wiki content | Tampering | Parse only; no `Invoke-Expression`, no dot-sourcing of docs |

## Plan decomposition guidance (for the planner)

Suggested waves; each parallel unit owns disjoint files so worktrees merge cleanly.

- **Wave 0 (serial, one agent):** (1) `.gitattributes` + `.gitignore`; (2) IVT line; (3) both project scaffolds, sln, driver interfaces, `World`, probes, trait-skip base, completeness test; (4) lint skeleton, gate, inventory script, `test-scripts.ps1` and fixtures; (5) wiki skeleton, `about.md`, CLAUDE.md "The Wiki" section; (6) workflow files. Exit: empty suite runs on `windows-latest`, lint clean on an empty wiki, gate self-test green.
- **Wave 1 (parallel, up to 4 worktrees):** per slice: `Contracts/<Slice>Contract.cs`, `V1Driver.<Slice>.cs`, `*_V1.cs`, wiki area pages and `BHV-<AREA>` IDs (areas owned per agent). Suggested split: (a) Paths + Catalog, (b) Backup, (c) Restore + the v1-message-map unit tests, (d) Status + Scan + fixture corpus and generators. Ingest of `SPEC.md` and `docs/DECISIONS.md` into `invariants/` precedes this wave (schema step 1).
- **Wave 2 (parallel):** unmapped-list ingest for view-model test files (schema step 3), services/view-model concepts (step 4), views, UAT files at the tag, feature inventory and the v2 UI acceptance script (step 5), `fix` commits to `cases/` (61 commits begin with `fix` at the tag [VERIFIED: `git log v1.0.2 --grep="^fix" | wc -l` = 61]) (step 6), RETROSPECTIVE and CONCERNS to pitfalls (step 7), sources (step 8).
- **Wave 3 (serial):** baseline run from a worktree at the tag and the inventory page; full lint plus semantic pass; flip the three lint warnings to errors; delete `.planning/WIKI-SCHEMA.md` only after CLAUDE.md and `about.md` carry the rules; record the phase exit in `log.md`.

Feature-inventory sources: SPEC.md sections 1-4 and UI (headings at lines 132-340 [VERIFIED: grep]), `.planning/phases/01-bugfixing-refactoring/01-UAT.md` and `.planning/phases/02-audit-follow-ups/02-UAT.md` (both exist at the tag [VERIFIED: `git ls-tree -r v1.0.2`]), the five dialog XAML files (`AboutDialog`, `AddGameDialog`, `ChangeSaveFolderDialog`, `RestorePickerWindow`, `ScanWindow`) plus `MainWindow.xaml` [VERIFIED: ls], and `docs/userguide/{en,de}`.

## Sources

### Primary (HIGH confidence)
- Executed this session: xunit.v3.mtp-off spike (pass, static and dynamic skip, `SkipUnless`, theory rows, cross-assembly abstract inheritance, trait-driven skip, TRX layout); v1 test run (782 passed); PowerShell extractor (676 distinct keys); ACL/symlink probe; Cloud Files API spike (register ok, create failed).
- Files read: `.planning/REQUIREMENTS.md`, `ROADMAP.md`, `STATE.md`, `WIKI-SCHEMA.md`, `MILESTONE-CONTEXT.md`, `research/ARCHITECTURE.md` (sections 1-4), `research/STACK.md` (sections 7-9, installation), `research/PITFALLS.md` (P-08, P-09, P-10, P-16, P-22, M-03), `research/SUMMARY.md` (row table), v1 `src/SavegameBunker/Services/{BackupService,RestoreService,GameCatalog,PathResolver,PathCompare,IdSlug,ReparseFile,BackupComparer,KnownGamesScanner,SaveStatusScanner}.cs`, `Models/*.cs`, `ViewModels/{BulkRunRules,CatalogSession}.cs`, `SavegameBunker.csproj`, `tests/SavegameBunker.Tests/{TestFileSystem,SavegameBunker.Tests.csproj}` and test-name listings, `.github/workflows/test.yml`, `release.yml`, `.gitattributes`, `.gitignore`, `Directory.Build.props`, `global.json`, `C:/Dev/Keystone/scripts/lint-wiki.ps1` and its workflow.
- NuGet flat-container and search API (versions, authors, owner, downloads), 2026-12-08.

### Secondary (MEDIUM confidence)
- [github.com/actions/runner-images Ubuntu2404-Readme](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2404-Readme.md): preinstalled PowerShell 7.6.10; the same search noted `ubuntu-latest` migrating to 26.04 in November 2026, so confirm the version in the job log.
- [GitHub Docs: Building and testing PowerShell](https://docs.github.com/en/actions/tutorials/build-and-test-code/powershell): pwsh and Pester preinstalled on hosted runners.
- `.planning/research/STACK.md` section 9 (xunit default-package failure reproduced there, `mtp-off` success reproduced here).

### Tertiary (LOW confidence)
- Web search for `windows-latest` elevation and symlink behaviour returned only general Windows rules (admin or Developer Mode), nothing runner-specific: treat A1 to A3 as unverified and rely on probes.
- Cloud Files struct layout for `CF_PLACEHOLDER_CREATE_INFO` was written from memory of the header; the failing `0x8007017C` may be a layout error, not an environment limit.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, executed in this environment on SDK 10.0.404.
- Architecture (two-project contract/driver, trait-skip, gate): HIGH, each mechanism executed; the V1Driver mapping content is derived from code read but not yet written.
- Test triage and decision mapping: MEDIUM, based on test names and the service code, not on reading every test body; the planner confirms per file.
- Layout generators: MEDIUM for junction/ACL/lock, LOW for placeholder, unmeasured for `windows-latest`.
- CI changes: MEDIUM; workflows read, not run.
- Pitfalls: HIGH where tied to executed evidence or code lines, MEDIUM where carried from `.planning/research/PITFALLS.md`.

**Research date:** 2026-12-08
**Valid until:** 2027-01-07 (30 days) for package versions; the tag-based facts are permanent; re-check the `ubuntu-latest` image if the lint job fails on pwsh.
