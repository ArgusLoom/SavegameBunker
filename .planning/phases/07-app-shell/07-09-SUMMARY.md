---
phase: 07-app-shell
plan: 09
subsystem: ui
tags: [wpf, restore, bulk-restore, close-flow, command-gate, dialogs]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-08 backup actions, bulk run, band, command gate; 07-03 queue bridge and operation queue
provides:
  - restore of one game from Ctrl+R, the row menu and a backup's own button, with one question (Cancel is the default) and words for every outcome
  - one BulkRestore operation behind the several-games view's Restore button (question per game with Restore backup, Skip this game, Cancel all; games left out are named)
  - the lock after an open interrupted restore, which disables Restore only (RowListViewModel.SetRestoreLocked is the hook 07-10 feeds)
  - leftover-folder warning in the detail pane with an Open folder button, the restored status line, the safety-copy note
  - CloseFlow and CloseCoordinator: closing the window asks what the queue's kind and phase call for (APP-06)
  - OperationContext.LeaveFinishing in Core
  - BHV-UI-170 to 184 and 236; BHV-UI-023 marked superseded by APP-06
affects: [07-10 recovery outcomes (feed the lock), 07-11 backup folder choice and the copy to a new folder (names its folders in CloseFacts), 07-13 spec texts, 07-14]

requirements: [APP-01, APP-03, APP-04, APP-06, APP-12]
plan_head_before: 91bc2d5072401dbc5e671ed4650a62f59d8fbd84
plan_head_after: a69dd8ada27af375ae82c2468695a1214eb68cda
commits: 8
actuals:
  tokens: 51000
  tasks: 3
  commits: 8

tech-stack:
  added: []
  patterns:
    - "A bulk restore is one queue operation whose body is the single restore in a loop; each game leaves the final step (LeaveFinishing) before the next question"
    - "Closing the window is one pure function over the queue state (CloseFlow.Decide) plus a coordinator that carries it out; the window's OnClosing only asks the coordinator and refuses in the final step whatever the coordinator said"
    - "A window test closes a real Window; the harness tears a rig down with CloseWithoutAsking so held work cannot trap it"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/CloseFlow.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RestoreActionsTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/BulkRestoreTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CloseFlowTests.cs
    - tests/SavegameBunker.App.Tests/Views/RestoreWindowTests.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowCloseTests.cs
  modified:
    - src/SavegameBunker.Core/Operations/OperationContracts.cs
    - src/SavegameBunker.Core/Operations/OperationQueue.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/ViewModels/RestoreActions.cs
    - src/SavegameBunker.App/ViewModels/RestorePromptText.cs
    - src/SavegameBunker.App/ViewModels/StatusSweep.cs
    - src/SavegameBunker.App/ViewModels/RowViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
    - src/SavegameBunker.App/ViewModels/BulkSummary.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Views/VerdictBandView.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - tests/SavegameBunker.App.Tests/Harness/HoldingEngine.cs
    - tests/SavegameBunker.App.Tests/Harness/WindowRig.cs
    - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/log.md

key-decisions:
  - "The lock after an open interrupted restore disables Restore only; Back up stays enabled (owner 2026-12-17, R-01)"
  - "Nothing closes the window or ends the process in the final step; the ten-second bound never applies there; MainWindow.OnClosing refuses it even if the flow said yes"
  - "A question that waits for the player (AwaitingConfirmation) is cancelled and the window closes with no question of its own; a catalog write is waited for with no question and no cancel; a status sweep and a scan never hold the window"
  - "Current saves are called backed up only when SafetyCopy is not null"

requirements-completed: []

duration: 4 sessions
completed: 2026-12-17
---

# Phase 7 Plan 09: Restore for one and several games, and closing the window Summary

**One click and one question restore a game, one operation restores several, a left-over folder warns in the detail pane, and closing the window now asks what the running work calls for and never cuts off the final step.**

## Accomplishments

