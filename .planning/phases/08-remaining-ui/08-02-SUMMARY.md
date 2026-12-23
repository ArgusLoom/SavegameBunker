---
phase: 08-remaining-ui
plan: 02
subsystem: ui
tags: [wpf, add-game, validation, entry-points, scaling, dialog-template]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: AddGameFlow, AddGameViewModel, ShellContext and the footer entry point (08-01)
provides:
  - "Add a game says why a name cannot be used and keeps Add game off (BHV-UI-255, 256)"
  - "Add a game opens from the footer, the first run and a search with no match (BHV-UI-257)"
  - "Scaling.Factors, Apply, ApplyToPopup, AssertFits: the 125 and 150 percent check every later dialog uses (BHV-UI-258)"
  - "One dialog template whose title and buttons stay in view while its middle scrolls"
affects: [08-04, 08-06, 08-07, 08-10, 08-12, 08-14, 08-15, "every dialog of the window"]

requirements: [APP-13, APP-14]
requirements-completed: []
plan_head_before: d137b04ae181a525bd3b9cac8bac8fd59473cd0d
plan_head_after: 07a1c6d8cae7751ea747358038cee64c24556c47
commits: 6
actuals:
  tokens: 15400
  tasks: 2
  commits: 6

tech-stack:
  added: []
  patterns:
    - "A dialog is checked at 1.0, 1.25 and 1.5 by a LayoutTransform on the window content, in ScalingTests"
    - "ShellDialog is title, scrolling middle, buttons; DialogHost turns off the library's scrolling of the whole dialog"

key-files:
  created:
    - tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs
    - tests/SavegameBunker.App.Tests/Harness/Scaling.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - .planning/phases/08-remaining-ui/deferred-items.md
  modified:
    - src/SavegameBunker.App/ViewModels/AddGameViewModel.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/GameListView.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
    - src/SavegameBunker.App/Views/DialogHost.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md
    - .planning/WINDOWS.md

key-decisions:
  - "Scaling technique (a): a ScaleTransform as LayoutTransform on the window content and on a popup root; VisualTreeHelper.SetRootDpi rejected because it changes no layout"
  - "A tall dialog scrolls only between its title and its buttons; the fix is in the one template and the one host"
  - "AssertFits brings a button of the scrolling part into view before asserting it; title and footer must be in view without scrolling"

coverage:
  - id: D1
    description: "An unusable or taken name is said under the field and keeps Add game off; the same game is not added twice"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-255)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Folder check, overlap, missing folder, newest answer only, nothing written by Cancel, Esc, Enter or a list changed outside"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs (BHV-UI-254, 256)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Three entry points, each off while a backup runs, while a dialog is open and without a games list"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs (BHV-UI-257)"
        status: pass
    human_judgment: false
  - id: D4
    description: "About, the unexpected-error dialog and Add a game keep title and buttons in view at 1.0, 1.25 and 1.5 in both themes"
    requirement: "APP-14"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/ScalingTests.cs (BHV-UI-258)"
        status: pass
    human_judgment: true
    rationale: "Real Windows text scaling is not reproduced (UIA-051); at 150 percent the middle of Add a game is small"

duration: 30min
completed: 2026-12-23
---

# Phase 8 Plan 02: Add a game rules and scaling Summary

**Add a game now refuses a name without a free id before the player presses the button, opens from all three places, and every dialog keeps its title and buttons in view at 125 and 150 percent.**

## Performance

- Duration: about 30 minutes.
- Tasks: 2. Commits: 6 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `e59c60d` | test(08-02): the rules of Add a game and its other entry points, failing |
| `be0e07a` | feat(08-02): Add a game refuses a name without a free id and opens from all three places |
| `b680834` | test(08-02): the dialogs at 125 and 150 percent, failing |
| `9b645f1` | fix(08-02): a tall dialog scrolls its middle, so title and buttons stay in view |
| `cd0decd` | test(08-02): a dialog that scrolls opens at the top of its middle part, failing |
| `07a1c6d` | fix(08-02): a dialog that scrolls opens at the top, and its scroll bar lies beside the content |

## Scaling spike (A1)

Window at 1000 x 500, About open. Candidates:

| | (a) `LayoutTransform` = `ScaleTransform(s, s)` | (b) `VisualTreeHelper.SetRootDpi` |
|---|---|---|
| Window content at 1.5 | 667 x 333 units | 1000 x 500, unchanged |
| About dialog at 1.5 | 123;-13.5;736.5;414 (leaves the window) | 248;118;491;276, same as at 1.0 |
| 900-unit probe at 1.5 | 1350 wide, cut off | same bounds as at 1.0, not cut off |
| Popup menu at 1.5 | desired size 214x101 to 291x122 | reports DPI 1.5, size unchanged |

