---
phase: 07-app-shell
reviewed: 2026-12-17T00:00:00Z
depth: deep
scope: interim review of plans 07-01 to 07-07 (code at commit 01b38c9, diff base 4959eef)
files_reviewed: 64
findings:
  critical: 0
  warning: 8
  info: 2
  total: 10
status: resolved
---

# Phase 07: Interim Code Review (plans 07-01 to 07-07)

**Reviewed:** 2026-12-17
**Depth:** deep
**Code read from:** a fixed copy of the repository at 01b38c9. Nothing in the working tree was read or changed.
**Status:** issues_found

## Summary

The Core side held up. The adversarial reading of ArchiveRelocator, PhysicalFileOperations, StatusEngine,
SettingsStore, FileLog, OperationQueue and the archive store found no way to lose, overwrite or corrupt a backup
or save folder (stage, verify, hash-compare, publish-never-overwrite order is intact; cancellation cleans staging;
the settings write is temp plus replace; the log chain serialises and rotates correctly). No Critical finding.

The defects sit in the App layer and are mostly about the player being told something that is not true, or being
left with a state that only a manual Refresh repairs:

- After the first backup creates the backup folder, every other game flips to "Can't check" with Back up disabled (WR-01).
- A save folder that cannot be read is worded "No saves yet" when no backup folder is chosen (WR-03).
- A plain click after a search keeps hidden games ticked, so a later bulk Back up acts on games the player is not looking at (WR-04).
- One failing status check abandons the rest of the sweep and leaves the other rows "Checking" forever (WR-02).

Proof levels: **Run** = I wrote a temporary test in the review copy, ran it, saw the wrong result, then deleted the
test. **Read** = proved by reading the code only. Findings for the known items (list does not regroup, Refresh during
a sweep, missing version/percent/multi-view tones, non-sticky headers) are deliberately not repeated. Later plans
07-08 to 07-13 (bulk, close flow, recovery, root change and relocation, settings keeper and log wiring) were not
reported as missing.

## Warnings

### WR-01: After a first backup creates the backup folder, all other checked games lose "Back up"

**File:** `src/SavegameBunker.App/ViewModels/RowListViewModel.cs:245-257` (cause), `src/SavegameBunker.App/ViewModels/StatusSweep.cs:66-86,119-125` (no re-check), `src/SavegameBunker.App/ViewModels/RowViewModel.cs:241-249`
**Proof:** Run (view-model level, `FakeEngine` with a root that is `FolderMissing` until the backup runs).
**Failure sequence:**
1. Backup folder does not exist yet. The start-up sweep probes it once (`FolderMissing`) and every game gets verdict `BackupFolderNotAvailable`. Rows read Unknown/RootMissing and Back up is enabled (`RowViewModel.Availability`, line 245-249), by design, so the first backup can create the folder.
2. The player backs up game A. The backup creates the folder. `CheckAfterWorkAsync` probes again and posts presence `Available`.
3. `SetRoot(Available)` re-applies the OLD report of every other checked game (B, C, ...) under the new root. The old report says "backup folder not available", which under an available root maps to `Unknown/BackupFolder` ("This game can't be checked right now.") and `CanBackUp` becomes false.
4. Nothing re-checks B and C: the sweep keeps `_checked` and only re-runs after a pre-emption. Run output: `before g2 canBackUp=True`, `after g1 Current, g2 Unknown/BackupFolder canBackUp=False "Can't check"`, band `CantCheckSome`, `CheckCalls(g2)==1`.
The player cannot back up any second game until a manual Refresh. The same stale report comes back whenever a share was offline during the last sweep and a later operation posts `Available` again.
**Fix:** In `StatusSweep.PostRoot` remember the last presence; when it changes (in either direction) forget the checked set (`_checked.Clear()` under `_gate`). After a single-game operation ends, start a sweep for the games without a result (the same place that restarts a pre-empted sweep). In `SetRoot`, do not re-apply a report that was taken under a different, unavailable root; mark those rows Checking instead.

### WR-02: One throwing status check abandons the whole sweep and leaves the rest "Checking" forever

**File:** `src/SavegameBunker.App/ViewModels/StatusSweep.cs:76-84,101-109`
**Proof:** Run for the behaviour once a check throws (a scripted `CheckStatusAsync` that throws for game 2 of 3). Whether the real engine can throw there is not proved; Core documents that it does not, so this is defence for an unexpected exception (path too long, driver or antivirus fault, a bug).
**Failure sequence:** `CheckGameAsync` has no per-game guard. The exception leaves the sweep body, the queue marks the operation faulted, and the status bar shows "The operation stopped because of an unexpected error". Run output: game 1 `Never`, games 2 and 3 `Checking`, band `Checking`. Games after the faulty one stay "Checking" and Back up stays disabled (`Reason_Checking`) for them, and no retry is queued.
**Fix:** Catch per game in the sweep loop (not on cancellation), report the failure for that game as `StatusChecked` with an Unknown/CantCheck outcome (or add an error state), and carry on with the next game. Leave `OperationCanceledException` alone.

