# Phase 5: Restore - Research

**Researched:** 2026-12-12
**Domain:** crash-safe folder swap on NTFS, write-once journal, pure recovery function, retirement of `legacy/` (.NET 10, BCL only)
**Confidence:** HIGH for the codebase facts and the swap mechanics already measured by spike 01; MEDIUM for the retry set (three of four scenarios not yet recorded); LOW for items tagged `[ASSUMED]`.

<user_constraints>
## User Constraints (from CONTEXT.md)

There is no `05-CONTEXT.md`: the owner chose to plan without `/gsd-discuss-phase`; open decisions are made in the plan with the documented defaults below. The binding inputs are therefore the roadmap, the requirements and the owner decisions of `.planning/MILESTONE-CONTEXT.md` section 6.

### Locked Decisions
- OD13: ask first, then `EnsureBackup`, then the swap; a declined restore writes nothing; restore never deletes an archive (MILESTONE-CONTEXT.md:561).
- OD15: no `-pre-restore` suffix on new archives; the result names the archive that served as safety copy (:563).
- OD17: the two suspected v1 defects are closed by design in v2 and proven by v2 tests skipped against `V1Driver` (:565).
- OD19: a leftover old folder is cleaned silently only when the safety archive is verified and the state is exactly live + old with matching operation ids; every other state prompts (:573).
- OD20: restore probes readability first and stops before any write, naming the file; no `-partial` archive for a restore (:574).
- ROADMAP Phase 5 **Process** bullets (ROADMAP.md:341-345) are binding: cross-AI review before execution; the recovery state table is in the plan before any code; HResults recorded on `windows-latest` before the classifier is keyed; "live + old + new" injected through the fault wrapper; fixtures dangling link, volume-root target, link in an ancestor.
- Tooling freeze (ROADMAP.md:110-116, owner 2026-12-10): no new guard, lint, gate, analyzer fixture or test about the test infrastructure. A probe test that records values is allowed because it is a test of product behaviour.
- RST-08 (the prompt UI) is Phase 7; Phase 5 fixes what it shows.
- Owner kept APP-09/APP-10/BAK-15 in scope (memory `v2-scope-kept`); do not re-propose cuts.

### Claude's Discretion
Everything the roadmap lists under "Decide in the plan" (decisions D1-D3 below) and the mechanics not fixed by an OD: journal format and write order, retry-set shape, injection mechanism, extractor hardening, recovery API shape, plan split, retirement scope.

### Deferred Ideas (OUT OF SCOPE)
- The recovery prompt, its copy and Cancel-disabled-with-reason in XAML (Phase 7, RST-08 / APP).
- An undo of a *completed* swap (reverse swap from `old` or from the safety archive): not built; see D6 and the WISHLIST candidate.
- Real-OneDrive manual check (deferred from Phase 4) stays a UAT item next to the new OneDrive-redirected save folder item (STATE.md:268-277).
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| RST-01 | Ask before anything is written; decline leaves no archive; restore never deletes an archive | Order in "Architecture Patterns"; `IRestoreEngine` has exactly one member (OutcomeFactoryTests.cs:127-134); D7 prompt data |
| RST-02 | `EnsureBackup` gate (`Created`/`Reused`/`NothingToProtect`) and readability probe before any write | `RestoreGate` and `ForRestoreSafetyCopy` exist (EnsureBackupResult.cs:40, :398-411); D10 probe placement |
| RST-03 | Own extractor, staging sibling, validator, manifest verification, times from manifest, fail closed | Seam extractor exists (PhysicalFileOperations.cs:257-318); D11 verification design and bounded extraction |
| RST-04 | Swap at the resolved target of a link; re-resolve before move-aside | `LayoutChecker.RequireDisjointAsync` returns the canonical save folder (LayoutChecker.cs:75-96); P-05 fixtures |
| RST-05 | Result names the safety archive; no `-pre-restore` on new archives | `RestoreRestored.SafetyCopy` (IRestoreEngine.cs:83); acceptance BHV-RESTORE-003/012 |
| RST-06 | Write-once journal in `%LOCALAPPDATA%\SavegameBunker\journals\`, flushed before first mutation, deleted at end; cancel before swap deletes it silently | `AppLocations.LocalDataRoot` (EngineServices.cs:16); `WriteDurableAsync`; D9 |
| RST-07 | Recovery = pure function, state table in the plan before code, totality test, unknown states preserved, no catalog re-resolve | Draft table in "Recovery State Table"; D1-D3, D6 |
| RST-09 | Silent leftover cleanup only in live + old, matching ids, verified safety archive | Table rows R5/R6; OD19 note on the `trash` row (D6) |
| RST-10 | Startup reports v1 `*.savegamebunker-restore-old-*` and `*-restore-tmp-*` folders without touching them | D13 report-only; `RestoreWarningKind.LeftoverFolder` already in the driver contract |
| RST-11 | Call-index crash tests for backup, restore, catalog write; fresh-process recovery drill | Fault wrapper and harness exist (see Codebase Facts); D5, D17 |
| RST-12 | Bounded retry only on recorded HResults; aside delete clears read-only and never follows links; failed cleanup = "succeeded with a leftover" | D4, D8; IN-04 fix |
| RST-13 | Cancel at stage boundaries, not during the swap | `OperationContext.EnterFinishing` exists (OperationContracts.cs:195-197); D14 |
</phase_requirements>

## Summary

Phase 2 and Phase 4 already built most of what restore needs: the typed outcome union and `RestoreGate`, the file seam with its own extractor and fault wrapper, the manifest, the verifier, `EnsureBackup` with the `ForRestoreSafetyCopy` preset, the overlap check that returns the canonical (link-resolved) save folder, the walker/hasher and the legacy reader. What does not exist at all is the restore engine itself (no `RestoreEngine` class; `V2Driver.Restore.cs:7-14` returns `Pending.Op`), the journal, the recovery function, the swap-specific seam behaviour (per-operation retry set, trash rename, reparse-aware `DeleteTree`) and the retirement of `legacy/`. Contract-level count of acceptance results that wait on `RestoreAsync`: 41 `[Trait("Slice","Restore")]` facts in `RestoreContract.cs` plus 8 rows in `RobustnessContract.cs` (BHV-ROBUST-017 x2, 018 x2, 019, 020 x3) = 49; STATE.md records 48 pending plus 3 platform skips at the Phase 4 exit, so about one of the 49 is a platform skip on the measuring machine (symlink needs privilege) `[VERIFIED: grep counts this session; STATE.md:41]`.

The mechanics are mostly settled by spike 01 (`f9d07f6`): a held file anywhere in the folder fails the move-aside with `IOException` 0x80070005 at once whatever the share mode; "live recreated mid-swap" shows up as 0x800700B7 on move-in; a failed delete of the aside folder leaves it half-deleted under its old name. The roadmap's three planning decisions are answered with defaults below (D1-D3), plus the three owner-reviewed items (D6, D7, D8). Three contract traps were found that the plan must handle: the acceptance test BHV-RESTORE-017 expects `VerificationFailed` for a legacy archive whose entry is named `sub\file.dat`, which `ArchiveEntryPath` would accept as `sub/file.dat` (D12); the seam extractor copies each entry without any bound (D11); and `OperationId` restarts at 1 per `V2Driver` instance, so journal and folder names must carry their own GUID (D15).

**Primary recommendation:** Build restore as ten sequential plans in three blocks: (1) contracts, journal and seam changes plus the early `windows-latest` HResult recording push; (2) the recovery state table and the pure function with its totality test, reviewed before any swap code is trusted; (3) the engine, link swap, crash tests, drill, exit, and `legacy/` retirement as its own last plan and last commit. Do not split the phase into two phases; split the plans (see "Phase size").

## Project Constraints (from CLAUDE.md)

- Everything written to disk is English; chat is German (memory). `.planning/` is tracked.
- Exactly two shipped packages (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2) in App; Core ships none. This phase adds no package; JSON and ZIP come from the BCL.
- All disk mutations go through `IFileOperations`; `PhysicalFileOperations` is the one implementation; BannedApiAnalyzers enforce it (`build/BannedSymbols.*.txt`); time through `TimeProvider`; no registry; `MessageBox` only in `StartupErrorBox`. `ZipFile.ExtractToDirectory` is banned in every overload (`build/BannedSymbols.Mutations.txt:52-61`) `[VERIFIED: grep]`.
- Services return typed results and `ErrorCode`s with parameters, never sentences; every new `ErrorCode` needs `[ErrorParameters]` and an `Error_<Member>` string in App `Strings.resx` (CONT-04, `ResxCoverageTests`).
- Restore order is load-bearing: ask, `EnsureBackup`, extract to a staging sibling, move live aside, move new in, delete aside; swap at the resolved target of a link; journal flushed before the first mutation.
- Classes `sealed`, file-scoped namespaces, XML docs explaining why.
- Wiki rules: a behaviour change updates its test and its `BHV` entry in the same commit; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes.
- Executor gotchas (memory): no `jq`; `Select-Object -First` kills `dotnet test`; strip user paths from committed files; `rm -rf` hook.
- Project skills: `.claude/skills` and `.agents/skills` do not exist `[VERIFIED: ls]`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Restore order, journal, swap, retry, cleanup | Core (`Restore/`, `IO/`) | none | No Windows or WPF API; runs on Linux CI; only `IFileOperations` mutates |
| Recovery decision (state table) | Core, pure static function | none | RST-07: pure function from plan + observed facts to allowed actions; testable exhaustively |
| Gathering facts for recovery (folder presence, safety archive state) | Core (reads only) | none | Uses read APIs and the verifier; never the catalog |
| Link resolution (`GetFinalPathNameByHandle`) | App `WindowsPathCanonicalizer` | Core `PortablePathCanonicalizer` (tests, Linux) | Existing split (CONT-09); Core only calls `IPathCanonicalizer` |
| Journal path | App supplies `LocalDataRoot` | Core appends `journals` | `AppLocations` is how the host hands paths to Core (EngineServices.cs:16) |
| Confirmation question | App/UI via the queue's `AwaitConfirmationAsync` | Core passes a data record | Core never words text (CONT-04) |
| Recovery prompt, card text, startup report display | App (Phase 7) | none | RST-08 is Phase 7 |
| Test-only fault injection and drill process | Tests | none | Wrapper lives in `Core.Tests/Faults` and is never shipped |

## Codebase Facts (cite file:line)

| Fact | Evidence |
|------|----------|
| `IFileOperations` has 13 members; 12 `[Mutating]` (CreateDirectory, WriteNew, WriteDurable, ReplaceFile, PublishNew, MoveDirectory, DeleteFile, DeleteDirectory, CreateArchive, ExtractArchive, CopyNew, AppendLine) and one `[NonMutating]` `OpenSharedReadAsync` | IFileOperations.cs:43-125 `[VERIFIED]` |
| Restore needs no new seam member for the swap itself: `MoveDirectoryAsync` (aside, in, trash), `DeleteDirectoryAsync`, `ExtractArchiveAsync`, `WriteDurableAsync` + `PublishNewAsync` (journal), `DeleteFileAsync` (journal), `CreateDirectoryAsync` (journals folder) | IFileOperations.cs:46-106 |
| `ExtractArchiveAsync(archive, destination, ExtractionPlan, progress, ct)` is "one call", requires a non-existing destination, refuses entries under `.savegamebunker/`, looks entries up by ZIP form, contains targets inside the root, sets `File.SetLastWriteTimeUtc` from the plan; it does `Directory.CreateDirectory(root)` which also creates missing parents | PhysicalFileOperations.cs:257-318 (esp. :260, :261-264, :301, :308) |
| The extractor copies an entry until the stream ends: `CopyAsync` has no length bound, and `ExtractionEntry` carries only `(EntryPath, LastWriteUtc)` | PhysicalFileOperations.cs:568-581; ArchiveContracts.cs:54 |
| Retry set and loop: `TransientLockHResults` = `unchecked((int)0x80070020)`, `unchecked((int)0x80070021)`; `MaxAttempts = 5`; `RetryDelay` = 200 ms; the filter catches `IOException` only | PhysicalFileOperations.cs:25, :28, :37-41, :339, :359 |
| One shared `RetryOnLockAsync` serves `PublishNewAsync` (:103), the copy-open (:118), `DeleteFileAsync` (:156), `MoveDirectoryAsync` (:188), `DeleteDirectoryAsync` (:192) | PhysicalFileOperations.cs:349-364 |
| `DeleteTree` treats every reparse-flagged folder as a link (IN-04) | PhysicalFileOperations.cs:383-387; STATE.md:268-277 |
| `ReparseRules.IsDirectoryLink(path, attributes)` is the existing correct test | ReparseRules.cs (public static) |
| `RestoreRequest(GameId Game, ArchiveName Archive)`, `RestorePrompt(GameId Game, ArchiveName Archive)`; `IRestoreEngine.RestoreAsync(request, confirm, progress, ct)` is the only member | IRestoreEngine.cs:15, :20, :208-212 |
| `StoredArchive` carries `Name` nullable because a renamed `.zip` has no `ArchiveName`; its remark says Phase 5's `RestoreRequest` must accept it | StoredArchive.cs:6-8, :26-34 |
| `RestoreOutcome` has five cases: Restored(safetyCopy, leftoverPath), Declined, Stopped(EnsureBackupResult), Failed(OperationError), Cancelled | IRestoreEngine.cs:38-62 |
| `EnsureBackupOptions.ForRestoreSafetyCopy` = `new(AllowReuse: true, AllowPartial: false)`; `RestoreGate.MayContinue` is true for Created, Reused, NothingToProtect only | EnsureBackupResult.cs:40, :401-411 |
| `EnsureBackup` with `AllowPartial` false stops before writing for walk-known unreadable paths (BackupEngine.cs:176-180) but a file that is only discovered unreadable while packing (a lock) is found after the staging archive was written (:224-227) | BackupEngine.cs:176-180, :200-227 |
| The overlap check returns the canonical save folder; `Ok` carries it, Overlap or Unknown refuse with `LayoutSaveFolderContainsBackup`/`LayoutSaveFolderInsideBackup`/`LayoutUnknown` | LayoutChecker.cs:75-96 |
| `EngineServices` has Backup, Status, Scanner, Relocator, Archives, Layout, SaveFolders but **no restore member**; `Locations.LocalDataRoot` exists and is `internal` | EngineServices.cs:29-98 |
| Queue: `OperationContext.AwaitConfirmationAsync` and `EnterFinishing()` (phase becomes `Finishing`, a cancel is recorded but does not stop it) | OperationContracts.cs:165-197 |
| `OperationId` is "unique within one run of the app" (a counter); `V2Driver` counts from 1 per instance | OperationId.cs:6-9; V2Driver.Backup.cs `_operations` |
| Phases: `Extracting` and `Swapping` exist | OperationPhase.cs |
| Fault wrapper modes `None`, `FailBefore`, `CrashAfter`, `Tear`, `CancelAfter`; `FaultHarness.ForEachCallIndexAsync(planFor, runOnce, assertAfter, real, maxCalls)` | FaultInjectingFileOperations.cs:5-20; FaultHarness.cs:20-57 |
| Backup and catalog crash tests already exist: `BackupEngineFaultTests.cs`, `CatalogFaultTests.cs` | `ls tests/SavegameBunker.Core.Tests/{Backup,Catalog}` |
| `IRestoreEngine` is pinned to a single member by `The_restore_facade_has_no_member_that_deletes_an_archive` (`Assert.Single(names)`), so recovery must be a separate type | OutcomeFactoryTests.cs:127-134 |
| V2Driver restore slice: `Pending.Op<Task<RestoreOutcome>>(Slice.Restore, nameof(RestoreAsync))`; `scripts/skip-allowance.json` is `{ "pendingAllowedSlices": ["Restore"] }`; an empty array is a supported value (fixture `bad-pending-over-allowance/allowance.json`) | V2Driver.Restore.cs:7-14; skip-allowance.json |
| `V2Driver` wires `new PhysicalFileOperations(TimeProvider.System)` and `PortablePathCanonicalizer`, with `LocalDataRoot` under a shared temp folder | V2Driver.cs (constructor) |
| `IRestoreDriver.RestoreAsync(catalogPath, gameId, archivePath(string), Func<PromptInfo,bool>, IProgress<int>?, ct)`; `RestoreFailureCode` has 9 members; `RestoreWarningKind` has `LeftoverFolder`, `SkippedPath` | IRestoreDriver.cs:7-107 |
| `RestoreService` of v1 (oracle): order at RestoreService.cs:96-234; layout refusal :279-305; stale `-tmp-` sweep :333-352; limits `MaxArchiveEntries = 100_000`, `MaxArchiveUncompressedBytes = 32L * 1024 * 1024 * 1024` | legacy/SavegameBunker/Services/RestoreService.cs |
| TimeProvider: the seam uses the injected provider for delays; `BackupEngine` takes `_clock`; Core never reads the system clock (banned list `BannedSymbols.Time.txt`) | PhysicalFileOperations.cs:361; BackupEngine.cs:56 |
| `ArchiveEntryPath.Validate` splits on `'/'` and `'\\'`, i.e. a backslash name validates as a normal name | ArchiveEntryPath.cs:77, :132 |
| `ArchiveVerifier.CheckMembership` (private static) enforces "spelled the way the manifest spells it" for v2 only | ArchiveVerifier.cs:151-190 |

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| .NET BCL `System.Text.Json` (`Utf8JsonWriter`/`Utf8JsonReader`) | net10.0 | Journal serialisation, same strict fail-closed style as `ManifestJson` | In the framework, no package; `ManifestJson.cs` is the in-repo pattern |
| .NET BCL `System.IO.Compression` | net10.0 | Central-directory inspection (limits, names, membership) | Already used by `ArchiveVerifier` and the seam |
| `System.Security.Cryptography` SHA-256 via `Hasher` | net10.0 | Verify extracted files against the manifest | `Hasher.FillAsync` exists (BackupEngine.cs:309) |

### Supporting (tests, already referenced)
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| xUnit v3 + `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 | per `Core.Tests.csproj` | `FakeTimeProvider` for retry loops | All seam retry tests (PhysicalFileOperationsTests.cs:63 uses it) |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Own strict journal reader | `JsonSerializer` with a DTO | Faster to write, but lenient defaults (missing members read as defaults) would turn a torn or foreign journal into a plan with empty paths; `ManifestJson` already chose the strict reader for the same reason |
| New `tests/SavegameBunker.Drill` exe for the fresh-process drill | Run the drill inside the xUnit host | In-process is not "a fresh process" (RST-11 wording); see D17 |

