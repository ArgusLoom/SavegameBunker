---
phase: 07-app-shell
plan: 06
subsystem: ui
tags: [wpf, mvvm, view-models, row-list, status-sweep, detail-pane, verdict-band, progress, status-bar]

requires:
  - phase: 07-app-shell
    provides: 07-01 tracer (QueueBridge, CommandGate, StaHost, ViewModelBoundaryTests) and the amended 06-UI-SPEC.md
  - phase: 07-app-shell
    provides: 07-02 BackupRootPresence and the status verdicts
  - phase: 07-app-shell
    provides: 07-05 GameState, GameStateText, the formats and the tokens
provides:
  - RowListViewModel (groups, order, search, selection by GameId, in-place changes) and the completed RowViewModel
  - StatusSweep (one queued sweep, one probe, no re-check of a checked game) and the check after each backup
  - DetailViewModel (one game, several games, no selection, archive list off the UI thread)
  - VerdictBandViewModel, ProgressMeter, StatusBarViewModel, ProgressSink, RootInfo
  - ShellViewModel with Band, StatusBar, Detail, a one-minute timer and Dispose
  - BHV-UI-120 to 137 (120 to 139 stay reserved)
affects: [07-07 window chrome, 07-08 bulk run, 07-09 to 07-14 every surface that binds Rows, Detail, Band or StatusBar]

actuals:
  tokens: 106129
  tasks: 3
  commits: 3

tech-stack:
  added: []
  patterns:
    - "One IUiDispatcher.Post per observer callback and per progress report; the UI side judges the report against the operation that runs now"
    - "The sweep is a queued operation whose body skips games that already have a result, so a pre-empted sweep that the queue starts again loses no work"
    - "Collections change in place (Insert, Remove, Move), never by Reset, and the selection is a GameId"
    - "Time only from TimeProvider: the minute timer is TimeProvider.CreateTimer plus Post, and every meter case runs on FakeTimeProvider"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/StatusSweep.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
    - src/SavegameBunker.App/ViewModels/ProgressMeter.cs
    - src/SavegameBunker.App/ViewModels/StatusBarViewModel.cs
    - tests/SavegameBunker.App.Tests/Harness/Reports.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RowListViewModelTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/StatusSweepTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/DetailViewModelTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/VerdictBandViewModelTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/ProgressMeterTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/StatusBarViewModelTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/RowViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/QueueBridge.cs
    - src/SavegameBunker.App/ViewModels/BackupActions.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - tests/SavegameBunker.App.Tests/ShellTracerTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/QueueBridgeTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The status of every game is one queued StatusSweep; a backup pre-empts it and the queue starts it again, so the body keeps a set of checked games and skips them"
  - "A backup reports its own status check as a second completion of the same operation, so the backed-up row gets its new state without a sweep"
  - "Unknown and blocked games are counted in words in the band and never in the backed-up number"
  - "Progress reaches the UI through one post per report and is judged there against the current operation id, so a late or foreign report changes nothing"
  - "A row that is seeded from a known backup starts in Backed up, otherwise in Needs you, until its first check arrives"

patterns-established:
  - "A test that needs an operation to be running holds the fake engine's backup open and reports progress from inside it through FakeEngine.DuringBackUp"
  - "A view-model test class takes every time from the injected clock; tests of text build the expected string from the same resource, so a reworded draft does not break them"

requirements-completed: []

duration: not captured (the session was compacted once)
completed: 2026-12-17
plan_head_before: 3f9f08c48daa79ca179d9d43bce29514c23a51bc
plan_head_after: ddad8d7335de25e108d9e0d8444a03f88fdb6d95
commits: 3
status: complete
---

# Phase 7 Plan 06: The list, the sweep, the detail pane, the band and the status bar Summary

**The main window's behaviour now exists and is tested before its XAML: a grouped, ordered, searchable list that is changed in place; one background sweep that fills it; a detail pane for one game or several; a verdict band that counts in words; a progress meter that derives its speed from the injected clock; and a status bar fed by the sweep's root probe.**

`requirements-completed` is empty on purpose: APP-01, APP-02, APP-03, APP-05 and APP-12 are shared with later plans, so the ready-ids gate holds them back until the last plan that names them.

## Accomplishments