### WR-03: An unreadable save folder reads "No saves yet" when no backup folder is chosen

**File:** `src/SavegameBunker.App/ViewModels/GameState.cs:223-230`, `src/SavegameBunker.App/ViewModels/RowViewModel.cs:241-249`; cause in `src/SavegameBunker.Core/Backup/StatusEngine.cs` (summary yields `NoSaves` when `Files == 0`, even with `Unreadable > 0`)
**Proof:** Run (`GameState.From` with root `NotConfigured`, `Save.State == NoSaves`, `Save.Unreadable == ["."]`: state `NoSaves`, text "No saves yet").
**Failure sequence:** The save folder exists but access is denied (or a sync client holds it). The walker reports zero files and one unreadable entry. With a configured, available root the verdict path guards this; with root `NotConfigured` (and in the `RootMissing` Availability branch) the app tells the player "No saves yet", disables Back up with `Reason_NoSaves`, and puts the game in the NoSaveData group. That is a false statement about save data, the same class as BAK-08.
**Fix:** In the `NotConfigured` branch and in `Availability`, treat `Save.Unreadable.Count > 0` as "can't check" (Unknown with the existing save-folder-unreadable reason) before mapping `NoSaves`.

### WR-04: A plain click after a search keeps hidden ticked games, so bulk Back up acts on the wrong games

**File:** `src/SavegameBunker.App/ViewModels/RowListViewModel.cs:326-337` (`SetSelection`), called from `src/SavegameBunker.App/Views/GameListView.xaml.cs:122`
**Proof:** Run (view-model level; the click path is `OnSelectionChanged` to `SetSelection`, confirmed by reading).
**Failure sequence:** Tick games a and b, type a search that hides them, click the only visible game c. `SetSelection([c], c)` unticks only the visible `Rows`, so a and b keep their tick. Run output: `SelectedGameId=c SelectedIds=a,b multi=True`. The pane shows the multi view of a and b, not c, and Back up selected runs on a and b. The wiki (BHV-UI-010 / ui-shell) says a plain click ends the multi-select; only `SelectOnly` and Esc clear hidden ticks, and a normal click does not go through `SelectOnly`.
**Fix:** In `SetSelection`, when `ids.Count < 2`, clear the tick of every row in `_all`, not only the visible ones (same as `SelectOnly`). Keep hidden ticks only when the selection stays a multi-select.

### WR-05: A command parameter of `DisconnectedItem` throws inside the command manager (possible crash)

**File:** `src/SavegameBunker.App/ViewModels/CommandGate.cs:57-62`, `src/SavegameBunker.App/ViewModels/ShellViewModel.cs:62,112-121`, `src/SavegameBunker.App/Views/MainWindow.xaml:43,53` (and further menu items)
**Proof:** Run for the throw (`RelayCommand<RowViewModel>.CanExecute(BindingOperations.DisconnectedSource)` raises `ArgumentException: Parameter "parameter" (object) cannot be of type MS.Internal.NamedObject`). Whether a context menu can see that value in the running app is Read only.
**Failure sequence:** The row menu passes `PlacementTarget.DataContext` as `CommandParameter`. When the row's container is removed or recycled while its menu is open (a sweep result regroups the row, or a Refresh reloads the list), WPF sets the container's DataContext to `DisconnectedItem`; the menu items re-query `CanExecute` with that object, `RelayCommand<RowViewModel>` throws, and the exception comes out of `CommandManager.RequerySuggested` on the dispatcher. The app has no `DispatcherUnhandledException` handler (searched), so it ends.
**Fix:** Make the row commands accept `object` (`RelayCommand<object>`) and cast with `as RowViewModel`, treating anything else as "cannot execute". Do this in `CommandGate.MakeStart<T>` / `MakeWindowAction<T>` once, so every typed command gets the guard.

### WR-06: Loading lists every archive folder before the window shows any game

