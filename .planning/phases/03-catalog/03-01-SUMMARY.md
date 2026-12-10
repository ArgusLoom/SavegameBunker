---
phase: 03-catalog
plan: 01
subsystem: catalog
tags: [catalog, layout, canonicalizer, system-text-json, wpf, v2-driver]

requires:
  - phase: 02-contracts
    provides: "EngineServices.Create, IFileOperations, IPathCanonicalizer (Windows and portable), WindowsPathComparer, PathResolver, GameId, OperationError/Result, V2Driver skeleton"
provides:
  - "Core Catalog folder: CatalogData, CatalogFile, CatalogLoad, CatalogService, CatalogSession, CatalogSaveResult"
  - "Core Layout folder: LayoutChecker, LayoutVerdict union, BoundedCanonicalizer"
  - "EngineServices.Catalog and EngineServices.Layout (Create keeps 5 parameters)"
  - "10 ErrorCode members with Error_ texts, plus the CatalogDamagedLine resx key"
  - "Loopback admin-share mapping in WindowsPathCanonicalizer"
  - "V2Driver Catalog slice with zero pending; Catalog removed from skip-allowance.json"
  - "Spike 02 and wiki pitfall final-paths-on-windows (Task 1)"
affects: [03-02, phase-04-backup, phase-05-restore, phase-07-app]

actuals:
  tokens: 35000
  tasks: 4
  commits: 4
plan_head_before: 5e62c40780c66ba42118cb6152f92e7051b98cad
plan_head_after: 96328e35f6b3464c9e4121ed6de6ca847ace3b0f

tech-stack:
  added: []
  patterns:
    - "Session-as-stamp: the CatalogSession that loaded the file is the opaque LoadStamp token, and its byte baseline drives D-01"
    - "Write through a unique temp beside the target, then ReplaceFileAsync or PublishNewAsync, each step its own IFileOperations call"
    - "Tri-state verdict union (private protected base, internal case constructors, abstract Match) like EnsureBackupResult"
    - "Bounded canonicalization: Task.Run plus WaitAsync(limit, TimeProvider, ct) with a per-volume slow mark"

key-files:
  created:
    - src/SavegameBunker.Core/Catalog/CatalogData.cs
    - src/SavegameBunker.Core/Catalog/CatalogFile.cs
    - src/SavegameBunker.Core/Catalog/CatalogLoad.cs
    - src/SavegameBunker.Core/Catalog/CatalogService.cs
    - src/SavegameBunker.Core/Catalog/CatalogSession.cs
    - src/SavegameBunker.Core/Catalog/CatalogSaveResult.cs
    - src/SavegameBunker.Core/Layout/LayoutChecker.cs
    - src/SavegameBunker.Core/Layout/LayoutVerdict.cs
    - src/SavegameBunker.Core/Layout/BoundedCanonicalizer.cs
    - .planning/spikes/02-catalog-paths-and-mutex/README.md
    - docs/wiki/pitfalls/final-paths-on-windows.md
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Paths.cs
    - scripts/skip-allowance.json
    - docs/wiki/behaviors/catalog-save.md
    - docs/wiki/index.md
    - docs/wiki/log.md
    - .planning/STATE.md

key-decisions:
  - "LayoutChecker.ResolveTimeLimit stays 3 s: spike 02 measured healthy resolves at 15 ms or less and a dead share at 21 s"
  - "The Acceptance project does not reference App; Windows-only spellings are proven in App.Tests through AppComposition.CreateEngine().Layout"
  - "A save may proceed on an Unknown verdict (a save is not an action); an Overlap on a new or changed game refuses the save"
  - "D-06 blocks on per-entry problems only; an unresolvable backupRoot is reported but does not block a save"
  - "V2Driver maps a null stamp to one cached session per path opened at the first null-stamp save and repeats a CatalogChangedExternally refusal once after the D-02 reload"
  - "CatalogChangedExternally text ends at 'new contents.'; Phase 7 composes the 'Please add X again' sentence from CatalogSaveResult.Edit"
  - "The loopback admin-share mapping stays as a fail-closed rule although spike 02 could not observe it (no admin shares on the dev host)"

patterns-established:
  - "Catalog writes go only through CatalogSession.SaveAsync; v1's static SaveGate is replaced by a per-instance SemaphoreSlim"
  - "Core composes no sentence fragments: CatalogProblem carries Subject, Position and Line; the driver or App words them"

requirements-completed: [CAT-01, CAT-02, CAT-03, CAT-04, CAT-05]

