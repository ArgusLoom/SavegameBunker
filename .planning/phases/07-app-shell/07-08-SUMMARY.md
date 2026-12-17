---
phase: 07-app-shell
plan: 08
subsystem: ui
tags: [wpf, backup, bulk-run, catalog-writer, dialogs, command-gate]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-07 window zones, dialog host, snackbar, command gate flag, menus
provides:
  - one-game backup from click to result (snackbar or failure dialog with its fix), Back up anyway, cancel that leaves nothing behind
  - first-backup dialog "Where should backups go?" with a live overlap check, and the catalog change flow (CatalogChanges) that tells why a change was refused
  - one BulkBackup operation behind the band's "Back up n games" and the several-games view's "Back up selected"
  - BulkSummary, the one pure function that counts results into five kinds (PA-05), and BulkRun, the band's view of a run
  - CommandGate.StartCommands, so a test walks every command that starts something
  - BHV-UI-150 to 163
affects: [07-09 restore (Restore buttons, close during a run), 07-11 backup folder choice from the band and Settings, 07-13 spec texts, 07-14]

requirements: [APP-01, APP-03, APP-04, APP-05, APP-06, APP-12]
plan_head_before: d7aa752f34d7780b7a35f685c90ee7078d5c5139
plan_head_after: 766106f07b8c870cfaedc16ef78ca869dd6449da
commits: 6
actuals:
  tokens: 58763
  tasks: 3
  commits: 6

tech-stack:
  added: []
  patterns:
    - "A bulk run is one queue operation whose body is the single-game body in a loop; the games the loop never reached are reported as cancelled in a finally block, so the five counts always add up to the games of the run"
    - "The band is told the games of a run before the queue reports its start (posted, so the order is the queue's) and builds the result when the queue leaves the operation"
    - "A test that must cover every command walks the gate's own list (CommandGate.StartCommands) instead of naming the commands"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/BulkSummary.cs
    - src/SavegameBunker.App/ViewModels/CatalogChanges.cs
    - src/SavegameBunker.App/ViewModels/BackupFolderChooser.cs
    - src/SavegameBunker.App/ViewModels/FolderChoiceViewModel.cs
    - src/SavegameBunker.App/ViewModels/DialogButtonState.cs
    - tests/SavegameBunker.App.Tests/ViewModels/BackupActionsTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CatalogChangesTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/BackupFolderChooserTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/BulkBackupTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/BulkSummaryTests.cs
    - tests/SavegameBunker.App.Tests/Harness/HoldingEngine.cs
  modified:
    - src/SavegameBunker.App/ViewModels/BackupActions.cs
    - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/QueueBridge.cs
    - src/SavegameBunker.App/ViewModels/CommandGate.cs
    - src/SavegameBunker.App/Views/VerdictBandView.xaml
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md

key-decisions:
  - "The run result is the band's verdict with its caption and buttons replaced (counts, failed names, Show in folder, close); it ends at dismiss, at the start of any operation but the background check, or at Refresh"
  - "Back up selected takes the ticked games whatever their state; the size caption of the several-games view sums the games of that same rule"
  - "Overall bytes of a run count only the packing of the running game; a game of unknown size joins the total when its first report after the reading phase names its size"
  - "NoChanges stays on a row until the run ends, then the row shows its checked state"

requirements-completed: []

duration: 3 sessions
completed: 2026-12-17
---

# Phase 7 Plan 08: Backup, first folder and bulk run Summary

**One game, many games and the first backup now run from the window: results in snackbars or one dialog with the fix, a first-backup folder dialog over the catalog writer, and a bulk run whose band counts five kinds that always add up.**

## Accomplishments

