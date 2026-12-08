---
phase: 01-knowledge-capture
plan: 17
subsystem: testing
tags: [wiki, returns-merge, index, log, unmapped-tests, invariants]

requires:
  - phase: 01-knowledge-capture
    provides: "returns files of 01-10, 01-11, 01-12 and 01-15; check-returns-merged.ps1 from 01-08"
provides:
  - "index.md carrying the 11 behaviour pages of wave 4 (backup, scan, status, bulk, feature inventory, UI)"
  - "log.md carrying the merge entry and the producers' ingest and create entries"
  - "unmapped-v1-tests.md with KnownGamesScannerTests, BackupComparerTests, SaveStatusScannerTests and BulkRunRulesTests ingested; BackupServiceTests pending with four rows"
  - "verified_by lists of partial-archive-is-named, links-are-never-followed and no-silent-failure"
affects: [01-18, 01-21, 01-24]

actuals:
  tokens: 1500
  tasks: 1
  commits: 1
plan_head_before: 567c5365a610e16a96254a54950969f47de7a871
plan_head_after: 29217dcb4cc510efb15e198033c173f33d18311e

tech-stack:
  added: []
  patterns:
    - "Merge by script over the returns text, then prove with check-returns-merged.ps1 before the lint"

key-files:
  created: []
  modified:
    - docs/wiki/index.md
    - docs/wiki/log.md
    - docs/wiki/behaviors/unmapped-v1-tests.md
    - docs/wiki/invariants/partial-archive-is-named.md
    - docs/wiki/invariants/links-are-never-followed.md
    - docs/wiki/invariants/no-silent-failure.md

key-decisions:
  - "Wave-5 pages (01-09, 01-13, 01-14, 01-16) stay unindexed here; their returns belong to 01-18, so the strict lint cannot reach 0 errors in this plan"

requirements-completed: [KNOW-01]

coverage:
  - id: D1
    description: "Every line of the wave-4 returns is applied; the merge check reports 0 unmerged"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "pwsh .planning/phases/01-knowledge-capture/check-returns-merged.ps1 -Merger 01-17 prints 'Returns merge check (01-17): 4 file(s), 42 line(s) checked, 0 unmerged.'"
        status: pass
    human_judgment: false
  - id: D2
    description: "Four classes read Status: ingested and BackupServiceTests stays pending"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -A3 over unmapped-v1-tests.md: KnownGamesScannerTests, BackupComparerTests, SaveStatusScannerTests, BulkRunRulesTests ingested; BackupServiceTests pending"
        status: pass
    human_judgment: false
  - id: D3
    description: "Strict lint reports 0 errors after this plan"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "pwsh scripts/lint-wiki.ps1 prints 'Wiki lint: 12 error(s), 60 warning(s).'; all 12 are 'page is not linked from index.md' for wave-5 pages"
        status: fail
    human_judgment: true
    rationale: "The 12 errors come from pages whose returns plan 01-18 merges; the orchestrator forbade merging them here. 01-18's own strict-lint criterion closes the gap."

duration: 12min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 17: Wave-4 returns merge Summary

**Wave 4's returns (01-10, 01-11, 01-12, 01-15) merged into the index, log, unmapped list and three invariants' `verified_by`, proven by the merge check at 42 lines, 0 unmerged.**

## Performance

- **Duration:** 12 min
- **Completed:** 2026-12-08T18:08:00Z
- **Tasks:** 1
- **Files modified:** 6

## Accomplishments

- 11 index lines added to the `behaviors` folder, sorted by page name.
- Log entries added newest first: `merge | wave 4 returns` on top, then the producers' entries in returns-file order (01-10, 01-11, 01-12 twice, 01-15).
- `KnownGamesScannerTests`, `BackupComparerTests`, `SaveStatusScannerTests` and `BulkRunRulesTests` set to `Status: ingested`; the one `SaveStatusScannerTests` row and the four `BackupServiceTests.DescribeVerificationFailure_*` rows applied verbatim. `BackupServiceTests` stays pending.
- `verified_by` filled for `partial-archive-is-named` (6 IDs), `links-are-never-followed` (3) and `no-silent-failure` (10), deduplicated and sorted.

## Task Commits

1. **Task 1: Merge wave-4 returns** - `29217dc` (docs)

**Plan metadata:** committed separately (docs: complete plan).

## Files Created/Modified

- `docs/wiki/index.md` - 11 behaviour lines
- `docs/wiki/log.md` - merge entry plus 5 producer entries
- `docs/wiki/behaviors/unmapped-v1-tests.md` - four classes ingested, five rows
- `docs/wiki/invariants/partial-archive-is-named.md`, `links-are-never-followed.md`, `no-silent-failure.md` - `verified_by` lists

## Decisions Made

- Wave-5 returns are not merged here, per the orchestrator's instruction; see the deviation below.

## Deviations from Plan

### Unmet plan criterion

**1. [Plan defect - sequencing] Strict lint does not reach 0 errors**
- **Found during:** Task 1 verification
- **Issue:** The plan's verify step and truth require `Wiki lint: 0 error(s),`. The lint reports 12 errors, all `page is not linked from index.md`: `behaviors/catalog-load.md`, `catalog-save.md` (01-09), `backup-overlap.md`, `backup-size-and-progress.md` (01-13), `restore-limits.md`, `restore-safety-backup.md`, `restore-swap.md` (01-14) and five `pitfalls/ui-*.md` pages (01-16). Their returns map to merger 01-18 in `check-returns-merged.ps1` and CONVENTIONS section 7, and the dispatch told this plan to merge only wave 4's returns. Zero errors come from wave-4 pages or from the lines this plan applied.
- **Fix:** None applied. Merging those returns would take 01-18's job and cross the dispatch scope. 01-18's merge task runs the same strict lint and merges exactly these pages.
- **Impact:** The `&&` chain in the plan's `<automated>` verify fails at the lint step, though the merge check passes. The remaining three acceptance criteria and the first two truths pass.

**Total deviations:** 1 (plan sequencing, not auto-fixed). **Impact:** closes when 01-18 merges.

## Issues Encountered

- Carried points, state only: `docs/wiki/log.md` header lists `merge` while `about.md` lists `create` and not `merge`; `about.md` is not in this plan. `invariants/restore-ordering.md` still has an empty `verified_by`; the restore returns are 01-18's.
- Git prints an LF-to-CRLF warning on the six files (`.gitattributes` `* text=auto`); the working tree is clean after the commit.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- 01-18 can merge wave 5's returns (01-09, 01-13, 01-14, 01-16, 01-24); that clears the 12 lint errors and fills the remaining invariants.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*

## Self-Check: PASSED

- Commit `29217dc` is an ancestor of HEAD; no file deleted by it.
- Acceptance criteria 1 to 4 pass (KnownGamesScannerTests ingested, BackupServiceTests pending, merge entry present, `, 0 unmerged.` printed).
- Plan verification: merge check passes; strict lint fails with the 12 wave-5 index errors listed above.