coverage:
  - id: D1
    description: "Catalog load, seed, malformed and unreadable reporting on V2 (CAT-01, CAT-02 load half, D-07)"
    requirement: "CAT-01"
    verification:
      - kind: integration
        ref: "dotnet test tests/SavegameBunker.Acceptance -c Release --filter FullyQualifiedName~CatalogContract_V2|FullyQualifiedName~RobustnessContract_V2 (41 + 17 Catalog-slice results passed, Windows and Linux leg)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Writer rules D-01..D-07 and CAT-05: byte compare and reload, damaged-entry block, read-only refusal, per-session .bak through temp and rename"
    requirement: "CAT-05"
    verification:
      - kind: integration
        ref: "CatalogContract_V2 BHV-CATALOG-014 to 029 and RobustnessContract_V2 BHV-ROBUST-005 (Windows and Linux leg)"
        status: pass
    human_judgment: true
    rationale: "The acceptance suite covers the save contract, but the D-03/D-04/D-06 specifics (.bak bytes, safety-copy failure, damaged lines) only got a scratch smoke run here; their discriminating tests land in 03-02"
  - id: D3
    description: "Tri-state overlap rule on resolved paths at load, at save and through RequireDisjointAsync, behind BoundedCanonicalizer (CAT-03, CAT-04)"
    requirement: "CAT-03"
    verification:
      - kind: integration
        ref: "Catalog slice still green after Task 4; guard tests OutcomeShape, Composition, PInvokeInventory, PathCanonicalizerContract, AppComposition green"
        status: pass
    human_judgment: true
    rationale: "No test yet asserts an Overlap or Unknown verdict, the time limit or the slow-volume mark; those tests (BHV-LAYOUT-*) are 03-02 Task 7"
  - id: D4
    description: "Loopback admin-share mapping in WindowsPathCanonicalizer"
    requirement: "CAT-03"
    verification: []
    human_judgment: true
    rationale: "The dev host has no admin shares, so the mapping is unexercised; 03-02 adds an App test that skips with platform: windows-paths smb-loopback unavailable and runs on windows-latest"

duration: 19min (Tasks 2-4, this executor); Task 1 by the previous executor
completed: 2026-12-10
status: complete
---

# Phase 3 Plan 01: Catalog Load, Writer Rules and Overlap Check Summary

**v2 catalog load, seed and save with byte-compare refusal, per-session `.bak` through temp and rename, damaged-entry block, and a tri-state overlap check on resolved paths behind a 3 s bounded canonicalizer; the Catalog slice passes on V2 with zero pending.**

## Performance

- **Duration:** about 19 min for Tasks 2 to 4 (21:59Z to 22:18Z); Task 1 was committed by the previous executor at 21:42Z, its start time is not recorded
- **Tasks:** 4 of 4
- **Files:** 28 changed, 2436 insertions, 39 deletions (base `5e62c40`)

## Accomplishments

- Spike 02 (Task 1, previous executor): the shipped `WindowsPathCanonicalizer` resolves junction, `subst`, volume GUID, trailing separator, `..` and missing-leaf spellings; a dead share blocked 21 s; the mutex works across two processes of one user.
- Catalog load end to end on V2 (Task 2): v1 format ported, 4 MiB limit, BOM strip, entry start lines, seed without creating folders, `CatalogFolderUnavailable` for a missing or unreachable folder.
- Writer rules D-01 to D-07 and CAT-05 (Task 3): the whole Catalog slice passes on Windows and on the Linux leg.
- Overlap rule (Task 4): `LayoutChecker` with Disjoint, Overlap and Unknown, a load that reports and never fails, a save that refuses an overlap on new or changed games, and `RequireDisjointAsync` for Phases 4 and 5.
- V2 progress: **151 of 357** `_V2` results pass (baseline 93). That already equals the 03-02 exit gate figure.

## Task Commits

1. **Task 1: Step 0 spike** - `11a8607` (docs, previous executor)
2. **Task 2: Tracer, catalog load end to end** - `f54aa8d` (feat)
3. **Task 3: Writer rules D-01..D-07 and driver save** - `a8310f6` (feat)
4. **Task 4: Overlap rule and loopback mapping** - `96328e3` (feat)

## Produced Types and Members (for 03-02)

