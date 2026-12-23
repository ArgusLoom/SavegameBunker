---
phase: 08-remaining-ui
plan: 17
subsystem: documentation
tags: [wiki, acceptance-script, pitfalls]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "Every Phase 8 surface as built (08-01 to 08-16)"
provides:
  - "UIA-010, 035 to 043, 049, 050, 051 and 053 describe the built window; no item of the script is marked Phase 8"
  - "The UI pitfall pages name the tests of the Phase 8 dialogs or carry a dated deferral"
affects: [08-18]

requirements: [APP-13, APP-14]
requirements-completed: []
plan_head_before: 1d1f23212333a565bfeeb5453d3708d11be6e7bf
plan_head_after: fa1705bd9d67cda87c0489e2c83f2e41b2c77939
commits: 1
actuals:
  tokens: 7700
  tasks: 1
  commits: 1

key-files:
  modified:
    - docs/wiki/behaviors/ui-acceptance-script.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/index.md
    - docs/wiki/log.md
    - docs/wiki/pitfalls/ui-busy-gating.md
    - docs/wiki/pitfalls/ui-dialog-thread-marshalling.md
    - docs/wiki/pitfalls/ui-progress-on-the-thread-pool.md
    - docs/wiki/pitfalls/ui-readonly-grid-bindings.md
    - docs/wiki/pitfalls/ui-silent-resource-failures.md

key-decisions:
  - "UIA-035 gets the D-02 refusal by two safe ways: a test journal file for 'can't be deleted right now', and a restore ended during extraction with the save folder renamed for 'a restore is unfinished'"
  - "UIA-004, 014, 032, 048 and 066 were corrected too, although the plan did not list them: their sentences about missing surfaces were false"

coverage:
  - id: D1
    description: "The acceptance script has steps and window texts for every Phase 8 surface"
    requirement: "APP-13"
    verification:
      - kind: other
        ref: "Plan verify command (two greps and scripts/lint-wiki.ps1), exit 0"
        status: pass
    human_judgment: true
    rationale: "Only the owner runs the script and marks an item passed (T-08-32)"
  - id: D2
    description: "Each pitfall checklist line about a Phase 8 dialog names a test or a dated deferral"
    requirement: "APP-14"
    verification:
      - kind: other
        ref: "Every newly cited test method was found in its test class"
        status: pass
    human_judgment: false

duration: about 20min
completed: 2026-12-23
---

# Phase 8 Plan 17: The acceptance script and the pitfall pages for Phase 8

The acceptance script now describes the window Phase 8 built, and the five UI pitfall pages say which tests hold their checklists for the new dialogs.

## Commits

| Hash | Subject |
|------|---------|
| fa1705b | docs(08-17): the acceptance script and the pitfall pages cover the surfaces of Phase 8 |

## Verification

- Plan verify command: both counts 0, `Wiki lint: 0 error(s), 0 warning(s).`, exit 0. The first run failed with one lint error, because the new log entry had landed inside the preamble of `log.md`; the entry was moved and the run repeated.
- No test run: documentation only, nothing under `src/` or `tests/` changed.
- Every quoted string of the rewritten items was compared with `Strings.resx` by a script. The quotes that match no whole string are typed test values ("Delta test", "hi-fi") and parts of a longer string ("folder found").
- Spot check of five quotes against `Strings.resx`: `Delete_Title` "Delete the backup from {0}?", `Remove_Body` "Nothing is deleted. The saves stay in {0} and the backups stay in {1}.", `Drop_Overlay` "Drop to add this save folder as a game", `Find_Progress` "{0} of {1} known games checked · {2} found so far", `About_GuideOnline` "Opened the online user guide — no offline copy was found next to the SavegameBunker executable.".
- A search of the added wiki lines for the Windows profile folder name returned nothing (T-08-38).
- No item is marked as passed (T-08-32). UIA-047 keeps its open owner question.

## Open and unverified

- No item of the script was run in the app. The steps are written from the code, the tests and the behaviour entries.
- UIA-035 steps 5 to 8 rest on reading `RestoreRecoveryTable` (a journal with the save folder renamed gives a question, with it in place a silent cleanup). Owner check.
- UIA-039 (real drag from Explorer), UIA-038 and UIA-049 (real browser start) and UIA-053 (real change of the Windows theme) are owner checks.
- UIA-040 to 043 use the real known-game locations of the PC. The items say how to make a test hit and not to back up, restore or delete a real game.
- The "Left out" row of Find games cannot appear with the bundled table; UIA-042 names its test.
- Dated deferrals in the pitfall pages: no forced exception inside the Phase 8 flows with a comparison of the commands (busy gating); no test that unticks a Find games hit, opens and closes a row and reads the tick (read-only grid bindings).

## Deviations from Plan

**1. [Rule 1] Stale sentences outside the listed items**
- UIA-004 and UIA-014 said the first-run buttons and "Add game…" are disabled; UIA-048 said About has no guide link; UIA-032 and UIA-066 did not name the delete button of a backup.
- Corrected in the same commit.

**2. UIA-056 left as it is**
- Its precondition ("end the application process during the swap") is hard to meet by hand. Recorded in `deferred-items.md`.

No defect of the window was found.

## Self-Check: PASSED

- The ten files listed above are in commit `fa1705b`; the commit is an ancestor of HEAD.