**Installation:** none. No new package.

**Version verification:** `dotnet --version` returned `10.0.405`; `global.json` pins the SDK. No registry lookup applies.

## Package Legitimacy Audit

No external package is installed by this phase (BCL only, test packages already present). `gsd-tools query package-legitimacy check` was not run because there is nothing to check.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| (none) | - | - | - | - | - | - |

**Packages removed due to [SLOP] verdict:** none
**Packages flagged as suspicious [SUS]:** none

## Architecture Patterns

### System Architecture Diagram

```
UI (Phase 7) / V2Driver
   | RestoreRequest(game, StoredArchive) + confirm callback + progress
   v
RestoreEngine.RestoreAsync  (never throws; every end is a RestoreOutcome case)
   1 resolve game, expand save folder           --fail--> Failed(Path*)            [no prompt]
   2 RequireDisjointAsync -> canonical target T --fail--> Failed(Layout*)          [no prompt]
   3 archive in <backupRoot>/<id>? (direct child) --fail--> Failed(ArchiveNotInBackupFolder)
   4 structural archive pass (central directory only: limits, names,
     membership, manifest parse)                --fail--> Failed(ArchiveTooLarge/Corrupt/Unreadable)
   5 refuse if an unresolved journal names T    --fail--> Failed(RestoreInterrupted)
   6 ASK  confirm(RestorePrompt)  ------ false ------> Declined   (nothing written)
   | step 1 reported
   7 open-probe of every live file (no write)   --fail--> Failed(SaveFilesUnreadable) -> Stopped/SafetyBackupIncomplete
   8 EnsureBackup(ForRestoreSafetyCopy)         --not Created/Reused/NothingToProtect--> Stopped(result)
   | ---- cancel allowed up to and including step 12 ----
   9 build RestorePlan (restoreId = GUID), write journal: tmp -> flush -> PublishNew   [first restore mutation]
  10 step 2: ExtractArchiveAsync -> T.savegamebunker-restore-tmp-<id>   (one counted call)
  11 verify staging tree by hash/length/time against manifest (legacy: entry hash vs file hash)
  12 re-resolve save folder, compare with plan.Target  --mismatch--> abort + cleanup
   | step 3 reported; onSwapBegin() -> queue EnterFinishing(); token ignored from here
  13 move live -> T.savegamebunker-restore-old-<id>     (skipped when live did not exist)
  14 move staging -> T                                   (failure: put old back, see Failure rows)
  15 move old -> T.savegamebunker-restore-trash-<id>    (new, D6)
  16 delete trash (read-only cleared, links never followed)   failure => Restored(leftoverPath)
  17 delete journal  -> Restored(safetyCopy, leftoverPath?)

Startup (Phase 7 calls Core):  RestoreRecovery.ScanAsync
   journals dir -> parse each (strict) -> gather facts L,O,N,T,safety -> Decide(plan, facts) -> allowed actions
   RestoreRecovery.ExecuteAsync(plan, action, shownAssessment): re-read facts, refuse if changed, then act
   leftovers with no journal (v1 or orphan) -> report only
```