**Kept: (a).** (b) changes the reported DPI and no layout, so it cannot fail. The fallback (c) was not needed.

## TDD Gate Compliance

Evidence records are under `.gsd/tdd-evidence/08-02/` (ignored); each of the three was classified `RED_EVIDENCE_OK`.

- **Task 1 RED** (`e59c60d`): 62 cases, 11 failed on assertions (no message for an unusable or taken name; the first-run and no-match buttons off). Target `The_message_goes_as_soon_as_the_name_gives_a_free_id`: expected the similar-name message, got null.
- The other new cases passed at RED, because 08-01 had already built that behaviour (folder check, overlap, missing folder, Cancel, Browse, volume, footer entry point). They describe it; they were not red first.
- **Task 2 RED** (`b680834`): 23 cases, 10 failed: About and Add a game at 1.25 and 1.5, the unexpected-error dialog at 1.5.
- **Added RED** (`cd0decd`): four About cases failed with a scroll offset of 20 and 87 in place of 0.
- GREEN: `be0e07a` (feat), `9b645f1` and `07a1c6d` (fix). No refactor commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| Task 1 verify (`AddGameFlowTests`, `MainWindowBindingTests`, `CommandGateTests`, `ResxCoverageTests`, `ResourceKeyTests`) | 155 passed, 0 failed (at `be0e07a`) |
| Task 2 verify (`ScalingTests`, `AboutTests`, `AddGameFlowTests`) | 58 passed, 0 failed (at `07a1c6d`) |
| App tests, whole project, last run | 1060 passed, 0 failed, 8 skipped (of 1068) |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `Phase8_NotAvailable` in `GameListView.xaml` / `MainWindow.xaml` | 0 / 6, as expected |

One earlier whole-project run had one failure in `ReopenTests` (see Deferred). `ScalingTests` has 18 dialog results (3 x 3 x 2), and no window in it is larger than 1000 x 500. The full solution and CI were not run.

## Real app check

Release build on an empty temp catalog at 1000 x 500, driven by UI Automation; no other instance was running.

- The first game was added from "Add a game manually…" on the empty list; the snackbar read "Added Beta Quest.".
- A second was added from "Add game…" under a search with no match.
- Add game was off for "!!!", for "BETA quest", for a folder inside the backup folder and for a missing folder, each with its sentence. games.json held exactly the two games.
- **Not seen with eyes in the real app:** screen capture did not work (no usable desktop). The look was checked on renders of the test window: Add a game and About at 1.0 and 1.5.
- **Not usable yet:** known-game suggestions, PCGamingWiki link, Find games, drop of a folder, Remove from list, delete of a backup, theme switch, user guide link.
- The real `settings.json` and `open-catalog.txt` were saved before and restored after each run; the log keeps the lines of these runs.

## Deviations from Plan

**1. [Rule 3] `AssertFits` changed after its RED commit.** As first written it failed on Browse…, which sits in the scrolling part at 1.5. The plan says the content scrolls, so a button there is now brought into view and then asserted. It was also made stricter: every button must lie inside the dialog box. Title and footer still have to be in view without scrolling. Commit `9b645f1`.

**2. [Rule 3] `DialogHost.cs` changed too.** The library scrolls the whole dialog, so the template alone could not keep title and buttons in place. The host turns that scrolling off. Commit `9b645f1`.

**3. [Rule 1] A scrolling dialog opened at its end.** About at 1.25 and 1.5 opened scrolled down. Test first (`cd0decd`), then fixed, with room for the scroll bar, which lay over the name field. Commit `07a1c6d`.

**4. The probe stands in the dialog layer, not in the dialog box.** The box is 560 units wide at most, so a 900-unit probe inside it is cut at any factor.

**5. One entry-point test uses a list without backups,** because of the binding trace described in Deferred.

## Deferred

In `deferred-items.md`:

- `DetailView.xaml` writes a binding trace when backup rows leave the tree. Not visible to the player.
- One `ReopenTests` case failed in one of three whole-project runs and passed in the other two. Not touched by this plan.

## Open for later

- At 150 percent in the smallest window the middle of Add a game is about 110 units high: the status line and Browse… need scrolling. For the owner's acceptance (UIA-051).
- Scaling of the other dialogs and of the menus is 08-15.
- Suggestions (08-04), PCGamingWiki (08-05), drop (08-06).

## Known Stubs

None added. `IdMessage`, the stub of 08-01, is filled, and entry 2 of `.planning/WINDOWS.md` is closed.

## Self-Check: PASSED

The four created files exist, and the six commits are ancestors of HEAD.
