# Architecture Research: v2.0 integration and build order

**Domain:** Windows desktop save-game backup tool (WPF + framework-free Core), rebuild milestone
**Researched:** 2026-12-07
**Confidence:** HIGH for the integration design (derived from MILESTONE-CONTEXT.md, v1 source and
the existing test project); MEDIUM for tool-behaviour details marked below (xunit.v3 on
`net10.0`, BannedApiAnalyzers corner cases). Every MEDIUM item is something the phase-2 failing
fixtures or a one-hour spike will confirm; none changes the architecture.

Scope note: locked decisions (OD1-OD17, section 7 rejections) are taken as given. This document
only answers *how the pieces plug together* and *in what order to build them*. Where it
interprets a contract, it says so; where it finds a hole in the plan, it lists it under
"Gaps in the plan" so the roadmapper can assign it.

---

## 1. System overview

```
 tests/                                         src/
 +--------------------------------+             +----------------------------------------------+
 | SavegameBunker.Acceptance      |             | SavegameBunker.App   (net10.0-windows, WPF)  |
 |  IEngineDriver (slice ifaces)  |             |  Views / XAML                                |
 |  abstract *Contract test cls   |             |  ViewModels (thread-agnostic)                |
 |  V2Driver  (net10.0)           |             |  QueueBridge  IUiDispatcher  CommandGate     |
 +---------------+----------------+             |  DialogService  Messages(.resx)              |
                 |                              |  Windows impls: KnownFolders, PathCanonicalizer|
 +---------------+----------------+             |  App.OnStartup = ONLY composition root       |
 | SavegameBunker.Acceptance.V1   |             +----------------------+-----------------------+
 |  (net10.0-windows, TEMPORARY)  |                                    | references
 |  V1Driver + *_V1 subclasses    |                                    v
 +---------------+----------------+             +----------------------------------------------+
                 | references                   | SavegameBunker.Core  (net10.0, no Windows API)|
                 v                              |  Contracts: Snapshot, Diff, EnsureBackupResult,|
        legacy/SavegameBunker (v1, frozen)      |    RestorePlan, outcomes, GameId, ArchiveName |
                                                |  Seams: IFileOperations, IPathCanonicalizer,  |
 Core.Tests (net10.0, Linux+Windows)            |    KnownFolderValues (data), TimeProvider     |
 App.Tests  (net10.0-windows)                   |  Engine: walker, ArchiveWriter/Verifier/Store,|
                                                |    BackupEngine, StatusEngine, RestoreEngine, |
                                                |    RecoveryPolicy, OperationQueue, Catalog    |
                                                |  EngineServices.Create(...)  (one wiring fn)  |
                                                +----------------------------------------------+
```

Dependency direction: `Views -> ViewModels -> Core interfaces`; `App -> Core`; `Core -> BCL only`.
`Acceptance` and `Core.Tests` reference Core only. Only `Acceptance.V1` references `legacy/`.

---

## 2. New, modified and reused components

### 2.1 New (written in the final design)

| Component | Project | Phase | Notes |
|-----------|---------|-------|-------|
| `IEngineDriver` (six slice interfaces), `V2Driver`, `Pending.Skip` helper, three-bucket report script | Acceptance | 1 (interface, V1), 2 (V2 skeleton) | See 3 |
| `SavegameBunker.Acceptance.V1` (V1Driver + `*_V1` subclasses) | tests, temporary | 1 | Deleted whole in phase 5 |
| `Core` and `App` projects, `Core.Tests`, `App.Tests`, architecture tests, API-ban fixtures | all | 2 | |
| `GameId`, `ArchiveName`, outcome records, `FailureCode`/`WarningKind` enums, `OperationProgress` | Core | 2 | |
| `IFileOperations` + `RealFileOperations` + `FaultInjectingFileOperations` (test) | Core / Core.Tests | 2 | See 4 |
| `KnownFolderValues` (record), `IPathCanonicalizer` | Core | 2 | See 8 |
| `Snapshot`, `FileEntry`, `Diff` types + `WindowsPathComparer` | Core | 2 (types), 4 (logic) | See 5 |
| `EnsureBackupResult` (5-case union), `RestorePlan`, `Manifest` (shape) | Core | 2 | |
| Engine-facing interfaces (`ICatalogService`, `IBackupEngine`, `IStatusEngine`, `IRestoreEngine`) and `EngineServices` | Core | 2 | See 9 |
| `OperationQueue` + `IOperationObserver` | Core | 2 | See 7 |
| `LayoutGuard` (overlap rule), catalog load/seed/validate/write, `CatalogLocator` | Core | 3 | |
| `SingleInstanceGuard` | App | 3 | App-level, no driver slice |
| `SnapshotWalker`, `Hasher`, `ArchiveWriter`, `ArchiveVerifier`, `ArchiveStore`, `LegacyArchiveReader`, `BackupEngine`, `StatusEngine`, known-games scan, `ArchiveRelocator` (F4 core) | Core | 4 | |
| `RecoveryPolicy` (pure), `RecoveryRunner`, `RestoreEngine`, journal store | Core | 5 | |
| `QueueBridge`, `IUiDispatcher`, `CommandGate`, view models, `FakeEngine` (test) | App / App.Tests | 7 | |
| `SettingsStore`, `FileLog` | Core (logic) + App (paths) | 7 | See 8.4 |

### 2.2 Copied and adapted leaves (R1) - not new designs

`PathResolver` (becomes an instance over `KnownFolderValues`, typed errors instead of `out string`),
reparse/junction rules from `DirectoryWalk`/`ReparseFile` (folded into `SnapshotWalker`),
`known-games.json` + `KnownGamesCatalog`, `IdSlug` (feeds `GameId`), `PathCompare` (becomes
`WindowsPathComparer`), size/elapsed formatters (App), `WikiUrl`, `HelpPath`, `DropFolder`, icons,
styles, XAML (phases 7-8). `KnownFolders.cs` P/Invoke moves to App unchanged.

### 2.3 Modified existing files (the complete list)

| File | Change | Phase |
|------|--------|-------|
| `src/SavegameBunker/SavegameBunker.csproj` (v1) | add `<InternalsVisibleTo Include="SavegameBunker.Acceptance.V1" />` - the **only** v1 edit; must land before the move to `legacy/` | 1 |
| `SavegameBunker.sln` | add Acceptance, Acceptance.V1; phase 2 swaps `src/SavegameBunker` for `legacy/SavegameBunker`, adds Core/App/Core.Tests/App.Tests; phase 5 removes legacy + V1 project | 1,2,5 |
| root `Directory.Build.props` | strictness (`TreatWarningsAsErrors`, `AnalysisLevel`) must **not** reach `legacy/`: give `legacy/Directory.Build.props` its own minimal content (MSBuild uses the nearest file and does not chain unless imported) | 2 |
| `.github/workflows/test.yml` | matrix per A4; wiki lint job from phase 1 | 1,2 |
| SPEC.md, DECISIONS.md, CLAUDE.md | per phase that implements a decision (OD1-OD3 rewrite hard constraints) | 2,3,4,5,9 |

### 2.4 Deleted

`tests/SavegameBunker.Tests` (end of phase 1 exit, executed in phase 2), `legacy/`,
`SavegameBunker.Acceptance.V1`, `SkipOnLegacy` calls and the `pending` path (phase 5 exit).

---

## 3. IEngineDriver: the black-box seam

### 3.1 Project split (decide in phase 1, not phase 2)

`V1Driver` needs `net10.0-windows` (it references the WPF v1 assembly). `V2Driver` and the test
bodies must run on Linux (A4). A single multi-targeted test project would run the net10.0 target
on Windows too and double-count V2. Recommended split:

- `tests/SavegameBunker.Acceptance` (`net10.0`): `IEngineDriver`, world/fixture builders, **abstract
  contract test classes** (`public abstract class BackupContract` with all the `[Fact]`s and an
  abstract `CreateDriver()`), `V2Driver`, and the concrete `BackupContract_V2 : BackupContract`.