- **Task 1 (one game).** `BackupActions.Present` words every `EnsureBackupResult` case by `Match`; Back up anyway is in the row menu, the more menu and the snackbar; a cancel in each engine phase leaves no new file and the row as it was; the row gets its status from the backup's own second completion (R-04).
- **Task 2 (first folder, refused changes).** `CatalogChanges` is the one road to the catalog writer and words every refusal (changed outside, damaged entries, write failure, folder overlap). `BackupFolderChooser` asks "Where should backups go?" and checks the folder live against every save folder; same-drive folders are accepted without a remark.
- **Task 3 (bulk).** One `BulkBackup` operation loops the games in list order with the single-game body and no dialog per game; the band says "Backing up 2 of 4 · name" over the overall bytes, rows wait / show percent / show No changes, a failed game keeps its state and its reason in the detail pane, and the band ends the run with "This run: ..." plus Show in folder and a close button. `Back up selected` in the several-games view is live.

## Verification (what I ran)

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors (also with `-warnaserror`).
- `dotnet test tests/SavegameBunker.App.Tests -c Release`: `Passed! - Failed: 0, Passed: 664, Skipped: 8, Total: 672` (the 8 skips are the existing environment skips of `WindowsPathCanonicalizerContractTests` and `LayoutWindowsFixtureTests`).
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: `Wiki lint: 0 error(s), 0 warning(s).`
- Core tests and the acceptance suite were not run (the orchestrator runs the full solution).

## Red runs

- Task 1 red: 25 failed, 5 passed, all on assertions. Task 2 red: 36 failed, 23 passed, all on assertions (the stale-answer test on a `TimeoutException`, because the stub never ran the check).
- Task 3 red (`07fcbe3`): `BulkBackupTests` 14 failed, 0 passed: 2 `Assert.Equal` collection differences, 2 string differences, 3 `Assert.True`, 7 `TimeoutException` (the stub commands never start a run, so a test that waits for the run to enter its hold times out; the wait was shortened to 15 s for this class). `BulkSummaryTests` failed on assertions against a stub that counts nothing (that first run was cut off by my own 110 s timeout, so its exact total is not recorded). The red commit carries the stubs (commands that do nothing, `Count` returning zeros).
- Between red and green I corrected the tests, not the assertions' meaning: the scripted engine used a local-kind `DateTime` that `Reports.Of` rejects (it threw inside the run, which made the first runs of the green code look broken), the real-engine failure case was changed from "a file where the archive folder belongs" (which the engine reports so that the game is counted blocked, not failed) to "another program holds the only save file" (a plain failure), and the several-games caption expectation names the two games without a backup. These edits are in `766106f`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Follow-ups of a dialog button were gated by the dialog itself**
- **Found during:** Task 2. A fix button runs while its dialog is open, and the gate refuses every start while a dialog is open.
- **Fix:** the follow-ups (`BackUpIfIdle`, `CheckAgain`, `ChooseBackupFolder`) ask the queue (`CommandGate.CanStartIn(Queue.Current)`), not the gate.
- **Commit:** 4096d35.

**2. [Rule 3 - Blocking] A stale background process overwrote `BackupActions.cs`**
- **Found during:** Task 1. A hung earlier shell command woke up when killed and wrote old content over the committed file; restored with `git checkout -- <file>`; the tree was clean afterwards. Nothing of it reached a commit.

**3. [Rule 2 - Missing critical] Start commands had no list to walk**
- **Issue:** the acceptance test "every command the gate made is disabled mid-run" needs the gate's own list. Added `CommandGate.StartCommands` (the commands made by `MakeStart`), no change of behaviour.

### Departures from the plan text

- "Cancel before game one starts: all cancelled" is tested as a cancel inside the first game (`A_cancel_inside_the_first_game...`). A cancel strictly before the first `BackUpAsync` cannot be forced without a race; the loop does check the token before each game (`if (cancellationToken.IsCancellationRequested) break;`), and the games it never reaches are reported as cancelled in a `finally`.
- The `finally` that reports unreached games is the only structure around the engine calls; there is no `catch` of our own.
- `RowViewModel.cs`, `GameListView.xaml` and `IShellEngine` changes listed in the plan's file guidance: `RowViewModel.cs` needed none (the existing `RowActivity.Waiting/NoChanges` were enough); `ProbeFolderAsync` and `SaveCatalogAsync` were added to `IShellEngine` in Task 2 as planned.

## Assumptions

