---
phase: 08-remaining-ui
plan: 15
subsystem: ui
tags: [shortcuts, scaling, dialogs, popups, accessibility]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "The Scaling helper and the form of ScalingTests (08-02); every Phase 8 dialog (08-02 to 08-14)"
provides:
  - "Ctrl+B and Ctrl+R never act on a game the search hides (BHV-UI-299, 300)"
  - "A scaling check for every dialog of the app and for both menus and the suggestion popup (BHV-UI-258, 301)"
  - "Scaling.AssertPopupFits and Scaling.AssertNoTextCut"
affects: [08-16, 08-17]

requirements: [APP-14]
requirements-completed: []
plan_head_before: bdd370ee4266bcdf6966ed3323936ae016d23699
plan_head_after: 055d77b0966aa816cd788881a76c78dbe2e3be52
commits: 6
actuals:
  tokens: 15700
  tasks: 3
  commits: 6

key-files:
  modified:
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellActions.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - tests/SavegameBunker.App.Tests/Harness/Scaling.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "The selection is dropped wherever a game leaves the visible list, also when a list that was read again renames it out of the search"
  - "The dialogs that had no scaling row share one window for each theme and factor and are shown one after the other; each that does not fit is named in the failure"
  - "Scaling form (a) of 08-02: a LayoutTransform on the window content and on the root of each popup"
  - "The caption of the Settings menu is at most 320 units wide; the line under a folder field at most 424"

coverage:
  - id: D1
    description: "A shortcut acts only on the focused game in view"
    requirement: "APP-14"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs (BHV-UI-145, 299, 300)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Every dialog keeps its box and buttons in the window at 1.0, 1.25 and 1.5 in both themes"
    requirement: "APP-14"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/ScalingTests.cs (BHV-UI-258)"
        status: pass
    human_judgment: true
    rationale: "Real Windows text scaling is not reproduced (UIA-051)"
  - id: D3
    description: "Both menus and the suggestion popup stay in the work area with every entry whole"
    requirement: "APP-14"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/ScalingTests.cs (BHV-UI-301)"
        status: pass
    human_judgment: true
    rationale: "Real Windows text scaling is not reproduced (UIA-051)"
---

# Phase 8 Plan 15: Shortcuts after a search, dialogs and popups at 125 and 150 percent

The shortcuts act only on the focused game in view, and every dialog and popup of the app has an automated check at 1.0, 1.25 and 1.5 in both themes; the checks found two layout faults, now fixed.

## Commits

| Hash | Subject |
|------|---------|
| 20a531c | test(08-15): shortcuts with a focused search box and after a search, one failing |
| 29c9f26 | fix(08-15): a game the search hides stays unselected, and Ctrl+B reads the game in view |
| 8cf66c1 | test(08-15): every dialog at 125 and 150 percent, the folder line failing |
| 9e18928 | fix(08-15): the line under a folder field wraps before the scroll bar |
| 9cc1e92 | test(08-15): the menus and the suggestion popup at 125 and 150 percent, failing |
| 055d77b | fix(08-15): the backup folder on top of the Settings menu is cut with an ellipsis |

## Scaling form

Form (a) of 08-02: a `ScaleTransform` as `LayoutTransform` on the window content, and on the root of each popup. The transform-free fallback was not needed. No row is skipped, and no window is larger than 1000 x 500.

## Every class that builds a DialogRequest, and the row of each dialog

`Other` is `ScalingTests.Every_other_dialog_of_the_app_stays_inside_the_window`; the name after it is the name the test reports on failure. Every other entry is a test of `ScalingTests`.

| Builder | Dialog | Row |
|---|---|---|
| ShellViewModel | About; About with the guide status | `About_keeps_...`; `About_with_the_line_of_the_guide_link_...` |
| CrashReport | Unexpected error | `The_unexpected_error_dialog_...` |
| AddGameFlow | Add a game | `Add_a_game_with_a_long_name_...` |
| RemoveGameFlow | Remove from list | `Remove_from_list_...` |
| FindGamesFlow | Scanning; results; nothing found | `The_scanning_dialog_of_Find_games_...`; `The_results_of_Find_games_...`; `Nothing_found_by_Find_games_...` |
| FindGamesFlow | Taken meanwhile | Other: "games found but added elsewhere" |
| DeleteBackupFlow | Delete question | `The_delete_question_...` and Other: "delete question" |
| DeleteBackupFlow | Restore unfinished; cannot check; not deleted | Other: "delete refused, a restore is unfinished"; "delete refused, the journals cannot be read"; "backup not deleted" |
| RestorePromptText | Restore question; of several games | Other: "restore question"; "restore question of several games" |
| RestoreActions | Stopped; failed; cancelled with journal kept | Other: "restore stopped"; "restore failed"; "restore cancelled with its journal kept" |
| BackupActions | Backup failed | Other: "backup failed" |
| CloseFlow | Two questions, two notices | Other: "close during a restore of several games"; "close while backups are copied"; "close during a recovery"; "close in the final step" |
| StartupReminder | Startup reminder | Other: "startup reminder" |
| CatalogReport | Damaged entries; not loaded | Other: "some games not loaded"; "games list not loaded" |
| CatalogChanges | Changed outside (the game added elsewhere); damaged; folder overlap; not saved (Find games) | Other: "list changed outside, a game being added"; "list with damaged entries"; "backup folder overlaps a save folder"; "games found but not saved" |
| BackupFolderChooser | Choose the backup folder | Other: "choose the backup folder", "change the backup folder" |
| ChangeSaveFolderFlow | Change save folder | Other: "change the save folder" |
| RootChangeFlow | Copy offer; copying; problems; refused | Other: "offer to copy the backups"; "copying the backups"; "backups not copied"; "backup folder not changed" |
| RecoveryFlow | Question; failure; gave up; list unreadable | Other: "interrupted restore"; "interrupted restore that failed"; "interrupted restore left unsettled"; "interrupted restores not listed" |

