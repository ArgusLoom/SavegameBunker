---
phase: 05-restore
plan: 11
subsystem: restore-exit
tags: [restore, phase-exit, skip-gate, spec, decisions, wiki, requirements]

requires:
  - phase: 05-restore
    provides: "05-01 to 05-10: the v2 restore, its recovery, the crash sweeps and the drill"
provides:
  - "Empty pending-slice allowance; Phase 5 exit figure 354 of 357 _V2 results"
  - "SPEC.md section 4, docs/DECISIONS.md, CLAUDE.md and the wiki describe the v2 restore"
  - "STATE.md owner assumptions and UI-SPEC follow-ups E1 to E9"
  - "RST-01 to RST-07 and RST-09 to RST-13 marked complete"
affects: [phase-07 recovery cards and restore copy, phase-09 cutover]

actuals:
  tokens: 16600
  tasks: 3
  commits: 3
plan_head_before: d4015de9317fd0f93a498c1e4d575d319fd43e90
plan_head_after: 7b90c27a9993c6ce2938e09f196d9b9dd04cd2c9

tech-stack:
  added: []
  patterns: []

key-files:
  created:
    - .planning/phases/05-restore/05-11-SUMMARY.md
  modified:
    - scripts/skip-allowance.json
    - SPEC.md
    - docs/DECISIONS.md
    - CLAUDE.md
    - docs/wiki/invariants/restore-ordering.md
    - docs/wiki/pitfalls/folder-swap-on-windows.md
    - docs/wiki/index.md
    - docs/wiki/log.md
    - .planning/STATE.md
    - .planning/ROADMAP.md
    - .planning/REQUIREMENTS.md
    - .planning/phases/05-restore/05-VALIDATION.md

key-decisions:
  - "The Phase 5 exit figure is 354 of 357, as the skip gate prints it; the 355 of 358 that STATE.md carried since e6a455e does not match a run of the same acceptance sources"
  - "The wiki pages update last_verified, not an updated key, which the wiki rules do not have"
  - "The D-01 row of docs/DECISIONS.md carries the full step list, so four documents state the order in the same words"

requirements-completed: [RST-01, RST-02, RST-03, RST-04, RST-05, RST-06, RST-07, RST-09, RST-10, RST-11, RST-12, RST-13]

coverage:
  - id: D1
    description: "The whole solution on Windows and the Linux leg pass with an empty pending allowance"
    verification:
      - kind: integration
        ref: "dotnet test SavegameBunker.sln -c Release + scripts/check-test-skips.ps1 (-MinV1Results 1 -MinV2Results 1); scripts/test-linux-leg.ps1"
        status: pass
    human_judgment: false
  - id: D2
    description: "SPEC.md, docs/DECISIONS.md, CLAUDE.md and the wiki describe the built restore"
    verification:
      - kind: other
        ref: "Task 2 grep gates, step-list comparison over the four files, scripts/lint-wiki.ps1"
        status: pass
    human_judgment: true
    rationale: "The gates check phrases and structure; whether the prose describes the behaviour correctly is a reading judgement"
  - id: D3
    description: "Owner assumptions, follow-ups and requirement statuses recorded"
    verification:
      - kind: other
        ref: "Task 3 grep gates and the BHV-RESTORE trace loop"
        status: pass
    human_judgment: true
    rationale: "The planner defaults need the owner's confirmation"
  - id: D4
    description: "Manual rows of 05-VALIDATION.md (OneDrive-redirected folder, elevated directory symlinks, cloud placeholder, volume mount point)"
    verification: []
    human_judgment: true
    rationale: "Needs a real OneDrive client, elevation or a spare volume; none was run"

duration: 10min
completed: 2026-12-16
status: complete
---

# Phase 5 Plan 11: Phase exit Summary

The pending-slice allowance is empty and the full chain passes with it: 354 of 357 `_V2` results on Windows and 315 of
357 on the Linux leg, the rest platform skips, none pending, none failed, V1 still green.

## Commits

| Task | Commit | Content |
| ---- | ------ | ------- |
| 1 | `a5b0c20` | Empty skip allowance, exit figure in STATE and ROADMAP, validation statuses, volume mount point row |
| 2 | `b14d364` | SPEC section 4, decision rows, CLAUDE.md restore order, wiki |
| 3 | `7b90c27` | Owner assumptions, E1 to E9, IN-04 done, ROADMAP goal, twelve requirements |

