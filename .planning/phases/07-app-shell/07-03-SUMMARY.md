---
phase: 07-app-shell
plan: 03
subsystem: core
tags: [relocation, backup-root, progress, operation-queue, durability, root-comparison]

requires:
  - phase: 07-app-shell
    provides: 07-02 BackupRootPresence and ArchiveStore.ProbeRoot
  - phase: 04-backup-and-status
    provides: ArchiveRelocator, ArchiveStore, ProgressThrottle
provides:
  - IFileOperations.CopyNewAsync(source, target, IProgress<long>?, ct), flushed to disk before the handle closes (R2-IN-02)
  - OperationProgress.ItemsDone and ItemsTotal; relocation reports archives done of total and bytes inside one archive (G15, PA-18)
  - OperationKind.Relocation
  - ArchiveRelocator.CompareRootsAsync and RootComparison (G17)
  - one resolved-path rule for a pair of roots, shared by the offer and the copy
  - OperationContext.AwaitConfirmationAsync with a nullable game (R-01)
  - BHV-BACKUP-348 to 354, BHV-RESTORE-153, BHV-BACKUP-332 restated
affects: [07-10 recovery run (question without a game), 07-11 backup-folder offer and copying dialog]

actuals:
  tokens: 19500
  tasks: 3
  commits: 3

tech-stack:
  added: []
  patterns:
    - "A relocation Tally sits behind a ProgressThrottle: in-archive byte reports are throttled, the end of each archive (ReportPhaseEnd) and the final report always arrive"
    - "The in-archive part of the byte count is clamped to the archive's listed size and high-water marked, so the sum never falls across a second pass or a short listing"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/RootComparison.cs
    - tests/SavegameBunker.Core.Tests/Backup/RootComparisonTests.cs
  modified:
    - src/SavegameBunker.Core/IO/IFileOperations.cs
    - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
    - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
    - src/SavegameBunker.Core/Operations/OperationContracts.cs
    - src/SavegameBunker.Core/Progress/OperationProgress.cs
    - src/SavegameBunker.Core/EngineServices.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
    - tests/SavegameBunker.Core.Tests/IO/FileOperationsSeamTests.cs
    - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveOpenerTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveRelocatorTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/BackupEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/HasherTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs
    - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
    - docs/wiki/behaviors/archive-relocation.md
    - docs/wiki/behaviors/restore-recovery.md
    - docs/wiki/log.md

key-decisions:
  - "The resolved-path check of a pair of roots runs only when the old root exists: a folder that is not there holds nothing to copy, and BHV-BACKUP-333 (BackupRootUnavailable) and the offline answers of BHV-BACKUP-353 keep their own results"
  - "A same-named archive is present by game folder and file name with OrdinalIgnoreCase, the store's own rule; a new game folder that cannot be listed shows nothing present (the copy then names the problem per archive)"
  - "Relocation reports start with a report at zero, so the dialog can say 0 of N at once; the end of every archive is reported unconditionally and only the reports inside a copy are throttled (100 ms, 16 steps, as the backup engine does)"

patterns-established:
  - "A comparison that must agree with a mutation shares one private rule with it (CheckRootsAsync), never two copies"

requirements-completed: []

duration: about 75min (estimated; the start time was not captured)
completed: 2026-12-17
plan_head_before: 046d49adb89ef52030c494136345adbe6003cfa4
plan_head_after: af9889329b95120f5810b723fe4c3d05ddd5dc13
commits: 3
status: complete
---

# Phase 7 Plan 03: Core side of the backup-folder change Summary

**A copied archive is flushed to disk before it is verified and published, relocation progress says "n of N archives" with bytes moving inside one archive, `CompareRootsAsync` says what the new folder lacks on resolved paths, and a queue question can belong to no game.**

## Accomplishments