- `tests/SavegameBunker.Acceptance.V1` (`net10.0-windows`, project reference to the Acceptance
  project and to v1): `V1Driver` and `BackupContract_V1 : BackupContract` subclasses.

Why this shape:

- xUnit discovers inherited test methods on a concrete subclass, including across assemblies
  (base class must be `public`). Each driver therefore reports its own pass/pending/fail
  buckets by class name (`...Contract_V1` / `..._V2`) and by a `[Trait("Driver","V1")]` on the
  subclass - the "three buckets per driver" requirement falls out of the test runner, with no
  `[Theory]` data plumbing.
- Phase 1 creates both projects with only the V1 subclasses populated; phase 2's move to
  `legacy/` then only edits one `ProjectReference` path. Phase 5 deletes one project and edits
  no test.
- A4's "V1Driver on windows-latest only, V2Driver on both" is a project-level CI decision.
- The "no v2 project references `legacy/`" architecture test (A2) must whitelist
  `Acceptance.V1` (a test-support project, not a v2 product project); state this in the test.

### 3.2 Interface shape

Do not make one 40-method interface. Split by **slice**; the slice is the unit of "pending",
of the `[Trait("Slice", ...)]` tag, of parallel ports in phase 1 and of `V1Driver`/`V2Driver`
partial-class files (`V1Driver.Backup.cs`), which removes merge conflicts when phase 1 ports test
files in parallel worktrees.

```csharp
public enum Slice { Paths, Catalog, Backup, Status, Scan, Restore }

public interface IEngineDriver : IPathsDriver, ICatalogDriver, IBackupDriver,
                                  IStatusDriver, IScanDriver, IRestoreDriver
{
    DriverKind Kind { get; }                 // V1 | V2 - only for SkipOnLegacy and reporting
    KnownFolderValues Folders { get; }       // the values THIS driver resolves %DOCUMENTS% etc. with
}

public interface IBackupDriver
{
    // The world is the filesystem. The driver gets paths, never engine objects.
    Task<BackupOutcome> BackupAsync(string catalogPath, string gameId, BackupRequest request,
                                    CancellationToken ct = default);
    Task<IReadOnlyList<ArchiveInfo>> ListArchivesAsync(string catalogPath, string gameId);
    Task<DeleteOutcome> DeleteArchiveAsync(string catalogPath, string gameId, string archivePath);
}

public interface IRestoreDriver
{
    Task<RestoreOutcome> RestoreAsync(string catalogPath, string gameId, string archivePath,
                                      Func<PromptInfo, bool> confirm, CancellationToken ct = default);
}
```

Neutral result records (owned by the test project, never v1/v2 types):

```csharp
public sealed record BackupOutcome(
    OutcomeKind Kind,                              // Created | Reused | Partial | NothingToProtect
                                                   // | Failed | Cancelled | Declined | Restored | NoOp
    string? ArchivePath,
    ArchiveKind NameKind,                          // Plain | Partial | PreRestore (legacy names only)
    IReadOnlyList<string> SkippedPaths,
    IReadOnlyList<DriverWarning> Warnings,         // (WarningKind Kind, string? Path)
    FailureCode? Failure,                          // null unless Kind == Failed
    IReadOnlyList<PromptRecord> Prompts);          // what confirm() was asked and answered
```

Design rules:

1. **Outcome kind is a closed enum plus a failure code, never message text.** `V1Driver` derives
   it from the call, `OperationResult.{Success,Cancelled,HasWarning}`, the returned archive path and
   its `-partial`/`-pre-restore` suffix, the internal overload's skipped-paths list and the
   filesystem. Where v1 returns only prose for a failure (refusals), `V1MessageMap.cs` holds an
   exact-match table of known v1 messages -> `FailureCode`; an unmatched message throws
   `UnmappedV1MessageException` (test fails loudly, per W2). One file, reviewed by hand in phase 1.
2. **Declined vs no-op can never look alike**: `OutcomeKind.Declined` (confirm returned false) and
   `NoOp`/`Reused` are distinct values, and `Prompts` records every prompt with the answer given.
   A decline test asserts `Declined` *and* the resulting tree (nothing written, nothing removed).
3. **Confirm callback is synchronous in the driver** (`Func<PromptInfo,bool>`) so test bodies are
   one-liners (`confirm: _ => true`). `V2Driver` adapts it to Core's async confirmation
   (`Func<RestorePrompt, CancellationToken, ValueTask<bool>>`, section 9); `V1Driver` adapts it to
   v1's `Func<RestorePrompt,bool>`. Decision-ordering tests (OD13: v2 asks *before* writing the safety
   copy, v1 after) need no extra interface: the test's callback inspects the archive folder at prompt
   time and stores what it saw in its own closure.
4. **`Folders` is part of the driver**, because v1 cannot be pointed at synthetic Known Folders
   (it calls `Environment.GetFolderPath` and `SHGetKnownFolderPath` directly). `V1Driver.Folders`
   returns the real machine values; `V2Driver.Folders` returns synthetic ones. Path tests assert
   `Resolve("%DOCUMENTS%/x") == Path.Combine(driver.Folders.Documents, "x")`. Tests that need
   `%APPDATA%` and friends therefore never hard-code a location, and everything else uses
   absolute templates inside the temp world.
5. **Crash-point, recovery-drill and API-ban tests are not driver tests.** v1 has no seam to inject
   faults, so they live in `Core.Tests` and the drill project. "Whole acceptance suite passed on
   V2Driver, zero pending" at phase 5 exit therefore concerns the black-box behaviours only.
6. **`V2Driver` is a second composition root**, so it must not hand-wire services (drift risk).
   It calls `EngineServices.Create(...)` (section 9) with a synthetic `KnownFolderValues`, the real
   `RealFileOperations`, a fake `TimeProvider` when a test needs one and the portable
   `IPathCanonicalizer`.

### 3.3 "Not implemented" becomes a skip: xUnit v2 vs v3

Facts (verified against xunit.net docs, HIGH):

| | xUnit v2 (2.9.3, what the repo uses) | xUnit v3 |
|---|---|---|
| Static skip | `[Fact(Skip = "...")]`, or a `FactAttribute` subclass that sets `Skip` in its constructor | same |
| Dynamic skip from test body or helper | **none built in**; needs the test-only package `Xunit.SkippableFact` (`[SkippableFact]`/`[SkippableTheory]`, `Skip.If`, throws `SkipException`) | `Assert.Skip(reason)`, `Assert.SkipWhen`, `Assert.SkipUnless`; usable from any helper because it just throws |
| Exception-based | n/a | any exception whose message starts with `$XunitDynamicSkip$` is a skip |
| Dynamic-skipped tests run | n/a | through the full pipeline: constructor, fixtures, disposal run before the skip applies (temp worlds still get cleaned up) |

Recommendation: **the Acceptance projects use xunit.v3** (they are brand new; the v2-only
`tests/SavegameBunker.Tests` is deleted in phase 2 and may coexist until then). Reasons: `Assert.Skip`
works from inside the driver, no third-party package, no attribute swap on every test, and
`TestContext.Current.CancellationToken` for cancellable tests. Consequences to accept: v3 test
projects are `OutputType=Exe`; `Microsoft.NET.Test.Sdk` plus `xunit.runner.visualstudio` 3.x
keep `dotnet test` and the existing CI command working; minimum supported target is net8.0, so
`net10.0` is expected to work by roll-forward (MEDIUM - confirm in the first phase-1 plan with a
two-test spike before anything is ported). Fallback if the spike fails: stay on 2.9.3 and add
`Xunit.SkippableFact`, using `[SkippableFact]` everywhere; only the one helper below changes.

The mechanism is one 10-line helper called from every unbuilt `V2Driver` method; no decorator
over six interfaces, no try/catch in tests:

```csharp
internal static class Pending
{
    [DoesNotReturn]
    public static T Skip<T>(Slice slice, string operation) =>
        throw SkipHelper.Raise($"pending: slice={slice} op={operation}");   // v3: Assert.Skip(...)
}
// V2Driver.Backup.cs, until phase 4:
public Task<BackupOutcome> BackupAsync(...) => Pending.Skip<Task<BackupOutcome>>(Slice.Backup, nameof(BackupAsync));
```

Conventions that make the three buckets machine-countable:

- Reason prefixes are the contract: `pending:` (slice not built in V2), `decision:OD1` (changed by a
  decision, skipped on V1), `platform:` (OS/capability, set statically).
- **Static, OS-dependent skips** (junction, ACL deny, OneDrive placeholder, Windows path
  semantics) use a `[WindowsFact]` attribute that sets `Skip` in its constructor; this works in v2
  and v3 and shows up at discovery time. Do **not** use dynamic skip for these.
- **Decision-tagged tests** call `driver.SkipOnLegacy("OD1")` as the first statement
  (`Assert.SkipWhen(Kind == V1, "decision:OD1")`). A second test-assembly check (Acceptance project,
  reflection over `[Trait("Decision", ...)]` methods plus a text scan for the helper call) keeps the
  tag and the skip from drifting apart.
- `scripts/acceptance-report.ps1` reads the TRX (`NotExecuted` + message prefix) and prints
  passed / pending / failed per driver and per slice. Phase exit checks become: failed = 0,
  `pending` count for slices <= the phase's slice = 0. The `slice=` in the reason names the slice
  of the *operation that was unbuilt*, so a restore test whose arrange step calls backup is
  correctly pending on `backup` until phase 4 - which is the right order anyway.
- Parallelism: tests that touch process-global state (environment variables, `Strings.Preload` in
  the V1 project) go into one `[Collection]`; everything else gets a unique temp world.

---

## 4. IFileOperations: the mutation seam

### 4.1 What the interface is

**Every method on `IFileOperations` is a mutation; reads are not on it.** This removes the
"which operations count" question: the fault wrapper counts every call that reaches it, and a new
mutating capability cannot be added without becoming countable and injectable. Reads
(`File.OpenRead`, `Directory.EnumerateFileSystemEntries`, `ZipFile.OpenRead`, `File.Exists`) stay
direct `System.IO` in Core: the walk and verifier work on real temp directories in tests, and the
ACL/junction/placeholder fixtures need the real filesystem anyway.

| Method (all mutating, each = one counted call) | Used by | Phase |
|---|---|---|
| `CreateDirectory(path)` | backup (archive folder), restore (staging parent), journals dir | 2 |
| `CreateArchive(stagingPath, ArchivePayload, ct, IProgress)` -> zip containing payload + manifest, flushed | `ArchiveWriter` | 2 |
| `ExtractArchive(archivePath, destDir, ExtractionPlan, ct, IProgress)` -> payload only (never `.savegamebunker/`), manifest mtimes applied, **one call** | `RestoreEngine` (staging extraction); no trial restore exists (F4) | 2 |
| `PublishNew(from, to)` -> move file, fails if `to` exists | backup publish (rename without overwrite) | 2 |
| `MoveDirectory(from, to)` (retry on sharing violation only) | restore aside / move in / recovery | 2 |
| `DeleteFile(path)`, `DeleteDirectory(path)` (recursive) | stale staging cleanup, restore cleanup, restore picker delete | 2 |
| `WriteDurable(path, bytes)` -> create/truncate, write, `Flush(true)` | restore journal | 2 |
| `ReplaceFile(tempPath, targetPath)` | catalog write, settings write | 2 |
| `CopyNew(from, to)` -> copy, fails if exists | F4 archive relocation | 2 |
| `AppendLine(path, text)` | `FileLog` | 2 (see 4.4) |

Two corrections the roadmapper should carry into phase 2's plan:

- **Write a mutation inventory table in phase 2 and review it against every later phase** (catalog
  seed/write, backup staging/publish/cleanup, restore, journal write/delete, F4 copy, archive
  delete, settings write, log append). The interface must be complete at phase 2 exit (RETROSPECTIVE
  lesson 1); F4's copy and the log append are not mentioned in section 3 of the milestone context but
  are mutations.
- Zip creation and extraction are *inside* the seam as single calls because `ZipFile.Open` /
  `CreateFromDirectory` / `ExtractToDirectory` are on the ban list. Consequence: a crash *inside*
  extraction leaves a half-filled staging folder. That is safe by design (staging is never trusted
  alone, section 6.3) and is exercised by the "tear" fault mode below.

### 4.2 Banned APIs: the seam is the only place

`RealFileOperations.cs` is the single file allowed to call the banned symbols. Mechanism
(BannedApiAnalyzers, `RS0030`; symbol-level, so MEDIUM on corner cases):

- `BannedSymbols.txt` per project via `<AdditionalFiles>`; the one allowed file carries a file-level
  `#pragma warning disable RS0030`. An architecture test (source-text scan) asserts that this
  pragma exists in exactly one file in the repository. This is the cheapest way to make "the only
  place" mechanically true; no per-file allow-list exists in the analyzer.
- The milestone's list (A3) is **incomplete as written**. Bans cannot depend on argument values, so
  anything that can mutate in *some* overload must be banned wholesale. Add at least:
  `File.Copy`, `File.Create`, `File.Open`, `File.OpenWrite`, `File.AppendAll*`, `File.SetLastWrite*`,
  `File.SetCreation*`, `File.SetAttributes`, `File.SetUnixFileMode`, `File.CreateSymbolicLink`,
  `File.Move` (all), `FileInfo.{Delete,MoveTo,CopyTo,Replace,Create,Open*,AppendText,CreateText}`,
  `DirectoryInfo.{Create,Delete,MoveTo,CreateSubdirectory}`, `Directory.{CreateDirectory,Move,Delete,
  SetLastWrite*,CreateSymbolicLink}`, `FileSystemInfo.{Delete,CreationTime*,LastWriteTime*}` setters,
  every `FileStream` constructor (reads use `File.OpenRead`/`File.OpenHandle` with read mode only),
  `StreamWriter(string)` ctors, `ZipFile.{Open,CreateFromDirectory,ExtractToDirectory}`,
  `ZipFileExtensions.*` (create/extract), `ZipArchive..ctor(Stream, ZipArchiveMode)` (reads use
  `ZipFile.OpenRead`), `ZipArchive.CreateEntry`, `ZipArchiveEntry.{Delete,ExtractToFile}`,
  `Path.GetTempFileName` (it creates a file). Property setters may need accessor-level IDs
  (`M:...set_LastWriteTimeUtc(System.DateTime)`); the failing fixture decides.
- Core-only additional bans that exist to protect section 8 and the clock: `Environment.GetFolderPath`,
  `Environment.GetEnvironmentVariable`, `Environment.ExpandEnvironmentVariables`,
  `AppContext.BaseDirectory`, `DateTime.Now/UtcNow`, `DateTimeOffset.Now/UtcNow`,
  `Stopwatch.GetTimestamp`, `Task.Delay` overloads without a `TimeProvider`, `Thread.Sleep`.