Namespace `SavegameBunker.Core.Catalog`:
- `CatalogData(string? BackupRootTemplate, IReadOnlyList<CatalogGame> Games)`, `CatalogGame(string Id, string DisplayName, string SaveDirTemplate)`
- `enum CatalogProblemKind { DuplicateId, UnsafeId, MissingId, MissingDisplayName, MissingSaveDir, UnresolvableBackupRoot, NullEntry }`
- `CatalogProblem(CatalogProblemKind Kind, string? Subject, int Position, int? Line)`. Subject is null for a null entry and for an entry with no display name; Position is 0 and Line null for `backupRoot`.
- `enum CatalogEditKind { AddGame, AddGames, ChangeSaveFolder, RemoveGame, ChangeBackupFolder }`, `CatalogEdit(CatalogEditKind Kind, string? GameName, int Count)`
- `CatalogLoad`: `Path` (as given), `Seeded`, `Fatal` (`OperationError?`), `Data`, `Problems`, `Layout` (`IReadOnlyList<GameLayout>`, empty on a fatal load)
- `CatalogService` (internal ctor): `const DefaultFileName = "games.json"`, `DefaultCatalogPath`, `ResolveCatalogPath(IReadOnlyList<string>)`, `Result<string> ResolveBackupRoot(string? template, string catalogPath)`, `Task<CatalogSession> OpenAsync(string path, CancellationToken)`. Internal: `CatalogDirectory(string)`, `TempPathFor(string)` (`.{name}.{guid:N}.tmp` beside the target), `Canonicalizer` (`BoundedCanonicalizer`), `Layout`.
- `CatalogSession`: `Path`, internal `ResolvedPath`, `Current`, `Task<CatalogLoad> ReloadAsync(CancellationToken)`, `Task<CatalogSaveResult> SaveAsync(CatalogData, CatalogEdit?, CancellationToken)`. The safety copy is `<resolved path>.bak`.
- `CatalogSaveResult` (internal ctor): `IsSaved`, `Error`, `Edit`, `DamagedLines`
- Internal `CatalogFile`: `MaxCatalogBytes = 4 MiB`, `Parse`, `Serialize`, `SeedTemplate`, `SeedTemplateBytes()`; internal `CatalogParse`.

Namespace `SavegameBunker.Core.Layout`:
- `LayoutChecker` (internal ctor): `public static readonly TimeSpan ResolveTimeLimit = 3 s`, `Task<IReadOnlyList<GameLayout>> CheckAsync(string? backupRoot, IReadOnlyList<LayoutGame>, CancellationToken)`, `Task<Result<string>> RequireDisjointAsync(string backupRoot, IReadOnlyList<LayoutGame>, GameId, CancellationToken)` (throws `ArgumentException` when the game is not in the list), internal `CheckSomeAsync(root, games, toCheck, ct)`.
- `LayoutVerdict` with cases `LayoutDisjoint`, `LayoutOverlap(Relation, SaveFolder, BackupFolder)`, `LayoutUnknown(Path)` and `Match<T>(disjoint, overlap, unknown)`; `enum OverlapRelation { SaveFolderContainsBackup, SaveFolderInsideBackup }`; `LayoutGame(GameId Id, string? SaveFolder)`; `GameLayout(GameId Id, LayoutVerdict Verdict)`.
- Internal `BoundedCanonicalizer(IPathCanonicalizer, TimeProvider, TimeSpan)`: `CanonicalizeAsync(path, ct)` and `ResolveAsync(path, ct)` returning `(string? Path, bool TimedOut)`. A slow-volume short-circuit reports `TimedOut = true`.

`EngineServices`: public `Catalog` and `Layout`; one `BoundedCanonicalizer` is shared by both. `Create` still has 5 parameters.

`ErrorCode` additions: `CatalogMalformed`, `CatalogUnreadable`, `CatalogFolderUnavailable`, `CatalogWriteFailed` (all `path`); `CatalogChangedExternally` (`path`); `CatalogHasDamagedEntries` (`path`, `lines`); `CatalogSafetyCopyFailed` (`path`, `safetyCopy`); `LayoutSaveFolderContainsBackup`, `LayoutSaveFolderInsideBackup` (`backupFolder`); `LayoutUnknown` (`path`). Resx key `CatalogDamagedLine` = "line {0}".

`WindowsPathCanonicalizer`: internal static `LoopbackAdminShareToLocal(string)`; loopback servers are localhost, 127.0.0.1, ::1, [::1] and `Environment.MachineName`.

## Discretion Decisions (from the plan objective)