Not dialogs, with their rows: the drop overlay (`The_card_of_a_dragged_folder_...`), the game menu, the Settings menu and the suggestion popup of Add a game (`The_menus_and_the_suggestion_popup_stay_on_the_screen_uncut`). The plan's "bulk summary" is shown in the band and is no dialog. `DialogRequest.Failure` is a factory without a caller (not touched).

## TDD Gate Compliance

- Task 1 RED (`20a531c`): 21 cases, 1 failed (`A_game_that_a_new_list_renames_out_of_the_search_...`, expected no selection, got alpha). The other new cases passed at red: the behaviour already held. They are regression tests, not red first.
- Task 2 RED (`8cf66c1`): 6 of 6 cases of the new theory failed, on the folder line of "choose the backup folder" and "change the save folder". All other dialogs passed at red. To see that each dialog is really looked at, the buttons were pushed out of the box by a temporary XAML change: every name of the theory appeared in the failure.
- Task 3 RED (`9cc1e92`): 6 of 6 failed, the caption 1175 units wide. The check stops there, so the suggestion popup was not reached at red; it was seen to fail with a temporary height of 60 on its border, and the game menu with a temporary `MaxHeight`.
- The evidence was read from the test logs. `gsd_run check tdd-red-evidence` was not run (no adapter for `dotnet test` output).
- `8cf66c1` was amended once before anything followed it, to repair the wiki lint.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Task 1 filter: 115 passed, 0 failed. Task 2 filter: 106 passed, 0 failed.
- Full App suite after the last commit, two halves one after the other: views 252 passed, 0 failed (2 m 24 s by the runner, 158 s wall clock; about 130 s before this plan); rest 1085 passed, 8 skipped, 0 failed (25 s).
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "SelectedGameId" ShellActions.cs`: 0. `git diff df61c49 -- ShellStartup.cs` is empty; the `ShellActions` constructor is unchanged.
- The Task 3 filter was not run on its own; the full suite covers it.
- Not run: Core tests and the two acceptance suites (no Core file changed).

### Real app check

Release build on a temporary games list of two games, driven by UI Automation and real key presses; no other instance was running. `settings.json` and `open-catalog.txt` were restored byte for byte.

- Ctrl+B with a game focused wrote one archive. With a search that hides it, Ctrl+B and Ctrl+R wrote nothing and asked nothing; the same after the search was cleared.
- Settings menu (11 entries) and game menu (6 entries): none outside the work area. The list under Add a game showed eight rows and its count line, over the edge of the dialog.
- Looked at in the dark theme only, at this PC's display scale.

## Deviations from Plan

**1. [Rule 1] A reread list left a hidden game selected.** When a list that is read again renames the focused game out of the search, the game stayed selected and came back on clearing the search. `RowListViewModel` now drops the selection there too; the file was not in the plan's list.

**2. [Rule 1] The line under a folder field ran under the scroll bar.** 440 units wide beside the icon; now 424.

**3. [Rule 1] A long backup folder widened the Settings menu to the length of its path.** The caption had trimming but no width; now `MaxWidth="320"`.

**4. One theory for the dialogs without a row, not one theory per kind,** to keep the added time small. A failure names each dialog.

**5. The new checks assert on the real dialog host, not on `FakeDialogs.Requests`:** the plan's cases run in the real window, which has no fake host.

**6. The check itself.** `Scaling.AssertFits` no longer treats the arrows and track of a scroll bar as buttons of the dialog. The new dialog theory also asserts that no text ends outside the dialog or in the room of the scroll bar.

## Known and accepted

- At 150 percent in the smallest window, Add a game needs scrolling to reach Browse.
- At 150 percent in the smallest window, Find games shows one game.

## Open

- The menus have no scroll area. At 150 percent the Settings menu needs about 600 units of screen height; it fits a 768 high screen at 100 percent display scale. A lower work area would cut entries. UNOWNED.
- The file name beside "Reopen" in the Settings menu has no width limit, so a very long list name widens the menu. Not covered by a test. UNOWNED.
- Owner check: real Windows text scaling of the window, dialogs and menus (UIA-051).

## Threat Flags

None. No new input, network or file access.

APP-14 is not marked complete: 08-16 and 08-17 still hold it.

## Known Stubs

None.

## Self-Check: PASSED

The six commits are ancestors of HEAD; the listed files exist.

## Found by the check after the plan

- CI has a screen of 1024 x 768. WPF gives a popup three quarters of the screen's height, and the library's menu template has no scroll area, so the last
  entries of the Settings menu were cut off at 125 and 150 percent. Both menus now scroll (`ScrollingMenu` in `Styles.xaml`, BHV-UI-302, red test first).
- A popup may lie over the taskbar there, as the list of a combo box does. It stays on the screen, and the check asks for the screen, not for the work area
  the plan names.
- The suggestion list takes the scale of its name field by itself. The first version of the test scaled it a second time and so looked at 225 percent.