- **The list (Task 1, BHV-UI-120 to 125, 127).** Four groups in section 3 order, each ordered by urgency (Needs you only), then name (culture, ignoring case), then id. Search filters every group at once; a group with no visible row is absent; the selection is a `GameId` and survives re-sorting, filtering and removal (next in the group, else the previous, else none); multi-select is a set of ids. `Rows` is one `ObservableCollection` that only gets Insert, Remove and Move. A row has a monogram, a hue from an FNV-1a hash (not `string.GetHashCode`, which differs per run), its words and its availability of Back up and Restore with the reason when one is off.
- **The sweep (Task 2, BHV-UI-126).** `StatusSweep` queues one `StatusSweep` operation: it probes the backup root once and posts it ahead of the first result, then checks each game that has no result and delivers it with `ReportGameCompleted(game, StatusChecked.Of(report))` under the same id it gave `SetCurrentGame` (review concern R-04). A backup that starts during the sweep pre-empts it; the queue runs the sweep again from its start and the body skips what it already has. After a backup the same operation checks the game once more, so its row moves to Backed up without waiting for anything. A failed backup keeps its words after that check.
- **The detail pane (Task 2, BHV-UI-128 to 130).** One game: name, status line, save folder, size, file count, last change, the computed note (five unreadable paths named, then "and n more"), and the backups newest first with age, date and size. An empty backups box says one of four sentences (save data and no backup; blocked by an overlap; no save data yet; backup drive disconnected); an archive folder that could not be read says nothing. Several games: a title, each game's short state and size, and a caption with the size to back up and how many have no backup yet. No selection: one sentence. The facts say "Checking…" until the row has a report. The archive list is read on the pool, and a list that arrives after the selection moved on is dropped.
- **The band, the progress and the status bar (Task 3, BHV-UI-131 to 137).** `VerdictBandViewModel` picks a running backup or restore first, then the first checks, then the backup root (offline names the drive; a missing folder on a connected drive uses the section 16 draft), then the verdict of the rows. `ProgressMeter` takes `OperationProgress` and a `TimeProvider`: percent (null for a zero total), bytes, a rate over a sliding ten-second window that exists once two reports at least a second apart exist, time left, and a start-over on a phase change. `ProgressSink` posts every report; the band judges it against the current operation id. `StatusBarViewModel` shows the folder with its free space (read by the sweep's probe, not by the bar), "not chosen yet", "Drive not connected", the games list and the full paths as tooltips, a long path cut at the front. `ShellViewModel` owns a timer on `TimeProvider.CreateTimer` that posts a refresh of the relative times each minute, and is `IDisposable`; `App.OnExit` disposes it.

## Task Commits

1. **Task 1: The list groups, orders, filters and selects in the view model** - `653ee91` (feat)
2. **Task 2: A background sweep fills the rows and the detail pane reads them** - `364f445` (feat)
3. **Task 3: The band, the progress and the status bar say what runs and what it means** - `ddad8d7` (feat)

`plan_head_before: 3f9f08c48daa79ca179d9d43bce29514c23a51bc`, `plan_head_after: ddad8d7335de25e108d9e0d8444a03f88fdb6d95`, 3 commits measured with `git rev-list --count`. `actuals.tokens` is chars/4 over the 29 files this plan changed, read at their final size.

## Verification run (as printed)

| Command | Result |
|---------|--------|
| Task 1: `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 Warning(s), 0 Error(s) |
| Task 1: App tests `RowListViewModelTests, ViewModelBoundaryTests, ResxCoverageTests` | Passed 44, Failed 0 |
| Task 2: App tests `StatusSweepTests, DetailViewModelTests, ShellTracerTests, ViewModelBoundaryTests` | Passed 24, Failed 0 (after the flaky case of deviation 7 was fixed) |
| Task 3: App tests `VerdictBandViewModelTests, ProgressMeterTests, StatusBarViewModelTests, QueueBridgeTests, ViewModelBoundaryTests` | Passed 42, Failed 0 |
| Full App tests, five runs after Task 3 | Passed 451, Skipped 8, Failed 0, Total 459 each time |
| `dotnet build SavegameBunker.sln -c Release -warnaserror` (end) | 0 Warning(s), 0 Error(s) |
| `dotnet test SavegameBunker.sln -c Release --no-build` | V1 373 (348 passed, 25 skipped); Acceptance 423 (417 passed, 6 skipped); App.Tests 459 (451 passed, 8 skipped); Core.Tests 1487 (1465 passed, 22 skipped); 0 failed |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` (after each task and at the end) | 0 error(s), 0 warning(s) |
| `grep -c "### BHV-UI-1[23][0-9]" docs/wiki/behaviors/ui-shell.md` | 18 |
| Post-commit deletion check after each commit | printed nothing |
| Mutations (each restored from a copy, `git diff` clean afterwards) | Task 1: urgency compare replaced, 3 tests failed. Task 2: sweep skip-rule and the status-text guard disabled, 3 `StatusSweepTests` failed. Task 3: Unknown added to the backed-up count and a negative rate allowed, `VerdictBandViewModelTests` and `ProgressMeterTests` failed 2 of 25 (one each) |

The real window was not started: `dotnet run` would read and write the real `%LOCALAPPDATA%\SavegameBunker`. Everything above is view-model level, over `FakeEngine` and over the real engine in two tests (`AppWorld`, temporary folders).

## Deviations from Plan

**1. [Rule 3 - Blocking] One word in `MainWindow.xaml`.** The plan says no XAML changes. `RowViewModel.LastBackupText` was replaced by `ListText` (the row now words every state, not only the last backup), and the one binding that read the old name had to follow, or the window would show an empty column. No layout, style or element changed.

**2. [Scope, left to 07-08] The two bulk rows of the section 4 table.** "Bulk running" and "Bulk finished" need the bulk run, which does not exist yet; the band has no state to read them from. `VerdictBandViewModelTests` has one case for each other row of the table, named after it. Plan 07-08 adds the two rows with the run.

**3. [Scope, left to the restore surface] The "putting back the backup from ‹date›" part of the Restoring caption.** The band does not know which archive a restore uses; that arrives with the restore request. Restoring shows title, percent, bytes, speed and time left. Wording stays as the table has it once the date is known.

**4. [Scope, left to the views] Band buttons are data.** `BandAction` names Back up, Choose backup folder, Check again and Cancel; the view binds them to commands in 07-07 and later. "Check again" needs a way to run the sweep again; that command comes with the window.

**5. [Interpretation] `StatusSweep` takes `Action<RootInfo>` instead of the row list,** because three things (rows, band, bar) read the same probe and the shell routes it. `IShellEngine` gained `FreeSpaceOf` so the bar's free space is read inside the queued sweep (T-07-19), not on the UI thread.

**6. [Rule 1 - Bug in my own first design] A backed-up game's check wiped the failure of a failed backup.** The check that follows a backup came through the same bridge call that clears the status text; `QueueBridge` now clears it only for an outcome that is not `StatusChecked`. Covered by `A_failed_backup_keeps_its_words_when_the_check_after_it_arrives`.

**7. [Rule 1 - Flaky test of my own] `QueueBridgeTests.A_start_the_queue_answers_with_Busy_...` failed once in a full run.** Selecting a row now starts the archive listing in the background, and the test counted rows' posts before it landed. The shared setup now awaits `Detail.ListingTask` and runs the dispatcher. Eight further full runs and the three-run check passed.

**8. [Test removed] The "listed off the UI thread" assertion by thread id.** I first asserted that `ListArchives` ran on another thread than the test's. xUnit's test thread is a pool thread, so the assertion could fail by coincidence on a busy pool. It is gone, with the `FakeEngine.ListingThreadId` that fed it. What stays: `A_list_of_archives_that_arrives_after_the_selection_moved_on_is_dropped` holds the listing open while the selection moves and returns, which cannot happen if the read ran on the calling thread; the code reads through `Task.Run`.

**9. [Process] Red phases were mostly compile errors, and some code came before its test.** New classes had tests written first that failed to compile; they were not run red against stubs. `ProgressMeter` was written (in Task 2's working tree) before its tests; `VerdictBandViewModel`, `StatusBarViewModel` and `DetailViewModel` were drafted before their test files and the tests then passed on the first run, which is why each task ends with a mutation run that proves the tests can fail (list above). Task 3's tests were not seen red before their code existed.

**10. [Small additions]** `Reports` (test harness for building status reports), `ProgressSink`, `RootInfo`, `RowActivity` on the row, `RowListViewModel.ApplyOperation` and `SetPercent` (the row of the running operation shows its activity and percent through the bridge), and `FakeEngine` hooks (`StatusResult`, `Presence`, `Listing`, `Free`, `Layout`, `HoldCheck`, `HoldListing`, `DuringBackUp`). Each serves a case of this plan.

No Rule 4 change. No package added. `legacy/` untouched.

## Decisions Made

- **Initial group of a seeded row:** a game with a known backup starts in "Backed up", a game without one in "Needs you", until its check arrives (APP-02; the plan did not word this). The row says "Checking…" meanwhile, and 07-05 left a Checking state without a group for exactly this.
- **The band recomputes on every state applied and every group change,** not on a timer; relative times do not appear in the band.
- **Free space** comes from `FreeSpace.TryGet` through the engine seam, once per sweep and not at all for an offline or missing root.

## Flagged assumptions

- **APP-05, unclassified edge.** No edge category was recognised for the meter, so I took a total of zero bytes, a first report that is already at 100 %, and a pause between reports as the relevant cases; each has a test. A report whose byte count moves backwards is read as no progress and never as a negative rate.
- **Ten-second window.** The window of the rate is not in the spec; ten seconds with a one-second minimum span is my choice. The rate falls on the next report after a pause, not while nothing arrives.
- **One minute for the relative times.** From the plan; the timer posts one refresh and checks nothing.
- **Free space of a share** is null when `FreeSpace.TryGet` cannot tell, and the bar then shows the folder without it.

## Draft texts for UI-SPEC section 16 (PA-22; plan 07-13 adds them)

All are in `Strings.resx`, each with the plan's wording as a draft for the owner to confirm. ‹…› is filled at run time.

| Where | Draft |
|-------|-------|
| Band while the first checks run | "Checking your games…" |
| Running line while the files are read, bytes only / bytes and speed | "Checking what changed… · ‹bytes›" / "Checking what changed… · ‹bytes› · ‹size›/s" |
| Time left | "about ‹n› s left" (under a minute, the spec's form) / "about ‹n› min left" / "about ‹n› h left" |
| Band title, games that cannot be checked and nothing else needs the player | "‹game› can't be checked right now" / "‹n› games can't be checked right now" |
| Band title, no game has save data | "No game has save data yet" |
| Band title, one game backed up | "Your game is backed up" |
| Band caption parts | "‹n› of ‹m› games backed up" / "1 needs attention" / "‹n› need attention" / "1 can't be checked" / "‹n› can't be checked" / "‹game› has no save data yet" / "‹n› games have no save data yet" |
| Blocked title | "‹game› is blocked" / "‹n› games are blocked", then ", and 1 game needs a backup" / ", and ‹n› games need a backup" |
| Band, folder missing on a connected drive | "The backup folder ‹path› isn't there. A backup creates it, or choose another backup folder." (the section 16 draft, with the path in the Windows spelling) |
| Detail pane, nothing selected | "Select a game to see its backups and restore them." |
| Detail, no backups | "No backups yet. The first one is made when you back up ‹game›." / "No backups yet. The first one can run once the folders no longer overlap." / "No backups yet. The first one can be made once ‹game› has save data." / "No backups to show while the backup drive is disconnected. Connect it to see them." |
| Detail, several games | "‹n› games selected"; "About ‹size› to back up. Restore asks about each game first." with "; ‹game› has no backup yet." or "; ‹n› games have no backup yet." |
| Disabled Back up or Restore, reasons | "Still checking this game." / "There's no save data to back up yet." / "This game is blocked. Fix what's blocking it first." / "This game can't be checked right now." / "Connect the backup drive first." / "This game has no backup to restore." |
| Row words | "Waiting" / "Restoring" / "No changes" |
| Group headers | "Needs you" / "Can't check right now" / "No save data yet" / "Backed up" |
| Search box | "Search ‹n› games" |
| Status bar | "Backups: ‹path›" / "Backups: ‹path› · ‹size› free" / "Backups: not chosen yet · the first backup asks for a folder" / "Drive not connected" / "Games list: ‹file›" |

## Known Stubs

None. Every value a model exposes is read from a report, the queue or the clock. The band's two bulk rows and the restore date are named in deviations 2 and 3; they are absent, not faked.

## Threat Flags

None. No network endpoint, auth path or file access outside the plan's threat model was added; the free-space and archive-list reads go through the engine seam inside the queue or off the UI thread (T-07-19).

## Self-Check: PASSED

- FOUND: all 12 created files above exist.
- FOUND: commits 653ee91, 364f445 and ddad8d7 are ancestors of HEAD.
- `git rev-list --count 3f9f08c48daa79ca179d9d43bce29514c23a51bc..HEAD` before this commit printed 3.
