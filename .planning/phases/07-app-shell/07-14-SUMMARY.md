---
phase: 07-app-shell
plan: 14
subsystem: ui
tags: [wpf, uat, owner-acceptance, real-app]
status: complete

requires:
  - phase: 07-app-shell
    provides: "The window as built in 07-01 to 07-13"
  - phase: 08-remaining-ui
    provides: "Add game, so that the window can be tried with real data"
provides:
  - "07-UAT.md with every result: 126 passed, 2 not possible on this PC, 0 pending"
  - "The owner's acceptance of the window, 2026-12-28"
affects: [09-cutover]

requirements: [APP-03, APP-08, APP-11, RST-08]
requirements-completed: [APP-03, APP-08, APP-11, RST-08]

key-decisions:
  - "The owner delegated the test runs on 2026-12-28; results run by Claude say so in 07-UAT.md, and every acceptance and decision is the owner's own"
  - "Cases 7 and 9 are not possible: the PC has no OneDrive client and Documents is not redirected"
  - "The unexpected-error dialog says Open log folder (OP-07); every other recommendation and all draft texts are confirmed"
  - "The proposed App architecture lines are in CLAUDE.md (PA-25)"

completed: 2026-12-28
---

# Phase 7 Plan 14: Owner acceptance Summary

**The owner accepted the window on 2026-12-28. 07-UAT.md holds 126 passed results and 2 that this PC cannot run.**

## Tasks

| Task | State |
|------|-------|
| 1 Gate and owner file | done, `b0b76f3` |
| 2 Restore cases 9, 10 and 7 | done: case 10 pass, cases 9 and 7 not possible (no OneDrive) |
| 3 Window, start time, v1 folder, assumptions | done: accepted |

## Measured

- Start with 100 games, Release, five starts: 511, 517, 448, 473, 471 ms (target 1000 ms). One start with 250 games took 1330 ms; no target covers it.
- A copy of a real v1 backup folder: 30 games, 34 backups, all listed; two restores equal to their archives.

## Deviation from the plan

The plan says that no agent runs a case. The owner changed that on 2026-12-28. Claude ran the steps in the real app with real mouse and keyboard input and test data.

## Found and fixed

| Find | Commit |
|------|--------|
| About changed its height | `d86eb07` |
| The snackbar did not stand out (owner's wish) | `079a7f6` |
| Cancel was lost while the progress moved | `133dd54` |
| Esc and Enter did nothing after the Windows folder picker | `86e1865` |
| A locked backup was reported as a failed write of the new file | `86e1865` |
| Two Tab stops showed no focus | `86e1865` |
| A disconnected backup drive read "No backups yet" | `86e1865` |
| "Show details" opened the log folder | `52b98c1` |

## Known and not changed

- "Reopen last games list" does not notice a file that is deleted while the window is open.
- A partial backup has no mark in its row of the Backups card; the restore question warns.
- Screen readers: the title bar buttons have no names, the games list ignores a selection made through UI Automation, and after a Refresh the Restore buttons were missing from the UI Automation tree until another game was selected.
- A backup leaves out a volume mounted inside the save folder and does not say so (SPEC: links are not followed).
- Once, on a busy machine, closing gave up on writing the settings: the window place of that run was lost, a hidden `.settings.json.<id>.tmp` stayed, and the log had no line about it.
- Once, a bulk backup of one game ran 3 seconds after a start without a click by the script. Not reproduced; a click by the owner in the reminder is possible.
- `BackupFolderChooserTests.A_games_list_changed_while_the_dialog_was_open_names_the_act_shows_the_new_list_and_runs_no_backup` failed once in a whole local run and passed in every later run, CI included. Cause unknown.