- **Task 1 (one game).** `RestorePromptText.Single` builds the question (newer-saves warning first, the backup, the folder replaced or the link, the safety copy or "no saves", the incomplete-backup line); Cancel is the default and dismiss. `RestoreActions.Start` runs the engine restore with the ask, the swap-begin callback and the status check against the restored archive. `RowViewModel` carries `Restored`, `Leftovers` and the restore lock; `DetailViewModel` shows "Backed up · restored the ‹date› backup just now", the safety-copy note, a Restore button per backup and the leftover warning with Open folder. Ctrl+R, the row menu and the backup button share one path.
- **Task 2 (several games).** `RestoreActions.StartBulk` runs one `BulkRestore` operation: one question per game with Restore backup, Skip this game and Cancel all, games with no restorable backup or an open interrupted restore are left out and named, the band says "Restoring n of N · name", the closing line is built by `BulkRunRules.RestoreOutcome` (a failure wins over a skip). Each game ends with `LeaveFinishing` so the Cancel button's final-step state does not stick.
- **Task 3 (closing).** `CloseFlow.Decide` is a pure table over kind and phase; `CloseCoordinator.RunAsync` asks, cancels once and waits at most ten seconds (`TimeProvider`), and keeps waiting in the final step. `MainWindow.OnClosing` cancels the close, hands it to the coordinator and closes when it says yes; a second close click while it decides asks nothing.

## Verification (what I ran)

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- `dotnet test SavegameBunker.sln -c Release --no-build`: App `Passed! - Failed: 0, Passed: 755, Skipped: 8, Total: 763`; Core `Passed! - Failed: 0, Passed: 1467, Skipped: 22, Total: 1489`; Acceptance `Passed! - Failed: 0, Passed: 417, Skipped: 6, Total: 423`; V1 acceptance `Passed! - Failed: 0, Passed: 348, Skipped: 25, Total: 373`.
- The close, restore and bulk restore test classes ran three more times in a row: 62 of 62 passed each time (a check for flakiness; the waits are tasks and polls, no fixed sleeps).
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: `Wiki lint: 0 error(s), 0 warning(s).`
- No `testhost` or `SavegameBunker` process was left running after the runs.
- Not run: the app by hand and the CI legs on Linux. The layout of the new dialogs and states was not compared with the artboards (the orchestrator renders them).

## Red runs

- Task 1 red: 26 failed, 3 passed of 29, on assertions (the window tests by timeout or a missing menu item, because the stubs start nothing).
- Task 2 red: 10 failed, 1 passed.
- Task 3 red (`41094f4`): `Failed: 39, Passed: 9, Total: 48`. The 9 passes are cases where the stub (close at once, no question) is already the right answer.
- The Core addition `LeaveFinishing` has its own red run (`37d97a9`) and code commit (`57fd31b`).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] `OperationContext.LeaveFinishing` added to Core**
- **Found during:** Task 2 (bulk restore)
- **Issue:** Once a game enters the final step the queue stays in Finishing to the end of the operation, so every later question of a bulk restore would sit in Finishing: Cancel disabled and the close flow refusing.
- **Fix:** `OperationContext.LeaveFinishing()` and `OperationQueue.LeaveFinishing(id)`; two tests in `OperationQueueTests`. Red `37d97a9`, code `57fd31b`.
- **Files modified:** `OperationContracts.cs`, `OperationQueue.cs`, `OperationQueueTests.cs`
- **Commit:** 57fd31b

**2. [Rule 3 - Blocking] StatusSweep overload instead of an optional parameter**
- **Found during:** Task 1
- **Issue:** An optional `DateTime?` after the `CancellationToken` trips CA1068.
- **Fix:** an overload with the restored archive time; the old signature stays.
- **Commit:** d4908fa

**3. [Rule 3 - Blocking] The notice button sits below the InfoBar**
- **Found during:** Task 1
- **Issue:** The WPF-UI `InfoBar` shows no `Content`, so the Open folder button cannot go inside it.
- **Fix:** a `StackPanel` with the bar and the button under it (automation id `NoticeAction`).
- **Commit:** d4908fa

**4. [Rule 1 - Bug] Test harness torn down through the close flow**
- **Found during:** Task 3
- **Issue:** `WindowRig.Dispose` called `Window.Close()`, which now starts the flow and would trap a window with held work.
- **Fix:** `MainWindow.CloseWithoutAsking()` (internal, documented as a test teardown); the shipped window never calls it.
- **Commit:** a69dd8a

### Departures from the plan text

- The bulk result is shown as a snackbar, not as a band result (the band result of 07-08 is for backups).
- A bulk run shows only the running row as Restoring; the other rows are not marked Waiting.
- Ctrl+R restores the focused game only; the several-games view does the bulk run.

## Assumptions

