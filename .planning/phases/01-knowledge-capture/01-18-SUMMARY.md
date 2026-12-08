---
phase: 01-knowledge-capture
plan: 18
subsystem: testing
tags: [wiki, returns-merge, feature-inventory, ui-acceptance-script, unmapped-tests, invariants]

requires:
  - phase: 01-knowledge-capture
    provides: "returns of 01-09, 01-13, 01-14, 01-16 and 01-24; feature inventory and BHV-UI blocks from 01-12; merge check from 01-08"
provides:
  - "index.md carrying the 24 wave-5 pages (catalog, backup, restore, pitfalls, concepts, sources) and the UI acceptance script"
  - "log.md with the wave-5 merge entry, the producers' entries and the script entry"
  - "unmapped-v1-tests.md with 37 more classes ingested; only ServiceContractTests stays pending"
  - "verified_by lists of seven invariants, restore-ordering included"
  - "feature-inventory.md with 20 rows pointing at the engine pages first"
  - "behaviors/ui-acceptance-script.md: UIA-001 to UIA-053 covering all 43 active FI rows"
affects: [01-19, 01-20, 01-21]

actuals:
  tokens: 35370
  tasks: 3
  commits: 3
plan_head_before: e256fe4957e0b1f834362aceb5953ef0d3cf1c7e
plan_head_after: 96103b2e8ffdefdb93d4b7a1cb91937abe0890bb

tech-stack:
  added: []
  patterns:
    - "Merge by script over the returns text, then prove with check-returns-merged.ps1 before the lint"
    - "Behaviour page column names the engine page first and keeps the BHV-UI prose links"

key-files:
  created:
    - docs/wiki/behaviors/ui-acceptance-script.md
  modified:
    - docs/wiki/index.md
    - docs/wiki/log.md
    - docs/wiki/behaviors/unmapped-v1-tests.md
    - docs/wiki/behaviors/feature-inventory.md
    - docs/wiki/invariants/absent-versus-malformed-catalog.md
    - docs/wiki/invariants/destination-is-the-users-choice.md
    - docs/wiki/invariants/links-are-never-followed.md
    - docs/wiki/invariants/no-silent-failure.md
    - docs/wiki/invariants/restore-ordering.md
    - docs/wiki/invariants/save-folder-never-half-written.md
    - docs/wiki/invariants/untrusted-archive-limits.md

key-decisions:
  - "Retargeted inventory rows keep their BHV-UI prose links after the engine page, because the prose blocks still hold what the window adds"
  - "UIA-047 (unexpected failure) needs a diagnostic hook that v1 never had; it is recorded as blocked, not passed, when the v2 build lacks one"

requirements-completed: [KNOW-10, KNOW-06, KNOW-01]

coverage:
  - id: D1
    description: "Every line of the wave-5 returns is applied; the merge check reports 0 unmerged"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "pwsh .planning/phases/01-knowledge-capture/check-returns-merged.ps1 -Merger 01-18 prints 'Returns merge check (01-18): 5 file(s), 502 line(s) checked, 0 unmerged.'"
        status: pass
    human_judgment: false
  - id: D2
    description: "45 of 46 v1 classes read Status: ingested; strict lint reports 0 errors"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -c '^Status: pending$' unmapped-v1-tests.md prints 1; pwsh scripts/lint-wiki.ps1 prints 'Wiki lint: 0 error(s), 18 warning(s).'"
        status: pass
    human_judgment: false
  - id: D3
    description: "Feature-inventory rows name the engine pages that hold their behaviour"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "20 rows changed; lint 0 errors; restore-swap.md and restore-safety-backup.md present; 3 deferred rows unchanged"
        status: pass
    human_judgment: true
    rationale: "Which rows an engine page 'holds' is a judgement; FI-004, FI-005, FI-011, FI-012 and other UI-only rows keep prose links only"
  - id: D4
    description: "The UI acceptance script covers every active FI ID and no deferred one"
    requirement: "KNOW-10"
    verification:
      - kind: other
        ref: "comm of active FI IDs against Covers lines prints 0 uncovered; no Covers line names FI-044 to FI-046; 53 UIA items"
        status: pass
    human_judgment: true
    rationale: "Whether the steps and expected texts are adequate is signed off by a human in plan 01-21"