- The Acceptance suite does not reference App. `V2Driver` keeps `PortablePathCanonicalizer` (closed in STATE.md by Task 1).
- The nearest-existing-ancestor walk stays inside the `IPathCanonicalizer` implementations; Phase 3 moved no code for it.
- A save proceeds on Unknown; an Overlap on a new id, a changed save folder, or any game when the backup root changed, refuses the save before the `.bak`.
- D-06 blocks on per-entry problems only, not on `UnresolvableBackupRoot`.
- The `open-catalog.txt` marker belongs to 03-02 Task 5 and is not built here.
- The null-stamp driver mapping is in place: one session per full path, a reload first when that session is fatal, and one repeat after `CatalogChangedExternally`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Folder or missing parent at the catalog path would have been seeded**
- **Found during:** Task 2
- **Issue:** The plan maps a `FileNotFoundException` to "absent, seed it". `new FileInfo(path).Length` also throws `FileNotFoundException` when a folder is at the path or the parent folder is missing. That would turn BHV-ROBUST-005 into a seed attempt and CAT-02 into `CatalogWriteFailed`.
- **Fix:** `Directory.Exists(resolved)` gives `CatalogUnreadable` first. `File.Exists(resolved)` plus `Directory.Exists(folder)` now decide between seed and `CatalogFolderUnavailable` before the size check and the read. The read itself still maps `DirectoryNotFoundException` and the network HResults (53, 67, 1231) to `CatalogFolderUnavailable`.
- **Files:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs`
- **Commit:** `f54aa8d`

**2. [Rule 3 - Blocking] Path-code mapping shared with the catalog driver**
- **Found during:** Task 2
- **Issue:** `ResolveBackupRoot` must reuse the Path-code mapping, which was inline in `V2Driver.Resolve`.
- **Fix:** Extracted it as the private `ToPathFailureKind(ErrorCode)` in `V2Driver.Paths.cs`, which is not in the plan's file list. Behaviour is unchanged.
- **Commit:** `f54aa8d`

### Implementation choices worth knowing (not deviations from intent)

- In the D-01 comparison, a `DirectoryNotFoundException` counts as "absent, changed". The reload then reports `CatalogFolderUnavailable`.
- Each successful save rebuilds `Current` through the same path as a load, so it runs a full layout check over all games after the write. That costs one extra round of canonicalizations per save.
- `LayoutUnknown.Path` is the game id when the save folder template itself does not expand, because no path exists to name.
- The layout check skips games with an invalid id: they have no archive folder, and the load drops them anyway.
- Line numbers are counted on the BOM-stripped bytes; a BOM does not add a line.
- The Linux leg passed BHV-CATALOG-028 and 036 without a `Capabilities.FileLock` skip, so none was added.

**Total deviations:** 2 auto-fixed (1 bug, 1 blocking). **Impact:** both only make the plan's own outcomes hold; no scope change.

## Issues Encountered

None blocking. A scratch smoke run (outside the repo, `dotnet run` file-based app, deleted afterwards) confirmed several behaviours: the load-time overlap verdicts, `RequireDisjointAsync` Ok and Overlap, the `.bak` on the first save, the overlap refusal carrying its `CatalogEdit`, D-01 refuse and reload, the D-06 refusal with line 5, no leftover `.tmp`, `CatalogFolderUnavailable` with no folder created, BOM accepted, 5 MiB rejected as malformed, and read-only refused. The smoke host needed `PublishAot=false`, because file-based apps disable reflection-based JSON. That does not affect the shipped app, where trimming and AOT are off.

## Owner Sign-off Items

- The loopback admin-share mapping (Consequence b of spike 02) is unverified on the dev host. Its proof is the 03-02 App test on windows-latest.

## Verification

- `dotnet build SavegameBunker.sln -warnaserror`: succeeded.
- `dotnet test SavegameBunker.sln`: Acceptance 206 passed / 209 skipped, App.Tests 122 / 6, Acceptance.V1 348 / 25, Core.Tests 530 / 9; 0 failed.
- Catalog slice: CatalogContract_V2 41 of 41 and the 17 Catalog-slice RobustnessContract_V2 results pass on Windows, and the same filter passes on the Linux leg (70 passed, 26 skipped, 0 failed). The skip gate reports no violation.
- `_V2` gate: "V2 progress: 151 of 357 _V2 result(s) pass."
- The Acceptance csproj has no App project reference (count 0). PInvokeInventoryTests is green, so no new P/Invoke. No new file under `scripts/` or `build/`.

## Next Phase Readiness

Ready for 03-02: the single-instance guard, the Core and App tests with BHV entries (including the D-03/D-04/D-06 specifics and the BHV-LAYOUT tests for verdicts, the time limit and the slow-volume mark), the SPEC and DECISIONS notes, and the exit gate.

## Self-Check: PASSED

- FOUND: all 9 created Core files, the spike README and the wiki pitfall page
- FOUND: commits 11a8607, f54aa8d, a8310f6, 96328e3 on HEAD
- Key links present: `Catalog.OpenAsync` in V2Driver.Catalog.cs, `ReplaceFileAsync` and `CheckSomeAsync` in CatalogSession.cs, `WaitAsync` in BoundedCanonicalizer.cs, `Catalog = ` in EngineServices.cs