### Recommended Project Structure
```
src/SavegameBunker.Core/Restore/
  IRestoreEngine.cs        # request/prompt/outcome changes (D7), still one member
  RestoreEngine.cs         # the order above
  RestorePlan.cs           # record + names derived from (target, restoreId)
  RestorePlanJson.cs       # strict writer/reader, version 1, size cap
  JournalStore.cs          # journals folder: list, write (tmp+publish), delete
  RestoreFacts.cs          # Presence tri-state, SafetyArchiveState, LiveExistedBefore
  RestoreRecoveryTable.cs  # public static pure function Decide(plan, facts)
  RestoreRecovery.cs       # ScanAsync / AssessAsync / ExecuteAsync (gathers facts, acts)
  ArchiveInspector.cs      # central-directory pass (limits, names, membership), internal
  ExtractionVerifier.cs    # post-extract compare, internal
src/SavegameBunker.Core/IO/PhysicalFileOperations.cs   # per-operation retry sets, DeleteTree link fix, bounded extract
tests/SavegameBunker.Core.Tests/Restore/               # plan json, table totality, engine, swap fault, recovery fault, probe
tests/SavegameBunker.Drill/                            # console exe for the fresh-process drill (D17)
```

### Pattern 1: Decision as a pure function over observed facts
**What:** `Decide(RestorePlan plan, RestoreFacts facts) -> RecoveryDecision` is a static, allocation-only function; gathering facts is a separate async class. The in-process failure paths of `RestoreEngine` call the same function to know whether a rollback is allowed, so the engine and recovery cannot disagree.
**When to use:** every state-dependent step of restore and recovery.
**Example:**
```csharp
// Source: design for this phase; style follows EnsureBackupResult.Match and RestoreGate (EnsureBackupResult.cs:398-411)
public enum Presence { Present, Absent, Unknown }

public sealed record RestoreFacts(
    Presence Live, Presence Old, Presence New, Presence Trash,
    bool LiveExistedBefore, SafetyArchiveState Safety);

public static RecoveryDecision Decide(RestorePlan plan, RestoreFacts facts) => (facts.Live, facts.Old, facts.New, facts.Trash) switch
{
    // one arm per row of the table; the last arm is "preserve and report"
    _ => RecoveryDecision.PreserveAndReport(),
};
```

### Pattern 2: Journal published by rename
**What:** write `<restoreId>.json.tmp` with `WriteDurableAsync` (flushes), then `PublishNewAsync` to `<restoreId>.json`. A visible `.json` is therefore complete; a `*.json.tmp` is a restore that never started and is deleted silently. A `.json` that does not parse is bit rot or foreign: preserve and report.
**When to use:** RST-06. Two counted calls, both in the crash-index sweep.

### Pattern 3: Names derived from target and id, never scanned
**What:** `staging = target + ".savegamebunker-restore-tmp-" + id`, `old = ... "-restore-old-" + id`, `trash = ... "-restore-trash-" + id`; the journal stores them and recovery re-derives and compares, so recovery validates "names carry the plan's id and sit beside the recorded save folder" (ROADMAP.md:342) by construction. Names are built from the v1 markers `.savegamebunker-restore-tmp-` and `-old-` (RestoreContract.cs:28-29).
**When to use:** all swap paths. Recovery uses only these absolute paths and never re-resolves the catalog (RST-07).

### Anti-Patterns to Avoid
- **Passing the link path to a mutating call.** The plan stores the canonical target in one typed field and the cataloged path in a differently named display field; add a test that no `CallLog` path equals the link path (P-05).
- **Trusting `N` (staging) on disk.** It may be partial; `N` is trusted only when `O` exists and `L` is absent (the roadmap rule).
- **`Directory.Exists == false` as "nothing to protect".** Use tri-state presence: Absent only on a not-found error with an existing parent; anything else is Unknown.
- **Deriving the restore id from `OperationId`.** It is a per-process counter (see D15).
- **Sweeping `-old-` siblings by name** (v1 deleted `-tmp-` by name; BHV-RESTORE-020 keeps `-old-` alive).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| ZIP extraction | `ZipFile.ExtractToDirectory` | `IFileOperations.ExtractArchiveAsync` | Banned (Mutations list :52-61); own extractor already contains the zip-slip defence (`ResolveInside`) |
| Entry-name safety | A second validator | `ArchiveEntryPath.Validate` + `WindowsPathComparer` | The one validator (CONT-03); reserved names, ADS, drive-relative, NFC/NFD |
| Archive verification | New hashing code | `ArchiveVerifier` (structure) and `Hasher` (files) | Phase 4 tested; "verification must be independent" (wiki pitfall) |
| Overlap and link resolution | `Directory.Exists`/`ResolveLinkTarget` in the engine | `LayoutChecker.RequireDisjointAsync` and `IPathCanonicalizer` | Fail-closed contract; ancestors and chains handled |
| Retry and delay | `Thread.Sleep` loops | `RetryOnLockAsync` with `TimeProvider` | Banned time APIs; testable with `FakeTimeProvider` |
| Tree delete | `Directory.Delete(path, true)` | `DeleteDirectoryAsync` (`DeleteTree`) | Never follows links, clears read-only; needs the IN-04 fix |
| Crash simulation | Mocks per step | `FaultInjectingFileOperations` + `FaultHarness` | Counts every mutating call, goes dead after a crash |
| Safety-copy semantics | A second backup writer | `IBackupEngine.EnsureBackupAsync(ForRestoreSafetyCopy)` | The one function behind the Backup button |

**Key insight:** the destructive part of restore is five or six counted seam calls. Everything else is deciding, from facts, which of them may run. Keep the decision pure and the calls dumb.

## Decisions the plan must make (defaults with reasoning)

### D1. Safety archive verification at recovery: full, lazy
**Default:** full verification (`ArchiveVerifier.VerifyAsync`, which reads every entry and checks SHA-256 against the manifest, ArchiveVerifier.cs:48-146), run only when the answer can change the outcome: the "safe" sentence, the silent cleanup of rows R5/R6, and the wording of R3/R4. Rows that do not depend on it (R1, R2, R8 with no live before) skip it. Cheap verification (open, central directory, manifest parse) is rejected because a manifest that matches over a corrupt payload is exactly the case Phase 4 proved can exist (BackupEngine.cs:321 "The manifest is a claim until the payload is read back"). **Cost handling:** the assessment runs off the UI thread with progress and cancel; the prompt is shown with the neutral wording first and upgrades to the "safe" wording when verification completes (Phase 7 decides the presentation; Core exposes `SafetyArchiveState.NotChecked` for that interval). `[ASSUMED]` that typical save sets verify in seconds; sets near the 5 GiB flag limit (SaveSetLimits.cs:11-15) take minutes, hence cancel and progress.

### D2. "volume not found" versus "corrupt" without disabling "Put old saves back"
**Default:** `SafetyArchiveState` = `NoSafetyArchive` | `Verified` | `VolumeNotFound` | `Missing` | `Unavailable` | `Corrupt` | `NotChecked`. Classification from existing error codes: `ArchiveCorrupt`/`ArchiveManifestInvalid` -> `Corrupt`; `ArchiveNotFound` while the backup root is unreachable (`ArchiveStore.IsRootReachable` false, ArchiveStore.cs:198) -> `VolumeNotFound`; `ArchiveNotFound` with a reachable root -> `Missing`; `ArchiveLocked`/`ArchiveCloudUnavailable`/`ArchiveUnreadable` -> `Unavailable`. **No table row lets any of these disable a rollback that draws on the `old` folder**; they only turn the "previous saves are safe" sentence off and decide silent-versus-prompt in the cleanup rows. The assessment uses the absolute safety archive path from the journal only (no catalog). PITFALLS M-07 (research/PITFALLS.md:910-914) already says this and carries the 2026-12-10 correction.

### D3. The prompt re-reads disk state on click and refuses if it changed
**Default (what Core must expose):**
- `RestoreRecovery.AssessAsync(plan)` returns `RecoveryAssessment(PlanId, RestoreFacts Facts, RecoveryDecision Decision, bool PreviousSavesAreSafe)`; `PreviousSavesAreSafe` is true only when `Safety == Verified`.
- `RestoreRecovery.ExecuteAsync(plan, action, RecoveryAssessment shown, progress, ct)` re-gathers the facts, recomputes the decision and compares `Facts` by value with `shown.Facts`. If they differ it mutates nothing and returns `RecoveryResult.StateChanged(newAssessment)`; if equal it runs the action. The comparison includes the verified-safety state, so a plug-in or unplug between display and click also refuses.
- Every action is itself restartable: it re-derives from the table row it finds, so a stop during recovery (RST-11) lands in a row of the same table.
- Because `IRestoreEngine` is pinned to one member (OutcomeFactoryTests.cs:127-134), these live on a separate public class exposed as `EngineServices.Recovery`.

### D4. Recording the transient-lock HResults on windows-latest
**Default:** one Windows-only probe test class in `Core.Tests` (a test, so within the tooling freeze), `RestoreSwapHResultProbeTests`, that builds each scenario with real `PhysicalFileOperations`, calls `MoveDirectoryAsync` with retry disabled by `FakeTimeProvider`, and records for each scenario **both the exception type and `HResult`** with `ITestOutputHelper` and pins them with `Assert.Equal` once recorded. Scenarios: (a) an open `FileStream` inside the folder (spike E3: 0x80070005 `IOException`, all four share modes, mmap), (b) a child process whose working directory is inside the folder (spike E4: 0x80070020 `IOException`), (c) a deny ACE on the **parent** folder (not run by the spike; expected `UnauthorizedAccessException`, `[ASSUMED]`), (d) a directory symlink save folder (not run by the spike, privilege needed; windows-latest is elevated per spike README E2), (e) move-in onto a recreated live folder (0x800700B7, E5), (f) delete of an aside tree with a held file (0x80070020, E6). Skip reasons use the existing vocabulary (`platform: deny-acl`, `platform: symlink`, `platform: file-lock`, `platform: junction`; scripts/test-vocabulary.psd1). **Sequencing constraint for the plan:** the probe is the first thing pushed (owner allows pushing working branches, memory `push-permission`), the values are read from the windows-latest trx stdout, written into the plan summary and pinned, and only then is the per-operation set fixed (D8). The local Windows run is informative; CI is authoritative because only `windows-latest` is a stable image.

