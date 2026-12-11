---
phase: 04-backup-and-status
plan: 03
subsystem: backup-status
tags: [walker, hasher, classifier, snapshot, reparse, free-space, bak-05, bak-08, bak-09, bak-12]

requires:
  - phase: 02-core-contracts
    provides: Snapshot, UnreadablePath, ArchiveEntryPath, WindowsPathComparer, ReparseRules, IFileOperations.OpenSharedReadAsync
  - phase: 04-backup-and-status
    provides: BackupNote and BackupNoteKind, the manifest rules that every path list obeys (plans 04-01 and 04-02)
provides:
  - SnapshotWalker and the public WalkResult (metadata-only walk; opens no file, follows no link)
  - UnreadableClassifier (exception to UnreadableReason, IsTransientLock)
  - Hasher (SHA-256 fill over OpenSharedReadAsync with cumulative progress, subset and early exit)
  - GameResolution (catalog plus game id to save folder, backup root, archive folder and layout games)
  - SaveFolders (public facade: WalkAsync, ComputeSaveDataSizeAsync) as EngineServices.SaveFolders
  - FreeSpace.TryGet (display-only free space, null for anything unknown)
  - ComputeSaveDataSizeAsync and TryGetAvailableFreeSpace run on the V2 driver
affects: [04-04 store, 04-05 writer and verifier, 04-06 BackupEngine, 04-07 reuse, 04-08 StatusEngine, 04-09 scan, phase-05 restore, phase-07 size and free-space display]

actuals:
  tokens: 16700
  tasks: 3
  commits: 6
plan_head_before: c73c346444c8f6b2cec832ac7bf34061fa6b4203
plan_head_after: ecfe51019c1d3bbeca7bea7c295a2f390a772eae

tech-stack:
  added: []
  patterns:
    - "A directory listing through FileSystemEnumerable yields attributes, length and write time in one pass; FileSystemInfo.Attributes and LastWriteTimeUtc are on the ban list"
    - "A listing that fails, even midway, records its folder as unreadable and discards the partial list"
    - "Platform-dependent rows skip with an Assert.Skip reason that starts with platform:"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/SnapshotWalker.cs
    - src/SavegameBunker.Core/Backup/UnreadableClassifier.cs
    - src/SavegameBunker.Core/Backup/Hasher.cs
    - src/SavegameBunker.Core/Backup/GameResolution.cs
    - src/SavegameBunker.Core/Backup/SaveFolders.cs
    - src/SavegameBunker.Core/Backup/FreeSpace.cs
    - tests/SavegameBunker.Core.Tests/Backup/SnapshotWalkerTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/UnreadableClassifierTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/HasherTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
    - docs/wiki/behaviors/backup-engine.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "A walked file whose real name ArchiveEntryPath refuses (or a second name equal under WindowsPathComparer) is recorded in Snapshot.Unreadable under its raw name with reason Other; it is never listed as a file and never throws"
  - "The walk does not put that raw name anywhere near a manifest: 04-05's writer must map it before it writes the skipped list (hand-off below)"
  - "Files and folders share one seen-set, so a folder and a file that collide by case are reported, never both listed"
  - "A name must already be in the canonical ZipName spelling to be archivable, so a name with a backslash is refused, not rewritten"
  - "CloudUnavailable is only 0x8007016A (assumption A3); every other unrecognised failure is Other, which is still partial and never empty"
  - "Walk output is sorted with an ordinal comparison, so a walk is deterministic whatever order the file system lists in"

requirements-completed: []

duration: about 45 min of work (clock 04:05 to 08:00 UTC includes a usage-limit pause)
completed: 2026-12-11
status: complete
---

# Phase 4 Plan 03: Walker, hasher and exception classifier Summary

**A metadata-only save-folder walk that keeps access denied apart from empty, an exception classifier that tells locked from denied from offline cloud, a SHA-256 hasher that never retries a live file, and the size and free-space members live on V2.**

## Performance

