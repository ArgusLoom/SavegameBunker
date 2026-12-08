---
phase: 01-knowledge-capture
plan: 05
subsystem: testing
tags: [powershell, skip-gate, trx, fixtures, v1-baseline, know-09]

requires:
  - phase: 01-knowledge-capture
    provides: "tracer check-test-skips.ps1, test-vocabulary.psd1, inventory-v1-tests.ps1 (01-01) and the wiki skeleton (01-22)"
provides:
  - "scripts/check-test-skips.ps1 enforcing the full KNOW-09 rule set"
  - "11 new gate fixture cases (9 bad, 2 good) run by scripts/test-scripts.ps1"
  - "docs/wiki/behaviors/v1-baseline.md: 676 v1.0.2 methods with result count and outcome from a real run at the tag"
affects: [01-06, 01-07, 01-08, 01-10, 01-13, 01-14, 01-16, 01-21]

actuals:
  tokens: 25000
  tasks: 2
  commits: 3
plan_head_before: 2abbc59a1b21cd6ab631f6ce555bbae72c9f4a81
plan_head_after: cd9e1187e59e1fadf41e5012ba3aa66f621d0c03

tech-stack:
  added: []
  patterns:
    - "Gate reads AcceptedDecisionIds and SkipPrefixes from test-vocabulary.psd1 only (UD-1); no local copy"
    - "TRX results are attributed to a class by joining UnitTestResult/@testId to UnitTest/@id TestMethod/@className"

key-files:
  created:
    - docs/wiki/behaviors/v1-baseline.md
    - .planning/phases/01-knowledge-capture/returns/01-05-returns.md
    - scripts/fixtures/check-test-skips/ (11 new case folders)
  modified:
    - scripts/check-test-skips.ps1

key-decisions:
  - "A decision: skip needs a class name ending _V1; a result whose class cannot be resolved from the TRX counts as 'other' and so fails a decision: skip"
  - "A TRX that cannot be parsed is reported with its file name and counted as one finding; the loop continues with the next file"
  - "Violations print as 'Skip gate: <test>: <rule>'; the summary line keeps the tracer wording so earlier fixtures still hold"

patterns-established:
  - "Each gate rule has its own fixture folder with a one-test-pair TRX; allowance variants ride in the case folder (allowance.json)"

requirements-completed: [KNOW-06, KNOW-09]

duration: ~15 min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 05: Full skip gate and v1.0.2 baseline Summary

**check-test-skips.ps1 now fails on zero results, failed results, unknown or case-variant prefixes, unknown decision IDs, decision skips outside `_V1` classes and pending skips outside the (empty) allowance, and the wiki records the 676 v1.0.2 methods as all Passed from a real run at the tag.**

## Performance

- **Duration:** ~15 min
- **Completed:** 2026-12-08T08:51Z
- **Tasks:** 2
- **Files modified:** 26 (1 script, 1 wiki page, 1 returns file, 23 fixture files)

## Accomplishments

- Gate rules: ordinal case-sensitive prefix match; `decision:OD<n>[,OD<m>]` with every ID in `AcceptedDecisionIds` and only on a class ending `_V1`; `pending:` needs `slice=<Slice>` inside `pendingAllowedSlices`; zero results, any non-Passed/NotExecuted outcome and an unparseable TRX each exit 1.
- TRX loading uses `XmlReader` with `DtdProcessing = Prohibit` and `XmlResolver = $null` (T-01-13).
- Per-suffix result counts (`_V1`, other) are appended to `GITHUB_STEP_SUMMARY` when set.
- Baseline: detached worktree of `v1.0.2` (`2eebb47`, SDK 10.0.404), `dotnet test -c Release` gave 782 results, all Passed (676 methods; Theory rows account for the difference). Worktree removed and pruned; tag hash unchanged.

## Task Commits

1. **Task 1 RED: fixtures** - `be32ca1` (test)
2. **Task 1 GREEN: full gate** - `f6683ae` (feat)
3. **Task 2: baseline page and returns** - `cd9e118` (docs)

## Verification

- `pwsh -NoProfile -File scripts/test-scripts.ps1`: "Script self-tests: 40 passed, 0 failed."
- Task 1 criteria: `grep -c OD13` = 0; `grep -c GITHUB_STEP_SUMMARY` = 3; `bad-*` folders = 10 (>= 7).
- Task 2 criteria: 676 baseline rows; Failed/Skipped rows = 0; `git worktree list | wc -l` = 1; `v1.0.2^{commit}` = 2eebb47f38baffb659e5f8f04015be5819737fe0.
- `scripts/lint-wiki.ps1 -AllowUnindexed`: 0 errors (65 pending-class warnings from the unmapped skeleton, expected).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing critical] Extra fixtures for behaviours without a listed folder**
- **Found during:** Task 1
- **Issue:** The behaviours list an unparseable TRX, an empty skip message and `decision:` with no ID, but `files_modified` named no folders for them.
- **Fix:** Added `bad-unparseable-trx`, `bad-empty-reason` and `bad-decision-no-id` so each KNOW-09 failure mode is a red fixture.
- **Files modified:** scripts/fixtures/check-test-skips/bad-unparseable-trx, bad-empty-reason, bad-decision-no-id
- **Commit:** be32ca1

**2. [Rule 1 - Bug] Two fixture expectations did not match the rule text**
- **Found during:** Task 1 GREEN run
- **Issue:** `bad-decision-on-v2-class` and `bad-empty-reason` expected output wording the script does not print.
- **Fix:** Adjusted the `ExpectedOutput` strings to the final rule wording.
- **Commit:** f6683ae

**Total deviations:** 2 auto-fixed. **Impact:** none on scope; fixture count is above the plan's minimum.

## Notes

- Index line and log entry (`ingest | v1.0.2 test baseline`) are in `returns/01-05-returns.md`; the batch merger applies them. `v1-baseline.md` is not in `index.md` until then (lint run with `-AllowUnindexed`).
- The scratch worktree lived in the session scratchpad, outside the repository.

## Known Stubs

None.

## Threat Flags

None.

## Self-Check: PASSED

- Files exist: scripts/check-test-skips.ps1, docs/wiki/behaviors/v1-baseline.md, returns/01-05-returns.md, all fixture folders.
- Commits exist: be32ca1, f6683ae, cd9e118.
