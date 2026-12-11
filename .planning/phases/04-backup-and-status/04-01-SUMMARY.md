---
phase: 04-backup-and-status
plan: 01
subsystem: backup-status
tags: [diff, status, legacy-comparer, backup-need, bulk-rules, wiki]

requires:
  - phase: 02-core-contracts
    provides: Snapshot and Diff contract, WindowsPathComparer
  - phase: 03-catalog
    provides: V2Driver slice pattern, Core test conventions
provides:
  - Diff.Compare logic (BAK-09) and DiffOptions.ManifestMetadata
  - StatusVerdict vocabulary incl. NotFullyChecked, LegacyComparer (v1 mtime rules, pure)
  - BackupNeed.Of (BAK-14), BulkRunRules, SaveSetLimits
  - V2Driver Compare, NeedsBackup, IsOversized and the four Bulk members
  - wiki page behaviors/status-diff.md (BHV-STATUS-101 to 117)
affects: [04-07 reuse, 04-08 StatusEngine, phase-07 bulk buttons]

actuals:
  tokens: 10400
  tasks: 3
  commits: 5
plan_head_before: 197c8934acc3ff92274522299feb7cec2aa90590
plan_head_after: c9c9c6335890788af19633429d7c9a25c238e6ac

tech-stack:
  added: []
  patterns:
    - "Pure Core rule + private static To* mapper in the V2 driver"
    - "Core returns kinds, counts and names; text is Phase 7"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/StatusVerdict.cs
    - src/SavegameBunker.Core/Backup/LegacyComparer.cs
    - src/SavegameBunker.Core/Backup/BackupNeed.cs
    - src/SavegameBunker.Core/Backup/BulkRunRules.cs
    - src/SavegameBunker.Core/Backup/SaveSetLimits.cs
    - tests/SavegameBunker.Core.Tests/Backup/DiffTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/BackupNeedTests.cs
    - docs/wiki/behaviors/status-diff.md
  modified:
    - src/SavegameBunker.Core/Backup/Diff.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
    - tests/SavegameBunker.Core.Tests/Contracts/SnapshotTests.cs
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "A1: v2 manifests compare times exactly (ManifestMetadata, tolerance zero); owner to confirm"
  - "A8: NotFullyChecked counts as needing a backup, so a bulk run never skips a game whose data was not fully read"
  - "A11: Diff compares empty directories too; one present on one side only is Added or Removed"
  - "Diff.Unchanged counts files only; empty directories do not count towards it"
  - "BulkRunRules.ChangedTargets and SelectedTargets return BulkCandidate rows (not names), so Phase 7 keeps the row identity"

requirements-completed: [BAK-09, BAK-14]

duration: 45min
completed: 2026-12-11
status: complete
---

# Phase 4 Plan 01: Pure status rules Summary

**Diff.Compare, v1's mtime rules as Core LegacyComparer, the BackupNeed rule and the bulk-run rules are implemented as pure Core functions, and Compare, NeedsBackup, IsOversized and the four Bulk members now run on V2.**

## Performance

- **Duration:** about 45 min (start time was not recorded; estimate)
- **Tasks:** 3 (1 tracer, 2 TDD)
- **Files:** 8 created, 5 modified

## Accomplishments

- Tracer: StatusContract_V2 BHV-STATUS-001 to 018 and 032 and BHV-ROBUST-015 pass on V2 through `LegacyComparer` and `BackupNeed`; no tolerance, a backup one tick before the save is "changed".
- `Diff.Compare` implemented: WindowsPathComparer keys, content and metadata levels, empty directories, Indeterminate on unreadable live paths or missing hashes, ordinal-sorted output. The DiffTests tables pass on Windows and on the Linux leg (NFC/NFD included).
- `DiffOptions.ManifestMetadata` added with zero tolerance; `LegacyMetadata` untouched; the SnapshotTests throw-pin was removed and the presets test extended.
- `BackupNeed`, `BulkRunRules`, `SaveSetLimits` with BackupNeedTests covering NotFullyChecked and newest-partial adjacency, which the acceptance vocabulary cannot express.
- Wiki page `status-diff.md` with BHV-STATUS-101 to 117, index and log entries; lint-wiki passes (0 errors).

## Gate results