**File:** `src/SavegameBunker.App/ViewModels/ShellViewModel.cs:153,176-195`
**Proof:** Read.
**Failure sequence:** `ReadGames` calls `_engine.ListArchives` for every game before `Rows.Load` is posted (line 190). With a backup root on an unreachable or sleeping network share, each call blocks on a per-game timeout, so a catalog of N games leaves the list empty (first-run view) for roughly N times the timeout, although the sweep was designed to probe the root once (`StatusSweep.PostRoot`) and show "can't check" rows at once.
**Fix:** Probe the root once at the top of `ReadGames` (`_engine.ProbeRoot`); only list archives when it is `Available`, otherwise seed `NewestBackupAt` with null. Or post the rows first and fill the seeds when the sweep arrives.

### WR-07: The first load is fire-and-forget; a failure leaves a blank window with no message

**File:** `src/SavegameBunker.App/App.xaml.cs:83` (versus `ViewModels/ShellViewModel.cs:259,303-311`)
**Proof:** Read.
**Failure sequence:** `_loadTask = shell.LoadAsync(CancellationToken.None)` is not wrapped. `Refresh` routes the same call through `ObserveAsync`, which turns an exception into the status text. On first load an exception (catalog read throws unexpectedly, `ReadGames` throws, `Task.Run` fault) is stored in `_loadTask`, never awaited, and nothing is posted: `_catalog` stays null, the list is empty, `ShowColumns`/`ShowFirstRun` keep their initial values, and the status bar is empty. Back up is disabled for no stated reason.
**Fix:** Use the same wrapper: `_loadTask = shell.RefreshOrLoadObserved()` (expose `ObserveAsync(() => LoadAsync(...))` as an internal method) so the failure becomes `Shell_OperationFaulted`.

### WR-08: Shift+click and Ctrl+A select games inside collapsed groups

**File:** `src/SavegameBunker.App/Views/GameListView.xaml` (group `IsCollapsed` trigger collapses containers), `src/SavegameBunker.App/Views/GameListView.xaml.cs:112-122`
**Proof:** Read (WPF behaviour; not run).
**Failure sequence:** A collapsed group's rows are still items of the ListView; their containers are only `Visibility.Collapsed`. A Shift+click range or Ctrl+A in Extended selection mode selects them as well. `OnSelectionChanged` passes them to `SetSelection`, so games the player cannot see are ticked, show up in the multi view and are acted on by Back up selected.
**Fix:** Drop rows whose group is collapsed from `selected` in `OnSelectionChanged` (and re-sync the ListView), or remove collapsed rows from the item source instead of hiding their containers.

## Info

### IN-01: First fill selects nothing when the first load was empty

**File:** `src/SavegameBunker.App/ViewModels/RowListViewModel.cs:190-197`
**Proof:** Run (`Load([])` then `Load([a, b])`: `SelectedGameId` stays null).
**Issue:** `_filled` becomes true on the first call even when it held no games (empty catalog, or a fatal catalog error), so a later Refresh after the player fixed or filled the catalog selects no game and the pane stays on the empty hint.
**Fix:** Set `_filled = true` only when `_all.Count > 0` after the load.

### IN-02: An informational outcome is shown in the failure colour

**File:** `src/SavegameBunker.App/ViewModels/ShellViewModel.cs:293`, `src/SavegameBunker.App/Views/StatusBarView.xaml:73-78`
**Proof:** Read.
**Issue:** `Open_OpenedInExplorer` ("No editor is set up for this file type, opened ... in Explorer.") is not a failure, but it goes to `StatusText`, which is bound to `ShellFailureText` with the Bad brush (red).
**Fix:** Either give the bar a tone property set by the caller, or leave this outcome out of `StatusText` (no words, as for `Opened`).

---

_Reviewed: 2026-12-17_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: deep_

## Resolution (2026-12-17)

Every finding was checked against the code. Each fix has a test that failed before it.

| Finding | Result |
|---------|--------|
| WR-01 | Fixed, BHV-UI-139. The other rows go back to Checking and a sweep follows the backup. |
| WR-02 | Fixed, BHV-UI-126. The game reads "Can't check", the others are checked, the fault is still reported. |
| WR-03 | Fixed, BHV-UI-118. Reads "Never backed up", as it does under a chosen backup folder. |
| WR-04 | Fixed, BHV-UI-124. A plain click ends every tick; Ctrl and Shift add to hidden ones. |
| WR-05 | Fixed in `CommandGate`, BHV-UI-144. |
| WR-06 | Fixed, BHV-UI-126. One probe ahead of the listings, none while the root is out of reach. |
| WR-07 | Open, owned by plan 07-10: `StartupFlow` replaces the first load and its task is observed. |
| WR-08 | Fixed, BHV-UI-124. Confirmed by a window test first. |
| IN-01 | Fixed, BHV-UI-123. |
| IN-02 | Fixed, BHV-UI-147. The message is a snackbar now. |
