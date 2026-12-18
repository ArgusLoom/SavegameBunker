---
phase: 07-app-shell
plan: 12
subsystem: ui
tags: [wpf, settings, window-state, reopen, log, about, crash-report]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-04 SettingsStore and FileLog, 07-10 StartupFlow and the dialog host, 07-11 blocked-game notices and the copy
provides:
  - the window opens at its saved place, size and maximized state, never off screen; the last selected game is selected at the start; settings are read after the guard (500 ms bound) and saved at exit inside the one 2 s bound
  - a settings file that does not parse is reported once as a snackbar with Open folder and is never written
  - Reopen last games list as a Settings menu entry (never read at the start), Open log folder, About, and the caption "Backups go to {folder}"
  - the log of a run (start, load, recovery, each operation, each game) with ids, paths, counts and codes only
  - one unexpected-error dialog for a faulted operation, a failed start step, an unhandled failure of the window and an unobserved task
  - BHV-UI-220 to 228 and BHV-LOG-008 to 010; BHV-UI-051, 057 and 061 point at them
affects: [07-13 spec texts (draft list below), 07-14, Phase 8 theme entries and the user guide link]

requirements: [APP-09, APP-10, APP-03]
plan_head_before: 7c49b54974606182a89a7d3c4e94fee54b322d13
plan_head_after: 1a361c8b617d9cb244614203410f54d5c67954b4
commits: 6
actuals:
  tokens: 112000
  tasks: 3
  commits: 6

tech-stack:
  added: []
  patterns:
    - "One AppServices record (engine, settings store, log) built from one PhysicalFileOperations and one AppLocations"
    - "The Reopen offer is a plain field of the settings keeper and the shell; the start never reads it, and its file is checked off the UI thread"
    - "Reopen runs a second StartupFlow with the steps of the launch (recovery, settings snackbar, reminder) replaced by no-ops"
    - "The bridge logs from the engine thread, the shell logs from its own flows; both write only kinds, ids, phases, counts and error codes"
    - "Unhandled-failure hooks live in Infrastructure, the one folder allowed to name the dispatcher's event arguments"

key-files:
  created:
    - src/SavegameBunker.App/Infrastructure/AppServices.cs
    - src/SavegameBunker.App/Infrastructure/UnexpectedErrorHooks.cs
    - src/SavegameBunker.App/ViewModels/SettingsKeeper.cs
    - src/SavegameBunker.App/ViewModels/AboutViewModel.cs
    - src/SavegameBunker.App/ViewModels/CrashReport.cs
    - src/SavegameBunker.App/Views/WindowPlacer.cs
    - src/SavegameBunker.App/Views/AboutView.xaml
    - src/SavegameBunker.App/Views/AboutView.xaml.cs
    - tests/SavegameBunker.App.Tests/ViewModels/SettingsKeeperTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/ReopenTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/AboutTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CrashReportTests.cs
    - tests/SavegameBunker.App.Tests/Views/WindowPlacerTests.cs
  modified:
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/SavegameBunker.App.csproj
    - src/SavegameBunker.App/Infrastructure/AppComposition.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellPlatform.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/QueueBridge.cs
    - src/SavegameBunker.App/ViewModels/StatusBarViewModel.cs
    - src/SavegameBunker.App/ViewModels/CatalogChanges.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/ViewModels/IShellPlatform.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/SavegameBunker.Core/Logging/FileLog.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/settings-and-log.md
    - docs/wiki/log.md

key-decisions:
  - "FileLog.EnsureFolderAsync is a small Core addition: the log makes its folder with the first entry, which at the Error level may never come, so Open log folder would find nothing"
  - "Reopen records the marker through IShellEngine.RecordOpenCatalogAsync and the exit waits for it before it clears the marker"
  - "An unexpected failure keeps the red status text and adds the dialog; the whole exception goes to the log at Error before the dialog is tried"
  - "The About version is the title bar's helper (2.0 for 2.0.0.0), not the three-part form of the artboard"
  - "The check of every game is logged at Debug as a whole, so an Info log is not a log of sweeps"
---

# Phase 7 Plan 12: Settings, Reopen, log, About and the unexpected-error dialog Summary

The window comes back where it was left, the start reads settings without letting them choose a list, and what a run does is in a log a player can open from the Settings menu or About. Anything unexpected becomes one plain dialog instead of the end of the app.

## What was built