- **Duration:** about 45 min of work; the wall clock (04:05 to 08:00 UTC) includes a usage-limit pause
- **Tasks:** 3 (1 tracer, 2 TDD)
- **Files:** 9 created, 5 modified

## Accomplishments

- Tracer: `GameResolution`, `SnapshotWalker` and `SaveFolders` size a save folder end to end on V2 (BHV-BACKUP-106 to 108 pass, 109 skips on symlink privilege).
- The walk lists path, length and UTC write time from the directory listing and opens no file. A file held with `FileShare.None` is listed with its true length (BHV-BACKUP-224), so a status sweep neither fails on a running game nor downloads a OneDrive placeholder.
- A root or subfolder the account cannot list is `Unreadable` (`.` for the root), never Missing and never empty; a folder whose files all sit in a denied subfolder is not provably empty (BHV-BACKUP-222, 223).
- Only the top-level `.savegamebunker` entry (any case) is left out, with one `LeftOutFolder` note; `sub/.savegamebunker/x.dat` and `.savegamebunkerx/y.dat` are save data (BHV-BACKUP-225, 226).
- `UnreadableClassifier` maps UnauthorizedAccessException to AccessDenied, 0x80070020 and 0x80070021 to SharingViolation, 0x8007016A to CloudUnavailable, everything else to Other.
- `Hasher.FillAsync` reads through `OpenSharedReadAsync`, fills lowercase hex SHA-256, reports cumulative bytes, stops at the first hash that differs without reading the rest, and opens a failing file once.
- `FreeSpace.TryGet` answers null for empty, whitespace, relative, UNC and unmounted input, asks the volume root so a missing folder works, and creates nothing (BHV-BACKUP-115 to 120 pass on V2).

## Task Commits

1. **Task 1: Tracer, size end to end on V2** - `3d6455b` (feat)
2. **Task 2: Walker edge rules and classifier** - RED `4a85d7c` (test), GREEN `8c94681` (feat)
3. **Task 3: Hasher, free space, wiki** - RED `2e6d9b6` (test), GREEN `44a3aca` (feat), wiki `ecfe510` (docs)

**Plan metadata:** the docs commit that carries this SUMMARY, STATE.md and ROADMAP.md.

## Gate results

- Core.Tests: 704 passed, 14 skipped, 0 failed (672 passed at 04-02). App.Tests: 130 passed, 8 skipped. V1 suite: 348 passed, 25 skipped. All on Windows.
- Linux leg (SDK container), Core.Tests Backup namespace: 120 passed, 5 skipped, 0 failed. The walker and classifier subset alone: 16 passed, 5 skipped.
- Acceptance suite: 253 passed, 162 skipped, 0 failed. **V2 progress: 198 of 357 `_V2` results pass** (189 at 04-02, so +9: BHV-BACKUP-106, 107, 108, 115 to 120). The skip allowance is unchanged.
- `lint-wiki`: 0 errors, 0 warnings. `dotnet build -c Release`: 0 warnings, 0 errors.

## BHV IDs used

BHV-BACKUP-220 to 237 on `docs/wiki/behaviors/backup-engine.md`: 220 walk metadata, 221 classifier, 222 unreadable root, 223 unreadable subfolder, 224 no file opened, 225 reserved entry, 226 adjacency, 227 links, 228 case collision, 229 refused names, 230 cancellation, 231 hash fill, 232 subset, 233 early exit, 234 open failure once, 235 progress, 236 cancel leaves no stream, 237 free space. 238 to 319 stay free for 04-04 onward.

## Rows that skipped, by leg

- **Windows:** the symlink row (no symlink privilege on this host), the case-collision row (NTFS folds case) and both refused-name rows (Win32 rewrites `trailing.` and refuses `a:b`). The deny-ACL, held-file and junction rows ran and passed.
- **Linux:** the deny-ACL rows (three), the held-file row and the junction row. The symlink, case-collision and refused-name rows ran and passed. Every skip reason starts with `platform:` and the skip gate accepted both legs.
- **Acceptance:** BHV-BACKUP-109 skips on the symlink capability before it reaches the driver.

