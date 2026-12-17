---
phase: 07-app-shell
plan: 02
subsystem: core
tags: [status, operation-queue, outcome, archive-store, backup-root, partial-backup]

requires:
  - phase: 07-app-shell
    provides: 07-01 tracer (QueueBridge as the one writer of row state, IShellEngine seam)
  - phase: 04-backup-and-status
    provides: StatusEngine, StatusVerdict, ArchiveStore, Manifest
provides:
  - StatusChecked (GameOutcome case carrying a StatusReport; Of, Report)
  - StatusVerdict.SkippedCount (int?, G16)
  - BackupRootPresence enum and ArchiveStore.ProbeRoot (R2-IN-04, PA-14)
  - BHV-STATUS-148 to 151, BHV-BACKUP-346 and 347
affects: [07-03 to 07-14, row list, status sweep in the App, backup-folder InfoBar and Back up button]

actuals:
  tokens: 10500
  tasks: 3
  commits: 3

tech-stack:
  added: []
  patterns:
    - "A sweep is an ordinary OperationRequest of kind StatusSweep: SetCurrentGame, CheckAsync, ReportGameCompleted(game, StatusChecked.Of(report))"
    - "One rule per question about a backup root: IsRootReachable is ProbeRoot == Available"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/StatusChecked.cs
    - src/SavegameBunker.Core/Backup/BackupRootPresence.cs
    - tests/SavegameBunker.Core.Tests/Operations/StatusSweepDeliveryTests.cs
  modified:
    - src/SavegameBunker.Core/Backup/StatusVerdict.cs
    - src/SavegameBunker.Core/Backup/StatusEngine.cs
    - src/SavegameBunker.Core/Backup/ArchiveStore.cs
    - tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveStoreTests.cs
    - tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs
    - docs/wiki/behaviors/status-diff.md
    - docs/wiki/behaviors/backup-listing.md
    - docs/wiki/log.md

key-decisions:
  - "The skipped count is filled in StatusEngine on both partial paths (baseline comparison and legacy rule), because a first-ever partial v2 backup has no complete baseline and the legacy rule answers for it"
  - "StatusChecked is a class beside the record StatusReport (CS8864); 07-PATTERNS.md said otherwise and the plan won"
  - "ProbeRoot has no answer for access denied: Directory.Exists does not throw for it; the limit is in the doc comment and in BHV-BACKUP-346"

patterns-established:
  - "A hand-made v2 partial archive in a test: Manifest.Create with skipped paths, ManifestJson.Serialize into .savegamebunker/manifest.json, a -partial name, write time one minute after the newest archive"

requirements-completed: []

duration: about 40min (estimated; the start time was not captured)
completed: 2026-12-17
plan_head_before: 713a92274ac7b24891aab711146b49fd3361bc03
plan_head_after: a6ffa12c18a00a80c79abca3e4ffe9cdeadd903d
commits: 3
status: complete
---

# Phase 7 Plan 02: Status side of Core Summary

**A status sweep now reaches the queue's observer as one `StatusChecked` per game, a partial verdict carries the number of paths the backup missed, and `ArchiveStore.ProbeRoot` tells a missing folder from an offline volume.**

## Accomplishments

- `StatusChecked` (sealed, factory-only, no text) carries a `StatusReport` through `ReportGameCompleted`. A sweep over three games on the real engine delivers three results in catalog order; a backup that pre-empts the sweep keeps the delivered result, runs, and the sweep request runs again under a new operation id with no Idle state in between.
- `StatusVerdict.SkippedCount` is the length of the newest v2 partial archive's skipped list; null for a v1 archive, an unreadable manifest and every other verdict. No verdict kind and no order of checks changed.
- `BackupRootPresence { NotConfigured, Available, FolderMissing, VolumeOffline }` and `ArchiveStore.ProbeRoot`; `IsRootReachable` calls it. `StatusEngine`, `RestoreEngine`, `ArchiveRelocator` and `RestoreRecovery` are unchanged.

## Task Commits

1. **Task 1: A sweep result reaches the observer as StatusChecked** - `036fae0` (feat)
2. **Task 2: The number of files a partial backup missed (G16)** - `f5677cf` (feat)
3. **Task 3: Missing folder and missing drive are two answers (R2-IN-04)** - `a6ffa12` (feat)

`plan_head_before: 713a92274ac7b24891aab711146b49fd3361bc03`, `plan_head_after: a6ffa12c18a00a80c79abca3e4ffe9cdeadd903d`, 3 commits measured with `git rev-list --count`.

## Verification run (as printed)

