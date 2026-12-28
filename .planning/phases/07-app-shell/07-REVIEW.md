---
phase: 07-app-shell
reviewed: 2026-12-28
depth: standard
scope: plans 07-08 to 07-13 (code at commit 23578c3); 07-01 to 07-07 are in 07-REVIEW-INTERIM.md
findings:
  critical: 0
  warning: 5
  info: 4
  total: 9
status: resolved
---

# Phase 7: Code Review Report (plans 07-08 to 07-13)

**Reviewed:** 2026-12-28, by the orchestrator, no separate reviewer
**Code read:** in `ViewModels` the backup, restore, bulk, close, start, recovery, folder change, settings, crash report and About classes, `CommandGate`, `QueueBridge`, `StatusSweep` and `ShellViewModel`; `ShellEngine`, `ShellPlatform`, `SingleInstanceGuard`, `UnexpectedErrorHooks`, `WindowPlacer`, `DialogHost`, `MainWindow.xaml.cs`, `App.xaml.cs`; in Core `OperationQueue`, `ArchiveRelocator`, `SettingsStore` and `FileLog`. XAML was not read again.
**Status:** the five warnings are fixed in `e94b56d`; the four notes stay as they are

## Summary

No way was found to lose a save folder or an archive. A restore takes only an archive the engine lists for that game, the pane drops the backups of the game before when the selection changes, and the copy to a new folder never replaces a file. The one finding that could lose data concerns the games list (WR-01) and needs a slow disk.

WR-01 to WR-03 and WR-05 were reproduced by a test that failed before the fix. WR-04 was found by reading; its fix has no test of its own.

## Warnings (all fixed)

### WR-01: A change could write the games of one list into another

**File:** `CatalogChanges.cs` (`RunAsync`), `ShellViewModel.cs` (`Refresh`)
**Issue:** A Refresh and a Reopen read the games list outside the queue. When such a read ended while Find games looked at the disk inside its write, the session already held the new list. The writer compared the new file with itself, found no outside change and wrote the games of the list before into it. In the same way a Refresh that ended after a Reopen put the list before back into the session, under the name of the new one.
**Fix:** The change is refused with the existing dialog for a list that changed outside when the session holds other data than at its start. Reopen is off while a Refresh reads.
**Remaining:** The list the window reads again after a change is not part of that block, so Reopen pressed in the moment after a change can still be overtaken by it on a very slow share. The next change is then refused or goes to the list the session holds; Refresh repairs the window.

### WR-02: Change backup folder switched without naming a game it could not read

**File:** `RootChangeFlow.cs` (`RunAsync`)
**Issue:** A game whose old archive folder could not be listed was named only when another backup was missing at the new folder. With nothing else missing the folder was switched with "Backups now go to {0}.", although that game may have backups in the old one.
**Fix:** The offer is shown in that case too and names the game.

### WR-03: After a copy the switch waited for the check of all games

**File:** `RootChangeFlow.cs` (`CopyAsync`)
**Issue:** The flow waited for `Drained`, which includes the background check that the copy had interrupted. With many games the dialog closed and nothing was said until the check ended; an operation started meanwhile made the switch fail as busy after a complete copy.
**Fix:** It waits for `UserWorkEnded`, as the comparison does.

### WR-04: The first backup could wait for the check of all games

**File:** `ShellActions.cs` (`StartWhenIdleAsync`)
**Issue:** The same wait as WR-03, in the short moment in which the write of the first backup folder still leaves the queue.
**Fix:** The same.

### WR-05: The result of a bulk backup stayed after Reopen

**File:** `ShellViewModel.cs` (`BeginLoading`)
**Issue:** "This run: ..." and the names of failed games belonged to the list that was open before.
**Fix:** Reopen ends the result, as Refresh does.

## Notes (not changed)

- **IN-01** `App.xaml.cs`, `SettingsStore.cs`: when the 2 seconds at exit run out, the process ends inside the save. The settings of that run are lost, a hidden `.settings.json.*.tmp` stays and no log line says so; "window closing" without "settings saved" after it is the only sign. Seen once on a busy machine. The old file stays whole.
- **IN-02** `MainWindow.xaml.cs`: a shutdown of Windows closes the window whatever `OnClosing` answers, so the place of the window and the selected game are not noted then. An interrupted restore is covered by the journal. Read, not tried.
- **IN-03** `WindowPlacer.cs`: the check uses the rectangle around all screens. With screens of different size a window can lie in a corner that no screen shows. Fixed later, in `746d6cd`.
- **IN-04** `StartupReminder.cs`: Back up is the default of the reminder, as specified, so Enter or Space pressed just after the start begins a backup. This may explain the unexpected bulk backup 3 seconds after a start in the acceptance; not proven. A backup changes no saves.

## Follow-up: review of the whole v2 code (2026-12-28)

A second review covered all of `src/`. Its fourteen findings were checked against the code and fixed in `746d6cd`; the behaviour entries are listed in `docs/wiki/log.md` under the same date. Each fix has a test; twelve were seen failing before the fix. The tests for the place of the window and for the start of the folder picker were written together with their fix.

Left as it is: taking one game out of several selected games through UI Automation is still undone by the list (BHV-UI-328).
