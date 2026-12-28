---
phase: 09-cutover
plan: 10
subsystem: docs
tags: [user-guide, german, v2, cutover]

requires:
  - phase: 09-cutover
    provides: the ten English guide pages for version 2 and the list of bold app names (09-09)
provides:
  - the ten German guide pages for the version 2 window
  - navigation title "Ein Spiel hinzufügen"
affects: [09-11 and later (release pack carries both guides)]

actuals:
  tokens: 26000
  basis: touched
  tasks: 2
  commits: 2
commits: 2
plan_head_before: 9c2fbeb7e60cde4a388745e761e27a1f3d638469
plan_head_after: 022c9fe1515a96e6f80b815016780bd3d6ed9eec

tech-stack:
  added: []
  patterns: []

key-files:
  created:
    - .planning/phases/09-cutover/deferred-items.md
  modified:
    - docs/userguide/de/docs/index.md
    - docs/userguide/de/docs/getting-started.md
    - docs/userguide/de/docs/how-to/back-up-your-saves.md
    - docs/userguide/de/docs/how-to/restore-a-save.md
    - docs/userguide/de/docs/how-to/add-a-game.md
    - docs/userguide/de/docs/how-to/change-the-backup-folder.md
    - docs/userguide/de/docs/how-to/move-to-a-new-pc.md
    - docs/userguide/de/docs/reference/games-list-format.md
    - docs/userguide/de/docs/reference/keyboard-shortcuts.md
    - docs/userguide/de/docs/reference/limitations.md
    - docs/userguide/de/zensical.toml

key-decisions:
  - "German guide: the SmartScreen words are those of a German Windows, with the English ones in brackets"
  - "German guide: the example date in 'Already backed up' is written as the app writes it on a German system (25 Nov. 2026)"

requirements-completed: []

coverage:
  - id: D1
    description: "Start, getting started, back up, restore and add a game in German describe version 2"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-10-PLAN.md (heading counts, navigation without Scan, Find games, Restore backup, zensical build)"
        status: pass
    human_judgment: true
    rationale: "Whether the German text says the same and reads naturally needs a native reader; the owner sees the pages at the checkpoint."
  - id: D2
    description: "Backup folder, new PC, games list format, shortcuts and limitations in German carry every limit of the English pages"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-10-PLAN.md (heading counts, no v1 bold names or Alt keys, data folder, both builds)"
        status: pass
      - kind: other
        ref: "scratch comparison per page: table rows, list items, link targets and bold app names against the English page"
        status: pass
    human_judgment: true
    rationale: "Counts show that nothing structural is missing, not that each sentence keeps its strength."
  - id: D3
    description: "Both guide sites build from clean folders and switch language from file://"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "python scripts/verify_help_pack_hrefs.py: checked 20 pages, no root-absolute hrefs, switcher resolvable"
        status: pass
      - kind: manual_procedural
        ref: "headless Edge on file://: limitations page, German to English and back"
        status: pass
    human_judgment: false

duration: about 6min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 10: German user guide for version 2 Summary

**The ten German guide pages follow the English ones heading by heading, with the app's names in English and
bold and a German gloss where the word needs one.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `044720d` | docs(09-10): rewrite the German guide pages for the daily tasks |
| 2 | `022c9fe` | docs(09-10): rewrite the German backup folder, new PC and reference pages |

Commit 2 also rewords one sentence of the backup page from task 1.

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | exit 0; `zensical build`: `No issues found`. Run again before commit 2 (tracer gate): exit 0 |
| Task 2 verify command | exit 0; both builds from clean site folders `No issues found`; `checked 20 pages across 2 site trees`, `OK: no root-absolute hrefs, switcher present and resolvable everywhere` |
| Language switch from disk | Both site folders copied to a scratch `help/en` and `help/de`; headless Edge clicked the switcher on the limitations page: German to English and English back to German, each time the same page in the other language |
| Table rows and list items per page | equal in both languages on all ten pages; link targets equal |
| Bold app names | every bold app name of the English page is on the German page |
| `dotnet build`, `dotnet test`, app start | not run (dispatch: the test gate of the orchestrator was running) |

Differences of the bold comparison, all intended: **Ctrl+Klick** and **Shift+Klick** for the English
"click"; the date form **25 Nov. 2026** in one example; **Weitere Informationen** and **Trotzdem ausführen**
(the German SmartScreen words, not tried on this PC).

## Errors found in the English pages

None. No English page was changed.

## Deviations from Plan

None. The plan was executed as written.

## Deferred Issues

The language switch replaces the first `/en/` or `/de/` in the page path, so an unpack folder of that name
would break it. Logged in `deferred-items.md`; no later plan is named for it (UNOWNED).

## Known Stubs

None.

## Issues Encountered

None.

## User Setup Required

None.

## Next Phase Readiness

Both guides describe version 2. REL-01 stays open while later plans list it.

## Self-Check: PASSED

Both task commits are ancestors of HEAD, the changed files exist and the coverage classifier reports no error.