- App-only: `MessageBox`; and the same mutation list (the log and settings go through the seam too).
  The pre-window last-resort failure report that v1 does with a native `MessageBox` needs a
  sanctioned replacement (a P/Invoke `MessageBoxW` in one pragma'd class, or `TaskDialog`);
  decide it in phase 2 or the ban will be suppressed ad hoc in phase 7.
- View-model rules (no `System.Windows.Threading`/`System.Windows.Data`) cannot be expressed as a
  per-namespace ban list in a shared assembly. Implement them as an **architecture test over IL
  metadata** (`System.Reflection.Metadata` is in the shared framework, no package): enumerate member
  references of every type in `SavegameBunker.App.ViewModels` and fail on any declaring type in
  `System.Windows.*`. A text scan for `using System.Windows.Threading` is the fallback and is weaker.
- **Failing fixtures**: one directory per rule group under `tests/fixtures/api-bans/`, each a tiny
  csproj that imports the real `Directory.Build.props` and the real `BannedSymbols.txt` by path,
  excluded from the solution and from globbing. One `dotnet build` per group, asserting the exact
  set of `RS0030` locations in the output (a fixture with 12 violations is one build, not 12).
  Include one *positive control* (the same code inside the sanctioned file compiles) so a fixture
  cannot fail for the wrong reason.

### 4.3 Call-index fault injection

`FaultInjectingFileOperations(IFileOperations inner, FaultPlan plan)` in `Core.Tests`; it records a
`CallLog` (method + paths) and applies one fault at call N:

| Mode | Simulates | Wrapper behaviour |
|---|---|---|
| `FailBefore(n)` | ordinary I/O error (disk full, denied); process alive | throw `IOException` instead of calling inner |
| `CrashAfter(n)` | kill after call n returned | call inner, then enter **dead** state |
| `Tear(n)` | torn write | call inner, truncate the produced file/folder partially, then dead |
| `CancelAfter(n)` | user cancel at boundary | call inner, then cancel the test's `CancellationTokenSource` |

**The dead state is the key detail.** After a crash fault, *every* later call through the wrapper
throws `SimulatedCrash`. Core's service boundary catches exceptions and converts them to outcomes
(and may try to roll back); with the dead state those rollback attempts cannot touch the disk, so
the directory is exactly as a killed process would leave it. Without it, the engine's own
catch-all would "recover" and hide the bug. The test then builds *fresh* services over the same
directory with the real operations and runs recovery.

Harness shape (one generic helper, reused for backup, restore, catalog write, journal write,
recovery itself):

```csharp
for (var n = 1; n <= MaxCalls; n++) {
    using var world = World.Fresh();
    var faulty = new FaultInjectingFileOperations(real, FaultPlan.CrashAfter(n));
    _ = await Run(world, EngineServices.Create(env, faulty, clock, canon));
    if (!faulty.Triggered) break;                    // n exceeded total calls: operation completed
    Oracle.AssertNoDataLost(world, world.Original);  // live U old U verified archive covers original
    await Oracle.AssertRecoverable(world, EngineServices.Create(env, real, clock, canon));
}
Assert.True(n > 1 && n < MaxCalls);                  // the loop really ran and really terminated
```

Rules:

- Run each mode separately; `FailBefore` additionally asserts the *returned* outcome is `Failed` with
  a specific `FailureCode` and that no staging/journal remnants remain (process alive, so cleanup
  must work).
- The `CallLog` doubles as the oracle for "load-bearing order": the restore test asserts the
  sequence `[WriteDurable(journal), ExtractArchive, MoveDirectory(live->old), MoveDirectory(new->live),
  DeleteDirectory(old), DeleteFile(journal)]` after `EnsureBackup`'s own calls. This is how
  "the order must not be reordered" becomes a failing test, not a comment.
- The sharing-violation retry (D5) lives *inside* `RealFileOperations`, so one logical call
  stays one index; retry is tested directly against the real implementation with a real held lock
  (Windows only, `[WindowsFact]`), with delays through `TimeProvider` so tests do not sleep.
- Progress callbacks: Core tests pass a synchronous `IProgress<T>` (assignment-only) rather than
  `Progress<T>`, because the test host has no `SynchronizationContext` and `Progress<T>` posts to
  the thread pool (CLAUDE.md note); otherwise counts race with assertions.

### 4.4 Interactions to design out now

- **Logger vs. injection.** `FileLog` appends through the seam but receives the *unwrapped*
  `RealFileOperations`; the engine receives the (possibly wrapped) instance. Otherwise log writes
  shift every call index. In crash tests the logger is a null sink.
- **Mid-write observation.** Anything not behind the seam (streams handed back to the engine)
  is invisible to the injector. This is why create/extract/durable-write are whole-operation methods.
- `FailBefore`/`CrashAfter` on `CreateArchive` leave a staging file: the next backup run must delete
  stale staging (`<archive>.tmp`-style name owned by `ArchiveName`) - a Phase 4 acceptance
  assertion, not just a unit test.

---

## 5. Snapshot, Diff and EnsureBackup

### 5.1 Types (contract in phase 2, logic in phase 4)

```csharp
public sealed record Snapshot(
    string Root,                                  // resolved location actually walked (D5 target)
    Presence Presence,                            // Present | Missing
    ImmutableArray<FileEntry> Files,              // RelativePath, Length, LastWriteUtc, Sha256?
    ImmutableArray<string> EmptyDirectories,
    ImmutableArray<UnreadablePath> Unreadable);   // path + reason; "access denied" is never "empty"

public enum DiffLevel { Metadata, Content }
public sealed record DiffResult(ImmutableArray<string> Added, ImmutableArray<string> Removed,
                                ImmutableArray<ModifiedFile> Modified, int Unchanged,
                                bool Indeterminate);   // Indeterminate = any Unreadable on the live side
public static class Diff { public static DiffResult Compare(Snapshot baseline, Snapshot live, DiffOptions o); }
```

Integration decisions:

1. **`Diff` is a pure function over two `Snapshot`s.** It needs no filesystem, so it is tested on
   Linux with table-driven cases (case-only renames, NFC vs NFD, 2-second tolerance, unreadable
   paths, hashes absent on one side). Path keys use one `WindowsPathComparer` (OrdinalIgnoreCase
   over NFC-normalised strings) everywhere a path is a dictionary key: walk results, manifest
   membership (C1), Diff. One comparer type prevents the Linux-ordinal trap.
2. **The manifest is `Snapshot` + metadata** (`Manifest.ToSnapshot()`); legacy archives produce a
   `Snapshot` from entry names and DOS times with `DiffOptions.TimeTolerance = 2s`. One diff, two
   baseline sources. `DiffOptions` carries the tolerance; v2 manifests default to exact time
   (decision for phase 4: exFAT/FAT32 rounding of the *live* volume can make exact comparison
   report false changes after a cross-volume restore; status is a hint, so a tolerance equal to the
   coarsest supported granularity is acceptable, but **skip decisions use `Content` level only**).
3. **Hashing is a separate step, not a walk option baked in.** `SnapshotWalker.WalkAsync(root,
   ct, progress)` returns metadata-level snapshots (cheap, never hydrates cloud placeholders -
   it must not open files). `Hasher.FillAsync(snapshot, only: paths, ct, progress)` returns a new
   snapshot with hashes. Reason: status sweeps never hash; `EnsureBackup` hashes only candidates
   whose metadata already matches (a length difference proves a change without reading a byte),
   with early exit on the first definitive difference.
4. `Snapshot.Unreadable` is data; each consumer decides (C2): status -> "not fully checked";
   backup -> pack the rest, `Partial`; restore -> stop before the swap; `Diff` -> `Indeterminate`,
   so equality is never claimed. "Folder counts as nothing to protect" is a single predicate
   `Snapshot.IsProvablyEmpty` (missing, or fully read with zero files); a folder whose files all sit
   in unreadable subfolders is *not* empty. **Open design point for phase 4's plan:** when nothing
   is readable but something is unreadable, `EnsureBackup` returns `Failed(AllUnreadable)` rather
   than writing an empty `-partial` archive; restore stops either way (success criterion 2).

### 5.2 EnsureBackup data flow (the one function behind Backup and the safety copy)

```
EnsureBackup(gameId, options{AllowReuse}, ct, progress)
 1. catalog entry -> PathResolver.Resolve(template)            [KnownFolderValues]
 2. LayoutGuard.Check(catalog, game)  -> Failed(OverlapRefused) [phase 3; re-run every time]
 3. live  = SnapshotWalker.Walk(resolvedSaveDir)                [metadata]
 4. if live.IsProvablyEmpty                         -> NothingToProtect
    if nothing readable but Unreadable non-empty    -> Failed(AllUnreadable)
 5. if AllowReuse and live.Unreadable is empty:
      base = ArchiveStore.NewestCompleteV2(game)    (never legacy, never -partial)
      if base != null:
         d = Diff(base.Manifest, live, Metadata)
         if d has no definitive difference:
             live = Hasher.Fill(live, only: files whose metadata matched)       [progress, MB/s]
             if Diff(base.Manifest, live, Content) equal
                and ArchiveVerifier.Verify(base)   (re-read payload, hash vs manifest) -> Reused(base)
         (any difference or any verification failure: fall through - corrupt archive is never reused)
 6. ArchiveWriter.Write: CreateArchive(staging) with hashes computed *while packing*;
    manifest = what was actually packed + skipped paths + completeness flag
 7. ArchiveVerifier.Verify(staging)                                    -> Failed on mismatch
 8. IFileOperations.PublishNew(staging, final)                         -> Created | Partial
    (same-second collision: ArchiveName supplies the disambiguated name)
```

Notes:

- Step 5 hashes the live files once for the *decision*; step 6 hashes again as it packs, because
  the packed bytes are what the manifest must describe (a file may change between the passes).
  Do not try to merge the passes; the correctness argument depends on the manifest describing the
  packed bytes. For unchanged trees the second pass never happens (that is the point of OD8).
- "Back up anyway" is `AllowReuse = false`: steps 5 skipped, steps 6-8 identical, verification
  never skipped.
- Result type is a sealed-record union with exhaustive `switch` (TreatWarningsAsErrors turns a
  missing case into a build error). Factory methods only (private constructors), so a fake engine
  cannot fabricate an invalid case such as `Reused` without an archive. Restore's gate is
  `result switch { Created or Reused or NothingToProtect => Continue, _ => Stop }` in one place.
- Archive name time: `TimeProvider.GetLocalNow()`-derived `yyyy-MM-dd_HHmmss` to keep v1's
  names; `manifest.createdUtc` from `GetUtcNow()`. Never `DateTime.Now`.
- `Reused` verification reads the full payload: it is progress-reporting and cancellable (D4).

### 5.3 Status data flow

`StatusEngine.Check(game)`: resolve -> walk (metadata) -> baseline = newest complete archive's
manifest (read via central directory + one entry; add an in-memory cache keyed by path+length+mtime
only if the 100-game performance target fails) -> `Diff(Metadata)` -> `StatusResult`
(`NoBackup | UpToDate | Changed | NotFullyChecked | BackupLocationUnavailable`). A newest archive that
is legacy or `-partial` yields the v1 verdict path (mtime based) or `Changed`/`NotFullyChecked`
as C2 says. `BackupNeed` (the ported `BulkRunRules.NeedsBackup`, which counts a newest `-partial`
as needing backup) is a pure function over `StatusResult` + archive list in Core, so bulk planning in
phase 7 never re-implements it.

---

## 6. RestorePlan, journal and recovery

### 6.1 Plan and journal

`RestorePlan` (immutable, versioned, serialised with `System.Text.Json`, which is BCL and not a
"serialization library" in the CLAUDE.md sense):

```csharp
public sealed record RestorePlan(
    int Version, string OperationId, string GameId,
    string SaveFolder,            // absolute, AFTER link resolution (D5): the swap target
    string StagingFolder,         // <save>.savegamebunker-restore-tmp-<id>
    string AsideFolder,           // <save>.savegamebunker-restore-old-<id>
    string SourceArchive,
    string? SafetyArchive,        // null only for NothingToProtect
    bool LiveExistedBefore,       // disambiguates the all-absent state (see 6.2)
    DateTimeOffset CreatedUtc);
```

- Names derive purely from `(SaveFolder, OperationId)` in `RestorePlan.Create`, so the folder
  names on disk and the journal can never disagree.
- Journal path: `<journalsDir>\restore-<id>.json`, `journalsDir` handed to Core as data (8.4).
  Written once by `IFileOperations.WriteDurable` *after* `EnsureBackup` returned a continuing result
  (the plan holds the safety archive) and *before* the first mutation of the save folder. Deleted by
  `DeleteFile` as the last step. Never updated.
- Restore order, with cancellation boundaries (`ct` is checked only where marked, never between 5
  and 6):

```
1 confirm (async callback)           [ct]  declined -> Declined, nothing written
2 EnsureBackup(AllowReuse: true)     [ct]  continue only on Created|Reused|NothingToProtect
3 resolve link target, LayoutGuard   [ct]
4 build plan; WriteDurable(journal)  [ct]  cancel after this deletes the journal, no prompt
5 ExtractArchive -> staging; verify against manifest (membership, hashes, containment)  [ct]
  ----------------------------- point of no return for cancellation -----------------------------
6 MoveDirectory(save -> aside)
7 MoveDirectory(staging -> save)
8 DeleteDirectory(aside); DeleteFile(journal)     (cleanup failure is reported, never undone)
```

  Four straight-line steps, no generic executor; `CallLog` ordering test (4.3) pins them.

### 6.2 Recovery as a pure function

```csharp
public readonly record struct DiskState(bool LivePresent, bool OldPresent, bool NewPresent, bool SafetyVerified);
public static class RecoveryPolicy
{
    public static RecoveryDecision Decide(RestorePlan plan, DiskState state);   // total, no IO
}
public sealed record RecoveryDecision(RecoveryKind Kind, ImmutableArray<RecoveryAction> Allowed);
```

- `DiskProbe.Probe(plan)` is the only impure part (three `Directory.Exists`, one cheap-or-full
  archive verification - phase 5 plan must pick; recovery is rare, so prefer full verification and
  state the sentence "safe" only when it passed). Distinguish offline volume from corrupt archive
  in the *probe* (log it), but the table input stays a single bool.
- **Totality test:** one theory enumerates all 16 `DiskState` combinations x `LiveExistedBefore`
  and asserts every row yields either a defined action set or `PreserveAndReport`. A new input can
  never silently fall through. The state table lives in the phase 5 plan *and* in the test as data.
- Draft rows to seed the plan (the phase-5 plan owns the final table):

| live | old | new | Reading | Allowed |
|---|---|---|---|---|
| 1 | 0 | 1 | before swap; `new` **may be half-extracted** | Discard staging; Retry restore from the plan (re-extract + verify, never "move `new` in") |
| 1 | 0 | 0 | before extraction, or fully done | Forget journal (no user data touched) |
| 0 | 1 | 1 | mid-swap; `new` was verified before the aside move | Finish (move `new` in, delete old) or Put old back |
| 0 | 1 | 0 | `new` lost, live missing | Put old back only |
| 1 | 1 | 0 | swap done, cleanup pending | Finish cleanup (delete old). No "put back" |
| 1 | 1 | 1 | something recreated the folder mid-swap | Touch nothing; report |
| 0 | 0 | 1 | live and old vanished | Touch nothing; report (safety archive path if verified) |
| 0 | 0 | 0 | `LiveExistedBefore ? vanished : never started` | report / Forget accordingly |

  The important modelling point: **`new` is trustworthy only when `old` exists without `live`**
  (the order guarantees verification preceded the aside move). In every other state it may be
  incomplete, so "Finish" there means "restart from step 5", not "rename the staging folder".
- Recovery actions use the `IFileOperations` seam, only absolute paths from the plan, never the
  catalog (D2), and are idempotent, so the call-index harness runs *recovery itself* under faults.
- Unparseable/torn journal: `RecoveryScanner` returns `UnreadableJournal(path)`; it is reported
  and left on disk. v1 leftovers (`*.savegamebunker-restore-old-*`) and stray
  `*-restore-tmp-*` folders are reported by the same scanner (read-only listing; no action buttons).
- Recovery drill = helper console project `tests/SavegameBunker.Drill` (net10.0, references Core):
  command 1 runs a restore with `CrashAfter(n)` and then really kills itself
  (`Environment.FailFast`), command 2 starts fresh and runs the scan + decision. The test spawns
  both as processes over a real temp directory, including a kill during command 2.

### 6.3 Link at the save-folder path (D5)

Resolve once with `FileSystemInfo.ResolveLinkTarget(returnFinalTarget: true)` (portable, handles
symlinks and junctions) via the same `IPathCanonicalizer` family; stage and aside folders are
siblings of the *target*. `RestorePlan.SaveFolder` already holds the target, so recovery needs no
link logic.

---

## 7. Operation queue as the single source of UI state

### 7.1 Core side (contract and implementation in phase 2)

Interpretation, not a re-argument of E1: the behaviour E1 requires ("no row action during a bulk
run", "current item is the state") is a **single-slot runner**, so the contract should say so.

```csharp
public sealed class OperationQueue
{
    public OperationState Current { get; }                       // immutable snapshot, includes Version
    public StartResult TryStart(OperationRequest request);        // Rejected(Busy) when a user op runs
    public void CancelCurrent();
    public Task Drained { get; }
    public IOperationObserver Observer { set; }
}
public interface IOperationObserver                              // called from ANY thread, serialised, in order
{
    void StateChanged(OperationState state);                     // Idle | Running(kind, games, phase, progress, cancelRequested)
    void GameCompleted(string gameId, GameOutcome outcome);      // bulk/sweep: per-game result as it lands
}
```

- Kinds: `StatusSweep` (background class), and user operations `Scan`, `Backup`, `Restore`,
  `BulkBackup`, `BulkRestore`, `Recovery`, `CatalogWrite`. A user operation **pre-empts** a running
  sweep (cooperative cancel, sweep re-queued after); a user operation while another user operation
  runs is rejected, not queued. Commands are disabled in that state anyway, so there is nothing to
  queue; do not build a multi-item FIFO.
- The queue serialises observer calls (one lock, monotonically increasing `Version`), so a UI marshaller
  that preserves posting order cannot show an older state after a newer one.
- Bulk operations are **one** operation with a current-game field in the state, not N queued items;
  per-game confirmation is the async confirm callback invoked by the operation body, and the
  queue state says `AwaitingConfirmation(gameId)` while it waits. This replaces v1's blocking
  `Confirm(...).GetResult()` from a worker thread (a wishlist defect) with an awaitable.
- Cancel semantics are queue-visible: `cancelRequested` is state; restore past its boundary reports
  `Finishing` so the UI can say "finishing safely" instead of pretending to cancel.
- Core tests: deterministic, using `TaskCompletionSource` gates and a recording observer; no UI
  thread, no timers (`ManualTimeProvider : TimeProvider`, ~20 lines, hand-written - a package for
  this would violate the spirit of the dependency rule).

### 7.2 App side (phase 7)

```
OperationQueue --(any thread, ordered)--> QueueBridge : IOperationObserver
      QueueBridge --IUiDispatcher.Post--> RowListViewModel.Apply(state)    // only writer of row state
                                      --> CommandGate.Refresh(state)       // re-queries ALL commands
                                      --> StatusLineViewModel.Apply(state)
```

- `IUiDispatcher { void Post(Action a); }` only (no synchronous `Invoke`). `WpfDispatcher`
  wraps `Dispatcher.InvokeAsync`; `ManualDispatcher` in `App.Tests` queues actions and runs them
  on demand, which also lets a test run them *out of thread* to prove the view model never assumes
  a thread. Timers and debounce use `TimeProvider.CreateTimer` plus `Post`; there is no timer
  interface to add.
- **`CommandGate`** replaces v1's hand-maintained requery list: every command is created through
  `gate.Command(execute, canExecute)`, which registers it; `CanExecute = queue is idle-or-sweep &&
  extra predicate`; `Refresh(state)` raises `CanExecuteChanged` on the registered set. A command
  that is not created through the gate does not compile into the view model (private constructor
  of the command wrapper). Commands are plain `RelayCommand`s that call `TryStart`; they are not
  `AsyncRelayCommand`s, because in-flight state now belongs to the queue, not to each command.
- Filtering lives in the row-list view model (`IReadOnlyList<RowViewModel> VisibleRows`), debounced
  through `TimeProvider`; no `CollectionViewSource`.
- Statuses from a sweep arrive through `GameCompleted`; `RowListViewModel.Apply` is the only
  code that assigns `Row.Status` / `Row.Activity`. Rows are keyed by `GameId`, not by reference
  (v1 lesson).
- Window close mid-operation: `queue.CancelCurrent()`, await `Drained` with a bounded timeout;
  a restore past the boundary is allowed to finish.
- App tests (E4) run entirely on `ManualDispatcher` + a queue wired to `FakeEngine` gates:
  blocked-mid-bulk, confirmation order, cancel, close, rescan, partial failure.

---

## 8. How Core receives OS-resolved values

### 8.1 Data, not interface

```csharp
public sealed record KnownFolderValues(
    string Documents, string? SavedGames, string AppData, string LocalAppData, string UserProfile);
public sealed record AppLocations(string ExeDirectory, string LocalDataRoot);   // journals, logs, settings under it
```

Both are built once in `App.OnStartup` (`Environment.GetFolderPath` for the BCL-resolvable ones,
the existing `SHGetKnownFolderPath` P/Invoke for Saved Games) and handed to
`EngineServices.Create`. `PathResolver` becomes an instance over `KnownFolderValues`; the unresolved
`%SAVEDGAMES%` case (value `null`) maps to `FailureCode.UnresolvedKnownFolder` with the token as
parameter. `ToTemplate` (reverse mapping for Change Save Folder) uses the same record. Data rather
than an interface because the values are constant for the process and have no behaviour; tests
construct them with a literal. Core must never call `Environment.GetFolderPath` (it returns
Linux-specific paths on Linux; the ban in 4.2 enforces this).

### 8.2 Where an interface *is* needed: path canonicalisation (hole in the plan)

F1 requires `GetFinalPathNameByHandle` (junctions, symlinks, `subst`, 8.3 names), which is a
Windows P/Invoke, so it cannot live in Core. Add to the phase-2 contract set:

```csharp
public interface IPathCanonicalizer { string? Canonicalize(string path); }   // null => cannot resolve => fail closed
```

- App implements it with `GetFinalPathNameByHandle` (nearest existing ancestor for not-yet-existing
  paths; case-insensitive comparison happens in Core).
- Core.Tests and `V2Driver` use a portable implementation (`Path.GetFullPath` + `ResolveLinkTarget`).
  This means acceptance tests on Linux never exercise `subst`/8.3; the Windows implementation is
  covered by `App.Tests` running the same abstract contract class (shared source linked from a
  `tests/Shared` folder) against real junctions, `subst` and short names. Optional later: let the
  Windows leg of `Acceptance` reference App just for `Windows*` classes. Decide in the phase-3 plan.

### 8.3 Windows path semantics on Linux

Drive letters, UNC and backslashes are meaningful only on Windows. Rule: Core's path *syntax*
code is written for Windows semantics and tested on Windows with `[WindowsFact]`; Linux CI runs the
logic that is host-neutral by constructing paths from the test root (`Path.Combine`). `WindowsPathComparer`
is the one host-independent piece (explicit comparer, tested on both). Do not try to make
`C:\...` literals work on Linux.

### 8.4 Settings and log

`SettingsStore` (read-modify-write that preserves unknown entries; never writes an unparseable
file) and `FileLog` are hand-written but contain no WPF: put the *logic* in Core so Linux CI can test
it through the seam, and let App supply `AppLocations`. This slightly extends A1's list; say so in the
phase-7 plan. `logLevel` flows from settings to `FileLog` at composition time.

---

## 9. Fake engine behind phase-2 contracts

Phase 2 defines the engine-facing surface that view models consume, and one wiring function:

```csharp
public interface ICatalogService { ... }     // load, resolve template, validate, write (instance, compare-before-replace)
public interface IBackupEngine   { EnsureBackup, ListArchives, DeleteArchive, Verify, Relocate }
public interface IStatusEngine   { Check, Sweep, BackupNeed }
public interface IRestoreEngine  { Restore(request, confirm, progress, ct), Recover(plan, action) }

public sealed record EngineServices(ICatalogService Catalog, IBackupEngine Backup,
                                    IStatusEngine Status, IRestoreEngine Restore, OperationQueue Queue)
{
    public static EngineServices Create(KnownFolderValues f, AppLocations l, IFileOperations ops,
                                        IPathCanonicalizer c, TimeProvider clock);
}
```

(The names are four interfaces at most; they are the *engine facade the UI uses*, not the internal
split behind `EnsureBackup`, which stays `ArchiveWriter`/`ArchiveVerifier`/`ArchiveStore`.)

- `App.OnStartup`, `V2Driver` and Core's integration tests all call `EngineServices.Create`; this is
  a static factory, not a container. View models receive only the interfaces they need.
- `FakeEngine` (in `App.Tests`) implements the four interfaces over an in-memory catalog and archive
  list with scriptable results and `TaskCompletionSource` gates, so a test can hold a backup "open"
  mid-bulk. It uses the real `OperationQueue`.
- Drift control: outcome records use factory methods (a fake cannot construct an invalid case);
  `EnsureBackupResult`, `StatusResult`, `RestoreOutcome` are unions the fake must produce; and phase 7
  is only *accepted* against the real engine (already in the plan). Add one generic contract test per
  interface (cancel honoured, never throws across the boundary, progress monotonic) in `Core.Tests`
  and run the same abstract class against `FakeEngine` in `App.Tests`.
- Message text: outcomes carry `FailureCode`/`WarningKind` plus typed parameters. `Messages.Describe(outcome)`
  in App is a pure `switch` expression over the enums; a reflection test asserts every enum value has a
  `.resx` entry (replaces v1's `ResourceKeyTests`). Exception text may appear only as a `Detail`
  string, never as the message.
- Confirmation contract: `Func<RestorePrompt, CancellationToken, ValueTask<bool>>`; `DialogService`
  marshals to the UI thread and awaits, no `GetResult()` on a worker thread.

---

## 10. Suggested build order inside each phase

Each line: *what* -> why it must precede the next -> `verify`.

### Phase 1 - Knowledge capture

1. **Acceptance skeleton and driver-shape spike**: both projects, slice interfaces, `World` builder,
   `Pending`/`SkipOnLegacy`, report script; port **three** representative tests (path resolution,
   backup, restore with confirm) end to end against `V1Driver`; settle xunit.v3 on net10.0.
   Edit v1's csproj with the `InternalsVisibleTo` line *now* (internal overloads the driver needs:
   `Backup(..., out archivePath, out skippedPaths)`, `PartialSuffix`, `PathCompare`). Freeze the
   interface. -> verify: spike green on V1, report script prints buckets.
   This must precede parallel porting; otherwise agents edit one driver file concurrently.
2. **Fixture corpus (W3)**: static archives/catalogs first (they unblock `ArchiveName` later), layout
   generators next, upgrade/recovery drill *data* last. -> verify: each generator has a self-test
   (junction really is a reparse point, deny-ACL really throws) and skips with a reason elsewhere.
3. **Parallel ports by slice** (one worktree per slice partial class): paths, catalog, backup, status,
   scan, restore, pure rules (`BulkRunRules`). Each test carries `Behavior` and `Slice` traits;
   v2-decided behaviours (OD1, OD8, OD13, OD15, OD17) are written to the v2 expectation, tagged
   with `Decision`, skipped on V1. -> verify: `V1Driver` suite green on `windows-latest`.
4. **V1 inventory + results** recorded (TRX committed under docs) before `tests/SavegameBunker.Tests`
   is touched. `V1MessageMap` hand-reviewed against service code.
5. **Wiki, lint, feature inventory, UI script** run in parallel from step 1 (no code dependency).

### Phase 2 - Skeleton and contracts

1. Move v1 to `legacy/` (`git mv`), repoint `Acceptance.V1`, delete old Tests, add
   `legacy/Directory.Build.props`. -> verify: V1 acceptance still green, solution builds.
2. Create Core, App (empty startup), Core.Tests, App.Tests; A2 architecture tests.
3. **Strict build + `BannedSymbols.txt` + failing fixtures with positive control** *before any
   engine code*, so no violation can accumulate. -> verify: every ban fixture fails with the
   expected `RS0030` set.
4. Value types and cross-cutting shapes: `GameId`, `ArchiveName` (parsing against the W3 fixtures),
   outcome and failure-code types, `OperationProgress`, `TimeProvider` rule, `ManualTimeProvider`,
   cancellation conventions (services catch `OperationCanceledException` at the boundary and return
   `Cancelled`).
5. `IFileOperations` (complete per the mutation inventory), `RealFileOperations` (the pragma'd file),
   `FaultInjectingFileOperations`, harness helper with its own tests on a trivial operation
   (proves the dead-state behaviour before real engine code depends on it).
6. `KnownFolderValues`, `AppLocations`, `IPathCanonicalizer` (+ portable impl), copy-adapt
   `PathResolver`; App gets the Windows implementations.
7. Domain contracts: `Snapshot`/`Diff` types, `Manifest` shape, `EnsureBackupResult`, `RestorePlan`,
   engine-facing interfaces, `EngineServices`.
8. `OperationQueue` + observer, fully implemented with deterministic tests (needed by phase 7, which
   may start right after phase 2; a contract without an implementation would be rebuilt then).
9. `V2Driver` skeleton + `Pending` + CI matrix; flip the **paths** slice live.
   -> verify: path tests pass on V2 on Linux and Windows, all others pending, none failed.
10. Cross-AI review (`/gsd-review`) of the plan *and* of the mutation inventory against phases 3-8.

### Phase 3 - Catalog

1. `LayoutGuard` (pure over canonicalised paths; callable as a function because phases 4 and 5 call
   it again right before backup and swap) with the OD1 matrix as table tests.
2. Catalog model, parse (comments, trailing commas, forward slashes via `JsonSerializerOptions`),
   validation, seed template, `CatalogLocator` (args -> exe dir; unreachable directory is reported,
   never seeded).
3. Catalog writer through `ReplaceFile` with byte compare against the loaded content; first use of
   the call-index harness on a catalog write (external edit, first creation, external deletion).
4. `SingleInstanceGuard` in App (30 lines, real named mutex test on Windows) - no driver slice
   covers it; do not let it fall between phases.
   -> verify: catalog slice passes on V2; none failed.

### Phase 4 - Backup and status

1. `Diff` logic (pure, Linux) + `WindowsPathComparer` tables.
2. `SnapshotWalker` (copy leaf rules; link-at-root resolution; unreadable recorded) and `Hasher`.
3. `Manifest` JSON + `ArchiveName`-based `ArchiveStore` including `LegacyArchiveReader`
   (listing and baseline selection first; the writer needs them for collision names and baseline).
4. `ArchiveWriter` + `ArchiveVerifier` as a pair (round-trip tests first, then corrupt-archive tests).
5. `BackupEngine.EnsureBackup` per section 5.2; call-index harness over the backup path (no partial
   archive visible at any index, stale staging cleaned next run).
6. `StatusEngine` + `BackupNeed` + status-sweep entry point.
7. Known-games scan slice (see "Gaps": no phase owns it in the milestone context).
8. `ArchiveRelocator` core for F4 (copy + verify), because it only needs the store, verifier and
   `CopyNew`, and phase 7 would otherwise need phase 4 internals while "running against a fake".
9. Flip V2Driver slices: backup, status, scan. -> verify: backup and status tests pass on V2 and
   both success-criterion tests (corrupt-payload archive, unreadable-subfolders-only) are green
   for the backup half.

### Phase 5 - Restore

1. **Recovery state table in the plan, then `RecoveryPolicy` + the totality test** - before any
   restore code, as the milestone requires. Include the `LiveExistedBefore` field and the "`new` is
   trusted only when old-without-live" rule.
2. `RestorePlan` creation, journal write/read (torn-tolerant reader), `DiskProbe`.
3. Restore pipeline as four straight-line steps + `CallLog` order test; link-target swap.
4. Confirm-first with the `EnsureBackup` gate; acceptance: declined restore writes nothing,
   restore never deletes an archive, safety copy named in the result.
5. Call-index harness over restore in all four modes (`FailBefore`, `CrashAfter`, `Tear`,
   `CancelAfter`) with the data-loss oracle.
6. `RecoveryRunner` + scanner (v1 leftovers, strays, unreadable journals); harness over recovery.
7. Recovery drill project with real process kill.
8. Flip V2Driver restore; **last commit of the phase**: delete `legacy/`, `V1Driver`,
   `Acceptance.V1`, `SkipOnLegacy`, the `pending` path and its lint check; update CI.
   -> verify: full acceptance suite on V2, zero pending, zero failed, on Ubuntu and Windows (Windows-only
   generators skip with a reason).

### Phase 7 - App shell (against the fake, then the real engine)

1. `IUiDispatcher`, `ManualDispatcher`, `FakeEngine`, queue wired in `App.Tests` first.
2. `QueueBridge`, `CommandGate`, row-list VM (filter, selection by `GameId`), toolbar VM, status
   line VM, startup-flow VM (load report, health check, reminder, recovery prompt *before* the
   first sweep is allowed to start).
3. VM-boundary architecture test (IL metadata scan) green before XAML exists.
4. XAML copied/adapted per `UI-SPEC.md` only after each VM exists, with a binding-check test.
5. `SettingsStore` + `FileLog` (Core logic, App paths); overlap fix + backup-root change UI using
   `ArchiveRelocator`.
6. Swap fake for real `EngineServices.Create` in `App.OnStartup`; run UI script, upgrade drill.

---

## 11. Patterns to follow and anti-patterns

**Follow**

- *One wiring function, many roots*: `EngineServices.Create` for App, V2Driver, integration tests.
- *Mutation = seam call; reads = direct*: keeps injection complete without mocking the whole of
  `System.IO`.
- *Pure decision, impure probe*: `Diff`, `RecoveryPolicy`, `BackupNeed`, `Messages.Describe` are
  pure and table-tested; probes are thin.
- *Data crossing the OS boundary is a record*; behaviour crossing it is a small interface.
- *Test-visible order*: the `CallLog` and an exhaustive `switch` turn "load-bearing order" and
  "every case handled" into build/test failures.

**Avoid**

- Shaping `IEngineDriver` after v1 types, or exposing engine objects through it.
- Matching message text in any driver or test.
- A fault injector that lets the engine's own rollback run after a "crash" (hides bugs).
- Splitting phase-2 contracts across later phases: queue implementation, mutation inventory and
  `IPathCanonicalizer` all belong in phase 2.
- Letting the logger share the injected `IFileOperations` instance.
- `Progress<T>` in Core tests; assertions against it race.
- Using dynamic skip for OS conditions (static `[WindowsFact]` is clearer and works on v2/v3).
- A second `Directory.Build.props` accident: strictness leaking into `legacy/` (v1 would stop
  compiling and the reference would be edited, violating "never edited").

---

## 12. Gaps in the plan (for the roadmapper)

| # | Gap | Where it bites | Suggested resolution |
|---|-----|----------------|----------------------|
| 1 | Known-games **scan** and the `BulkRunRules.NeedsBackup` rule are ported to the acceptance suite in phase 1 but no v2 phase 2-5 builds them; phase 5 exit requires zero pending | phase 5 exit | scan -> phase 4 (reuses the walker); `BackupNeed` -> phase 4 with status |
| 2 | `IPathCanonicalizer` is not in the phase-2 contract list but F1 needs a Windows API | phase 3 | add to phase 2 (8.2) |
| 3 | Mutation inventory incomplete in A3 (copy, create, append, setters, `FileStream` ctors, temp file) | phase 2 exit | extend ban list (4.2); review inventory against all phases |
| 4 | F4 archive relocation core needs store+verifier but is scheduled in phase 7 | phase 7 start | build `ArchiveRelocator` in phase 4 |
| 5 | Single instance (F5) is in phase 3 but has no engine slice / driver test | phase 3 | App-level class + App.Tests; keep in phase 3 |
| 6 | `SettingsStore` and `FileLog` logic is testable only if placed in Core (A1 list omits them) | phase 7 | place logic in Core, paths from App |
| 7 | `Acceptance.V1` references `legacy/`; A2 says no v2 project may | phase 2 | whitelist as test-support, state in the architecture test |
| 8 | Pre-window crash report uses `MessageBox`, which A3 bans everywhere | phase 7 | sanction one P/Invoke class |
| 9 | `V1Driver` needs `InternalsVisibleTo`; v1 is "never edited" from phase 2 | phase 1 | one-line csproj edit in phase 1, before the move |
| 10 | "Nothing readable but something unreadable" has no `EnsureBackup` case | phase 4 | `Failed(AllUnreadable)`; confirm in the phase-2 contract review |

---

## 13. Confidence and open questions

| Item | Confidence | Note |
|------|------------|------|
| Driver/slice/test-class structure | HIGH | standard xUnit inheritance; matches status rule |
| xUnit v3 dynamic skip API | HIGH | official docs; `net10.0` compatibility MEDIUM (spike in phase 1) |
| Seam = all mutations, dead-state injector | HIGH | design reasoning from the D3 requirement |
| BannedApiAnalyzers corner cases (ctors, property setters, allowing one file) | MEDIUM | docs confirm `M:`/`#ctor`/`P:` IDs, not accessor or per-file allowance; failing fixtures are the proof |
| IL-metadata test for VM namespace rules | MEDIUM | feasible with `System.Reflection.Metadata`; effort ~1 plan |
| Recovery table rows | MEDIUM | seed only; phase 5 plan owns it and the totality test guards it |
| Queue as single slot with sweep pre-emption | MEDIUM | interprets E1; confirm against UI-SPEC from phase 6 |

Open: cheap vs full verification of the safety archive at recovery; metadata time tolerance for v2
manifests on exFAT/FAT32; whether the Windows leg of `Acceptance` should reference App for the real
canonicalizer.

## Sources

- C:/Dev/SavegameBunker/.planning/MILESTONE-CONTEXT.md (locked decisions, sections A-G, 6, 7)
- C:/Dev/SavegameBunker/.planning/PROJECT.md, .planning/codebase/ARCHITECTURE.md, CLAUDE.md
- v1 source inspected: `Services/RestoreService.cs`, `Services/BackupService.cs` (public/internal
  surface), `Services/KnownFolders.cs`, `Services/PathResolver.cs`, `Models/OperationResult.cs`,
  `tests/SavegameBunker.Tests/*.csproj` (xunit 2.9.3, `InternalsVisibleTo` only for `SavegameBunker.Tests`)
- xUnit.net v3 "What's new" (dynamic skip: `Assert.Skip/SkipWhen/SkipUnless`, `$XunitDynamicSkip$`):
  https://xunit.net/docs/getting-started/v3/whats-new (HIGH)
- xUnit.net v3 migration (packages, `OutputType=Exe`, net8.0 minimum, `xunit.runner.visualstudio` 3.x):
  https://xunit.net/docs/getting-started/v3/migration (HIGH)
- Xunit.SkippableFact for v2 and its v3 note:
  https://aarnott.github.io/Xunit.SkippableFact/docs/xunit-v3.html (MEDIUM, via search summary)
- BannedApiAnalyzers `BannedSymbols.txt` format:
  https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md (HIGH for format, accessor/per-file behaviour not confirmed)
