---
phase: 04-backup-and-status
plan: 06
subsystem: backup-status
tags: [ensure-backup, create-path, collision-ladder, staging-sweep, fault-harness, progress-throttle, bak-03, bak-05, bak-08]
status: complete

requires:
  - phase: 03-catalog-and-layout
    provides: CatalogService, LayoutChecker (CAT-03), the fault harness and FaultInjectingFileOperations
  - phase: 04-backup-and-status
    provides: EnsureBackupResult and IBackupEngine (04-01), the walk (04-03), ArchiveStore (04-04), ArchiveWriter and ArchiveVerifier (04-05)
provides:
  - BackupEngine.EnsureBackupAsync for the create path (AllowReuse false), wired through EngineServices.Backup
  - ArchiveStore.SweepStagingAsync (stale *.zip.tmp in the game's own folder only)
  - Collision ladder (bare name, then -1 to -100, then RenameLimitReached)
  - ProgressThrottle byte step (stepsPerPhase) and ReportPhaseEnd (decision D-P1)
  - V2Driver.BackupAsync for AllowReuse false, with the Packing-only byte sink
affects: [04-07 reuse (lifts the AllowReuse true pending skip), 04-08 StatusEngine, phase-05 restore safety copy]

actuals:
  tokens: 26500
  tasks: 3
  commits: 6
plan_head_before: db456534e45166baf1fb124be8f8dab5b5797085
plan_head_after: e04015db1e4f1c4d7ea2bc3b37b306be2db5399a

tech-stack:
  added: []
  patterns:
    - "One ProgressThrottle per operation, built after the overlap check, so a refused request reports nothing"
    - "The archive name is taken from the clock only after the staging file verified"
    - "PublishNew is the only way an archive gets its name, so a collision is an IOException with the target present and the ladder moves on"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/BackupEngine.cs
    - tests/SavegameBunker.Core.Tests/Backup/BackupEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/BackupEngineFaultTests.cs
  modified:
    - src/SavegameBunker.Core/Backup/ArchiveStore.cs
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Progress/ProgressThrottle.cs
    - tests/SavegameBunker.Core.Tests/Progress/ProgressTests.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
    - docs/wiki/behaviors/backup-engine.md
    - docs/wiki/concepts/threading-and-progress.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "D-P1 (progress, reversible, for the owner): ProgressThrottle gains an optional byte step per phase and ReportPhaseEnd instead of an unthrottled side channel. With stepsPerPhase > 0 and a known total, a report is also forwarded when BytesDone advanced by one step of the total since the last forwarded report; the producer states the end of a phase with ReportPhaseEnd, never inferred from the byte counts. Zero steps is the old behaviour and no earlier ProgressTests row changed. BackupEngine uses 100 ms and 16 steps. The rejected alternative, a side channel that bypasses the throttle, would break CONT-07."
  - "AllowPartial is honoured by the create path (OD20): a caller that accepts no partial archive gets SaveFilesUnreadable before any write when the walk saw an unreadable entry, and the staging file is deleted when the pack skipped a file."
  - "An unreadable save root with no readable file is SaveFolderUnreadable, any other all-unreadable case is AllUnreadable; neither is ever NothingToProtect (BAK-08)."

requirements-completed: []

duration: not recorded
completed: 2026-12-11
---

# Phase 4 Plan 06: EnsureBackup create path Summary

**`BackupEngine.EnsureBackupAsync` creates a verified archive in the load-bearing order (overlap check, sweep, walk, stage, verify, name, publish with a collision ladder), survives a crash, an I/O error or a cancel at every counted call, and reports progress through a throttle with a byte step (D-P1).**

## Performance

- **Tasks:** 3 of 3 (tracer, create-path tests with the fault harness, progress step), 6 commits
- **Requirements:** BAK-03, BAK-05 and BAK-08 stay Pending: later plans (04-07, 04-08) declare them too, so they close with the last declaring plan.

## Accomplishments

- **Tracer (1d67493).** `BackupAsync` with `AllowReuse` false runs end to end through `BackupEngine` from `V2Driver`. The acceptance slice that backs up with `AllowReuse` false now runs: 40 `RestoreContract_V2` tests that used it now skip as pending Restore instead of pending Backup. The `Pending.Op` for Backup is left only for `AllowReuse` true (04-07).
- **Create path.** Order: resolve the game and root, `LayoutChecker.RequireDisjointAsync`, sweep stale `*.zip.tmp` in the game's own folder, walk, create the folder, write staging, verify the staging file, take the clock, publish with the ladder. Nothing touches the disk before the overlap check. An empty or missing save folder is `NothingToProtect`, and anything unreadable is a failure, never "nothing to protect".
- **Tests (fb02a7d).** `BackupEngineTests` BHV-BACKUP-280 to 297 (24 rows) and `BackupEngineFaultTests` BHV-BACKUP-294 (three rows: `CrashAfter`, `FailBefore`, `CancelAfter` at every counted call). **The create path makes 4 counted calls**: sweep delete, create directory, create archive, publish new. The harness total equals the unfaulted run's call log in every row. After any fault the earlier archive is byte-identical, every `*.zip` present verifies, a cancelled run leaves no staging file, and the next clean run succeeds and leaves no `*.zip.tmp`. `Tear` on `PublishNew` is not used, because it is a pessimistic stress case that would contradict the "no unverified zip" oracle.
- **Progress (b732041, 249032c, 96adb6f).** Walking, Packing, Verifying and Publishing reports go through one throttle per operation; the Publishing report is the only `IsFinal` one. D-P1 turned a bar that jumped from empty to done on a fast pack into 4 to 24 monotonic Packing reports for a 5 MB single file (BHV-BACKUP-299). `V2Driver` forwards Packing byte counts only.
- **Wiki (e04015d).** BHV-BACKUP-280 to 299 on `behaviors/backup-engine.md`, the D-P1 paragraph on `concepts/threading-and-progress.md` (now `applies_to: both`), `index.md` and `log.md`. `lint-wiki`: 0 errors, 0 warnings.

## Verification

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Core tests (Windows): 828 passed, 14 skipped, 0 failed. Acceptance suite (Windows): 270 passed, 145 skipped, 0 failed.
- `_V2` run with the skip gate: 216 passed, 142 skipped, 0 failed of 358 results; **V2 progress: 215 of 357 `_V2` results pass** (211 at 04-04; 04-05 added no acceptance rows). The skip allowance file is unchanged.
- Linux leg (`scripts/test-linux-leg.ps1`), Core filter `ProgressTests|BackupEngine`: 42 passed, 6 skipped, 0 failed. All 6 skips are `platform:` rows (Windows lock and deny ACL).
- `ProgressTests.cs` over the plan's commit range: 0 removed or edited lines, only added rows.

## TDD Gate Compliance

`workflow.tdd_mode` is not enabled for this phase; both `tdd="true"` tasks were run in test-first spirit anyway, with these limits, assessed by hand because `gsd_run check tdd-red-evidence` cannot read TRX.

- **Task 1 (tracer)** is production code committed first, then proven end to end by the acceptance contracts.
- **Task 2** is a tests-only commit (fb02a7d) over an engine that already existed from the tracer, as in 04-05, so most rows were green on first run. RED was shown by mutation instead: with the progress edits left out the "name taken after verification" row failed on its planned assertion; each of these mutations of the finished engine made at least one new row fail, and the engine was restored byte-for-byte afterwards: name taken before verification, no collision ladder (stop at the first taken name), no sweep, sweep before the overlap check, no staging cleanup, no verification, a ladder limit of 105.
- **Task 3** has a true RED (249032c): compile scaffolding only in `ProgressThrottle` (a step count it ignores, a `ReportPhaseEnd` that forwards nothing), and 6 of 45 rows failed on their planned assertions (five throttle rows and the 5 MB shape row). GREEN is 96adb6f. REFACTOR: none needed.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing critical functionality] AllowPartial handling in the create path**
- **Found during:** Task 1 and 2
- **Issue:** The `IBackupEngine` contract and `EnsureBackupOptions.ForRestoreSafetyCopy` require a caller that accepts no partial archive to get none (OD20), but the plan listed no row or code for it, so the restore safety copy could have been a partial archive.
- **Fix:** Return `SaveFilesUnreadable` before any write when the walk saw an unreadable entry, and delete the staging file when the pack skipped a file. Rows BHV-BACKUP-295.
- **Files modified:** `src/SavegameBunker.Core/Backup/BackupEngine.cs`, `tests/SavegameBunker.Core.Tests/Backup/BackupEngineTests.cs`

