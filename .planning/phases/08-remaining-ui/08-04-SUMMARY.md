---
phase: 08-remaining-ui
plan: 04
subsystem: ui
tags: [wpf, add-game, known-games, type-ahead, popup]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: AddGameFlow and AddGameViewModel (08-01, 08-02), KnownGamesRanking (08-03)
provides:
  - "Add a game suggests known games, ranked, with their save folder (BHV-UI-259, 260, 262)"
  - "The folder of a taken suggestion may not exist yet (BHV-UI-261, D-03)"
  - "IShellEngine.ProbeKnownGamesAsync, KnownGamePlace, SuggestionRow, AddGameViewModel.Suggestions and Take"
  - "Views/KnownGameNameBox: a text box with a popup list that does not take the focus"
affects: [08-05, 08-06, 08-15, 08-17]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 5d63a7e90b96351ebc396b9692dedbafc24f18c5
plan_head_after: e24fd1044121ad432386661d8fa197b49c23c24f
commits: 2
actuals:
  tokens: 22000
  tasks: 1
  commits: 2

tech-stack:
  added: []
  patterns:
    - "A popup list under a text box keeps the focus in the box; its rows and the list are not focusable"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/SuggestionRow.cs
    - src/SavegameBunker.App/Views/KnownGameNameBox.xaml
    - src/SavegameBunker.App/Views/KnownGameNameBox.xaml.cs
  modified:
    - src/SavegameBunker.App/ViewModels/AddGameViewModel.cs
    - src/SavegameBunker.App/ViewModels/AddGameFlow.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/ViewModels/StatusBarViewModel.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md

key-decisions:
  - "The spike rejected ui:AutoSuggestBox: a ui:TextBox with a Popup and a ListBox"
  - "An exact name or alias typed by hand fills folder and id, and the typed text is not rewritten (v1 rewrote it to the display name)"
  - "The popup closes when the dialog scrolls; it does not follow"
  - "Eight rows, 34 characters of path, so the words behind the path stay in the row"

coverage:
  - id: D1
    description: "Up to eight ranked rows with path, alias, In your list, the counted line and the no-match row, in both themes"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-259)"
        status: pass
    human_judgment: true
    rationale: "Looked at on renders of the test window at 1000 x 500; the popup at 125 and 150 percent is 08-15"
  - id: D2
    description: "Taking a suggestion fills name, folder and table id, never over a typed folder"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-260)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A suggested folder that does not exist is accepted and written; a typed one is refused"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-261)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Arrow keys, Enter, Esc, click, and closing on focus loss and scroll"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-262)"
        status: pass
    human_judgment: false

duration: 20min
completed: 2026-12-23
---

# Phase 8 Plan 04: Known-games suggestions in Add a game Summary

**Add a game lists up to eight ranked known games under the name, and taking one fills the folder and the table's id without replacing a folder the player chose.**

## Performance

- Duration: about 20 minutes.
- Tasks: 1. Commits: 2 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `45ba2ca` | test(08-04): the known-games suggestions of Add a game, failing |
| `e24fd10` | feat(08-04): Add a game suggests known games and takes their folder |

## Spike (A6): `ui:AutoSuggestBox` in the real dialog

Throwaway test on the real `ShellDialog`, keys sent through `InputManager` in the off-screen test window.

| Condition | Result |
|---|---|
| Popup opens with items inside the `ContentDialog` | yes (344 x 96 units, 2 items) |
| Esc closes the list and not the dialog (with a `ShellDialog` skip) | yes |
| Down, then Enter takes the highlighted item | **no**: Down moved the focus to a row without selecting it, and Enter threw `NullReferenceException` in `AutoSuggestBox.GetStringFromObj` |

**Fallback taken:** `ui:TextBox` plus WPF `Popup` with a `ListBox` (`Views/KnownGameNameBox`). Not measured with a physical keyboard. The control would also have written a greyed row into the name when it was chosen.

## TDD Gate Compliance

- **RED** (`45ba2ca`): 40 cases, 16 failed. Target `Typing_a_name_lists_what_is_on_this_PC_first_then_what_starts_with_it_then_the_rest` failed on its assertion (list not open); `gsd-tools check tdd-red-evidence` gave `RED_EVIDENCE_OK` (record under `.gsd/tdd-evidence/08-04/`, ignored). Some of the other failures were exceptions on the empty stub list, not assertions.
- **GREEN** (`e24fd10`). No refactor commit.
- Added in the GREEN commit, so never red: `A_suggestion_is_written_with_the_id_and_the_folder_of_the_table_whether_or_not_the_folder_exists` (real engine).
- Changed in the GREEN commit: `The_dialog_shows_why_a_name_is_taken_and_Enter_and_Esc_then_write_nothing` presses Enter twice, because the first one now closes the list. The click test raises `Mouse.PreviewMouseUpEvent`; the event of the RED commit is a direct event and never reached the list.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 warnings, 0 errors |
| App tests, whole project (includes the classes of the plan's filter) | 1078 passed, 0 failed, 8 skipped (of 1086) |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c ProbeKnownGamesAsync .../IShellEngine.cs` | 1 |

The full solution, the Linux leg and CI were not run.

## Real app check

Release build on a temp catalog at 1000 x 500, driven by UI Automation and posted key messages. No other instance was running. `settings.json` and `open-catalog.txt` were saved before and restored after.

- "wit" showed eight rows and "8 of 16 matches · keep typing to narrow it down"; a nonsense name showed the no-match row; Esc closed the list and left the dialog open.
- With a typed folder, Down and Enter took "Nine Witches: Family Disruption" and the typed folder stayed.
- With an empty folder the same keys filled the folder under Saved Games, which does not exist on this PC; the note showed and Add game was on.
- games.json then held `id` `nine-witches-family-disruption` and `saveDirTemplate` `%SAVEDGAMES%/Nine Witches Family Disruption`.
- **Not seen with eyes in the real app:** screen capture failed (no usable desktop). The look was checked on renders of the test window in both themes.
- **Not usable yet:** PCGamingWiki link, Find games, drop of a folder, Remove from list, delete of a backup, theme switch, user guide link.

## Deviations from Plan

**1. [Rule 3] A view of its own.** The list lives in `Views/KnownGameNameBox.xaml(.cs)`, not in `ShellDialog.xaml.cs`, which only skips Esc and Enter while the name box reports an open list.

**2. [Rule 1] Own row template in the popup.** The library's selected row painted the accent colour behind dark text, seen on the first render.

**3. [Rule 1] A typed exact name keeps the typed text.** The plan says it counts as taken. Rewriting the name to the display name, as v1 did, changes the text under the caret while the player is still typing. Folder and id are taken.

**4. `SuggestionRow` has one more field, `Path`,** for the tooltip with the whole folder. `StatusBarViewModel.CutAtFront` became internal and takes a length, so the popup cuts a path the same way.

**5. A failing probe is swallowed.** The suggestions are then ranked without "found" and show no folder. Nothing is logged, because the flow has no log in its context.

## Decisions Made

See `key-decisions`.

## Open for later

- **Owner acceptance:** deviation 3; and while the list is open it covers the folder field until the player clicks elsewhere or presses Esc.
- **08-15:** the popup at 125 and 150 percent. It is its own window: it does not take the test's layout transform and needs `Scaling.ApplyToPopup` on its child. Its width follows the name box.
- **08-17:** UIA-036 and UIA-037 still hold the v1 steps.
- Window move, resize and deactivation close the list in code; no test drives those three.
- PCGamingWiki link is 08-05.

## Known Stubs

None.

## Self-Check: PASSED

The three created files exist, and both commits are ancestors of HEAD.
