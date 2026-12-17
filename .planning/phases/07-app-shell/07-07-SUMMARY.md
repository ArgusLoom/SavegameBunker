---
phase: 07-app-shell
plan: 07
subsystem: ui
tags: [wpf, wpf-ui, fluent-window, list, detail-pane, context-menu, shortcuts, dialog-host, snackbar, command-gate]

requires:
  - phase: 07-app-shell
    provides: 07-01 tracer (QueueBridge, CommandGate, StaHost, BindingErrorTrace, ViewModelBoundaryTests)
  - phase: 07-app-shell
    provides: 07-05 GameState, formats and the colour tokens
  - phase: 07-app-shell
    provides: 07-06 Rows, Detail, Band and StatusBar view models, the sweep and the status words
provides:
  - MainWindow as a FluentWindow with the four zones (band, list beside detail pane, status bar) and the first-run centre
  - Row, more-actions and Settings menus on the real ContextMenu, Ctrl+B as a window input binding, Refresh, Open save folder, Open games list
  - IShellPlatform and ShellPlatform (the one place that starts a process or opens a picker)
  - DialogRequest, IShellDialogs, DialogHost over one ContentDialogHost, the ShellDialog template, the failure-with-a-fix request
  - SnackbarViewModel and SnackbarView on TimeProvider
  - CommandGate.SetDialogOpen (O-01), one flag that only the start rule reads
  - Test harness WindowRig, ShellRig, Visuals, FakePlatform, FakeDialogs
  - BHV-UI-140 to 149 and 235
affects: [07-08 bulk run, 07-09 restore (Ctrl+R, Restore buttons), 07-10 to 07-14 every dialog and snackbar message, 07-13 modal child windows, Phase 8 add and find games]

actuals:
  tokens: 137335
  tasks: 3
  commits: 3

tech-stack:
  added: []
  patterns:
    - "A ContextMenu is a separate visual tree: the row (or the more button) carries the shell in Tag, the menu takes it as DataContext through PlacementTarget.Tag, and every item passes the row as CommandParameter"
    - "Every zone is one UserControl over its own view model; the window opens off screen in a test per state and theme and the binding trace must stay empty"
    - "A dialog is a DialogRequest answered with a button id; one host, one template, one gate flag set before the show and cleared before the answer"
    - "A test that needs Ctrl sets the left Ctrl entry of the thread key table for one key event, because WPF reads the left and right key and not the generic one"

key-files:
  created:
    - src/SavegameBunker.App/Views/VerdictBandView.xaml
    - src/SavegameBunker.App/Views/VerdictBandView.xaml.cs
    - src/SavegameBunker.App/Views/GameListView.xaml
    - src/SavegameBunker.App/Views/GameListView.xaml.cs
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Views/StatusBarView.xaml
    - src/SavegameBunker.App/Views/SnackbarView.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/DialogHost.cs
    - src/SavegameBunker.App/Views/Converters/SymbolNameConverter.cs
    - src/SavegameBunker.App/Views/Converters/GroupSummaryConverter.cs
    - src/SavegameBunker.App/Infrastructure/ShellPlatform.cs
    - src/SavegameBunker.App/ViewModels/IShellPlatform.cs
    - src/SavegameBunker.App/ViewModels/DialogRequest.cs
    - src/SavegameBunker.App/ViewModels/SnackbarViewModel.cs
    - tests/SavegameBunker.App.Tests/Harness/WindowRig.cs
    - tests/SavegameBunker.App.Tests/Harness/ShellRig.cs
    - tests/SavegameBunker.App.Tests/Harness/Visuals.cs
    - tests/SavegameBunker.App.Tests/Harness/FakePlatform.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeDialogs.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs
    - tests/SavegameBunker.App.Tests/Views/DialogHostTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/SnackbarViewModelTests.cs
  modified:
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/Views/DetailView.xaml.cs
    - src/SavegameBunker.App/Views/StatusBarView.xaml.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/CommandGate.cs
    - src/SavegameBunker.App/ViewModels/RowViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/Themes/Styles.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/SavegameBunker.App/App.xaml.cs
    - tests/SavegameBunker.App.Tests/ShellTracerTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CommandGateTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RowListViewModelTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "Group headers are plain, not sticky: the section 5 fallback; the list is a grouped virtualised ListView with IsVirtualizingWhenGrouping and no sort of its own"
  - "The list's selection lives in the view model; the ListView only carries user gestures to it, and a selection change outside a gesture is put back from the view model"
  - "Menus and the more button share one GameMenu resource (x:Shared off); the Tag/PlacementTarget pattern is the only way an item reaches the shell"
  - "ShellPlatform opens only a folder or a .json file; any other file is shown selected in Explorer and never started; every path is one argument"
  - "The dialog-open flag blocks the start rule only: window actions that start no operation (open a folder) stay enabled, and cancel stays enabled"
  - "The snackbar has its own timer on TimeProvider and does not use the library's timeout, which cannot pause"

