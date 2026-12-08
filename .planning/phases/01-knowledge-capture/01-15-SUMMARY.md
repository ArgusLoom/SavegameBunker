---
phase: 01-knowledge-capture
plan: 15
subsystem: testing
tags: [acceptance-suite, status, comparison, bulk-run, xunit-v3, wiki]

requires:
  - phase: 01-knowledge-capture
    provides: "01-02 driver surface (IStatusDriver), 01-03 TestWorld and layout generators, 01-10 and 01-11 contract and returns shape to mirror"
provides:
  - "IStatusDriver: SaveSnapshot, ComparisonResult, Compare, IsOversized, BulkRow, BulkOutcome and the bulk target and outcome members"
  - "V1Driver.Status: IStatusDriver over v1 SaveStatusScanner, BackupComparer and BulkRunRules with throwing enum switches"
  - "StatusContract: 41 ported tests (BHV-STATUS-001..041) green on V1Driver"
  - "behaviors/status-comparison.md, behaviors/save-status-scan.md, behaviors/bulk-runs.md"
  - "returns/01-15-returns.md for merger 01-17 (sets the three classes ingested)"
affects: [01-17, 01-20, 02-engine]

actuals:
  tokens: 45000
  tasks: 2
  commits: 2
plan_head_before: ca973097e3250e6c1d4d9792bf0859341b97ad2f
plan_head_after: 09f8446c2a0155c837ec5ff1c912c0f19c41a17a

tech-stack:
  added: []
  patterns:
    - "The comparison rule is a pure driver member over in-memory SaveSnapshot and ArchiveInfo values, so comparer tests need no filesystem and v2 must satisfy the same truth table"
    - "v1 returns bulk-run closing sentences as prose only; the driver reads the shape by matching the message against the one sentence each shape would produce for the same inputs (V1MessageMap), and unknown text throws"
    - "Every v1/neutral enum conversion is an explicit switch expression that throws on an unknown value (T-01-27)"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs
    - tests/SavegameBunker.Acceptance.V1/StatusContract_V1.cs
    - docs/wiki/behaviors/status-comparison.md
    - docs/wiki/behaviors/save-status-scan.md
    - docs/wiki/behaviors/bulk-runs.md
    - .planning/phases/01-knowledge-capture/returns/01-15-returns.md
  modified:
    - tests/SavegameBunker.Acceptance/Driver/IStatusDriver.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Status.cs

key-decisions:
  - "Compare returns a ComparisonResult (verdict, newest archive time, elapsed), not a bare ComparisonKind, because the ported assertions read NewestTakenAt and Elapsed"
  - "StatusOutcome gains LastModified, because the three-files scanner test asserts the newest write time"
  - "The oversized thresholds are asserted through a pure IsOversized member instead of building a 20,001-file or 5 GiB save folder"
  - "The bulk target selections and closing outcomes are ported through neutral BulkRow and BulkOutcome members, so only FormatSkippedList is listed as unmapped"
  - "SaveStatus.Error text is not carried; the PathError kind is the contract and the NotNull(Error) assertion is implied by it"

requirements-completed: [KNOW-04, KNOW-05, KNOW-06]

coverage:
  - id: D1
    description: "41 of the 42 tests of BackupComparerTests, SaveStatusScannerTests and BulkRunRulesTests run through IStatusDriver on V1Driver; the 42nd is listed as implementation detail"
    requirement: "KNOW-04"
    verification:
      - kind: test
        ref: "dotnet test tests/SavegameBunker.Acceptance.V1 --filter FullyQualifiedName~StatusContract_V1: 49 passed, 0 skipped, 0 failed; skip gate 'Skip gate: 49 result(s), 49 passed, 0 skipped, 0 failed.'"
        status: pass
    human_judgment: false
  - id: D2
    description: "The comparison and the bulk NeedsBackup rule are pure driver members covering every ComparisonKind"
    requirement: "KNOW-04"
    verification:
      - kind: test
        ref: "StatusContract BHV-STATUS-001..018 and BHV-STATUS-032"
        status: pass
    human_judgment: false
  - id: D3
    description: "A save folder with unreadable paths reports them in SkippedPaths (subfolder and root), skipping with a platform reason only when the machine cannot deny reads"
    requirement: "KNOW-05"
    verification:
      - kind: test
        ref: "StatusContract BHV-STATUS-024, 028, 030, 031"
        status: pass
    human_judgment: false
  - id: D4
    description: "Three behaviour pages map BHV-STATUS-001..041; coverage loop reports 0 MISSING over the 42 inventory keys; lint clean"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "coverage loop prints keys=42 missing=0; lint-wiki.ps1 -AllowUnindexed prints 'Wiki lint: 0 error(s), 74 warning(s).'"
        status: pass
    human_judgment: false
  - id: D5
    description: "The Why it matters reasons and the page prose state the right behaviour"
    requirement: "KNOW-06"
    verification: []
    human_judgment: true
    rationale: "Whether each reason is the right one is editorial and no check asserts it"

duration: 35min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 15: Status slice Summary

**41 of the 42 v1 status tests (comparer truth table, save-status scan, bulk-run rules) running through `IStatusDriver` on `V1Driver`, with the comparison and the bulk rules as pure driver members**

## Performance

- **Duration:** about 35 min
- **Completed:** 2026-12-08
- **Tasks:** 2
- **Files:** 8 created or modified (plus this summary)

## Accomplishments