- Blocked = `LayoutSaveFolderContainsBackup`, `LayoutSaveFolderInsideBackup`, `LayoutUnknown`, `BackupRootUnavailable` (PA-05, the plan's text); every other `Failed` code is failed. The test enumerates every `ErrorCode`.
- A game found unchanged (`Reused`, and `NothingToProtect`) shows No changes until the run ends; the spec's section 12.4 then shows its normal state.
- Failed names appear in the band's caption after the counts, not as a second line.
- Show in folder opens the backup folder (resolved from the catalog at click time), not the folder of one archive.
- The disabled "Restore newest backups…" button of the several-games view and the "Choose backup folder…" band button keep "Not available yet" (owners below).

## Texts that are my draft and need the spec in 07-13 (section 16)

`FolderChoice_Invalid`, `FolderChoice_CannotCheck`, `FolderChoice_OverlapInside`, `FolderChoice_OverlapContains`, `Dialog_CatalogNotSaved_Title`, `Dialog_BackupFolderOverlap`, `CatalogDamagedLine_Unknown`, `Result_Nothing_Missing`, `Result_Nothing_Empty`, `Bulk_Summary_Incomplete` (" · n incomplete"), `Bulk_Summary_Failed` (" · Failed: names"), `Band_Dismiss_Tooltip`.

## Destination rule check (T-07-28)

`DriveType` and `DriveInfo` occur only in `src/SavegameBunker.App/Platform/DriveHints.cs` (14 hits). They pick the starting folder of a picker, probe readiness, and name a drive kind for display ("USB drive"); nothing branches on a volume or drive type to refuse, redirect or relocate a folder. The only refusal of a backup folder is the layout overlap rule (equal, inside, containing a save folder).

## Known Stubs

- Band button "Choose backup folder…" (drive-missing row) and Settings entries stay "Not available yet": owner 07-11.
- "Restore newest backups…" in the several-games view, row Restore buttons, Ctrl+R, and closing the window during a run: owner 07-09.
- Spec confirmation of the draft texts above: owner 07-13.
- UNOWNED: none.

## Window states and dialogs added (for rendering against the artboards)

Dialogs:
1. Failure of one game: "‹game› can't be backed up" (error icon, cause, optional unreadable-files list; buttons Choose backup folder… or Check again, and Close).
2. First backup: "Where should backups go?" (note, folder field with Browse…, green or red status line with drive kind and free space, Use this folder (disabled until usable) and Cancel).
3. "The games list was changed outside SavegameBunker" (warning; Open games list, Close).
4. "The games list can't be changed right now" (damaged entries, warning; lines listed; Open games list, Close).
5. "The games list wasn't changed" (error; write failure, or backup folder that overlaps a save folder; Close).

Snackbars: created (size, Show in folder), already backed up (date, Back up anyway), partial (n files), nothing to protect (missing or empty), "Backup cancelled — no backup folder chosen."

Band: one game running (existing); bulk running ("Backing up 2 of 4 · name", bar over overall bytes, caption with size/rate/time, Cancel); bulk finished (verdict title, caption "This run: ... · n incomplete · Failed: names", buttons Show in folder and ×); "Back up n games" primary button enabled.

Rows: Waiting, percent on the running row, No changes. Detail pane: error InfoBar with the reason of the last failed backup of that game. Several-games view: "Back up selected" enabled, size caption by the same games. Menus: "Back up anyway" in the row menu and the more menu.

## Threat flags

None beyond the plan's register: the catalog is written only through `CatalogSession` (T-07-24), `BulkSummary` is tested over every `ErrorCode` (T-07-25), the overlap check is live per backup (T-07-26), cancel leaves no staging file (T-07-27, tested in each engine phase for one game), no volume rule exists (T-07-28).

## Self-Check: PASSED

- Created files exist: `BulkSummary.cs`, `CatalogChanges.cs`, `BackupFolderChooser.cs`, `FolderChoiceViewModel.cs`, `DialogButtonState.cs`, the five new test files and `HoldingEngine.cs` (checked in `git diff --name-status` of the plan range).
- Commits are ancestors of HEAD: 8e491ef, 00e49c2, 223e20c, 4096d35, 07fcbe3, 766106f (`git rev-list --count` over the plan range prints 6).