### D5. Injecting "live + old + new" through the fault wrapper
**Default:** add one `FaultPlan.RunAfter(int callIndex, Func<Task>/Action sideEffect)` mode to `FaultInjectingFileOperations`: after the inner call at that index returns, run the side effect and stay alive. The test uses it after the move-aside call to create the live folder **with a file inside**. A non-empty target makes `MoveDirectory(new, live)` fail on both Windows (0x800700B7) and Linux (the OS refuses a non-empty destination), so the row is reached identically on both legs. Do not rely on the real filesystem alone: PITFALLS P-04 says Linux `rename` replaces an *empty* destination directory (research/PITFALLS.md P-04 "Existing target") `[CITED: PITFALLS.md; not re-measured]`; whether `Directory.Move` in .NET adds its own existence check is `[ASSUMED]` unverified, so the plan adds one portable test that records what `Directory.Move` over an empty directory does on ubuntu-latest, and the injection stays non-empty regardless. The same hook injects "a game recreates the folder before the staged folder moves in" for the engine's rollback test.

### D6. "Put old saves back": which mechanism, and the trash rename (owner-reviewed item 1)
**Evidence of the conflict:**
- UI-SPEC says the card "Rolls back to the saves that were backed up just before the restore started" (06-UI-SPEC.md:352), which reads as the safety archive.
- ROADMAP says "volume not found" must not disable the action (ROADMAP.md:344) and PITFALLS M-07 says the action "does not need the archive" (PITFALLS.md:910-912), which means the action draws on the `old` folder.
- Spike f9d07f6 (2026-12-10 21:10 +0100) is later than UI-SPEC's last commit e8b4625 (2026-12-10 18:41 +0000 = 19:41 +0100, `git log` this session) and measured that a failed aside delete leaves the folder half-deleted under its old name (README E6, folder-swap-on-windows.md:30-31, :55-57). PITFALLS M-07 is already corrected (:913-915); STATE.md:216-220 recommends the trash rename.

**Options evaluated:**
1. Put-back only from `old`, no trash rename: correct only if `old` is never offered once deletion may have started. It is not offered in `live + old` anyway if the table forbids it, but the `-old-` name then means "complete or half-deleted", so every report of a leftover `-old-` folder ("holds your old saves, check and delete") can be false.
2. Put-back from the safety archive as a second restore: needs the volume (contradicts the roadmap), and needs a reverse swap with its own journal and states. Not justified.
3. **Recommended:** rename `old` to `<save>.savegamebunker-restore-trash-<id>` (one more counted `MoveDirectoryAsync`) before deleting. Invariant: a folder named `-old-` is always complete; a `-trash-` folder is only ever cleaned up, never restored from. Put-back draws on `old` only, and only in rows where the live folder is absent (R3, R4). The safety archive is never a put-back source in Phase 5; when `old` is gone the prompt names the verified safety archive and the user restores it through the normal list.

**Rows this adds to the table:** the `Trash` column and rows R6 (live + trash, silent cleanup under the same rule as R5), R9-R12 (trash in an impossible combination: preserve and report). Put-back is never allowed with `Trash = Present`. Silent OD19 cleanup of `live + old` is harmless even when `old` is half-deleted because it only continues a delete; the danger exists only in put-back.

**OD19 amendment to confirm with the owner:** OD19 says "exactly live + old". After the rename the same situation is `live + trash`. Treat `live + trash` as the same state for the silent-cleanup rule (R6). Recorded as assumption A1.

**Follow-up flagged, not edited (Phase 6 files are frozen to this phase):** UI-SPEC section "Recovery at start (G3)" (06-UI-SPEC.md:347-362) describes the second card as rolling back "to the saves that were backed up just before the restore started"; with this mechanism the card returns the `old` folder, and it exists only in the mid-swap state. Phase 7 must not cast the recovery cards' description text or their visibility rules in XAML until the owner accepts D6, and `06-UI-SPEC.md` needs a correction note (card two description and the per-state visibility) in a Phase 7 prerequisite task.

### D7. `RestoreRequest` and `RestorePrompt` carry the archive, not an `ArchiveName` (owner-reviewed item 2)
**Evidence:** `RestoreRequest(GameId Game, ArchiveName Archive)` and `RestorePrompt(GameId Game, ArchiveName Archive)` (IRestoreEngine.cs:15, :20); `StoredArchive.Name` is nullable and the remark says a renamed `.zip` is still restorable and "Phase 5's `RestoreRequest` must accept this type, not a parsed name" (StoredArchive.cs:6-8, :31). The remark at IRestoreEngine.cs:12-14 ("Phase 5 adds no second request shape") concerns the `RestorePlan` journal, not archive identity, so it is not a freeze.