- `IFileOperations.CopyNewAsync` takes `IProgress<long>?` and `PhysicalFileOperations` flushes the target to disk before the handle closes. The former internal overload is gone; the seven implementers outside `src/` follow the signature.
- `OperationProgress` gains `ItemsDone` and `ItemsTotal` (null for every other operation). The relocator reports 0..N archives, the bytes of the running copy on top of the finished sum, and always ends with exactly one final report. `OperationKind.Relocation` exists; no `switch` over the enum exists in `src/` or `tests/`, so nothing needed a new arm.
- `ArchiveRelocator.CompareRootsAsync` returns a `RootComparison` (old folder's totals, what the new folder lacks, unreadable games). It makes no counted file call and creates nothing. A same-named archive with other bytes counts as present and the copy leaves it alone (`RelocationConflict`).
- Both the comparison and the copy run one private check: blank, as written, then resolved through the shared `BoundedCanonicalizer` (`EngineServices` hands it over). A junction, a symlink or a trailing separator gives `RelocationSameRoot`; a root that does not resolve in time gives `LayoutUnknown` naming it.
- `OperationContext.AwaitConfirmationAsync` takes `GameId?`. With null the phase is `AwaitingConfirmation` and `CurrentGame` is null while the question is open, also after a game was set; a second user operation gets `Busy` meanwhile.

## Task Commits

1. **Task 1: A copied archive is on disk before it counts, with bytes on the way** - `eeae5e6` (feat)
2. **Task 2: Archives done and total, a queue kind for the copy, and a question without a game** - `2dc6514` (feat)
3. **Task 3: What the new folder lacks** - `af98893` (feat)

`plan_head_before: 046d49adb89ef52030c494136345adbe6003cfa4`, `plan_head_after: af9889329b95120f5810b723fe4c3d05ddd5dc13`, 3 commits measured with `git rev-list --count`.

## Verification run (as printed)

| Command | Result |
|---------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` (after each task) | 0 Warning(s), 0 Error(s) |
| Task 1: Core tests `SavegameBunker.Core.Tests.IO`, `ArchiveRelocatorTests`, `FaultInjectionTests`, `HasherTests`, `ArchiveOpenerTests` | Passed 136, Skipped 4, Failed 0 |
| Task 1: source check (awk over `CopyNewAsync`, `grep -c 'FlushToDiskAsync(target'`) | 1 |
| Task 1 acceptance: `grep -c "CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress" IFileOperations.cs` | 1 |
| Task 2: Core tests `ArchiveRelocatorTests`, `ProgressTests`, `OperationQueueTests`, `BackupEngineTests` | Passed 101, Failed 0 |
| Task 2 acceptance greps: `ItemsTotal` in `OperationProgress.cs` / `Relocation` in `OperationContracts.cs` / `GameId? game,` | 2 / 1 / 1 |
| Task 3: Core tests `RootComparisonTests`, `ArchiveRelocatorTests`, `CompositionTests`, `EngineServicesTests` | Passed 39, Skipped 2, Failed 0 (before the clock fix, see Deviations) |
| Task 3: `RootComparisonTests` alone, three runs after the fix | Passed 11, Skipped 2, Failed 0 each time |
| Task 3: Linux leg `scripts/test-linux-leg.ps1 ... -Filter RootComparisonTests, ArchiveRelocatorTests, PhysicalFileOperationsTests` (after the fix) | Passed 76, Skipped 16, Failed 0; skip gate "92 result(s), 76 passed, 16 skipped, 0 failed" |
| Task 3 acceptance: `grep -c "CompareRootsAsync" ArchiveRelocator.cs` / `grep -c "BHV-BACKUP-35[1-4]" archive-relocation.md` | 2 / 6 |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` (after each task) | 0 error(s), 0 warning(s) |
| `dotnet test SavegameBunker.sln -c Release` (first full run) | V1 373 (348 passed, 25 skipped), Acceptance 423 (417 passed, 6 skipped), App.Tests 225 (217 passed, 8 skipped), Core.Tests 1425 with 1 failed (the flaky test below) |
| `dotnet test tests/SavegameBunker.Core.Tests -c Release` (after the fix) | Passed 1403, Skipped 22, Failed 0, Total 1425 |

The one-test-per-pair acceptance item "comparison, cancelled copy, comparison, full copy, comparison in one world" is `After_a_copy_cancelled_behind_the_first_archive_the_comparison_names_the_others_and_choosing_again_resumes`.

## Deviations from Plan

**1. [Rule 1 - Bug in my own test] The timeout test timed out the wrong root.** `A_root_that_does_not_resolve_in_time_is_unknown_and_names_that_root` advanced the fake clock at once; in the full run (thread pool busy) the old root's quick resolve had not finished yet and it timed out instead of the slow one (the failure named `old`). The test now waits until the slow resolve is held open before it advances the clock. Three isolated runs and the full Core run pass after that. Code not changed.

**2. [Interpretation] The resolved check is skipped for an old root that is not there.** The plan keeps `BackupRootUnavailable` for a missing old root (BHV-BACKUP-333), and an offline volume cannot be resolved at all (the canonicalizer has no ancestor and answers null, which would turn into `LayoutUnknown`). So `CheckRootsAsync` resolves only after `ProbeRoot(fromRoot) == Available`. The copy then returns `BackupRootUnavailable` as before and the comparison returns the presence with zeros.

**3. [Interpretation] Reports of a relocation changed in number.** The BHV-BACKUP-332 test asserted exactly four reports. A first report at zero and the reports from inside a copy join the one per archive, so the test now asserts the properties (every report carries the total, bytes never fall, the last one holds the total, exactly one final) and the wiki entry says so.

**4. [Process] Red phases were compile errors** in all three tasks (the new signature, `ItemsDone`, `CompareRootsAsync` and `RootComparison` did not exist); the tests were not run red against stubs. In Task 2 two assertions of my own tests failed once (the copy reports the full size before the archive ends, and listing order differs from seed order) and were fixed in the tests. No test can observe the flush of Task 1, as the plan says; the awk source check proves the call.

No Rule 4 change. No package added.

## Decisions Made

- See `key-decisions` above. One more: `RootComparison` has no error for a new game folder that cannot be listed; nothing counts as present there, because the copy that follows names the problem per archive and never overwrites.

## Known Stubs

None.

## Threat Flags

None. T-07-06 (flush before verify), T-07-07 (a same-named archive is present and never replaced), T-07-08 (resolved roots before any write) and T-07-09 (3 second bound) are mitigated as planned.

## Issues Encountered

- This machine cannot create directory symlinks without privilege, so the two symlink rows of `One_folder_under_two_spellings...` skip on the Windows leg (reason `platform: symlink ...`); the junction and trailing-separator rows run here and the symlink rows run and pass on the Linux leg. The junction row skips on Linux.
- The Windows-only rows `An_old_root_on_a_volume_that_is_not_connected...` and `An_old_game_folder_that_cannot_be_listed...` skip on Linux with the known capabilities `windows-paths` and `deny-acl`; the skip gate passes.

## Flagged assumptions (probe backstops)

- APP-08: the offer is "MissingArchives > 0" computed from this one call; the copy dialog of 07-11 can use `ItemsDone`/`ItemsTotal` and the byte counts as reported, and derives throughput itself. A copy cancelled behind the first archive is resumed by choosing the folder again, because the comparison then lists exactly the others.

## Next Phase Readiness

Ready for 07-10 (recovery run: a question without a game) and 07-11 (the offer and the copying dialog): `CompareRootsAsync`, `RootComparison`, `OperationKind.Relocation` and the new progress members are in Core, and `RelocateAsync` refuses the same pairs the offer does.

## Self-Check: PASSED

Created files exist (`RootComparison.cs`, `RootComparisonTests.cs`), and `eeae5e6`, `2dc6514` and `af98893` are ancestors of HEAD.

---
*Phase: 07-app-shell*
*Completed: 2026-12-17*
