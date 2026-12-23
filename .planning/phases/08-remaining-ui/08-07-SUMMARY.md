---
phase: 08-remaining-ui
plan: 07
subsystem: ui
tags: [wpf, remove-from-list, catalog, selection, multi-select]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: ShellContext and the flow shape (08-01), the Scaling helper (08-02)
provides:
  - "Remove from list in the row menu and the More actions menu (BHV-UI-273 to 278)"
  - "ViewModels/RemoveGameFlow; ShellViewModel.RemoveGame"
  - "A removed ticked game updates the multi-select (RowListViewModel.Remove)"
  - "FakeEngine.BackupRootError"
affects: [08-15, 08-17, 08-18]

requirements: [APP-13]
requirements-completed: []
plan_head_before: bd44a35041b6c18e26465008d4a24ddd82ebd739
plan_head_after: 962a86c0b761cde1c2808f94e451418ced846ec5
commits: 2
actuals:
  tokens: 13100
  tasks: 1
  commits: 2

tech-stack:
  added: []
  patterns:
    - "The list moves the selection after a removal, from what it holds when the new list is shown; a flow does not remember a successor"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/RemoveGameFlow.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RemoveGameFlowTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ShellTracerTests.cs
    - tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "No RowListViewModel.SuccessorOf(GameId) and no SelectOnly after the write: the list already selects the successor, at the moment of removal"
  - "A removal that leaves one tick ends the multi-select, as every other selection change does"
  - "A game that is alone in its group leaves nothing selected (existing rule of the list, UI-SPEC 12.1 names only the same group)"

coverage:
  - id: D1
    description: "The question names the game, the save folder and the backup folder; Cancel is the default and writes nothing"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ViewModels/RemoveGameFlowTests.cs (BHV-UI-273)"
        status: pass
      - kind: integration
        ref: "ScalingTests, Remove from list with a long name and long paths (BHV-UI-258)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Confirming removes the game, keeps or moves the selection correctly and says so; the last game leads to the first run"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "RemoveGameFlowTests (BHV-UI-274, 275, 276)"
        status: pass
      - kind: integration
        ref: "MenuAndShortcutTests (BHV-UI-274, 275, 276)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A removal changes no save file and no backup"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "ShellTracerTests.Removing_a_game_changes_the_games_list_and_not_one_byte_of_its_saves_and_backups (BHV-UI-277)"
        status: pass
    human_judgment: false
  - id: D4
    description: "The menu item is off while something runs or a dialog is open; a list changed outside is not overwritten"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "MenuAndShortcutTests, RemoveGameFlowTests (BHV-UI-278)"
        status: pass
    human_judgment: false

duration: 25min
completed: 2026-12-23
---

# Phase 8 Plan 07: Remove from list Summary

**Remove from list asks "Remove {game} from the list?" with Cancel as the default, takes the game out of games.json through the one writer, and leaves every save file and backup byte-identical.**

## Performance

- Duration: about 25 minutes (estimated from the commit times; the start was not recorded).
- Tasks: 1. Commits: 2 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `da0ef26` | test(08-07): Remove from list, failing |
| `962a86c` | feat(08-07): Remove from list |

## TDD Gate Compliance

- **RED** (`da0ef26`): stubbed command and strings; 24 of 69 filtered cases failed, all of them new. Target `RemoveGameFlowTests.The_question_names_the_game_and_both_folders_and_Cancel_is_the_default` failed with `Assert.Single() Failure: The collection was empty`; `RED_EVIDENCE_OK` (14 tests, 13 failed). Record in `.gsd/tdd-evidence/08-07/` (ignored).
- **GREEN** (`962a86c`): one test was corrected in this commit. `A_next_game_that_left_the_group_...` built its report from `DateTime.Now`, which `Reports.Of` rejects, so the group never changed. It now uses a fixed date and asserts that the group did change.
- No refactor commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| plan filter on App tests (`--no-build`) | 105 passed, 0 failed |
| `dotnet test tests/SavegameBunker.App.Tests -c Release` (whole project) | 1152 passed, 0 failed, 8 skipped (of 1160) |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c "Phase8_NotAvailable" .../MainWindow.xaml` | 5 |
| `git diff df61c49 --stat -- ShellStartup.cs ShellActions.cs` | empty |

The full solution, the Linux leg and CI were not run.

Mutation check, restored afterwards: with `TextWrapping="NoWrap"` on the dialog body the six long-path cases failed ("The paths did not wrap: 19 high"); with the tick handling switched off the three multi-select cases failed.

## Looked at

Renders of the test window at 1000 x 500 (100 percent light, 150 percent dark) with an 85-character name and long paths. The paths wrap, both buttons stay in view, and at 150 percent the body scrolls. The title ends in an ellipsis after two lines, so the question mark is cut; the full title is its tooltip, as for every dialog. No artboard shows this dialog.

## Real app check

Release app on a temporary catalog; `settings.json` and `open-catalog.txt` were saved and restored; no other instance was running.

- Driven by UI Automation: the menu item was enabled, confirming removed the game from `games.json`, the snackbar showed, and the save and backup files of the game had the same hashes.
- **Not checked:** no screenshot (screen capture failed, no usable desktop handle), and the dialog text was not read back from the real app. The window test over the real engine asserts the exact body.
- **The script had to kill the app.** A context menu opened through UI Automation stayed open, and the window then ignored the close request. The same happened with the menu opened and nothing removed. Without opening a menu the app closed with exit 0. So closing after a removal with a real mouse is unchecked.

## Deviations from Plan

**1. [Rule 1] No `SuccessorOf(GameId)` and no `SelectOnly` after the write.** The plan reads the successor before the dialog and selects it after the write. The list already selects the successor when the new list arrives (`RowListViewModel.Remove`). `SelectOnly` would have moved the selection when another game was removed, cleared the ticks, and could pick a game that had moved meanwhile.

**2. [Rule 1] A removed ticked game left the several-games view stale.** `Remove` did not announce the changed selection, and could leave one lone tick. Fixed in `RowListViewModel.Remove`; this also covers a game that disappears through Refresh.

**3. Tests in files the plan does not name:** `MenuAndShortcutTests.cs` (menu item, right-click removals, first run in the window) and `FakeEngine.cs` (`BackupRootError`).

## Assumptions

- A right-click on a game that is not selected selects it first (UI-SPEC section 8), so with the mouse the removed game is the selected one, or a ticked one of a multi-select.
- A game alone in its group leaves nothing selected, and the pane asks to select a game.
- Remove from list stays possible for a game with an unfinished restore (the plan's flagged assumption).

## Open for later

- **08-17:** UIA-010 still holds the v1 steps and says the item is disabled.
- **Owner acceptance (08-18):** remove a game with the mouse, then close the window.
- **Not usable yet:** Find games, delete of a backup, theme switch, user guide link.

## Known Stubs

None.

## Self-Check: PASSED

The two created files exist, and both commits are ancestors of HEAD.