- `IStatusDriver` now exposes the comparison as `Compare(SaveSnapshot, reachable, archives, restoredArchiveTakenAt)`, so the 18 comparer tests build in-memory values and v2 must give the same verdicts.
- `V1Driver.Status` scans and compares the way the status sweep does (scan with the backup folder, list archives only when reachable) and maps every enum through a switch that throws on an unknown value.
- `NeedsBackup` is checked for every `ComparisonKind`, including `LastBackupPartial`, which v1's own theory never listed.
- Unreadable subfolders and an unreadable save-folder root surface in `SkippedPaths`, the same relative paths a backup reports.
- Three behaviour pages and a returns file; `FormatSkippedList_names_five_and_counts_the_rest` is the one test listed as implementation detail.

## Task Commits

1. **Task 1: V1Driver.Status with the pure Compare member** - `d08ec6f` (feat)
2. **Task 2: Port the comparer, scanner and bulk-rule tests with three pages** - `09f8446` (feat)

## Decisions Made

See `key-decisions` above. The common thread: every ported assertion stays, so the driver grew exactly as far as the assertions needed.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `Compare` returns `ComparisonResult`, not a bare `ComparisonKind`**
- **Found during:** Task 1
- **Issue:** The plan's interface block says `ComparisonKind Compare(...)`, but BHV-STATUS-002, 003, 006, 009, 011, 013, 014 and 015 assert `NewestBackupTakenAt` and `Elapsed`. A bare kind would force weakening them, which the plan prohibits.
- **Fix:** Added `ComparisonResult(Kind, NewestTakenAt, Elapsed)` and made `Compare` return it. Consequence: the acceptance grep `grep -c 'ComparisonKind Compare(' ...` prints 0 instead of at least 1; the intent (a pure Compare member exists on `IStatusDriver`) is met by `ComparisonResult Compare(`.
- **Files modified:** tests/SavegameBunker.Acceptance/Driver/IStatusDriver.cs, tests/SavegameBunker.Acceptance.V1/V1Driver.Status.cs
- **Commit:** d08ec6f

**2. [Rule 2 - Missing critical] `StatusOutcome.LastModified` and four extra pure members**
- **Found during:** Task 1 and Task 2
- **Issue:** The three-files scanner test asserts the newest write time, which `StatusOutcome` lacked. The oversized theory would need a 20,001-file or 5 GiB folder through the filesystem. The acceptance floor of 38 ported tests cannot be met unless the bulk selections and closing outcomes are ported.
- **Fix:** Added `LastModified` to `StatusOutcome`; added `IsOversized`, `BulkBackupTargets`, `BulkSelectedTargets`, `BulkBackupOutcome` and `BulkRestoreOutcome` with `BulkRow` and `BulkOutcome`. The outcome shape is read by message matching through `V1MessageMap` and fails on unknown text. All additions are in the interface file this plan owns.
- **Files modified:** tests/SavegameBunker.Acceptance/Driver/IStatusDriver.cs, tests/SavegameBunker.Acceptance.V1/V1Driver.Status.cs, tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs
- **Commit:** d08ec6f, 09f8446

**3. [Plan-directed assertion gap] The scan's error text is not asserted**
- **Found during:** Task 2
- **Issue:** `A_template_the_resolver_rejects_...` also asserted `Assert.NotNull(status.Error)`. The plan says the error text is not mapped.
- **Fix:** BHV-STATUS-023 asserts the `PathError` kind and not `NoSaves`. The dropped assertion is implied: v1 builds a path error only together with a text. Recorded on the save-status-scan page and in the returns log.
- **Files modified:** tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs, docs/wiki/behaviors/save-status-scan.md
- **Commit:** 09f8446

**4. [Rule 1 - Naming] Two contract methods renamed from their v1 names**
- **Found during:** Task 2
- **Issue:** `NeedsBackup_is_true_only_for_changed_and_never_backed_up` and `Compare_called_twice_with_equal_inputs_returns_two_equal_BackupComparison_values` name v1 types or omit a verdict the contract now pins. `BackupOutcome_uses_the_all_succeeded_key_for_several_targets` names a v1 resource key.
- **Fix:** Renamed to `..._changed_never_backed_up_and_last_backup_partial`, `..._two_equal_results` and `BackupOutcome_counts_the_games_when_several_targets_succeed`. The Ported from lines keep the v1 names.
- **Commit:** 09f8446

**Total deviations:** 4 (1 bug, 1 missing critical, 1 plan-directed gap, 1 naming). **Impact:** the driver surface is larger than the plan's interfaces block; no assertion is weaker than its v1 original apart from the implied error-text check.

## Issues Encountered

- The `NeedsBackup` theory dropped v1's transient "Checking" row (the driver has no such kind) and gained a `LastBackupPartial` row.
- Stale v1 doc comment, not touched: `BulkRunRules.NeedsBackup` says it selects exactly two verdicts but the code also selects `LastBackupPartial`.
- Lint prints "SaveStatusScannerTests has 1 of 14 methods neither ported nor listed" and the three pages as unindexed; both resolve when merger 01-17 applies the returns file.

## Known Stubs

None.

## Threat Flags

None. Mitigation T-01-27 is applied: all four enum conversions in `V1Driver.Status.cs` throw on an unknown value.

## Next Phase Readiness

Ready for 01-17, which merges this plan's returns (three Index lines, the log entry, the `FormatSkippedList` row, three classes set ingested, and the invariant links for `partial-archive-is-named`, `no-silent-failure` and `links-are-never-followed`).

## Self-Check: PASSED

All eight files exist and both task commits (`d08ec6f`, `09f8446`) are on the branch.