- V2 progress printed by the skip gate over the whole acceptance suite: **189 of 357 `_V2` results pass** (plan floor was 151). Status-slice run alone: 67 of 104. Allowance file unchanged.
- Core.Tests: 611 passed, 10 skipped, 0 failed. Linux leg for DiffTests and SnapshotTests: 32 of 32 passed.
- Only `GetStatusAsync` (BHV-STATUS-019 to 025, 027 to 031) and BHV-ROBUST-014 remain pending in the Status slice; `Pending.Op` count in `V2Driver.Status.cs` is 1.

## BHV IDs used

BHV-STATUS-101 to 117 on `docs/wiki/behaviors/status-diff.md` (101 to 110 DiffTests, 111 to 117 BackupNeedTests). 118 and 119 stay free of the reserved range 101 to 119; 04-08 continues at 120.

## Owner assumptions to confirm

- **A1** exact time comparison for v2 manifests (`DiffOptions.ManifestMetadata`). A false alarm costs one Backup press; changing it is one preset.
- **A8** `NotFullyChecked` needs a backup (`BackupNeed.Of`).
- **A11** empty directories are compared; a folder on one side only is a change.

## TDD Gate Compliance

- Task 1 was a tracer (`feat(04-01)` 25e37ef), verified by its automated gate before commit.
- Task 2: RED `1a83486` (19 DiffTests fail), GREEN `8f72f5d`.
- Task 3: RED `9e55956`, GREEN `c9c9c63`. In the RED step the `BackupNeed` rows already passed (the rule was built in the tracer, so "unexpected green" for those rows is expected); the 8 bulk and oversize tests failed.
- RED evidence: `gsd_run check tdd-red-evidence` supports no .NET report format (TRX), so no classifier record was produced. Semantic assessment done by hand from the test logs: every red test executed and failed with `System.NotImplementedException` from the stub or the not-yet-implemented `Diff.Compare`, not from a build, discovery or fixture error.
- `workflow.tdd_mode` is not enabled in `.planning/config.json`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] RED commits carry compile scaffolding**
- **Found during:** Tasks 2 and 3
- **Issue:** the tests name `DiffOptions.ManifestMetadata`, `BulkRunRules` and `SaveSetLimits`, so they would not compile and the RED would be a build failure (INVALID_RED).
- **Fix:** the RED commits add the preset and throwing stubs (`NotImplementedException`); the GREEN commits fill them in.
- **Commits:** 1a83486, 9e55956

**2. [Rule 1 - Bug] Two test-data mistakes in my own RED tests**
- **Found during:** Task 3 GREEN
- **Issue:** the adjacency test used a complete archive newer than the save write (verdict UpToDate, correct per v1), and the outcome assertions compared list instances of different types by reference.
- **Fix:** older complete archive now predates the save write; outcomes are asserted field by field.
- **Commit:** c9c9c63

**3. [Rule 2 - Missing critical] Argument null checks in BulkRunRules**
- **Found during:** Task 3 (CA1062 under the repo's warnings-as-errors)
- **Fix:** `ArgumentNullException.ThrowIfNull` on every public parameter.
- **Commit:** c9c9c63

**Total deviations:** 3 auto-fixed. **Impact:** none on scope or behaviour.

### Plan interpretation

- The plan's `Pending.Op` verify counted 1 at the end; satisfied.
- The tracer gate was satisfied by the automated verify run immediately before the tracer commit (automated-only verify, `end-of-phase` mode); it was not repeated after the commit because the tree was identical.

## Issues Encountered

None blocking. A `python3` heredoc hung once in the Windows shell; replaced by node scripts. Unrelated `.planning/STATE.md` and `state.json` modifications that existed before the run are left to the state update step.

## Known Stubs

None.

## Threat Flags

None. The plan adds pure functions only; T-04-01 and T-04-02 mitigations are covered by DiffTests (BHV-STATUS-106, 108) and BackupNeedTests (BHV-STATUS-111).

## Next Phase Readiness

Ready for 04-02. 04-07 can reuse `Diff.Compare` with `DiffOptions.ContentExact`; 04-08 builds `StatusEngine` on `DiffOptions.ManifestMetadata`, `LegacyComparer` and `BackupNeed`, and flips `GetStatusAsync`.

## Self-Check: PASSED