patterns-established:
  - "WindowRig opens the shipped window over a FakeEngine off screen and returns a rig whose UntilAsync pumps the posted work and the dispatcher"
  - "A menu or a dialog button is clicked through its automation peer, so the real click handler and the real command run"

requirements-completed: []

duration: not captured (the session was compacted twice)
completed: 2026-12-17
plan_head_before: c01c8d38b26a1eb99c50a2e733f1fb0a8b5de7b8
plan_head_after: 3402f5b8cd9aa590fd80dd5fa5d6fe337ac530b9
commits: 3
status: complete
---

# Phase 7 Plan 07: The window on the tested view models, menus and shortcuts, one dialog host and one snackbar Summary

**The main window now shows the band, the grouped virtualised list, the detail pane and the status bar over the view models of 07-06, with real menus and Ctrl+B, and every later flow has one dialog host, one snackbar and a command gate that refuses starts behind an open dialog.**

`requirements-completed` is empty on purpose: APP-03 and APP-12 are shared with later plans, so the ready-ids gate holds them back until the last plan that names them.

## Accomplishments

- **The four zones (Task 1, BHV-UI-140 to 143).** `MainWindow` is a `ui:FluentWindow` (Mica, title bar with the icon, 1200 x 760, minimum 1000 x 500) with the band, a list column of 340 to 440 beside a `GridSplitter`, the detail pane and the status bar, each its own `UserControl`. The list has the search box, a grouped `ui:ListView` with virtualisation on while grouped (`IsVirtualizingWhenGrouping`, pixel scroll, recycling), 40 px rows, group headers with a chevron that folds the group, a no-match message with Clear search, and Add game and Find games disabled with "Not available yet" (PA-01). The detail pane scrolls, has an empty, a single and a several-games view, an `InfoBar` slot that takes a list of notices and shows none, and the facts and backups. With no games the first-run centre replaces band and columns. Every icon-only button has a tooltip and the same `AutomationProperties.Name`; every text is a `Strings` entry. `MainWindowBindingTests` opens the window per state (no games, normal, several selected, blocked, drive offline, running) in both themes and asserts that the binding trace stayed empty.
- **Menus and shortcuts (Task 2, BHV-UI-144 to 147).** Row menu (Back up, Open save folder, Remove from list disabled), the more button of the detail pane, and the Settings menu (Refresh, Open games list in editor, Theme entries disabled). A right-click on an unselected row selects it first; a menu left open on game A acts on A while Ctrl+B acts on the selection; the menu key and Shift+F10 open the menu of the focused row; during a run every item that starts something is disabled, also in a menu that was already open. `IShellPlatform` / `ShellPlatform` is the one place that starts a process: a folder or a `.json` file is handed to the shell as one path argument, any other file is shown in Explorer with `/select,`; a missing save folder, a missing games list, a games list without an editor and a failed start each give their own v1 sentence in the status bar. Refresh reloads and keeps the selection; the band's "Check again" runs it.
- **Dialogs and the snackbar (Task 3, BHV-UI-148, 149, 235).** `DialogRequest` (title, severity, body, entries, content, buttons with role, default, closes, dismiss and a `Run`) is answered by `IShellDialogs.ShowAsync` with the id of the button that ended it. `DialogHost` marshals from any thread to the UI thread, shows one dialog at a time in request order, lets a failing show fail its own caller only, and gives the dismissing id for Esc and for a cancelled token. `ShellDialog` is the one template: icon, a title of two lines with the full text as tooltip, body, a list in a box of about six rows, the buttons in request order. `SnackbarViewModel` shows a message for six seconds on `TimeProvider`, stops while the pointer is over it or it has focus, restarts on a new message, and closes with its button or Esc. `CommandGate.SetDialogOpen` is the one flag (O-01); only the start rule reads it, and a change raises every command. `DialogRequest.Failure` builds the section 9 "Failure with a fix" request from an `OperationError` through `Messages.Describe`.

## Task Commits

1. **Task 1: The main window shows the band, the list, the detail pane and the status bar** - `44fa099` (feat)
2. **Task 2: Menus and shortcuts act on the right game, and opening a folder or the games list reports what happened** - `a60758c` (feat)
3. **Task 3: One dialog host and one snackbar, and nothing starts behind an open dialog** - `3402f5b` (feat)