## Exit figure

At `d4015de` plus the empty allowance:

| Leg | Results | Passed | Skipped | Failed | V2 progress |
| --- | ------- | ------ | ------- | ------ | ----------- |
| Windows (whole solution) | 2294 | 2235 | 59 | 0 | 354 of 357 |
| Linux (Docker, Core and Acceptance) | 1782 | 1670 | 112 | 0 | 315 of 357 |

- Per project on Windows: App 131 passed, 8 skipped; V1 348, 25; Acceptance 417, 6; Core 1339, 20.
- The three `_V2` skips on Windows are `platform: symlink privilege not held`.
- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Gate output: `TestResults/05-11-gate.txt` (untracked).
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- CI is green on `0e20f9f`. The three commits of this plan are not pushed, so CI has not run them.

## Freeze check

`git diff --stat 686da7f..HEAD -- legacy tests/SavegameBunker.Acceptance.V1 .github ':!legacy/CLAUDE.md'` is empty. No
`timeout-minutes` value was raised.

The freeze paths do not cover the shared contracts, and one of them did change in Phase 5.
`tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs` was edited by plan 05-07's follow-up commits:

- `b92717c` skips BHV-RESTORE-019 on Linux (`platform: file-lock`); the commit records it as an owner exception to the
  contract freeze.
- `c82e890` and `83f5786` change the arrangement of BHV-RESTORE-026 (a changed save, and deny-create instead of
  deny-read on the archive folder). Neither commit records an owner approval.

## Edge ledger

22 items: 16 authored as truths, 6 flagged assumptions.

| # | Requirement | Category | Plan | Kind |
| - | ----------- | -------- | ---- | ---- |
| 1 | RST-07 | unclassified | 05-01 | flagged |
| 2 | RST-06 | unclassified | 05-02 | flagged |
| 3 | RST-12 | boundary | 05-03 | truth |
| 4 | RST-12 | precision | 05-03 | truth |
| 5 | RST-12 | idempotency | 05-03 | truth |
| 6 | RST-12 | concurrency | 05-03 | truth |
| 7 | RST-01 | unclassified | 05-04 | flagged |
| 8 | RST-02 | concurrency | 05-04 | truth |
| 9 | RST-05 | empty | 05-04 | truth |
| 10 | RST-05 | encoding | 05-04 | truth |
| 11 | RST-03 | adjacency | 05-05 | truth |
| 12 | RST-03 | empty | 05-05 | truth |
| 13 | RST-03 | ordering | 05-05 | truth |
| 14 | RST-13 | unclassified | 05-06 | flagged |
| 15 | RST-04 | idempotency | 05-07 | truth |
| 16 | RST-04 | concurrency | 05-07 | truth |
| 17 | RST-09 | unclassified | 05-09 | flagged |
| 18 | RST-10 | unclassified | 05-09 | flagged |
| 19 | RST-03 | concurrency | 05-10 | truth |
| 20 | RST-11 | adjacency | 05-10 | truth |
| 21 | RST-11 | empty | 05-10 | truth |
| 22 | RST-11 | ordering | 05-10 | truth |

## RST-03 clause trace

All classes are in `tests/SavegameBunker.Core.Tests/Restore` unless named otherwise.

| Clause | Class | BHV id |
| ------ | ----- | ------ |
| Own extractor and sibling staging | `RestoreJournalOrderTests` | BHV-RESTORE-077 |
| Refused entries | `RestoreArchiveInspectorTests` | BHV-RESTORE-082 |
| `.savegamebunker/` skipped | `RestoreEngineTests` | BHV-RESTORE-070 |
| Supported manifest version | `RestoreArchiveInspectorTests` | BHV-RESTORE-083 |
| Broken v2 manifest fails closed | `RestoreArchiveInspectorTests` (083, 084); `ArchiveStoreTests` and `ArchiveVerifierTests` in `Backup` | BHV-RESTORE-083, 084, BHV-BACKUP-253, 271 |
| Game identity | `RestoreEngineTests`, `RestoreArchiveInspectorTests` | BHV-RESTORE-130, 088 |
| Unique Windows-style destination paths | `RestoreArchiveInspectorTests` | BHV-RESTORE-082 |
| Exact membership | `RestoreArchiveInspectorTests` | BHV-RESTORE-083 |
| Times from the manifest | `RestoreEngineTests` | BHV-RESTORE-070, 134 |