1. **Window state and settings (task 1, `73ea445` red, `815fb1e` green).** `AppServices` bundles engine, settings store and log over one `PhysicalFileOperations`. `SettingsKeeper` loads after the single-instance guard with a 500 ms bound, takes the log level from the file, names invalid entries in the log, and saves at exit only when something it owns changed (an unparsable file is never written). `WindowPlacer` keeps the window on the virtual screen and clamps it to the minimum. The window is placed before it is shown; the last game is selected when it is still listed, else the first row (UI-SPEC 12.1). A file that does not parse shows a snackbar with Open folder after the recovery and report dialogs.
2. **Reopen, log folder, About (task 2, `bb3fcb4` red, `004879e` green).** The Settings menu follows UI-SPEC section 7: caption, Change backup folder, Refresh, Open games list, Reopen last games list (file name beside it, the reason as tooltip when off), Open log folder, the theme entries (the only disabled ones), About. Reopen runs the steps of the start without recovery, settings snackbar and reminder, updates the marker and the status bar, and turns the list that was open into the offer. About shows the 88 DIP icon (high quality scaling), "SavegameBunker {version}", "Built {date} · © ArgusLoom" with unknown parts left out, one sentence, the log folder link and one default Close. `BuildDate` is stamped only when the build is given it, as v1 does.
3. **Log and unexpected error (task 3, `0506cd0` red, `1a361c8` green).** `QueueBridge` logs each operation (start, phases at Debug, end with milliseconds) and each game outcome (type name, and for a failure code, arguments and cause); the shell logs the start, the load counts, the recovery step and the close. `CrashReport` words the report (activity, innermost message, reassurance, no stack or type name); `ReportUnexpected` writes the whole exception at Error, sets the status text and shows the dialog. A faulted operation, a failed start step, `ObserveAsync`, the dispatcher's unhandled failure and an unobserved task all reach it.

## Log lines (test paths only, user profile segments left out)

One start (fake engine, two games; the reminder asked and was answered yes):
```
2026-12-18T03:24:14.449Z info start 2.0, games list C:/fake/games.json
2026-12-18T03:24:14.455Z info games list loaded: 2 games, 0 problems
2026-12-18T03:24:14.460Z info recovery ended, a question was asked: False
2026-12-18T03:24:14.482Z info operation BulkBackup 2 started
2026-12-18T03:24:14.487Z info game alpha EnsureBackupCreated
2026-12-18T03:24:14.487Z info game beta EnsureBackupCreated
2026-12-18T03:24:14.487Z info operation BulkBackup 2 ended after 4 ms
```
One backup and one failure (real engine, temp world):
```
2026-12-18T03:24:14.202Z info games list loaded: 2 games, 0 problems
2026-12-18T03:24:14.259Z info operation Backup 2 started
2026-12-18T03:24:14.353Z info game alpha EnsureBackupCreated
2026-12-18T03:24:14.376Z info operation Backup 2 ended after 116 ms
2026-12-18T03:24:14.383Z info operation Backup 3 started
2026-12-18T03:24:14.386Z error game beta EnsureBackupFailed BackupRootUnavailable <temp>\SavegameBunker.AppTests\<id>\backups
2026-12-18T03:24:14.386Z info operation Backup 3 ended after 3 ms
```

## Verification as printed

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 Warning(s), 0 Error(s)
- `dotnet test tests/SavegameBunker.App.Tests -c Release`: `Passed!  - Failed: 0, Passed: 988, Skipped: 8, Total: 996`
- `dotnet test tests/SavegameBunker.Core.Tests -c Release`: `Passed!  - Failed: 0, Passed: 1468, Skipped: 22, Total: 1490`
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: `Wiki lint: 0 error(s), 0 warning(s).`
- Red runs failed on assertions: task 1 (Failed 27, Passed 9 of 36), task 2 (Failed 17, Passed 1 of 18; Core FileLogTests Failed 1 of 11), task 3 (Failed 11 of 11). Four red tests (two About fit tests and Reopen_is_disabled_while_something_runs of task 2, the start-log test of task 3) ended by a wait bound instead of an assertion, because the stub gave them nothing to wait for.
- The V2 acceptance suite was not run: the only Core change is the added `EnsureFolderAsync`.

## Deviations from Plan

### Auto-fixed / added