`plan_head_before: c01c8d38b26a1eb99c50a2e733f1fb0a8b5de7b8`, `plan_head_after: 3402f5b8cd9aa590fd80dd5fa5d6fe337ac530b9`, 3 commits measured with `git rev-list --count`. `actuals.tokens` is chars/4 over the 47 files this plan changed, read at their final size.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 Warning(s), 0 Error(s).
- `dotnet test SavegameBunker.sln -c Release --no-build`: V1 acceptance Passed 348, Skipped 25, Total 373; V2 acceptance Passed 417, Skipped 6, Total 423; App tests Passed 499, Skipped 8, Total 507; Core tests Passed 1465, Skipped 22, Total 1487; Failed 0 everywhere.
- `AppExemptFolderScanTests` (Core): Passed 3. `scripts/lint-wiki.ps1`: 0 error(s), 0 warning(s).
- `grep -n "MessageBox"` over `src/SavegameBunker.App` names only `StartupErrorBox.cs`. `GameListView.xaml` has `IsVirtualizingWhenGrouping` once and `SortDescriptions` zero times.
- Mutation checks: `StatusLine` broken to `StatusLineX` in `DetailView.xaml` turned all 12 state cases red once the assertion was moved inside the themed call. Before that fix the same mutation left all 12 cases green (Deviation 1); a scratch test showed the trace did hold two binding errors, so the flaw was in the test, not in the trace. With `SetDialogOpen(true)` removed from `DialogHost`, the O-01 test fails on `BackUpCommand.CanExecute`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] The binding-error assertion in the state theory did not fail**
- **Found during:** Task 1 verification (mutation check)
- **Issue:** the lambda returned a value and the assert ran after the themed block, so a broken binding left all 12 cases green.
- **Fix:** the assertion moved inside the themed call; the mutation now fails 12 of 12.
- **Files modified:** `tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs`
- **Commit:** `44fa099`

**2. [Rule 3 - Blocking] The row style targeted `ui:ListViewItem` but a plain `ListView` generates `ListViewItem`**
- **Found during:** Task 1
- **Fix:** the list is a `ui:ListView`; the group style and the ancestor lookups follow.
- **Commit:** `44fa099`

**3. [Rule 3 - Blocking] A test host crashed on `DateTime.Now` (Local kind) in a report**
- **Fix:** tests build times with `TimeProvider.System.GetLocalNow().DateTime`.
- **Commit:** `44fa099`

**4. [Rule 3 - Blocking] A left-over background edit wrote a second `xmlns:ui` and `xmlns:vm` into `Styles.xaml`**
- **Fix:** the duplicate attributes were removed; the file equals the committed one apart from line endings.

### Plan items taken differently

- Sticky group headers are not built; plain headers, as the plan allowed.
- Ctrl+R and the Restore buttons are left to 07-09, Back up all and Choose backup folder to 07-08 and 07-11; the band's buttons other than Cancel and Check again are disabled with "Not available yet", the multi-select buttons likewise.
- No percent bar on a row: `RowViewModel` exposes no percent value to bind.
- The title bar shows the name only; no assembly version exists in the v2 project.
- The shell failure text sits in the status bar until a later plan gives failures their dialogs.
- Stacked monograms in the multi view are omitted.
- `RowViewModel.IsCollapsed` (with a test in `RowListViewModelTests`) and `DetailViewModel.Notices` are small additions to the tested view models.
- The open flag stops starts only, as the plan says. "Open save folder" and "Open games list" start no operation, so they are not refused behind a dialog; the siblings of the dialog host are disabled by `ContentDialogHost`, so the menus are not reachable then anyway.
- Task 1 had its red phase as compile errors, and code came before its test in places; the tests were then written to fail on a wrong binding and proven so by mutation (see Verification).
- `AppComposition` builds the engine only, so the gate and the dialog host are made in `App.xaml.cs` and handed to the shell and the window.
- The plan-level step "start the app once with a test catalog and compare with artboards 01, 02, 03 and 16" was not done: the app records the open catalog under the real `%LOCALAPPDATA%\SavegameBunker` on start, and this run was forbidden to touch it. The state tests open the real window off screen instead; they check bindings and structure, not pixels, so no difference to the artboards has been looked at.

## What the dialog host does without the flag

Observed by removing `SetDialogOpen(true)` from `DialogHost` for one run of the O-01 test: with the dialog open over an idle queue, a Ctrl+B event raised on the dialog body and on the window started nothing (`ContentDialog` and the host take the key), but `BackUpCommand.CanExecute` stayed true and the open row menu item stayed enabled. The flag is what makes the commands themselves refuse; the key route alone is absorbed by the host in this setup, which the test does not rely on.

The modal-child-window case (a window that is modal on its own, which the dialog flag would not cover) has no consumer in this plan. It is for 07-13.

## Known Stubs

- The Phase 8 entry points (Add game, Find games, Remove from list, Theme entries) and the band and multi-select buttons that belong to 07-08, 07-09 and 07-11 exist as disabled controls with the tooltip "Not available yet". They are intentional and resolved by those plans.

## Threat Flags

None: `ShellPlatform` starts a process, which the plan's threat model names (T-07-20); it takes the path as one argument and opens only a folder or a `.json` file.

## Self-Check: PASSED

- All created files exist; commits `44fa099`, `a60758c` and `3402f5b` are ancestors of HEAD.
