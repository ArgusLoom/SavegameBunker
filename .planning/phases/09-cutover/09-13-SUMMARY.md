---
phase: 09-cutover
plan: 13
subsystem: release
tags: [cutover, uat, decisions, history]
status: complete
requires:
  - phase: 09-cutover
    provides: 09-UAT.md and the packed download (09-12)
provides:
  - the owner's results and decisions in 09-UAT.md
  - the local branch cutover/main-candidate with seven commits
affects: [09-14 merge, 09-15 release]
key-decisions:
  - "Option C: seven packages without .planning/, which is local only after 2.0.0"
  - "A neutral name replaces the owner's first name in the six older packages"
  - "A security note for 1.0.2 is published together with 2.0.0"
requirements-completed: []
completed: 2026-12-29
---

# Phase 9 Plan 13: Owner's re-run, decisions and the history for main Summary

The owner accepted the download of `56e47d0` in all eight steps, answered part B, and the approved history exists locally as `cutover/main-candidate`.

## What changed in this plan

- A warning for a backup that is too large to be restored; the hardware wording and the release date 2027-01-01.
- No tracked document outside `.planning/`, except the section on the planning workflow in `CLAUDE.md`, mentions that folder.
- Two code reviews and two security audits; every blocker and warning fixed, details in `09-13-NOTES.md`. The reports of the second round stay local until the release. The fixes of `56e47d0` themselves had no further review.
- The README shows the dark picture (owner's wish in A7).

## Owner's re-run

A1 to A8 passed on 2026-12-29. A1 needed its last step twice: the first time nothing was saved, and the log shows no attempt. A4 has one remark: Esc did not close the "…" menu; the owner accepts it, and it is in `WISHLIST.md`.

## The seven packages

| Commit | Subject |
|---|---|
| c3446f7 | docs: write down what version 1 does and pin it with an acceptance suite |
| eb6eb29 | feat: set up the version 2 projects, their contracts and the approved design |
| 134b909 | feat: load, seed and save the games list without losing a hand edit |
| a22e83f | feat: back up, judge and restore saves in the new engine |
| c24a200 | feat: add the new window with progress, cancel, recovery, settings and a log |
| 170d2c8 | feat: add the remaining dialogs, themes, shortcuts and scaling |
| a927d68 | feat: replace version 1 with version 2.0.0 |

Source `e131b2c`, candidate `a927d68`.

## Checks

- Gate on the source commit: Acceptance 423 passed, App 1436, Core 1573, 0 failed; build 0 warnings; wiki lint 0/0. CI `test` green, release dry run green.
- The candidate built from a fresh clone with 0 errors and warnings as errors. The first six trees are those of a trial in which each was built. The full suites ran on a trial of the last package, which differs from the candidate in the README line only.
- No package holds `.planning/`, the owner's first name or a co-author line.

## Deviations from Plan

- The tree of the candidate is not identical to that of the source commit (owner's decision B1), so the verify clause that compares both hashes does not hold. The file by file comparison shows `.gitignore` only.
- The two drift checks of the workflow (`verify-codebase-drift`, `ui-safety-gate`) report "block". They ask for a new codebase map and for a UI-SPEC in the phase folder; the UI-SPEC is `docs/UI-SPEC.md`. Not acted on.

## Self-Check: PASSED