- Listings for Ctrl+R, the menu and the bulk plan are read synchronously on the UI thread. A gap between listing and start would let another command through, so the read is kept in one step.
- A game with no restorable backup, or with an open interrupted restore, is left out of a bulk restore; when more than one game is left out for the same reason the caption counts them (owner 2026-12-10).
- A cancel asked for already (`CancelRequested`) is waited for without a second question.
- A flow that throws closes the window unless the queue is in the final step.
- The relocation folders in the close question come from 07-11; until then the question uses the sentence without folder names (`Close_Relocation_BodyNoFolders`).

## Texts that are my draft and need the spec in 07-13 (section 16)

The incomplete-backup prompt line; `Restore_Stopped_*` partial and cancelled reasons; `Restore_Cancelled_Title`; `Restore_Pending`; `Reason_RestoreOpen`; `Band_Cancel_FinalStep`; the `Restore_Bulk_*` family; `Band_BulkRestoring_Title`; `Close_BulkRestore_Body`; `Close_Relocation_BodyNoFolders`; `Close_Final_BodyNoGame`; `Close_Recovery_Body`.

## Known Stubs

- Recovery outcomes that join the restore lock: owner 07-10 (`RowListViewModel.SetRestoreLocked` is ready).
- Folder names in the "Stop copying and close?" question: owner 07-11 (`CloseFacts.RelocationFrom` and `RelocationTo` are null until then).
- "Choose backup folder…" in the band and Settings stay "Not available yet": owner 07-11.
- Spec confirmation of the draft texts above: owner 07-13.
- UNOWNED: none.

## Window states and dialogs added (for rendering against the artboards)

Dialogs:
1. Restore question for one game (title, newer-saves warning first when it applies, backup line, folder replaced or link, safety copy or "no saves", incomplete line; Restore and Cancel, Cancel default).
2. Restore question in a run of several games (adds the next-game line; Restore backup, Skip this game, Cancel all; Cancel all default).
3. Restore stopped, failed, cancelled and "interrupted restore pending" dialogs with the words for each cause.
4. "Stop the backup and close?", "Stop the restore and close?", "Stop copying and close?" (warning; Cancel and close, Keep waiting as default); variants for a run of several games with the finished count none, one or many.
5. "SavegameBunker can't close yet" (info; one button Keep waiting) in the final step of a restore and while a recovery works.

Band and rows: "Restoring ‹game›"; "Restoring n of N · name"; Cancel disabled in the final step with a tooltip; row shows Restoring.

Detail pane: Restore button per backup (tooltip names the lock reason or the restore tip); safety-copy note under a backup; status line "Backed up · restored the ‹date› backup just now"; warning bar for a left-over folder with an Open folder button; the locked Restore state.

Snackbars: restore done, bulk restore result, games left out.

## Threat flags

None beyond the plan's register. The restore asks first and writes nothing on Cancel; the lock disables Restore only; the final step cannot be closed or cancelled; the close flow adds no disk access.

## After the plan: findings of the orchestrator's check

Found by reading the code and by rendering the window against the artboards; each has a test that failed first.

| Finding | Fix |
|---------|-----|
| Cancel and close, answered when the final step had just begun, was refused instead of waiting for its end (UI-SPEC section 9) | The answer counts: wait without a limit, then close (BHV-UI-182) |
| Ctrl+R and the restore of several games read the backup folder on the UI thread (against T-07-19); this replaces the first assumption above | Read on the thread pool, start afterwards only when nothing changed meanwhile (BHV-UI-247) |
| A blocked game was restored by a run of several games; an unreadable folder or a missing drive counted as "no backup"; Ctrl+R with only incomplete backups did nothing without a word | Left out as "can't be restored right now", and Ctrl+R says why (BHV-UI-248) |
| The accent was on "Restore backup", and on no button of the close questions | The accent marks the default button; `DialogButtonRole.Primary` is gone (BHV-UI-249) |
| The snackbar after a restore was cut, with both buttons outside the bar | The text wraps (BHV-UI-250) |
| No restore icon on "Restore…"; no backup date in the band | Both added (BHV-UI-170, 175) |
| One test read the list of backups without waiting for it and failed in the full run | The test waits |

More draft texts for section 16 (07-13): `Restore_Bulk_Unavailable_One`, `Restore_Bulk_Unavailable_Many`, `Band_Restoring_From`.

## Self-Check: PASSED

Created files exist (`CloseFlow.cs`, five test files). Commits found on the branch: 37d97a9, 57fd31b, 064faee, d4908fa, a4d4665, 5506ad4, 41094f4, a69dd8a.
