---
phase: 07-app-shell
plan: 10
subsystem: ui
tags: [wpf, startup, recovery, restore, reminder, dialogs, command-gate]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-09 lock hook (RowListViewModel.SetRestoreLocked), CloseFlow, leftover warning in the detail pane; 07-08 bulk backup and band; 07-03 queue bridge
  - phase: 05-restore
    provides: RestoreRecovery scan/assess/execute and the state table (used as is, no Core change)
provides:
  - the ordered start (load, recovery, leftovers, damaged-list or not-loaded report, check, reminder) that begins after the window is shown (StartupFlow)
  - the damaged-entries report, the "games list could not be loaded" centre and the checking state of the window
  - recovery after an interrupted restore as one queue operation of kind Recovery, with the recovery dialog (command cards, Keep link, Open folder, Not now)
  - the lock of Restore of a game while an interrupted restore of it is open (Back up stays on)
  - leftover-folder warnings in the detail pane at the start
  - the startup reminder and the band buttons Choose backup folder / Check again for an unreachable backup folder
  - BHV-UI-185 to 197 in ui-shell.md (194 the reminder, 195 the health check of the backup folder); BHV-UI-024, 025 and 056 point at them
affects: [07-11 backup folder choice (adds the copy offer to ChooseBackupFolderCommand), 07-13 spec texts (draft list below), 07-14]

requirements: [RST-08, APP-03, APP-11]
plan_head_before: 23d451856f0ae8f5de7c00f942f983217a75a014
plan_head_after: c4c93664f4a67ee03f64051c50c8c2d5b6e7cbd6
commits: 6
actuals:
  tokens: 56000
  tasks: 3
  commits: 6

tech-stack:
  added: []
  patterns:
    - "The start is a plain sequence of guarded awaited steps; a step that throws is reported and the later ones still run"
    - "All recovery questions of a start are one queue operation: the queue's current item is the UI state, so no start command is enabled between two questions"
    - "A recovery outcome reaches the rows only through the queue bridge (ReportGameCompleted); a game is locked unless every journal naming it completed"
    - "A dialog body that needs more than text is a view model with a DataTemplate in ShellDialog and a ChoiceMade event that ends the dialog with an id"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/StartupFlow.cs
    - src/SavegameBunker.App/ViewModels/CatalogReport.cs
    - src/SavegameBunker.App/ViewModels/RecoveryFlow.cs
    - src/SavegameBunker.App/ViewModels/RecoveryDialogViewModel.cs
    - src/SavegameBunker.App/ViewModels/StartupReminder.cs
    - src/SavegameBunker.App/Views/RecoveryDialogView.xaml
    - src/SavegameBunker.App/Views/RecoveryDialogView.xaml.cs
    - tests/SavegameBunker.App.Tests/ViewModels/StartupFlowTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RecoveryFlowTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RecoveryEngineTests.cs
    - tests/SavegameBunker.App.Tests/Views/RecoveryDialogTests.cs
    - tests/SavegameBunker.App.Tests/Harness/InterruptedRestore.cs
  modified:
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
    - src/SavegameBunker.App/ViewModels/StatusSweep.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/AppComposition.cs
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
    - src/SavegameBunker.App/Views/VerdictBandView.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs

key-decisions:
  - "Recovery scans (read-only) outside the queue, then runs one Recovery operation only when there is something to ask or the journals folder cannot be listed"
  - "A journal that names a game that has no row locks that game for a later list; a journal that names no game locks no row"
  - "The reminder waits on StatusSweep.WhenSettledAsync (true when every game has a result, false when the list is replaced first) and reads the rows on the UI thread"
  - "The reminder is skipped when the backup folder is unreachable: the band already says so"

metrics:
  duration: two sessions
  completed: 2026-12-17
---

# Phase 7 Plan 10: The ordered start, recovery, reminder Summary