duration: 40min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 18: Wave-5 merge, inventory retarget and UI acceptance script Summary

**Wave 5's returns (01-09, 01-13, 01-14, 01-16, 01-24) merged at 502 lines, 0 unmerged; 20 inventory rows point at the engine pages; a 53-item UI acceptance script covers all 43 active functions.**

## Performance

- **Duration:** about 40 min
- **Completed:** 2026-12-08T21:10:00Z
- **Tasks:** 3
- **Files modified:** 12 (one created)

## Accomplishments

- 24 index lines added (2 catalog, 2 backup, 3 restore, 5 pitfalls, 6 concepts, 6 sources), sorted by link target; log entries added newest first with a `merge | wave 5 returns` entry.
- 37 classes set to `Status: ingested` (`GameCatalogTests`, `BackupServiceTests`, `RestoreServiceTests` and the 34 view-model, coordinator and leaf classes); the 34 classes' rows from 01-16 applied verbatim. Only `ServiceContractTests` stays pending, for 01-20.
- `verified_by` filled for seven invariants (`restore-ordering` now 16 IDs); `no-registry` has no wave-5 link and stays empty.
- 20 feature-inventory rows now name the catalog, backup, restore, status, scan or bulk page first; IDs, Function, Where in v1 and Status are unchanged.
- `ui-acceptance-script.md`: 53 items in walk order (startup, games list file, status, backup, bulk runs, restore, scan and add game, dialogs, scaling and theme), each with its own precondition; busy-gating items (UIA-022, UIA-023, UIA-027, UIA-040) name the running operation and the disabled actions.

## Task Commits

1. **Task 1: Merge wave-5 returns** - `b8b32b7` (docs)
2. **Task 2: Retarget feature-inventory links to the engine pages** - `8cd9e8a` (docs)
3. **Task 3: UI acceptance script** - `96103b2` (docs)

**Plan metadata:** committed separately (docs: complete plan).

## Final lint and state report

- Strict lint (no `-AllowUnindexed`): `Wiki lint: 0 error(s), 18 warning(s).` (was 12 errors after 01-17).
- Remaining warnings: `no-registry` empty `verified_by` (no returns cover it), `ServiceContractTests` pending (01-20), 16 citation warnings in `concepts/layout-generators.md` (bare file names with no path; plan 01-03 file, not in this list).
- With `-ExitGate on` the lint turns warnings into errors: 17 (16 layout-generators citations plus `ServiceContractTests` pending; the `no-registry` warning has no exit-gate error). Not this plan's to close; 01-20 and 01-21 own the pending class, and the citations need a fix in `concepts/layout-generators.md`.
- `docs/wiki/log.md` header lists `merge`; `docs/wiki/about.md` lists `create` but not `merge`. Left as is: `about.md` is not in this plan's file list.

## Deviations from Plan

None - plan executed exactly as written. Two small additions inside the plan's own files: the `feature-inventory.md` intro paragraph (which said 01-18 "retargets" rows) was reworded to describe the finished state and link the script, and the `Covers` coverage is by 53 items rather than the minimum 20.

## Issues Encountered

- A Bash call that started with an empty `python3` heredoc hung and was backgrounded; it changed nothing. The index and log edits were redone from a script file.
- Git prints an LF-to-CRLF warning on the wiki files (`.gitattributes` `* text=auto`); the working tree is clean after each commit.

## Known Stubs

None. UIA-047 depends on a v2 diagnostic hook that does not exist yet; the item says so and is to be recorded as blocked if the hook is missing.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- 01-19 and 01-20 can run; 01-20 ingests `ServiceContractTests`, 01-21 merges their returns and runs the exit gate.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*

## Self-Check: PASSED

- Commits `b8b32b7`, `8cd9e8a` and `96103b2` are ancestors of HEAD; none deleted a file.
- `docs/wiki/behaviors/ui-acceptance-script.md` exists with 53 `### UIA-` items.
- Acceptance criteria: 1 pending class; merge entry present; `concepts/archive-naming.md` indexed; merge check prints `, 0 unmerged.`; `restore-swap.md` linked; 4 `deferred (2026-12-07)` mentions (3 rows plus the intro); at least 20 UIA items; strict lint 0 errors; no Covers line names a deferred ID.