**1. [Rule 2 - Missing critical functionality] `FileLog.EnsureFolderAsync`.** Open log folder must work before the first entry; the log made its folder only with an entry, which at Error level may never come. Added a method that chains on the log's own tail and never throws, with `FileLogTests.The_log_folder_is_created_without_an_entry_so_it_can_be_opened_before_the_first_one` (BHV-LOG-010, a Core file the plan did not list). Commit `004879e`.

**2. [Rule 3 - Blocking] The unhandled-failure hooks sit in Infrastructure.** `DispatcherUnhandledException`'s arguments are in the banned `System.Windows.Threading`; only Views and Infrastructure may name them, so `UnexpectedErrorHooks` lives there instead of `App.xaml.cs`. Commit `1a361c8`.

**3. [Rule 1 - Test data] `lastGame` lives inside `windowState`.** My first test JSON put it at the top level; the tests and the file-shape test were corrected (`815fb1e`).

**4. The Settings menu order** follows UI-SPEC section 7 (Change backup folder first), not the order the menu had.

**5. The start test in the tests of the plan:** `AppWorld.Dispose` now flushes the log before deleting the folder, and `WorldRig` passes the log to the shell (harness only).

## Assumptions

- G11 snackbar shows in the Sweep step, after the recovery and report dialogs.
- Start selection (12.1) applies only when a settings keeper is present; a Reopen selects the first row because the last game belongs to the other list.
- Screens are the virtual screen union; an L-shaped gap between monitors is not detected.
- The version in About and the title bar is `2.0` for assembly version 2.0.0.0 (one helper, BHV-UI-244); the artboard's "2.0.0" would need a different title bar too.
- A log entry for an unexpected exception holds the exception text (type, message, stack): that is the one place a message of the failure is written. File contents never are; failures of a game carry the error code and its arguments (paths, ids) but not the exception detail.
- `Reopen` is off while the list loads (`IsLoading`) as well as while an operation runs.

## Known Stubs

None. The user guide link of About is not a stub: it is not shown until Phase 8 (PA-04).

## UNOWNED / left out

- The operation-specific wording of artboard 39 ("The backup of X stopped because of an unexpected error. Your save folder wasn't changed.") is not built; the dialog is the generic report of v1. Owner: plan 07-13 (spec texts) or the owner's acceptance.
- Theme entries (Follow Windows, Light, Dark) stay disabled with the Phase 8 hint (APP-13).
- The unhandled-failure hooks and the window placement call in `App.xaml.cs` are glue that no test reaches; the code they call is tested.

## Draft texts for owner acceptance and plan 07-13

Reopen_NoOffer, Reopen_SameList, Reopen_Gone, About_Sentence, Crash_Hint, Settings_Unparsable, Settings_OpenFolder, Menu_BackupsGoTo; the Reopen entry shows the file name as its gesture text.

## New window states and dialogs

- Window at its saved place, size and maximized state; the last game selected at the start.
- Snackbar "settings file couldn't be read" with Open folder.
- Settings menu: caption "Backups go to {folder}", Reopen last games list (file name beside it; tooltip with the path or the reason when off), Open log folder, About SavegameBunker.
- About dialog (icon, heading with version, build line, sentence, Open the log folder link, Close).
- Unexpected-error dialog "Something went wrong" (Show details, Close), which can stack two deep.

## Threat Flags

| Flag | File | Description |
|------|------|-------------|
| threat_flag: log-content | src/SavegameBunker.App/ViewModels/ShellViewModel.cs | an unexpected exception is written whole to the log; its message can hold a path |

## Self-Check: PASSED

All created files exist; commits `73ea445`, `815fb1e`, `bb3fcb4`, `004879e`, `0506cd0`, `1a361c8` are ancestors of HEAD.

## After the plan

The orchestrator ran the whole suite. One App test failed under load:
`RestoreActionsTests.A_backup_folder_that_does_not_answer_holds_neither_the_window_nor_a_later_start`. The list selects its first game by
itself, so the detail pane could take the listing hold that was meant for the restore. The test now clears the selection and waits for the
pane's last read before it holds the listing (`ece431a`). It then passed in 4 of 4 runs beside the Core suite. About, the
unexpected-error dialog and the settings snackbar were rendered in both themes, at full size and at 1000 x 500. All three are readable and
fit. No defect was found in the product code.

Open for owner acceptance (07-14):

- "Show details" in the unexpected-error dialog opens the log folder; the label promises the details themselves.
- The status bar also says "The operation stopped because of an unexpected error." while the dialog is open.