The restore rows 083 and 084 cover an unsupported version and unreadable or corrupt archives. Unparsable manifest JSON
has no restore-level row; it is proven at the shared manifest reader, which the inspector calls
(BHV-BACKUP-253, 271).

## Review finding trace

| Finding | Subject | BHV ids |
| ------- | ------- | ------- |
| 1 | Saves written after the safety copy | BHV-RESTORE-131, 129, 139, 147 |
| 2 | Manifest game identity | BHV-RESTORE-130, 088, 140 |
| 3 | Legacy verification | BHV-RESTORE-086 |
| 4 | Unflushed extraction and a trusted R3 | BHV-RESTORE-064, 141 |
| 5 | Rows with no choice block a game | BHV-RESTORE-049, 119 |
| 6 | Aside delete without a fresh proof | BHV-RESTORE-049, 139, 146, 148 |

Every BHV-RESTORE id in both tables is carried by a test (the Task 3 verify loop).

The review's own note (`05-REVIEWS.md`): it is "not a true cross-AI review". The only reviewer was the same model family
as the planner, and "the owner decides whether this review suffices or a second-family review runs first". The phase has
been executed since; the question is open.

## Owner sign-offs still open

None of these was approved on the owner's behalf.

1. Confirm the 26 planner defaults in STATE.md "Owner assumptions (Phase 5)" (each has a `docs/DECISIONS.md` row).
2. Decide whether a second-family review of the restore is still wanted.
3. Run the manual rows of `05-VALIDATION.md`: OneDrive-redirected save folder, directory symlinks elevated, cloud
   placeholder folder, volume mount point inside a save folder.
4. Accept the two arrangement changes to the BHV-RESTORE-026 contract row (`c82e890`, `83f5786`).

## Deviations from Plan

**1. [Rule 1 - Bug] STATE.md carried a wrong acceptance figure**
- **Found during:** Task 1
- **Issue:** STATE.md read "355 of 358"; the gate prints 354 of 357, and the acceptance sources are unchanged since the
  commit that figure names. Every earlier exit also counts 357.
- **Fix:** replaced with the gate's figure. Commit `a5b0c20`.

**2. [Rule 1 - Bug] SPEC "Known limits" still announced restore verification as future work**
- **Found during:** Task 2
- **Fix:** states the v2 CRC-32 check of legacy archives, and adds the limits without an undo, without bulk restore and
  with the archive caps on safety copies. Commit `b14d364`.

**3. [Accuracy] STATE.md open design point on safety-archive verification marked settled (full)**
- Commit `7b90c27`.

**4. [Small additions]** `docs/DECISIONS.md` has one extra row for the CI-timeout owner decision in "Build and
dependencies". The wiki index line of the swap page also names BHV-RESTORE-060 to 064 and 100 to 105, which were
missing.

**5. [Tool behaviour] ROADMAP phase status**
- Task 3 set the Phase 5 plan line to "11/11 plans complete". `gsd-tools roadmap update-plan-progress` rewrote it to
  "11/11 plans executed" and keeps the phase "In Progress" until the phase is verified. The tool's wording is kept.

No product code and no test code changed.

## Scope statements

No bulk restore API (D-09). The backup-row note "your saves from before the restore" is session-only (D-06). A completed
swap has no undo. The recovery prompt UI is Phase 7 (RST-08). `legacy/` stays until Phase 9 (D-10). No Phase 6 file was
edited.

## Known Stubs

None.

## Threat Flags

None. T-05-29 (no user path in the committed documents), T-05-30 (empty allowance) and T-05-SC (no package added) are
in place.

## Authentication Gates

None.

## Self-Check: PASSED

- Commits `a5b0c20`, `b14d364`, `7b90c27` are ancestors of HEAD.
- `05-11-SUMMARY.md` and `TestResults/05-11-gate.txt` exist.
