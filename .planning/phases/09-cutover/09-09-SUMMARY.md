---
phase: 09-cutover
plan: 09
subsystem: docs
tags: [user-guide, english, v2, cutover]

requires:
  - phase: 09-cutover
    provides: SPEC.md as one version 2 text (09-06, 09-07), README.md for version 2 and the version 2 screenshot (09-08)
provides:
  - the ten English guide pages for the version 2 window
  - navigation title "Add a game"
  - the list of bold names with their keys in Strings.resx, for the German guide
affects: [09-10 (German guide; same page set, same structure, bold names by key)]

actuals:
  tokens: 52000
  basis: touched
  tasks: 2
  commits: 2
commits: 2
plan_head_before: 93ca39bb48c5c298e6cbbea381fb83829f83a6c1
plan_head_after: 26063a158179985f5e3ffb28d1972afb626a17d0

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - docs/userguide/en/docs/index.md
    - docs/userguide/en/docs/getting-started.md
    - docs/userguide/en/docs/how-to/back-up-your-saves.md
    - docs/userguide/en/docs/how-to/restore-a-save.md
    - docs/userguide/en/docs/how-to/add-a-game.md
    - docs/userguide/en/docs/how-to/change-the-backup-folder.md
    - docs/userguide/en/docs/how-to/move-to-a-new-pc.md
    - docs/userguide/en/docs/reference/games-list-format.md
    - docs/userguide/en/docs/reference/keyboard-shortcuts.md
    - docs/userguide/en/docs/reference/limitations.md
    - docs/userguide/en/zensical.toml

key-decisions:
  - "Bold in the guide is only for texts of the app, keys and the two SmartScreen words; list leads are plain text"
  - "The games list example is an invented game (Example Quest)"

requirements-completed: []

coverage:
  - id: D1
    description: "Start, getting started, back up, restore and add a game describe version 2"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-09-PLAN.md (no v1 bold names, navigation, Find games, Restore backup, zensical build, restore page written)"
        status: pass
    human_judgment: true
    rationale: "Whether a player can follow each step in the real app needs a person; the app was not started in this plan."
  - id: D2
    description: "Backup folder, new PC, games list format, shortcuts and limitations describe version 2"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-09-PLAN.md (no v1 bold names or Alt keys, data folder, OneDrive limit, four menu entries, both builds)"
        status: pass
    human_judgment: true
    rationale: "The statements were checked against SPEC.md and view code by reading, not by a test."
  - id: D3
    description: "Both guide sites build and work from file:// with the language switch"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "python scripts/verify_help_pack_hrefs.py: checked 20 pages, no root-absolute hrefs, switcher resolvable"
        status: pass
    human_judgment: false

duration: about 10min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 09: English user guide for version 2 Summary

**The ten English guide pages describe the version 2 window, restore order, recovery, data folder and known
limits, with every bold app name taken from `Strings.resx`.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `c7a5e94` | docs(09-09): rewrite the English guide pages for the daily tasks |
| 2 | `26063a1` | docs(09-09): rewrite the English backup folder, new PC and reference pages |

Commit 2 also holds a one-line correction of the restore page (the button for older backups).

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | exit 0; `zensical build`: `No issues found` |
| Task 2 verify command | exit 0; both builds `No issues found`; `checked 20 pages across 2 site trees`, `OK: no root-absolute hrefs, switcher present and resolvable everywhere` |
| Restore page from disk | screenshot with headless Edge into the scratch folder: question before safety copy, layout in order; four non-app bold leads seen there and removed afterwards |
| Bold names against `Strings.resx` | scratch script over all ten pages: only keys and SmartScreen words have no entry |
| `dotnet build`, `dotnet test`, app start | not run (dispatch: the test gate of the orchestrator was running) |

## Bold names and their keys (for 09-10)

A value in a text is shown with a neutral example.

