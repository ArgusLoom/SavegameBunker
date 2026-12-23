---
phase: 08-remaining-ui
plan: 06
subsystem: ui
tags: [wpf, drag-and-drop, add-game, overlay]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: AddGameFlow.Command with an optional save folder (08-01)
provides:
  - "A save folder dropped onto the window opens Add a game with it (BHV-UI-268 to 272)"
  - "ViewModels/DropFolder, the one-existing-folder rule"
  - "Views/DropTarget, the decisions of a drag; MainWindow.DropTarget; the DropOverlay element"
affects: [08-15, 08-17, 08-18]

requirements: [APP-13]
requirements-completed: []
plan_head_before: afa2037f5f680538546f7e0b7652ee53370113ed
plan_head_after: 269b8134ae1143b47cb75bb130a565c1db4dea29
commits: 4
actuals:
  tokens: 13400
  tasks: 2
  commits: 4

tech-stack:
  added: []
  patterns:
    - "A Leave of a drag takes effect one UI turn later, so that the Enter of the next child can take it back"
    - "Drag handlers are tested by raising the routed events with DragEventArgs built by reflection"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/DropFolder.cs
    - src/SavegameBunker.App/Views/DropTarget.cs
    - tests/SavegameBunker.App.Tests/ViewModels/DropFolderTests.cs
    - tests/SavegameBunker.App.Tests/Views/DropTargetTests.cs
  modified:
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "The window answers on the Preview drag events: the search box takes drags itself and would swallow them"
  - "Every payload that is not one existing folder is refused window-wide, dragged text included, as in v1"
  - "A drop that was taken is not cancelled by a later drag; it is dropped only if Add game can no longer start"

coverage:
  - id: D1
    description: "Only one existing folder is accepted, checked off the UI thread, and only while Add game could start; late answers show nothing"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ViewModels/DropFolderTests.cs (BHV-UI-268)"
        status: pass
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/Views/DropTargetTests.cs (BHV-UI-269)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The window shows the tint, the dashed accent border and the card, in both themes and inside the smallest window"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "DropTargetTests (BHV-UI-270); ScalingTests (BHV-UI-270)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A folder dragged from Explorer and dropped opens Add a game with it"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "DropTargetTests (BHV-UI-271, 272), drag events raised by the test"
        status: pass
    human_judgment: true
    rationale: "No real drag from Explorer was made; it needs the mouse of the person at the computer (UIA-039)"

duration: 20min
completed: 2026-12-23
---

# Phase 8 Plan 06: Drop a save folder onto the window Summary

**One existing folder dragged over the window tints it with a dashed accent border and a card naming the folder, and dropping it opens Add a game with the folder filled in; everything else gets the no-drop cursor.**

## Performance

- Duration: about 20 minutes (from the commit times; the start was not recorded).
- Tasks: 2. Commits: 4 (before this summary).

## Commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `289414e` | test(08-06): the drop rule and the drop target of a save folder, failing |
| 1 | `80675ab` | feat(08-06): the drop rule and the drop target of a save folder |
| 2 | `3d87d32` | test(08-06): the window accepts a dropped save folder, failing |
| 2 | `269b813` | feat(08-06): a save folder dropped onto the window opens Add a game |

## How DragLeave between children is handled

WPF raises DragLeave on the part the pointer left and DragEnter on the next one, in one call. `Leave()` therefore only posts the end of the drag; an `EnterAsync` or `Over` that comes before it takes it back. An Enter with the same files is the same drag: the folder is not checked again and the overlay stays. A real exit from the window has no Enter after it, so the posted end runs. While a Leave is pending, an arriving answer shows nothing.

## Late answers

Each drag has a number. An answer counts only for the drag it was asked for, so nothing shows after Leave, after Drop or for a newer drag. The tests hold the check back and release it late.

## TDD Gate Compliance

- **RED, task 1** (`289414e`): 22 cases against stubs, 10 failed on assertions; target `DropFolderTests.One_existing_folder_is_accepted_with_its_path`, `RED_EVIDENCE_OK`. The refused-payload cases passed against the stub, as a stub refuses all.
- **RED, task 2** (`3d87d32`): 83 cases, 11 failed. Target `MainWindowBindingTests` (BHV-UI-142) failed on `Assert.True(AllowDrop)`, `RED_EVIDENCE_OK`. The other 10 failed because the overlay element did not exist, not on an assertion.
- **GREEN** `80675ab`, `269b813`. No test was changed in a GREEN commit. No refactor commit.
- `289414e` was amended once before any later commit: nested test helper classes hid the test names from the wiki lint.
- Records under `.gsd/tdd-evidence/08-06/` (ignored).

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 warnings, 0 errors |
| `dotnet test tests/SavegameBunker.App.Tests -c Release --no-build` | 1127 passed, 0 failed, 8 skipped (of 1135) |
| task 1 filter (DropFolderTests, DropTargetTests, ViewModelBoundaryTests) | 29 passed, 0 failed |
| task 2 filter (DropTargetTests, MainWindowBindingTests, ScalingTests, UiPitfallTests) | 89 passed, 0 failed |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c 'AllowDrop="True"' .../MainWindow.xaml` | 1 |
| `grep -c "Assert.False(rig.Window.AllowDrop" .../MainWindowBindingTests.cs` | 0 |

The filtered runs used `--no-build` after the one build. The full solution, the Linux leg and CI were not run.

## Looked at

Renders of the test window at 1000 x 500 with the overlay, list and first run, both themes, compared with `ui-spec/18-drop-save-folder.png`. Card, path and border show in full. The card has no drop shadow, unlike the artboard. The throwaway render test was removed.

## Real app check

Release build on a temp catalog; no other instance was running; `settings.json` and `open-catalog.txt` were saved and restored.

- The window started, responded, registered as an OLE drop target (`OleDropTargetInterface` window property) and closed normally.
- **Open: no real drag from Explorer was made** (UIA-039, owner's check): overlay while dragging, no flicker across the window, Add a game on drop, no-drop cursor for a file.
- A drag from an Explorer that runs as administrator onto the app that does not is refused by Windows without any event.
- **Not usable yet:** Find games, Remove from list, delete of a backup, theme switch, user guide link.

## Deviations from Plan

**1. [Rule 1] Preview drag events instead of DragEnter, DragOver, DragLeave and Drop.** The search box is a text box and handles drags itself; on the bubbling events a folder over it would never reach the window. v1 used the Preview events too.

**2. Artboard number.** The plan names `ui-spec/11`; the drop artboard is 18.

**3. Additions beyond the plan's members:** `DropTarget.PathsOf` (a payload that fails to hand over its data has no paths), `ShownPath` (the cut path), and an optional check parameter of the constructor so a test can hold the answer.

## Decisions Made

See `key-decisions`.

## Open for later

- **Owner acceptance (08-18):** the real drag (UIA-039). The plan's flagged assumption stands: a folder dragged while Add game is off gets only the no-drop cursor, where v1 also said why.
- **08-17:** UIA-039 still holds the v1 steps and says the window accepts no drop; 08-17 rewrites it.
- The path's tooltip cannot be hovered: the overlay takes no hit test and shows only during a drag. It is set as the plan says.

## Known Stubs

None.

## Self-Check: PASSED

The four created files exist, and the four commits are ancestors of HEAD.