The app now opens at once and tells the truth about the list it read, looks after an interrupted restore before anything is checked (one operation, one dialog per journal, only a pressed choice runs), and asks at most once about unsaved play, last.

## What was built

- **Task 1** (36f739b red, 940d06f green): the window is shown first; `StartupFlow` runs the steps in order. Damaged entries and an unloadable list have their own report and window state. BHV-UI-185 to 187.
- **Task 2** (88433c3 red, 357556d green): `RecoveryFlow` drives `RestoreRecovery` through the queue. Silent table rows run without a dialog; every other row asks with exactly the choices of the decision. The dialog never preselects or focuses a card; Enter is Not now. `Executed` gets the choice that was pressed and the assessment that was shown, and a changed disk re-asks in the same operation (three times at most). Not now, band Cancel and closing the window end a question as Not now. Outcomes are reported per game; Restore of a game stays off unless every journal of it completed. Leftover folders are posted to the detail pane. BHV-UI-188 to 193, 196, 197.
- **Task 3** (231bfdc red, c4c9366 green): the reminder is the last step (once per launch, after the check settled, skipped after any earlier dialog, with an unreachable folder, with nothing to back up). Yes runs the band's bulk backup after the dialog closed. The band's Choose backup folder opens the folder dialog through a gated command; Check again was already wired and is now covered. Nothing is stored. BHV-UI-194, 195; BHV-UI-024 and 056 updated.

## Verification as printed

- Task 1 green: `Passed!  - Failed: 0, Passed: 54, Skipped: 0, Total: 54` (StartupFlow/MainWindowBinding/ShellTracer/ResxCoverage); full App.Tests `Passed: 777, Skipped: 8, Total: 785`.
- Task 2 red: `Failed: 61, Passed: 1, Total: 62`; green: the three recovery classes `Failed: 0, Passed: 62` plus the closing-while-asked test.
- Task 3 red: 9 of 27 StartupFlowTests failed; green `Passed: 27`.
- Final: `dotnet test tests/SavegameBunker.App.Tests -c Release` printed `Passed!  - Failed: 0, Passed: 854, Skipped: 8, Total: 862`; `dotnet build SavegameBunker.sln -c Release -warnaserror` gave 0 warnings, 0 errors; `scripts/lint-wiki.ps1` 0 errors, 0 warnings. Core and acceptance suites were not run: no Core or acceptance file changed.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Test helper built a DateTimeOffset from a local DateTime with the wrong offset**
- **Found during:** Task 2 green
- **Issue:** `Reports.Archive` threw for `DateTime.Now`-based times, which faulted the load in 14 recovery tests
- **Fix:** the tests take the local time from `TimeProvider.System.GetLocalNow().DateTime` (also what the banned-API list wants)
- **Files modified:** tests/SavegameBunker.App.Tests/ViewModels/RecoveryFlowTests.cs
- **Commit:** 357556d

**2. [Rule 1 - Bug] One recovery test used a coverage value that does not mean "not proven covered"**
- **Fix:** `AsideCoverage.NotChecked` instead of `NotCovered`
- **Commit:** 357556d

**3. [Rule 3 - Blocking] Existing tests asked for no dialog while their games needed a backup**
- **Found during:** Task 3 green (full suite)
- **Issue:** with the reminder in place, the silent recovery rows, the leftover test and three StartupFlow tests saw a second dialog
- **Fix:** those tests use backed-up games; the reminder has its own tests. No production behaviour changed for them.
- **Commit:** c4c9366

**4. [Rule 2 - Missing critical] Close while a question is open was untested**
- **Fix:** added `Closing_the_window_while_a_question_is_open_is_Not_now_and_the_window_may_close`
- **Commit:** 357556d

No Core change. No Rule 4 stop.

## Assumptions