| Bold in the guide | Key in Strings.resx | Pages |
|---|---|---|
| 3 games need a backup | Band_Needs_Many | getting-started |
| A restore was interrupted | Recovery_Title | restore-a-save |
| Add 3 games | Find_AddMany | add-a-game, getting-started |
| Add a game manually… | FirstRun_Add | add-a-game, getting-started |
| Add game | Shell_AddGame (list), AddGame_Add (dialog) | add-a-game, getting-started, index |
| Already backed up · nothing in Example Quest changed since 25 Nov 2026, 18:30 | Result_Reused | back-up-your-saves |
| Back up | Shell_BackUp (button), Menu_BackUp (menu) | back-up-your-saves |
| Back up 3 games | Band_BackUp_Many | back-up-your-saves, getting-started, index |
| Back up anyway | Menu_BackUpAnyway | back-up-your-saves |
| Back up selected | Detail_Multi_BackUp | back-up-your-saves |
| Backed up | Group_BackedUp | getting-started |
| Backed up Example Quest, but 2 files couldn't be read. | Result_Partial_Many | back-up-your-saves |
| Backups go to E:\Backups | Menu_BackupsGoTo | change-the-backup-folder |
| Blocked | State_Attention_List | getting-started |
| Browse… | FolderChoice_Browse | add-a-game, back-up-your-saves, change-the-backup-folder, getting-started |
| Can't check right now | Group_CantCheck | getting-started |
| Cancel | Shell_Cancel | add-a-game, back-up-your-saves, change-the-backup-folder, restore-a-save |
| Cancel all | Restore_Button_CancelAll | restore-a-save |
| Change backup folder… | Menu_ChangeBackupFolder | change-the-backup-folder, move-to-a-new-pc |
| Change save folder… | Menu_ChangeSaveFolder | add-a-game, change-the-backup-folder, move-to-a-new-pc |
| Changed | State_Changed_List | getting-started |
| Check again | Band_CheckAgain | change-the-backup-folder |
| Choose another backup folder… | Notice_ChooseOtherBackupFolder | change-the-backup-folder |
| Choose backup folder… | Band_ChooseFolder | change-the-backup-folder |
| Copy backups | RootChange_Offer_Copy | change-the-backup-folder |
| Copy your backups to the new folder? | RootChange_Offer_Title | change-the-backup-folder |
| Dark | Menu_ThemeDark | games-list-format |
| Delete backup | Delete_Confirm | restore-a-save |
| Find games | Shell_FindGames | add-a-game, getting-started |
| Find games on this PC | FirstRun_Find | add-a-game, getting-started |
| Finish restore | Recovery_Finish_Name | restore-a-save |
| Follow Windows | Menu_ThemeFollow | games-list-format |
| In your list | AddGame_InYourList | add-a-game |
| Keep current folder | RootChange_Problems_Keep | change-the-backup-folder |
| Keep the folders and stop asking | Recovery_Keep_Name | restore-a-save |
| Keep your game saves safe | FirstRun_Title | getting-started |
| Last backup incomplete | State_Partial_List | back-up-your-saves, getting-started |
| Light | Menu_ThemeLight | games-list-format |
| Look up the save location on PCGamingWiki | AddGame_WikiLink | add-a-game |
| Name | AddGame_NameLabel | add-a-game |
| Needs you | Group_NeedsYou | getting-started |
| Never backed up | Row_NeverBackedUp | getting-started |
| No save data yet | Group_NoSaveData | getting-started, move-to-a-new-pc |
| Not fully checked | State_NotFullyChecked_List | back-up-your-saves, getting-started |
| Not now | Reminder_NotNow (getting-started), Recovery_NotNow (restore) | getting-started, restore-a-save |
| Note | Detail_Label_Note | getting-started |
| Open | Detail_Open | add-a-game |
| Open folder | Restore_OpenFolder, Recovery_OpenFolder | restore-a-save |
| Open games list in editor | Menu_OpenGamesList | games-list-format |
| Open log folder | Menu_OpenLogFolder | games-list-format |
| Open save folder | Menu_OpenSaveFolder | add-a-game |
| Put old saves back | Recovery_PutBack_Name | restore-a-save |
| Refresh | Menu_Refresh | games-list-format, getting-started |
| Remove from list | Remove_Confirm | add-a-game |
| Remove from list… | Menu_RemoveFromList | add-a-game |
| Reopen last games list | Menu_Reopen | games-list-format |
| Restore backup | Restore_Button_Restore | restore-a-save |
| Restore newest backups… | Detail_Multi_Restore | move-to-a-new-pc, restore-a-save |
| Restore newest backup… | Menu_RestoreNewest | restore-a-save |
| Restore… | Detail_Backup_Restore | move-to-a-new-pc, restore-a-save |
| Save folder | AddGame_FolderLabel | add-a-game |
| Select all | Find_SelectAll | add-a-game |
| Select none | Find_SelectNone | add-a-game |
| Settings | Shell_Settings | change-the-backup-folder, games-list-format, getting-started, move-to-a-new-pc |
| Show in folder | Result_ShowInFolder | restore-a-save |
| Show older backups (12 more) | Detail_Backups_ShowOlder | restore-a-save |
| Skip this game | Restore_Button_Skip | restore-a-save |
| Start empty | RootChange_Offer_Empty | change-the-backup-folder |
| Theme | Menu_Theme | games-list-format |
| Use new folder | RootChange_Problems_Use | change-the-backup-folder |
| Use this folder | FolderChoice_Use | add-a-game, back-up-your-saves, change-the-backup-folder, getting-started |
| Where should backups go? | FolderChoice_Title | back-up-your-saves, change-the-backup-folder, getting-started |

Exceptions, bold without a key: **Ctrl+B**, **Ctrl+R** (the app's `Menu_Gesture_*` hold the same text),
**Ctrl+click**, **Shift+click**, **Shift+F10**, **Enter**, **Esc** (keys), **More info**, **Run anyway**
(Windows SmartScreen).

App texts quoted without bold: "The list of files in this backup does not match its files." (first
sentence of `Restore_Prompt_StaleManifest`, restore page), the section title "Already backed up" (start
of `Result_Reused`), "Changed" in the limitations page (`State_Changed_List`). "Windows protected your PC"
is a Windows text.

## README against SPEC.md

One difference. README "Good to know" lists the files under `%LOCALAPPDATA%\SavegameBunker` as settings,
log, finished checks and restore record. SPEC.md "This machine" also names the marker with the path of the
open games list and the native files unpacked under `%TEMP%\.net`. The guide follows SPEC.md. README was
not changed (not a file of this plan); no later plan is named for it.

## Deviations from Plan

None in scope. Two small choices: the list leads on the limitations and games list pages are no longer
bold, so that bold means an app text; the games list example changed from a real game to an invented one.

## Known Stubs

None.

## Issues Encountered

None.

## User Setup Required

None.

## Next Phase Readiness

The German guide still describes version 1 and shows the version 2 picture until 09-10. REL-01 stays open
while later plans list it.

## Self-Check: PASSED

Both task commits are ancestors of HEAD, the changed files exist and the coverage classifier reports no error.