**Default:** `RestoreRequest(GameId Game, StoredArchive Archive)`. The engine uses **only `Archive.FullPath`** and re-derives everything else from a fresh listing, so a caller cannot smuggle a lying `Kind` or `TakenAt`. `RestorePrompt` becomes `(GameId Game, StoredArchive Archive, string SaveFolder, string Target, DateTime? LiveNewestWriteUtc, IReadOnlyList<StoredArchive> ArchivesPresent)`: `SaveFolder` is the cataloged expansion (what the driver's `PromptInfo.SaveFolder` shows and BHV-RESTORE-005 compares), `Target` differs only for a link, `LiveNewestWriteUtc` feeds the "restoring undoes everything you played since" warning (06-UI-SPEC.md:281), and the archive's date, age and size come from `StoredArchive.TakenAt` and `SizeBytes`. There is no safety archive field: with ask-first it does not exist yet (`PromptInfo.SafetyArchivePath` is asserted null at ask time, RestoreContract.cs:175).

**Every caller and test the change touches:** definitions at IRestoreEngine.cs:15, :20 and the doc at :12-14 and :199; no other source or test constructs either record (`grep` this session found no use outside IRestoreEngine.cs); `tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs:99,127-134` only count union cases and members; new construction sites are `RestoreEngine`, `V2Driver.Restore.cs` and the Phase 7 view model.

**Driver contract unaffected:** `IRestoreDriver.RestoreAsync` already takes `string archivePath` (IRestoreDriver.cs:101-107), so no contract class changes. `V2Driver.Restore.cs` builds the `StoredArchive` from the path by listing the game's archive folder and, for a path that is not listed (BHV-RESTORE-016 "does-not-exist.zip", BHV-RESTORE-008 archive in another folder), constructs a record from the path alone and lets the engine's containment check and open produce `ArchiveNotInBackupFolder` or `ArchiveNotFound`. `[VERIFIED: IRestoreDriver.cs read this session]`

### D8. Retry set for folder moves (owner-reviewed item 3)
**Evidence:** `TransientLockHResults` holds only `0x80070020` and `0x80070021` (PhysicalFileOperations.cs:37-41); `RetryOnLockAsync` is shared by five operations (:103, :118, :156, :188, :192) and catches `IOException` only (:359). The spike measured 0x80070005 as `IOException` immediately for any open file inside the folder in every share mode, for a memory-mapped file, and for a lock released after 300 ms (spike-output.txt lines 14-26, 39-40). The wiki says add 5 for folder moves (folder-swap-on-windows.md:55-57).

**Default:** make the retry set a parameter of `RetryOnLockAsync`. `MoveDirectoryAsync` uses `{0x80070005, 0x80070020, 0x80070021}`; every other operation keeps `{0x80070020, 0x80070021}`. Compare `(HResult & 0xFFFF)` against `{5, 32, 33}` rather than whole values, as the wiki recommends. This confines the cost (a lasting permission error fails after about 0.8 s instead of at once, 5 attempts x 200 ms, spike E4 811 ms) to the one operation that needs it, and leaves the Phase 2 tests of the other operations (PhysicalFileOperationsTests.cs:63-90) untouched. Caveat: a true ACL denial surfaced as `UnauthorizedAccessException` is never retried regardless, because the filter is `catch (IOException)`; D4 scenario (c) records which type a parent-ACL deny actually yields. Deleting the trash folder keeps the shared set (spike E6 shows 0x80070020 for a held file there).

### D9. Journal order, format and content
- **Order:** the journal is written after `EnsureBackup` succeeded (it must name the safety archive, and the plan is write-once) and before the first restore mutation (staging creation). `EnsureBackup`'s own writes precede it by design; they are an ordinary backup with its own staging protocol (BackupEngine.cs remarks). Literal RST-06 wording says "before the first mutation"; this is a reading to confirm (assumption A2). The alternative (journal before `EnsureBackup` with a null safety field) breaks write-once.
- **Format:** strict JSON, `format` = `"savegamebunker-restore-journal"`, `version` = 1, cap 64 KiB; members: `restoreId` (32 hex), `gameId`, `createdUtc`, `saveFolder` (cataloged display), `target` (canonical), `staging`, `old`, `trash`, `archivePath`, `safetyArchivePath` or null, `backupRoot`, `liveExistedBefore`. On read: absolute paths only, the three folder names must equal `target + marker + restoreId` exactly with the same parent, id must be 32 hex, game id valid, version known; anything else is `PlanInvalid` (preserve and report).
- **Location:** `Path.Combine(LocalDataRoot, "journals", restoreId + ".json")`; `CreateDirectoryAsync` for the folder is the first counted call. `AppLocations.LocalDataRoot` is `internal` to Core (EngineServices.cs:98-102 shows the internal property); the journal store is inside Core so no change is needed.
- **Refuse to start** while an unresolved journal names the same `target` (new error `RestoreInterrupted`), so one restore per save folder is also enforced across a crash.

### D10. Readability probe placement
`EnsureBackup(AllowPartial: false)` stops before any write only for paths the *walk* could not read (BackupEngine.cs:176-180). A file held with `FileShare.None` (BHV-RESTORE-002) is only found while packing (:224-227), after a staging file exists; Phase 4 deletes it, but "before any write" (OD20, RST-02) is then literally false. **Default:** the restore engine runs its own probe after the question and before `EnsureBackup`: walk the canonical save folder (metadata) and `OpenSharedReadAsync` + dispose every file (no read, no hash, uncounted, `[NonMutating]`), collecting unreadable paths; any failure returns `Failed` mapped to `SafetyBackupIncomplete` with the paths in `Warnings` (BHV-RESTORE-002 asserts a `SkippedPath` warning whose path contains `locked.dat`). Cost: one open per file (the 20,000-file flag limit, SaveSetLimits.cs:11). `EnsureBackup` keeps its own check as the second line.

### D11. Archive verification design and bounded extraction
- **Before the question (no write, central directory only):** one internal `ArchiveInspector` pass: declared-count and declared-size limits (100,000 entries, 32 GiB, directory entries not counted, as v1 RestoreService.cs:244-247), every name through `ArchiveEntryPath.Validate`, comparer duplicates, the reserved folder rule, manifest parse via `ArchiveStore.ReadManifestAsync`, exact membership both ways (expose `ArchiveVerifier.CheckMembership` as internal rather than duplicating it). The limits come first, so the 100,001-entry and 33.75 GiB archives (BHV-RESTORE-030/031) fail before names are looked at, and the at-cap archives (038/039) pass and are Declined. **No data is read** (the declared-size archives hold no data).
- **After extraction:** hash every extracted file and compare path, length, SHA-256 and last-write time with the manifest through `Diff.Compare(manifest.ToSnapshot(staging), walkAndHash(staging), DiffOptions.ContentExact)` plus the time check; empty directories compared by name. This is the independent round trip (wiki pitfall "verification must be independent") and it also proves the archive payload, because the manifest hash was taken from the source bytes at pack time. Legacy archives (no manifest): hash each ZIP entry stream and the extracted file, as v1 did (`BackupService.DescribeVerificationFailure`, RestoreService.cs:140-150).
- **Extraction bound (new, hardening):** `CopyAsync` in the extractor is unbounded (PhysicalFileOperations.cs:568-581), so a deflate bomb that declares small sizes can fill a disk although the declared-size cap passed. Add an expected length to `ExtractionEntry` (manifest length for v2, central-directory length for legacy) and fail with `InvalidDataException` at `length + 1` bytes. Plus a running total cap of 32 GiB. This changes an existing Phase 2 record and the seam tests that construct it (assumption A4).

### D12. Contract traps that need an explicit rule
- **BHV-RESTORE-017 (backslash entry).** The crafted legacy archive has one entry named `sub\file.dat` and the contract expects `VerificationFailed`, `Subject` = the archive path, `Detail` containing `sub/file.dat` (RestoreContract.cs:449-472). `ArchiveEntryPath.Validate` accepts the backslash as a separator (ArchiveEntryPath.cs:77, :132) and the extractor finds it by its forward-slash form (PhysicalFileOperations.cs:280), so a naive v2 restore would *succeed*. **Rule:** for every archive, legacy included, an entry whose raw `FullName` differs from its canonical forward-slash `ZipName` is refused with `VerificationFailed` (cause `ArchiveCorrupt`) and a detail that names the canonical spelling. v1 wrote forward slashes only (wiki archive-layout). The test is not decision-tagged, so changing the test would need a new owner decision; this rule avoids that.
- **Empty archive (BHV-ROBUST-020 `empty.zip`).** The test accepts `Failed` or `Restored`. **Default:** refuse an archive with zero files and zero directories (no legitimate backup is empty; `EnsureBackup` writes nothing for an empty folder), so a corrupt or hostile empty archive can never wipe a save folder.
- **Hostile names (BHV-ROBUST-019) and duplicates (020):** the inspector refuses the whole archive (fail closed); both tests allow `Failed`.

### D13. Leftovers: report, never sweep
v1 swept `-tmp-` siblings by name (RestoreService.cs:333-352). v2 restore sweeps nothing: it reports every `<leaf>.savegamebunker-restore-(tmp|old|trash)-*` sibling that still exists as `RestoreWarningKind.LeftoverFolder` (BHV-RESTORE-020 passes "gone or reported", 021 requires another game's folder untouched, 022 forbids a warning for a folder that is gone, 023 requires success with an undeletable one) and Phase 7's startup scan lists them (RST-10). Folders with a journal are handled by recovery; folders without one are report-only. Names carry no catalog data, so the scan never needs the catalog.

### D14. Engine surface additions
- A swap-begin callback so the queue can call `EnterFinishing()` (RST-13): `RestoreAsync(request, confirm, progress, onSwapBegin, ct)` with an `Action?`, or equivalently the engine reports `OperationPhase.Swapping` and Phase 7 reacts; the explicit callback is deterministic because the throttle can deliver reports late (STATE/CLAUDE note about thread-pool `Progress<T>`). Default: the explicit callback. The engine itself ignores the token from step 13 to the end (cleanup runs under `CancellationToken.None`, as `Cancellable.RunAsync` does).
- `RestoreFailed` gains `RecoveryPending` (true when a journal remains), so the UI can say "restart recovery" without scanning.
- New error codes (each needs `[ErrorParameters]` and an App `.resx` string): `ArchiveTooLarge(archive)`, `ArchiveNotInBackupFolder(archive)`, `SaveFolderInUse(path)` (move-aside failed after the retries), `SwapFailed(path)`, `RestoreInterrupted(path)`, `SaveFolderNoSibling(path)` (volume-root target), `SaveFolderParentMissing(path)`, `SaveFolderChanged(path)` (re-resolve mismatch), `JournalInvalid(path)`, `RecoveryStateChanged` is a result case, not an error. Existing `VerificationFailed`, `ArchiveCorrupt`, `ArchiveNotFound`, `SaveFilesUnreadable`, `WriteFailed`, `Layout*` are reused (ErrorCode.cs).

### D15. The restore id is a GUID, not the `OperationId`
`OperationId` is a counter "unique within one run of the app" (OperationId.cs:6-9) and `V2Driver` creates one per test starting at 1 while all drivers share one `LocalDataRoot`; a journal named by it would collide across tests and across runs. Use `Guid.NewGuid().ToString("N")` as v1 did for folder names (RestoreService.cs:149, :163); `Guid` is not banned (`ArchiveStore.NewStagingPath` uses it, ArchiveStore.cs:66).

### D16. Retirement scope
See "Retirement of `legacy/` and `V1Driver`" below. Default: a dedicated last plan with one commit, after the whole chain was green once with V1 still present.

### D17. Fresh-process drill
`xunit.v3` test assemblies cannot be re-entered as a worker, so the drill needs a tiny console project `tests/SavegameBunker.Drill` (references Core, links the fault wrapper sources from Core.Tests), added as a `ProjectReference` with `ReferenceOutputAssembly="false"` to Core.Tests so one build produces it on both OSes. Core.Tests prepares a real folder, starts the Drill with `Process` (scenario, folder, crash index), the first process dies with `Environment.FailFast` at the planned index, a second Drill process runs recovery against the same folder, and the test asserts the final disk state. Cases required by RST-11: stop during recovery, torn journal (`FaultPlan.Tear` on the journal write plus a hand-truncated `.json`), missing original folder (row R3/R4 variants), offline backup volume (safety archive path made unreachable, D2). `[ASSUMED]`: a new test project does not need new rows in the architecture guards beyond what they already enumerate (`RepoPaths.V2ProjectFiles()`); verify with `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Architecture"` in the first plan that adds it.

## Recovery State Table (draft for the plan; the plan must restate it before any code)

**Inputs:** `L` live, `O` old, `N` new (staging), `T` trash, each `P` (present) / `A` (absent, proven by not-found with an existing parent) / `U` (unknown: access denied, I/O error, parent missing); `B` = `LiveExistedBefore`; `S` = `SafetyArchiveState` (D2). Paths come only from the journal. Any `U` in L, O, N or T maps to row **RU**: no mutation.

**Actions:** `DiscardJournal` (delete the journal only), `CleanStaging` (delete N, then the journal), `Finish` (move N to L; then trash cycle: rename O to T, delete T, delete the journal), `PutBack` (move O to L; delete N; delete the journal), `CleanLeftover` (rename O to T if still O, delete T, delete the journal), `KeepLeftover` (delete the journal only, report the folder), `Dismiss` (delete the journal only, user-confirmed), `ReportOnly`. `OpenFolder` and `NotNow` are always allowed and never mutate.

| Row | L | O | N | T | Meaning (how our own sequence or the world gets there) | Allowed actions | Prompt? |
|-----|---|---|---|---|-----|----|----|
| R1 | P | A | A | A | Nothing started, or everything finished and only the journal is left | `DiscardJournal` | silent |
| R2 | P | A | P | A | Before the swap: staging may be partial (never trusted) | `CleanStaging` | silent (same as a cancel before the swap, RST-06) |
| R3 | A | P | P | A | Mid-swap: aside done, new complete (aside only follows verification) | `Finish`, `PutBack` | yes |
| R4 | A | P | A | A | Old only: live and staging gone | `PutBack` | yes |
| R5 | P | P | A | A | Swap done, cleanup pending | `CleanLeftover` silent iff `S = Verified`; else `CleanLeftover` (user-confirmed) or `KeepLeftover` | silent iff verified |
| R6 | P | A | A | P | Same as R5 after the trash rename (D6, OD19 reading A1) | as R5 (never any put-back) | silent iff verified |
| R7 | P | P | P | any | Live recreated mid-swap (D5), usually the game | `ReportOnly`, `Dismiss` | yes, touch nothing |
| R8a | A | A | P | A | `B = false`: before move-in, nothing existed to protect; staging untrusted | `CleanStaging` | silent |
| R8b | A | A | P | A | `B = true`: live and old both vanished | `ReportOnly`, `Dismiss` | yes |
| R9 | A | A | A | A | `B = false`: before extraction. `B = true`: live vanished | `B=false`: `DiscardJournal`; `B=true`: `ReportOnly`, `Dismiss` | silent / yes |
| R10 | A | A | A | P | Trash only (live removed by someone) | `ReportOnly`, `Dismiss` (never put-back) | yes |
| R11 | any | P | any | P | `old` and `trash` together: unreachable | `ReportOnly`, `Dismiss` | yes |
| R12 | every other combination of P/A | | | | Unknown to the table | `ReportOnly`, `Dismiss` | yes |
| RU | any `U` | | | | Cannot observe | `ReportOnly` only; journal kept | yes |
| RJ | - | - | - | - | Journal unparsable or `PlanInvalid` | `ReportOnly`; file kept | yes |
| RT | - | - | - | - | Only `<id>.json.tmp` exists | delete the tmp, silent | silent |

**What `S` changes (and nothing else):** the "previous saves are safe" sentence (only `Verified`), silent versus prompted in R5/R6, and the wording in R3/R4 (they still allow both actions in every `S`, including `VolumeNotFound` and `Corrupt`). `B = false` implies `S = NoSafetyArchive` or `Verified` and R3/R4/R5/R6/R7 never occur (no aside happens).

**Idempotence:** every action is a prefix-restartable sequence; after any stop the observed facts fall in a row of this table. Finish after move-in lands in R5, after the trash rename in R6, after the delete in R1.

**Totality test (the one required by RST-07):** enumerate `3^4 x 2 x |S| x {journal ok, journal bad}` combinations and assert (1) `Decide` returns a decision for every one (no exception, no null), (2) a mutating action only appears in the rows above, (3) no row with `T = P` allows `PutBack`, (4) `Finish` and `PutBack` require `L = A` and `O = P`, (5) `Finish` additionally requires `N = P`, (6) no row with any `U` allows a mutation, (6a) every silent row has exactly one mutation sequence and no prompt, (7) `PreviousSavesAreSafe` is true only when `S = Verified`. About 1,000 combinations, milliseconds.

**In-process failures map to rows, not to special cases:** move-aside fails -> rows R2 (clean staging, journal gone, live untouched; BHV-019); move-in fails with live absent -> R3, the engine tries `PutBack` itself and keeps the journal only if that also fails; move-in fails because live exists -> R7, touch nothing, `Failed` with `RecoveryPending`; trash delete fails -> R6, `Restored(safetyCopy, leftoverPath = trash)` (RST-12).

## Common Pitfalls

### Pitfall 1: The probe, the order and the acceptance assertions pull in different directions
**What goes wrong:** BHV-RESTORE-026 denies read on the archive folder (the ACE is inherited by the archive file too, LayoutGenerator.cs:196-217) and expects `SafetyBackupFailed` with only step 1 reported; a pre-question check that treats "archive unreadable by access denied" as fatal returns `ArchiveUnreadable` instead.
**How to avoid:** the pre-question structural pass aborts only on definitive archive verdicts (not found, not a ZIP, corrupt, manifest invalid, too large). Access denied, locked and cloud-offline do not abort before the question (v1 did the same: "an unreadable archive counts as within limits", RestoreService.cs:238-239); the later `EnsureBackup` or extraction produces the real failure. Progress step 1 is reported right after the answer is yes, step 2 before extraction, step 3 before the swap; a declined restore reports nothing (BHV-RESTORE-025).

### Pitfall 2: Shared journal folder in the acceptance run
**What goes wrong:** every `V2Driver` uses the same `LocalDataRoot` under the temp folder and the same operation ids from 1; parallel restore tests share `journals\`.
**How to avoid:** D15 (GUID names), and "refuse while an unresolved journal names the same target" compares targets, which differ per test world. A failed test that leaves a journal must not poison another test: journals name unique targets.

### Pitfall 3: Directory.Move semantics differ by OS
**What goes wrong:** Linux renames over an empty destination; a test that "recreates the live folder" as an empty folder passes or fails by runner.
**How to avoid:** D5 (non-empty injection, side-effect hook).

### Pitfall 4: A link path reaches a mutating call
**What goes wrong:** a refactor passes the cataloged path; the junction is replaced by a real folder (v1 defect, RestoreService.cs:180,199; spike E2).
**How to avoid:** two string fields with different names, and a test that scans `FaultInjectingFileOperations.CallLog` for the link path in the BHV-RESTORE-041 run. Dangling link: the canonicalizer follows a dangling link to its target (STATE.md Phase 2 02-06), so the target may not exist; the engine requires the **parent of the target** to exist before extraction (`ExtractArchiveAsync` would create missing parents, PhysicalFileOperations.cs:301), else `SaveFolderParentMissing`. Volume-root target (`D:\`) has no sibling: `SaveFolderNoSibling`. Link in an ancestor: the portable canonicalizer walks every segment (PortablePathCanonicalizer.cs), the Windows one resolves by handle.

### Pitfall 5: Half-deleted aside folder presented as the user's old saves
See D6. A startup report of a leftover `-old-` folder may say "holds the previous saves" only because the trash rename makes that name trustworthy; v1-written `-old-` leftovers are reported neutrally (v1 could also have half-deleted them).

### Pitfall 6: OneDrive Files On-Demand folder inside the save folder
`DeleteTree` treats every reparse-flagged folder as a link and calls a non-recursive delete, which fails with "directory not empty" for a populated cloud folder although `ReparseRules` archives it as content (IN-04, PhysicalFileOperations.cs:383-387; ReparseRules.cs doc). Fix with `ReparseRules.IsDirectoryLink` in `DeleteTree` before restore first calls `DeleteDirectoryAsync`; keep deleting real links as links. No automated test can create a cloud folder: add the OneDrive-redirected save folder item to the Phase 5 UAT next to the deferred Phase 4 check (STATE.md:268-277).

### Pitfall 7: Time and ZIP precision
ZIP times are DOS time and untrusted; set each file's time from the manifest (`ExtractionEntry.LastWriteUtc`), so status after a restore reads "up to date" (SPEC; C1). Legacy archives have no manifest times: the extractor then needs a defined value: use the ZIP entry time and let `LegacyComparer` apply its 2-second tolerance (MILESTONE-CONTEXT.md:245-247). The post-extract time check applies to v2 archives only.

### Pitfall 8: Prompt data and the "direction of the change"
06-UI-SPEC.md:281 needs the date, age and size of the backup and whether current saves are newer. With ask-first the prompt cannot name a safety backup (it does not exist yet). SPEC section 4 text ("the safety backup that was just taken", "-pre-restore") is stale for v2 and is rewritten in the exit plan.

## Code Examples

### Strict journal member check (style of ManifestJson)
```csharp
// Source: pattern from src/SavegameBunker.Core/Backup/ManifestJson.cs (strict Utf8JsonReader, fail closed)
// Each name must equal target + marker + id; anything else is PlanInvalid and the file is kept.
static bool NameMatches(string target, string marker, string id, string actual) =>
    string.Equals(actual, target + marker + id, StringComparison.Ordinal);
```

### Retry set as a parameter
```csharp
// Source: design; replaces the single static set at PhysicalFileOperations.cs:37-41
private static readonly IReadOnlySet<int> FolderMoveLockCodes = new HashSet<int> { 0x0005, 0x0020, 0x0021 };
private static bool IsTransient(IOException ex, IReadOnlySet<int> codes) => codes.Contains(ex.HResult & 0xFFFF);
```

### Crash sweep for restore (harness usage already proven for backup)
```csharp
// Source: tests/SavegameBunker.Core.Tests/Faults/FaultHarness.cs:20-57
await FaultHarness.ForEachCallIndexAsync(
    planFor: n => FaultPlan.CrashAfter(n),            // repeat for FailBefore, Tear and CancelAfter
    runOnce: files => RunRestoreAsync(files),
    assertAfter: async (n, files) => await AssertRecoverableAsync(n),   // fresh engine, real file ops, Assess + Execute
    real: new PhysicalFileOperations(TimeProvider.System),
    maxCalls: 64);
```

## Runtime State Inventory

This is not a rename phase, but retirement and the journal create runtime state worth naming.

| Category | Items Found | Action Required |
|----------|-------------|------------------|
| Stored data | New: `%LOCALAPPDATA%\SavegameBunker\journals\<id>.json` per interrupted restore. Existing user data: v1 `-restore-old-<guid>` siblings beside save folders | Code: journal store. No migration; v1 leftovers are reported, never touched |
| Live service config | None | None |
| OS-registered state | None | None |
| Secrets/env vars | None | None |
| Build artifacts | Untracked `tests/SavegameBunker.Tests/obj/` remnant; `legacy/**/bin|obj` | Ignore (untracked); `git ls-files legacy` is 83 files |

## Retirement of `legacy/` and `V1Driver` (the phase's last commit)

Precondition: the full chain (build, Core, App, V1, V2 acceptance, Linux leg, gate, wiki lint) was green once with V1 present; the owner or plan then deletes in **one commit**. `git ls-files legacy | wc -l` = 83 tracked files `[VERIFIED]`.

| Touch | What | Note |
|-------|------|------|
| `legacy/` | delete (includes `legacy/SavegameBunker.FixtureGen`) | Fixture README (tests/SavegameBunker.Acceptance/Fixtures/README.md:7) and `docs/wiki/concepts/fixture-corpus.md:56` name FixtureGen as the generator; rewrite to "generated at tag v1.0.2 / commit before deletion; static files, regenerate only by recovering the tool from git" |
| `tests/SavegameBunker.Acceptance.V1/` | delete (adapters, `V1MessageMap`, its tests, `_V1` classes) | These are not v1 tests, so the wiki rule "a v1 test is never deleted without being ported or listed" is not triggered; the v1 tests were deleted in Phase 2 and are already ported or listed |
| `SavegameBunker.sln` | remove projects `SavegameBunker.Acceptance.V1` {629C1851-...}, `SavegameBunker` {C747F4A1-...}, the `legacy` solution folder {871BE218-...} and their config lines | read the file's `GlobalSection`s; build must stay 0 warnings |
| `.github/workflows/test.yml` | drop `-MinV1Results 1` from the Windows gate (else the gate fails with "only 0 result(s) from classes ending _V1"), the `legacy/**/*.csproj` cache-key glob, comments naming the V1 suite | `CiWorkflowTests.cs:83` asserts `-MinV1Results 1` and `:107` forbids `Acceptance.V1` in the Linux job: update the first, the second can stay |
| `.github/workflows/release.yml` | lines 57, 80 and 104 read and publish `legacy/SavegameBunker/SavegameBunker.csproj` | **Owner decision:** after deletion a `v*` tag on `dev/refactoring` cannot release. Default: leave the file, record that releases from this branch are blocked until Phase 9 REL-02 reworks the workflow, and note v1 hotfixes come from `main`'s own copy (the workflow comment says hotfix branches off main have no `scripts/`) |
| `tests/SavegameBunker.Core.Tests/Architecture/` | `ProjectReferenceTests` (V1AdapterProject branch becomes "no project references legacy"), `StrictnessTests.Legacy_v1_evaluates_non_strict` (delete), `RepoPaths.Legacy` (delete), `CiWorkflowTests:83` | These are the guards that would otherwise fail; changing them is deletion of what retired, not new tooling |
| `scripts/check-test-skips.ps1`, `scripts/fixtures/check-test-skips/*`, `scripts/test-scripts.ps1`, `scripts/test-vocabulary.psd1` | **leave as they are** | Tooling freeze: no `_V1` class means no `decision:` skip is legal and `-MinV1Results` defaults to 0; the fixtures keep their meaning. Optional cleanup is a v2.1 note |
| `scripts/skip-allowance.json` | `{ "pendingAllowedSlices": [] }` (earlier, in the exit plan, not the retirement commit) | an empty array is supported |
| `tests/SavegameBunker.Acceptance` | `IsLegacy`, `DecisionSkipReason`, `ContractCompleteness` suffix parameter: leave (harmless, surgical) | `RestoreContract_V2` etc. stay |
| `CLAUDE.md` | Commands (`dotnet run --project legacy/...`), "During the v2.0 milestone two apps live side by side", "One catalog file: `legacy/SavegameBunker/games.json`" bullet, the "Architecture (v1, `legacy/`)" section | rewrite factually; CLAUDE.md itself says `legacy/` is deleted at the exit of Phase 5 |
| `README.md`, `SPEC.md`, `docs/DECISIONS.md`, wiki (`about.md`, `concepts/v1-driver-mapping.md`, `concepts/fixture-corpus.md`, `concepts/reparse-points.md`, `concepts/wall-clock-comparison.md`, `invariants/*`, `index.md`, `log.md`) | grep `legacy` and `V1Driver` this session lists these files | wiki `@v1.0.2` citations are tag-pinned and unaffected (lint reads `git ls-tree` of the tag); mark `v1-driver-mapping.md` `status: deprecated` or keep as history; add a `log.md` entry; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` |
| `src/Directory.Build.props`, `tests/Directory.Build.props`, `src/SavegameBunker.App/SavegameBunker.App.csproj` | comments mention `legacy/` chaining and "while v1 and v2 coexist" | comment-only edits; the assembly-name comment can stay until Phase 9 |

Progress figure at exit: `V2 progress: <passed> of 357` with 357 results unchanged (the `_V2` total does not shrink with V1's deletion). Expected on `windows-latest` about 357 minus platform skips there; on the owner's non-elevated machine symlink-needing rows skip.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK | build and tests | yes | 10.0.405 (`global.json` pins the 10 LTS band) | none needed |
| Docker | `scripts/test-linux-leg.ps1` (Linux leg) | yes | 29.10.1 | CI `test-linux` job |
| PowerShell | gate, lint, linux leg scripts | yes | 7.7.1 | none |
| `windows-latest` runner | recording D4, symlink/ACL rows | only via push to `dev/refactoring` | image-defined | local Windows run is informative, not authoritative |
| Elevated token (symlink privilege) | D4 scenario (d), BHV-RESTORE-004/041 variants | CI yes (spike README E2); local unknown | - | rows skip with `platform: symlink` |
| Real OneDrive account | IN-04 manual check | not available to automation | - | UAT item for the owner |

**Missing dependencies with no fallback:** none for automation.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit v3 (`xunit.v3.mtp-off` pattern), `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 |
| Config file | per-project `.csproj`; strict props in `tests/Directory.Build.props` |
| Quick run command | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~Restore"` |
| Full suite command | `dotnet build SavegameBunker.sln -c Release && dotnet test SavegameBunker.sln -c Release --no-build --logger trx --results-directory TestResults/05-full` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/05-full -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` (the V1 flag is dropped by the retirement commit) |

### Phase Requirements to Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| RST-01 | Ask first, declined writes nothing, no archive deleted | acceptance `_V2` | `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~RestoreContract_V2" --logger "trx;LogFileName=restore-v2.trx" --results-directory TestResults/05-t` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/05-t -AllowanceFile scripts/skip-allowance.json -MinV2Results 1`; BHV-RESTORE-005, 006, 025 | tests exist; driver pending |
| RST-02 | Gate on Created/Reused/NothingToProtect; probe names the file | acceptance + Core | same filter; BHV-RESTORE-002, 008-010, 026, 040; Core `RestoreEngineTests` | acceptance exist; Core Wave 0 |
| RST-03 | Own extractor, staging, validator, manifest verification, times, fail closed | acceptance + Core | BHV-RESTORE-001, 011, 013-017, 029-031, 038-039, BHV-ROBUST-019/020; Core `ArchiveInspectorTests`, `ExtractionVerifierTests`, bounded-extract tests in `PhysicalFileOperationsTests` | acceptance exist; Core Wave 0 |
| RST-04 | Swap at the link's target; re-resolve; dangling, volume root, ancestor link | acceptance + Core | BHV-RESTORE-041; Core `RestoreLinkSwapTests` (junction, dir symlink, dangling, volume root, ancestor) | 041 exists; Core Wave 0 |
| RST-05 | Result names safety archive; no `-pre-restore` | acceptance | BHV-RESTORE-003, 012 | exist |
| RST-06 | Journal written and flushed before first mutation, deleted at end, cancel before swap deletes it | Core | `RestoreJournalTests` (call-log order: the journal publish index precedes the first `ExtractArchiveAsync`), `RestorePlanJsonTests` (strict reader, name validation) | Wave 0 |
| RST-07 | Table totality, unknown preserved, no catalog | Core | `RestoreRecoveryTableTests` (the combinatorial enumeration of D-table); `RestoreRecoveryTests` | Wave 0 |
| RST-09 | Silent cleanup only verified live+old/trash | Core | `RestoreRecoveryTests` rows R5/R6 with each `SafetyArchiveState` | Wave 0 |
| RST-10 | v1 leftovers reported untouched | acceptance + Core | BHV-RESTORE-020/021/022/023; Core `LeftoverReportTests` | acceptance exist |
| RST-11 | Crash at every call index; fresh-process drill | Core | `RestoreSwapFaultTests`, `RestoreRecoveryFaultTests` (`FaultHarness` x {CrashAfter, FailBefore, Tear, CancelAfter}); `RestoreRecoveryDrillTests` via `tests/SavegameBunker.Drill`; existing `BackupEngineFaultTests`, `CatalogFaultTests` stay in the run | Wave 0 (fault ones for restore) |
| RST-12 | Retry only on recorded codes; delete clears read-only, no link follow; leftover = success | Core (Windows) + Linux | `RestoreSwapHResultProbeTests` (D4), `PhysicalFileOperationsRetryTests` (per-operation sets, `FakeTimeProvider`), `DeleteTree` cloud-folder test with `IsDirectoryLink` stubbed by a junction; BHV-RESTORE-019, 023 | Wave 0 |
| RST-13 | Cancel at boundaries, not in swap | Core | `RestoreCancelTests` (CancelAfter at each index: before swap -> `Cancelled`, journal gone; from `onSwapBegin` on -> token ignored); BHV-RESTORE-025 | Wave 0 |
| (exit) | zero pending, none failed | gate | `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~_V2" --logger "trx;LogFileName=v2.trx" --results-directory TestResults/05-exit` then the gate with `-MinV2Results 1`; assert `scripts/skip-allowance.json` has no `Restore` | - |
| (portable) | Linux leg | Core + acceptance | `pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/05-linux` (add `-Projects tests/SavegameBunker.Core.Tests -MinV2Results 0 -Filter "FullyQualifiedName~Restore"` for a quick portable check) | exists |

### Sampling Rate
- **Per task commit:** the quick Core filter plus, once the slice is live, `RestoreContract_V2|RobustnessContract_V2` with the gate.
- **Per wave merge:** `dotnet build SavegameBunker.sln -c Release`, whole Core.Tests, whole `_V2` acceptance with the gate, Linux leg; `lint-wiki` when wiki or tests change.
- **Phase gate:** the full chain green with V1 present, then the retirement commit, then build + Core + App + `_V2` + gate (no V1) + Linux leg + `lint-wiki`; `STATE.md` and ROADMAP progress table record `V2 progress`.

### Wave 0 Gaps
- [ ] `tests/SavegameBunker.Core.Tests/Restore/` (new folder): plan json, table totality, engine, swap/recovery fault, cancel, link swap, leftovers, probe.
- [ ] `FaultPlan.RunAfter` (D5) in `Faults/FaultInjectingFileOperations.cs` and its row in `FaultInjectionTests` (the reflection completeness test must still pass).
- [ ] `tests/SavegameBunker.Drill` project and its reference from Core.Tests (D17).
- [ ] The HResult probe class pushed first (D4).
- [ ] New `ErrorCode` members with `[ErrorParameters]` and App `Strings.resx` entries (`ResxCoverageTests` fails otherwise).

## Security Domain

`security_enforcement` is not set to false in `.planning/config.json`, so it applies `[VERIFIED: config.json read this session]`.

### Applicable ASVS Categories
| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | local desktop app |
| V3 Session Management | no | - |
| V4 Access Control | partly | per-user `%LOCALAPPDATA%` journal; recovery acts only on names derived from the journal's target and id |
| V5 Input Validation | yes | `ArchiveEntryPath.Validate` for every entry, strict journal reader, `ResolveInside` containment, declared-limit and bounded-extraction caps |
| V6 Cryptography | yes (integrity only) | SHA-256 from the BCL via `Hasher`; nothing hand-rolled |
| V12 Files and Resources | yes | zip-slip, zip bomb, symlink/junction following, device names and ADS in entry names |

### Known Threat Patterns for this stack
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Zip-slip (`..\`, drive-relative `C:x`, rooted names) | Tampering | Validator refuses; extractor re-checks containment (PhysicalFileOperations.cs:500-509); BHV-ROBUST-019 |
| Zip bomb with lying declared sizes | DoS | Declared-limit pass plus the new per-entry and total bound in the extractor (D11) |
| Junction/symlink inside the aside tree redirects a delete | Tampering | `DeleteTree` removes links as links (spike E6); IN-04 fix keeps that for real links only |
| Link at the save-folder path replaced by a real folder | Tampering / data loss | swap at resolved target, link never moved, re-resolve before move-aside (RST-04) |
| Tampered or stale journal makes recovery touch other folders | Tampering | recovery builds paths only from `target + marker + id`, requires equal names and same parent, acts only on those four names |
| Folder recreated by a game mid-swap | Tampering (benign) | row R7: touch nothing |
| Secrets in the journal | Information disclosure | journal holds paths and ids only; strip user paths from committed fixtures and docs (memory `gsd-executor-gotchas`) |

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| v1: safety backup first, ask after, delete the safety backup on decline | v2: ask first, then `EnsureBackup`; restore never deletes an archive | OD13, 2026-12-07 | Decline writes nothing; no ownership model for the safety copy |
| v1: `ExtractToDirectory`, unbounded, trusts the ZIP | own extractor with validator, manifest verification, hashed round trip | Phase 2 seam, Phase 5 engine | Closes zip-slip and CRC-not-checked gaps (.NET does not check CRC-32 on read) |
| v1: move the save folder (even a link) | swap at the resolved target | OD17, spike E2 | Link survives |
| v1: best-effort `Directory.Delete(recursive)` of the aside folder | trash rename then read-only-clearing, link-safe `DeleteTree` | spike E6 | `-old-` names stay truthful |
| Retry on sharing violation only | folder moves also retry 0x80070005 (bounded, 4 x 200 ms between 5 attempts) | spike E3/E3b | Passing antivirus locks no longer fail a restore at once |

**Deprecated/outdated:** SPEC section 4 text about `-pre-restore`, the safety backup "just taken" in the prompt, and "renamed straight back" (SPEC.md:406-435) must be rewritten in the exit plan; UI-SPEC card text per D6 (follow-up, not edited here).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | Treating `live + trash` as the same state as OD19's `live + old` for silent cleanup is acceptable to the owner | D6, table R6 | Owner may want a prompt for the trash row too (one more prompt after each crash in that window) |
| A2 | "Before the first mutation" in RST-06 means before the first restore mutation; `EnsureBackup`'s own writes legitimately precede the journal because the plan names the safety archive | D9 | If the owner means literally first, write-once breaks and the safety field must become mutable |
| A3 | A parent-ACL deny on the folder move raises `UnauthorizedAccessException`, not `IOException` | D4(c), D8 | If `IOException` with 0x80070005, a real permission error costs 0.8 s of retries (benign) |
| A4 | Adding an expected length to `ExtractionEntry` (a Phase 2 record) is acceptable | D11 | Seam tests that construct the record need edits |
| A5 | `Directory.Move` onto an existing empty directory behaves per the PITFALLS P-04 claim on Linux | D5 | Only affects what the portable probe test records; injection is non-empty so it is robust either way |
| A6 | A new `tests/SavegameBunker.Drill` project passes the existing architecture guards without new rows | D17 | A guard enumerating projects may need one expected-set row |
| A7 | Typical save sets verify in seconds; sets near 5 GiB take minutes | D1 | Recovery prompt waits longer; mitigated by progress and cancel |
| A8 | An empty archive must never replace a save folder | D12 | None for tests (both outcomes accepted); product choice |
| A9 | Leaving `release.yml` pointing at the deleted path until Phase 9 is acceptable | Retirement | A tag pushed from `dev/refactoring` before Phase 9 fails to release |
| A10 | windows-latest remains elevated so directory symlinks can be created | D4(d) | The symlink probe skips with `platform: symlink` instead of recording |

## Open Questions (RESOLVED)

Plan numbers in the resolutions below are those of the final eleven-plan split, not the draft table in
"Phase size and plan split".

1. **Owner confirmations bundled for one review:** A1 (trash row = OD19 state), A2 (journal after `EnsureBackup`), A9 (release workflow). All are reversible and none blocks writing the table.
   - Recommendation: record them in STATE.md "Owner assumptions (Phase 5)" like Phase 4's list.
   - RESOLVED: A1 and A2 are accepted as planner defaults by orchestrator resolutions 1 and 2 (05-01 table rows R6 and RT; journal order in 05-02 and 05-04). Plan 05-11 records both in its owner-assumption list (STATE.md "Owner assumptions (Phase 5)" and one DECISIONS.md row each) for the owner to confirm. A9 is obsolete: D-10 keeps `legacy/` and `release.yml` unchanged until Phase 9.
2. **Undo of a completed swap.** Not offered (R5/R6). If the owner wants it, it needs a reverse swap with its own states.
   - Recommendation: WISHLIST entry; the safety archive is reachable through the normal restore list and the prompt names it.
   - RESOLVED: no plan offers undo (05-01 table: R5 and R6 never offer `PutOldBack`, orchestrator resolution 10), and plan 05-11 records "no undo of a completed swap" as a scope statement. The WISHLIST entry was added on 2026-12-12 in `.planning/WISHLIST.md` Tier 3 ("Undo of a completed restore swap").
3. **Does restore's per-entry bound belong to Phase 5 or a Phase 4 follow-up?** It touches the Phase 2 seam contract.
   - Recommendation: Phase 5, plan 05-02, because RST-03 says "fails closed" and the bound is part of closing it.
   - RESOLVED: Phase 5, plan 05-03 (Task 2, `ExtractionEntry(EntryPath, LastWriteUtc?, Length)` and the bounded extraction); the final split moved the seam work from the draft's 05-02 to 05-03.
4. **Recording dependency on CI latency.** The plan chain waits for one `windows-latest` run before D8 is fixed.
   - Recommendation: push the probe in the first plan; plans 05-03 (table) and 05-04 (journal) do not depend on it.
   - RESOLVED: plan 05-01 Task 3 pushes the HResult probe and reads the `windows-latest` run, in the first plan of the phase. The retry classifier in plan 05-03 is keyed on those values; the recovery table is in 05-01 itself, and the journal (05-02) needs no recorded value.

## Phase size and plan split

12 requirements plus the retirement is large but coherent: one exit criterion (`_V2` zero pending) and one irreversible final commit. Recommendation: **keep one phase, plan ten sequential plans** (one per wave, as in Phase 4, each leading with a tracer task and keeping driver flips with the Core code they exercise), with the cross-AI review (`/gsd-review`, ROADMAP.md:342) run after the table plan and before the swap code. Natural cut if the owner wants a mid-phase checkpoint: after plan 05-06 (restore engine live, all 49 acceptance rows green, V2 progress about 355 of 357) and before recovery and the drill.

| Plan | Content | Requirements |
|------|---------|--------------|
| 05-01 | Tracer and contracts: `RestoreRequest`/`RestorePrompt` change (D7), new error codes + resx, `RestorePlan` + strict JSON + `JournalStore`, HResult probe test pushed and read from CI (D4), BHV-RESTORE-1xx wiki stubs | RST-06 (part), RST-12 (recording) |
| 05-02 | Seam: per-operation retry sets (D8), `DeleteTree` link fix (IN-04), bounded extraction (D11), `FaultPlan.RunAfter` (D5) | RST-12, RST-03 (part) |
| 05-03 | **Recovery state table document, then the pure `Decide` and its totality test** (D1-D3, D6); review checkpoint | RST-07, RST-09 |
| 05-04 | Inspector + verifier + prompt data; engine front half (resolve, layout, containment, ask, probe, `EnsureBackup` gate), V2Driver mapping for the refusal and decline rows | RST-01, RST-02, RST-05 |
| 05-05 | Extract, verify, swap, trash, journal lifecycle, progress steps, leftovers report; the happy-path and failure rows of RestoreContract_V2 | RST-03, RST-06, RST-10, RST-12 |
| 05-06 | Link-target swap, re-resolve, dangling/volume-root/ancestor fixtures, junction and symlink rows; cancel boundaries and `onSwapBegin` | RST-04, RST-13 |
| 05-07 | `RestoreRecovery` gather/assess/execute with the re-read refusal; recovery unit tests | RST-07, RST-09, RST-11 (part) |
| 05-08 | Call-index crash tests for restore and recovery; fresh-process drill project | RST-11 |
| 05-09 | Exit: allowance emptied, full chain, SPEC section 4 and DECISIONS rewrite, wiki (restore pages, `restore-ordering`, `folder-swap-on-windows` checklist), STATE/ROADMAP figures, UAT items (OneDrive-redirected folder) | all |
| 05-10 | Retirement commit (alone) | ROADMAP success criterion 5 |

## Sources

### Primary (HIGH confidence, read this session)
- `src/SavegameBunker.Core/Restore/IRestoreEngine.cs`, `IO/IFileOperations.cs`, `IO/PhysicalFileOperations.cs`, `IO/ArchiveContracts.cs`, `IO/ReparseRules.cs`, `Backup/EnsureBackupResult.cs`, `Backup/BackupEngine.cs`, `Backup/ArchiveVerifier.cs`, `Backup/ArchiveStore.cs`, `Backup/Manifest.cs`, `Backup/StoredArchive.cs`, `Backup/GameResolution.cs`, `Backup/SaveFolders.cs`, `Backup/SaveSetLimits.cs`, `Layout/LayoutChecker.cs`, `Paths/PortablePathCanonicalizer.cs`, `Outcomes/ErrorCode.cs`, `Progress/*`, `Operations/OperationContracts.cs`, `EngineServices.cs`
- `tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs`, `RobustnessContract.cs`, `Driver/IRestoreDriver.cs`, `V2/V2Driver*.cs`, `V2/Pending.cs`, `Layouts/LayoutGenerator.cs`
- `tests/SavegameBunker.Core.Tests/Faults/*`, `Architecture/CiWorkflowTests.cs`, `ProjectReferenceTests.cs`, `StrictnessTests.cs`, `Contracts/OutcomeFactoryTests.cs`, `TestEngine.cs`
- `.planning/ROADMAP.md`, `STATE.md`, `REQUIREMENTS.md` (RST rows), `MILESTONE-CONTEXT.md` (C1, C4, D1-D5, OD13-OD20), `phases/04-backup-and-status/04-10-SUMMARY.md`, `phases/06-design/06-UI-SPEC.md:281, :347-362`
- `.planning/spikes/01-restore-swap/README.md` and `spike-output.txt`; `docs/wiki/pitfalls/folder-swap-on-windows.md`; `docs/wiki/invariants/restore-ordering.md`; `.planning/research/PITFALLS.md` P-04, P-05, M-07, M-08
- `legacy/SavegameBunker/Services/RestoreService.cs` (the oracle), `.github/workflows/test.yml`, `release.yml`, `scripts/check-test-skips.ps1`, `scripts/test-vocabulary.psd1`, `scripts/skip-allowance.json`, `build/BannedSymbols.Mutations.txt`
- `git log` for commits f9d07f6 and e8b4625

### Secondary (MEDIUM confidence)
- PITFALLS.md claims about Linux `rename` over an empty directory and the `Directory.Move` cross-volume behaviour (project research, not re-measured here)

### Tertiary (LOW confidence)
- Items tagged `[ASSUMED]` in the Assumptions Log. No web search was needed: every question was answerable from the repository and the spike. Context7 requires authentication and was not used.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, no new dependency; BCL APIs already in use
- Architecture and recovery table: MEDIUM-HIGH, derived from the measured spike and the repository contracts; the table is a draft the plan restates and the review attacks
- Pitfalls: HIGH for items found in code and tests; MEDIUM for the parent-ACL exception type (unrecorded)

**Research date:** 2026-12-12
**Valid until:** 2026-12-26 (the repository moves; re-check `V2Driver.Restore.cs`, `skip-allowance.json` and `IRestoreEngine.cs` before planning if commits land)