- Recovery's scan runs outside the operation (it only reads), so a start with no interrupted restore never occupies the queue.
- The reminder for one game is shown (the "not when 1 or 2 appeared" rule of 12.5 is about other dialogs, not the number of games); its title and the Back up button use the one/many band texts.
- "Names, sizes and free space": the list shows `name · size` per game and the note shows the total and the free space of the drive.
- A cancelled sweep (user Cancel) leaves the reminder waiting; the start task then never completes, nothing awaits it.

## Known Stubs

- Leftover warnings are posted once at the start. A later Refresh reloads the rows and drops them until the next start (RowListViewModel.Load resets leftovers). Documented, not wired: the plan only asks for the start. Recorded in the windows ledger.
- No placeholder text, empty UI data or TODO was added.

## Draft texts for owner acceptance and plan 07-13

NotLoaded_Hint, Damaged_Loaded_None, Damaged_Reason_DuplicateId / UnsafeId / MissingId / MissingDisplayName, Damaged_Continue_None, Recovery_Changed, Recovery_Unreadable_Body, Recovery_ListFailed_Title / Body, Recovery_Failed_Title / TitleNoGame / Next, Recovery_Unsettled_Title / Body, Band_Recovery_Title, Band_Recovery_Waiting, Reminder_Body_One / Many, Reminder_Entry, Reminder_Note, Reminder_NoteFree, Reminder_NotNow. All carry a DRAFT or Phase 7 draft comment in `Strings.resx`.

## New window states and dialogs

States: "Checking your games…" before the list is read (no dialog in the way); games-list-not-loaded centre with Refresh; band "Looking after an interrupted restore" (bytes read, or "Waiting for your answer") with Cancel; Restore off with its reason for a game with an open interrupted restore; leftover warning in the detail pane at the start; band Choose backup folder enabled.
Dialogs: damaged-entries report; games-list-could-not-be-loaded report; recovery dialog (cards, Keep the folders link, Open folder, Not now); unreadable-journal variant; journals-folder-cannot-be-listed notice; recovery failure notice; unsettled notice; startup reminder.

## Threat Flags

| Flag | File | Description |
|------|------|-------------|
| threat_flag: disk-mutation-from-ui | src/SavegameBunker.App/ViewModels/RecoveryFlow.cs | The only new path that mutates player data runs a Core recovery action; it runs only for a choice the player pressed, with the assessment shown, and the dialog has no default card. Covered by the plan's threat model (mitigate). |

## Self-Check: PASSED

- Created files exist: StartupFlow.cs, CatalogReport.cs, RecoveryFlow.cs, RecoveryDialogViewModel.cs, StartupReminder.cs, RecoveryDialogView.xaml(.cs), the four test files and the harness file (checked with `[ -f ]`).
- Commits are ancestors of HEAD: 36f739b, 940d06f, 88433c3, 357556d, 231bfdc, c4c9366.

## After the plan

The orchestrator rendered every new state and dialog in both themes and at 1000 x 500 and compared them with artboards 25, 36 and 37.
Three findings, each with a red test first (`bc5efb2`), then the fix:

- The names on the recovery cards had no text colour of the theme and drew almost black on the dark surface. The card style now sets
  `SavegameBunkerTextBrush`.
- At the smallest window the recovery dialog was 35 px too tall, so focusing Not now scrolled its title out of view. The existing
  "fits the smallest window" test never resized the window. Cards and the safe box are tighter and the keep link carries its
  description on the same line; a new test resizes to 1000 x 500 and asserts the title and Not now are in view without scrolling.
- The centre for a malformed games list said "then choose Refresh" twice. The hint line now shows only when the reason does not say it.

Open for owner acceptance (07-14):

- Dates follow the Windows culture while the texts are English, so a German Windows shows "25 Nov. 2026" and "17 Dez. 2026" beside
  English sentences. This holds for every date in the app, not only here.
- While the games are checked at the start, every row sits under "Needs you".
- If the player cancels the start-up check, the reminder is never shown in that launch; nothing waits on it.