| Command | Result |
|---------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` (after each task) | 0 Warning(s), 0 Error(s) |
| Task 1: Core tests `StatusSweepDeliveryTests, OutcomeFactoryTests, OutcomeShapeTests` | Passed 13, Failed 0 (run 4 times, stable) |
| Task 2: Core tests `StatusEngineTests, BackupNeedTests` | Passed 58, Failed 0 |
| Task 2: Acceptance `StatusContract_V2` after the change | Passed 49, Failed 0, Skipped 0 |
| Task 2: Acceptance `StatusContract_V2` before the change (detached worktree at `036fae0`, removed afterwards) | Passed 49, Failed 0, Skipped 0: same number |
| Task 3: Core tests `ArchiveStoreTests, StatusEngineTests, ArchiveRelocatorTests` | Passed 108, Failed 0, Skipped 0 |
| Task 3: Linux leg `scripts/test-linux-leg.ps1 ... -Filter ArchiveStoreTests, StatusEngineTests, StatusSweepDeliveryTests` | Passed 85, Skipped 7, Failed 0; skip gate "92 result(s), 85 passed, 7 skipped, 0 failed" (first run failed the skip gate, see Deviations) |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` (after each task) | 0 error(s), 0 warning(s) |
| `grep -c "BHV-STATUS-14[89]" status-diff.md` | 2 (the headings of entries 148 and 149) |
| `grep -c "SkippedCount" StatusVerdict.cs` / `grep -c "ProbeRoot" ArchiveStore.cs` | 2 / 3 |
| `dotnet test SavegameBunker.sln -c Release` | App.Tests 217 (209 passed, 8 skipped), V1 373 (348 passed, 25 skipped), Acceptance 423 (417 passed, 6 skipped), Core.Tests 1407 (1387 passed, 20 skipped, 0 failed) |

The flaky `CatalogLoadTests.A_catalog_path_that_does_not_resolve_within_the_time_limit_is_unavailable_without_waiting` did not fail in the full run.

## Deviations from Plan

**1. [Interpretation] The skipped count is also filled on the legacy-rule path.** The plan says to fill it "where StatusEngine returns LastBackupPartial" and that a verdict from `LegacyComparer` keeps null. A first-ever backup that was partial (one locked file) is exactly the case where no complete v2 archive exists, so the legacy rule decides and the verdict would never carry a number. `LegacyComparer` itself is unchanged and still returns null; `StatusEngine` reads the newest archive's manifest after it when the verdict is `LastBackupPartial`. A v1 archive has no manifest, so it still gives null. Covered by `A_first_ever_backup_that_was_partial_says_how_many_paths_it_missed_although_the_legacy_rule_decides`. The "unless the baseline search already read it" clause never applies: the search skips every `-partial` archive.

**2. [Rule 3 - Blocking] Skip reason of the drive-letter test.** The first Linux leg run failed the skip gate: `drive-letter` is not in `PlatformCapabilities`. The test now uses `windows-paths` (a listed capability). Linux leg passes after the change. Committed in `a6ffa12`.

**3. [Process] Red phases were compile errors.** Each task's tests were written first and failed to compile (`StatusChecked`, `SkippedCount`, `ProbeRoot` did not exist); they were not run red against a stub. In Task 1 my own assertion (a `Distinct` over kinds that collapsed the rerun) failed once and was fixed in the test; in Task 2 the "every other verdict" test failed once because its arrange step never created the backup root (the first status read `BackupFolderNotAvailable`), also fixed in the test.

**4. [Small addition] `PlaceV2Partial` test helper** in `StatusEngineTests` builds a v2 partial archive by hand, because the existing `partial.zip` fixture is a v1 archive and a real partial backup needs a locked file (Windows only).

No Rule 4 change. No package added.

## Decisions Made

- `ProbeRoot` is an instance member with the same CA1822 suppression and reason as `IsRootReachable`, so callers keep reaching it through `EngineServices.Archives`.
- Relative root paths answer `VolumeOffline` (no path root). The backup root is expanded and absolute by the time it reaches the store; a relative one is a configuration error and "connect the drive" is the wrong words for it, so the App should treat `NotConfigured`/`VolumeOffline` of a relative path with care in 07-11. Recorded here, not decided here.

## Known Stubs

None.

## Threat Flags

None. T-07-04 (count of an already validated list) and T-07-05 (verdict stays `BackupFolderNotAvailable`, the difference is only a query) are as planned.

## Issues Encountered

- The UNC row of `A_path_without_a_root_and_a_share_that_does_not_answer_are_volume_offline` runs only on Windows and uses `\\127.0.0.1\<random share>\backups`. It answered at once on this machine (whole class under 2 s). On a machine whose SMB client waits for a timeout it could be slow; not observed.
- Access denied is not tested: the plan removed that row after review R-02, and the limit is stated in the doc comment and in BHV-BACKUP-346.

## Flagged assumptions (probe backstops)

- APP-11: the three unusable answers of `ProbeRoot` are taken as the complete input for the wording and the Back up button of 07-11; "another disk under the same letter" is accepted as a limit (T-07-05).

## Next Phase Readiness

Ready for the plans that build the row list and the sweep: a sweep body can be written exactly as in `StatusSweepDeliveryTests`, the detail line can say how many files a partial backup missed, and the backup-folder InfoBar can ask `ProbeRoot`.

## Self-Check: PASSED

Created files exist (`StatusChecked.cs`, `BackupRootPresence.cs`, `StatusSweepDeliveryTests.cs`), and `036fae0`, `f5677cf` and `a6ffa12` are ancestors of HEAD.

---
*Phase: 07-app-shell*
*Completed: 2026-12-17*