## Assumption A3 (cloud files)

Only 0x8007016A is classified CloudUnavailable. The comment on the constant cites A3 and the community source in RESEARCH F13. Until a machine with an offline OneDrive shows the HResults of other ERROR_CLOUD_FILE values, those are Other: still partial, never empty. The manual check is in 04-VALIDATION.md and has not run.

## Hand-off for 04-05 (decision on the carry-over from 04-02)

`ManifestJson.Parse` refuses any path `ArchiveEntryPath` refuses, in every path list including `skipped`, and also refuses `.`. The walker therefore:

- never lists a file or folder whose name is refused or duplicates an earlier one under `WindowsPathComparer`; it records it in `Snapshot.Unreadable` with reason Other, under its raw relative name, because the user needs to see which file it is;
- does not write any manifest; the raw name only becomes dangerous if the writer copies `Snapshot.Unreadable` into `skipped` unchanged.

**04-05 must map an unreadable path to a valid manifest path before writing it, and must refuse a partial archive it cannot describe.** Two cases need a rule there: a refused name (map it to its nearest valid ancestor folder, or hold it back as a failure) and the root path `.`, which the parser refuses. The root case cannot reach a written archive today, because an unreadable root leaves no files and a backup of nothing readable is a failure, but the writer should not rely on that. On Windows a refused name can barely exist (Win32 rewrites trailing dots and spaces and forbids the reserved characters), so the case is mostly a Linux-leg and `\\?\` concern; it is still data loss if mishandled, so it is recorded here rather than assumed away.

## Decisions Made

See the frontmatter. Besides the hand-off above: the walk treats a directory whose listing fails midway as wholly unreadable, because a partial listing could hide the very file that makes a folder non-empty; a folder holding only skipped links counts as an empty directory, as the plan's rule reads (no file, no subfolder, no unreadable entry).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] The walk uses FileSystemEnumerable, not DirectoryInfo.EnumerateFileSystemInfos**
- **Found during:** Task 1
- **Issue:** the plan's walk read `FileSystemInfo.Attributes` and `LastWriteTimeUtc`, which the ban list forbids in Core (RS0030); only `PhysicalFileOperations` is exempt, and the tooling freeze forbids a new exemption.
- **Fix:** `System.IO.Enumeration.FileSystemEnumerable<T>` hands over attributes, length and write time straight from the directory read, which is also one pass instead of one extra call per file. The enumeration options are the ones the plan names (no attribute skipped, inaccessible not ignored).
- **Files modified:** `src/SavegameBunker.Core/Backup/SnapshotWalker.cs`
- **Commit:** 3d6455b

**2. [Rule 1 - Bug] The plan names `BackupNoteKind.ReservedFolderSkipped`; 04-02 renamed it**
- **Found during:** Task 2
- **Issue:** CA1700 refused the word Reserved in 04-02, so the member is `LeftOutFolder`.
- **Fix:** the walker and its tests use `LeftOutFolder`; the note carries the constant path `.savegamebunker` whatever case the folder had.
- **Commit:** 8c94681

**3. [Rule 3 - Blocking] The driver helper is `OpenCatalogAsync`, not `LoadAsync`**
- **Found during:** Task 1
- **Issue:** `V2Driver.Catalog.cs` already has a public `LoadAsync(string)` with a different return type, so a private helper of that name would not compile.
- **Fix:** `OpenCatalogAsync` returns the `CatalogLoad`; the driver returns 0 for a fatal catalog or an unknown game, as v1 does, because `GameResolution` throws for an id absent from the catalog.
- **Commit:** 3d6455b

**4. [Rule 3 - Blocking] CA1822 on `SaveFolders.WalkAsync`**
- **Found during:** Task 1
- **Issue:** the member needs no instance data, but every other service is reached through its instance on `EngineServices`, and a static member cannot be called through the property that shares the type's name.
- **Fix:** a `SuppressMessage` with a justification, as `CatalogSession` and `OperationQueue` already do.
- **Commit:** 3d6455b

**5. [Rule 2 - Missing critical] Archivable means canonical, not only valid**
- **Found during:** Task 2
- **Issue:** `ArchiveEntryPath.Validate` accepts a backslash as a separator, but the manifest parser requires the forward-slash spelling, so a Linux file named `a\b` would pass validation and then make the manifest unparsable.
- **Fix:** the walker requires `ZipName == relative path`; such a name is recorded unreadable like any other refused name.
- **Commit:** 8c94681

**Total deviations:** 5 (3 blocking, 1 bug, 1 missing critical). **Impact:** none on scope; the only visible change is the name of the driver helper and the walk API used.

### Plan interpretation

- Free space is called directly by the driver (`FreeSpace.TryGet`), so `SaveFolders` has no free-space member: the plan allowed either, and "keep one route" applies.
- `HasherTests.cs` also holds `FreeSpaceTests`, because the plan lists no separate free-space test file.
- The walk sorts files, empty directories and unreadable paths ordinally; the plan did not ask for it, but it makes tests and later manifests independent of the file system's listing order.

## TDD Gate Compliance

- Task 1 was a tracer (`feat(04-03)` 3d6455b), verified by its automated gate (build, CompositionTests and ConventionTests 7 of 7, `BackupLayoutContract_V2` 3 passed and 29 skipped, skip gate clean) immediately before the commit, and again at the tracer gate. Mode is `end-of-phase` with an automated-only verify, so no checkpoint was raised.
- Task 2: RED `4a85d7c`, GREEN `8c94681`. RED run: 9 of 21 rows failed on their planned assertion or, for the three deny-ACL rows, on the `UnauthorizedAccessException` the tracer walker let escape instead of returning `Unreadable` (the planned behaviour absent); the two reserved-folder rows failed on `Assert.Single` (two files listed instead of one); the four classifier rows failed on the stub's constant Other. Rows already green in RED were expected: missing root, empty tree, file metadata, held file, adjacency, junction, cancellation. The "trailing." row first failed in RED because Windows rewrites the name; the test was corrected to skip when the listed name differs, before the RED commit. `RED` is not a build or discovery fault in any row.
- Task 3: RED `2e6d9b6`, GREEN `44a3aca`. The RED commit carries compile scaffolding (a Hasher returning an empty result and a FreeSpace returning null). RED run: 8 of 15 failed, one per hasher row and the positive free-space row, each on its assertion (`Assert.IsType<Snapshot>` on a null Filled, the open count, the progress count). The null-input free-space rows passed against the scaffold, which is expected.
- RED evidence: `gsd_run check tdd-red-evidence` supports no .NET report format (TRX), so no classifier record was produced; the semantic assessment above was made by hand from the test logs.
- `workflow.tdd_mode` is not enabled in `.planning/config.json`.

## Issues Encountered

None blocking. The attention points are the 04-05 hand-off and assumption A3 above. An accidental `rm -f /dev/null` was blocked by the OS and changed nothing.

## Known Stubs

None.

## Threat Flags

None beyond the plan's register. T-04-06 (links) is covered by BHV-BACKUP-227, T-04-07 (hostile names) by BHV-BACKUP-229 and 228, T-04-08 (access denied read as empty) by BHV-BACKUP-222 and 223, T-04-09 (locked tree) by BHV-BACKUP-234. T-04-SC: no package added.

## Next Phase Readiness

Ready for 04-04. Shared requirements BAK-05, BAK-08, BAK-09 and BAK-12 are declared by later plans of this phase too, so they stay Pending until the last declaring plan has its SUMMARY.

## Self-Check: PASSED

- Files found: SnapshotWalker.cs, UnreadableClassifier.cs, Hasher.cs, GameResolution.cs, SaveFolders.cs, FreeSpace.cs, SnapshotWalkerTests.cs, UnreadableClassifierTests.cs, HasherTests.cs.
- Commits found: 3d6455b, 4a85d7c, 8c94681, 2e6d9b6, 44a3aca, ecfe510.