**2. [Plan interpretation] Engine progress introduced in Task 2, tuned in Task 3**
- **Issue:** The Task 2 row "name taken after verification" needs a Verifying report to advance the clock inside, but the plan assigns progress to Task 3.
- **Fix:** Task 2 added the basic reports on the three-argument throttle (b732041); Task 3 switched to the step overload and the phase ends.

**3. [Trivial] Names that differ from the plan text**
- `ArchiveName.ForBackup` takes a `DateTimeOffset` (the plan said `DateTime`); the engine passes `TimeProvider.GetLocalNow()`.
- The reserved-folder note is `BackupNoteKind.LeftOutFolder` (renamed in 04-02), not `ReservedFolderSkipped`.
- `V2Driver.NextBackupMomentAsync` now waits for the next whole local second, because `ArchiveName` has one-second resolution and two backups of one game inside a second would otherwise take the `-1` suffix and fail contracts that expect a new name.

**Total deviations:** 1 Rule 2 addition, 2 interpretations. No architectural change.

## Decision for the owner (D-P1)

The byte step is reversible: `ProgressThrottle` takes `stepsPerPhase` and 0 turns it off; the engine's 100 ms and 16 steps are two constants in `BackupEngine`. If the owner prefers a time-only throttle, remove the constant and the 16 and the 5 MB row (BHV-BACKUP-299) is the only test that depends on it.

## Known Stubs

None. `BackupAsync` with `AllowReuse` true still reports `Pending.Op` (98 `Backup` contract skips); that is the planned boundary with 04-07 and not a stub in this plan's code. `EnsureBackupAsync` itself ignores the reuse option until 04-07 decides reuse from the manifest.

## Threat Flags

None. The create path adds no network endpoint, auth path or trust boundary. It writes only below the game's archive folder, after the overlap check (CAT-03).

## Issues Encountered

- CA1849 forbids synchronous file I/O inside async tests; the test world has static non-async `Put` and `PutBytes` helpers.
- STATE.md's header figure for V2 progress (151 of 357) was stale before this plan; it is updated with this plan's figure.

## Self-Check: PASSED

- Files: `BackupEngine.cs`, `BackupEngineTests.cs`, `BackupEngineFaultTests.cs`, `ProgressThrottle.cs` and the four wiki pages exist.
- Commits: 1d67493, fb02a7d, b732041, 249032c, 96adb6f and e04015d are ancestors of HEAD.
