---
phase: 07-app-shell
plan: 13
subsystem: ui
tags: [wpf, upgrade-drill, startup, ui-pitfalls, acceptance-script, spec, decisions]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-12 settings, Reopen, log, About; 07-10 StartupFlow; 07-11 backup-folder change and copy; 07-09 restore and close; 07-08 backup flows
provides:
  - an upgrade drill on the real engine: a v1 backup folder with two games and a renamed archive is listed and restored, copied to a new folder, switched, listed and restored again; the v1 folder stays byte-identical (APP-08, BHV-BACKUP-355)
  - the scan for left-behind restore folders runs beside the check of the games, so a save folder that does not answer holds nothing back (APP-11, BHV-UI-230)
  - one log line per start, "window usable after N ms", from a clock timestamp taken at the first line of the start to the first rendered frame (BHV-UI-231)
  - the UI pitfall checklist: multi-select ticks, no command left locked, strings from threads, singular and plural pairs (BHV-UI-232 to 234); a v2 coverage section on the five pitfall pages
  - the v2 acceptance script (UIA-001 to 066), the revised SPEC.md and docs/DECISIONS.md, the draft texts of 07-05 to 07-12 in UI-SPEC section 16, and the phase ledger below
affects: [07-14 owner acceptance, Phase 8 (the items marked Phase 8 in the script), Phase 9]

requirements: [APP-08, APP-11, APP-12]
plan_head_before: db2b52c77a535bf143b22f30e2a80168a48e8d35
plan_head_after: f866351d593ea9db3dce51aa28c062de7ad5d4df
commits: 5
actuals:
  tokens: 38000
  tasks: 3
  commits: 5

tech-stack:
  added: []
  patterns:
    - "The start awaits its steps in a fixed order, but the scan for leftovers is started by the sweep step and awaited just before the reminder"
    - "A clock timestamp is taken in OnStartup, handed to the window, and the first rendered frame logs the elapsed time once"
    - "Tests that hold a step open use a Gate of the fake engine (HoldListing, HoldLeftovers) and wait on states, never on elapsed time"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/V2/UpgradeDrillTests.cs
    - tests/SavegameBunker.App.Tests/Views/StartupTimeTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/MultiSelectStateTests.cs
    - tests/SavegameBunker.App.Tests/UiPitfallTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/StartupFlow.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/App.xaml.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - tests/SavegameBunker.App.Tests/ViewModels/StartupFlowTests.cs
    - SPEC.md
    - docs/DECISIONS.md
    - .planning/phases/06-design/06-UI-SPEC.md
    - docs/wiki/behaviors/ui-acceptance-script.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/archive-relocation.md
    - docs/wiki/pitfalls/ui-busy-gating.md
    - docs/wiki/pitfalls/ui-dialog-thread-marshalling.md
    - docs/wiki/pitfalls/ui-progress-on-the-thread-pool.md
    - docs/wiki/pitfalls/ui-readonly-grid-bindings.md
    - docs/wiki/pitfalls/ui-silent-resource-failures.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The leftover scan starts after the sweep step and runs beside it; the reminder still waits for both, and the dialog order (recovery, report, reminder) is unchanged"
  - "The usable line uses TimeProvider.System.GetTimestamp taken as the first line of OnStartup, so the number is the time the player waited and not a stopwatch started later"
  - "The drill pins the status after a restore of a v1 archive as Changed, the known limit of SPEC section 4 (BHV-STATUS-146), not the plan text's not-Changed"
  - "The items of the acceptance script that Phase 8 builds stay in the script with a Status line and their v1 text, so every active feature stays covered"
---

# Phase 7 Plan 13: Upgrade drill, usable window, pitfall checklist, spec and ledger Summary

The v2 shell now has the three proofs the phase promised: a v1 backup folder survives the upgrade on the real engine, the window is usable while a slow volume is still being scanned, and every UI pitfall of the wiki has a test or a dated deferral. The spec, the decisions and the acceptance script describe the app that exists, and the phase ledger below lists what is done, what Phase 8 owns and what is still open.

## What was built

1. **Upgrade drill (task 1, `f36cce6`).** `UpgradeDrillTests` (acceptance, both legs) works on copies of the v1 fixtures: two games and three archives, one renamed by the player. The real engine lists them newest first, restores with a yes (the saves become the fixture files and the earlier saves are in a new v2 archive), compares with an empty new folder, copies (all copied, the old folder byte-identical by SHA-256), switches through the one catalog writer, lists from the new folder in the same order and restores again. A second copy copies nothing. `V2Driver` gained an `Engine` property for it. No red run: the engine already did all this (the commit says so).
2. **Usable window and one usable line (task 2, red `249f73f`, green `51fa2ac`).** `StartupFlow` now starts the scan for left-behind folders beside the check; `FakeEngine.HoldLeftovers` holds the scan so a test can prove the list is usable while it waits. `App.OnStartup` takes a timestamp first, `MainWindow.NoteStart` hands it on and the first `ContentRendered` makes `ShellViewModel.NoteWindowUsable` log `window usable after {n} ms` once. Red: 3 of 4 new tests failed on state waits and assertions; the fourth (a held check) already held on the old order, and the commit says so.
3. **UI pitfall checklist (task 2, `d43bcfa`).** `MultiSelectStateTests` and `UiPitfallTests`, plus a "v2 coverage" section on the five pitfall pages naming the tests that cover each pitfall. Tests of behaviour that already works: no red run, and the commit says so. One dated deferral: a modal child window with its own dialog host and a real click goes with the Phase 8 restore picker (2026-12-16). The DataGrid write-back pitfall does not apply (PA-20: the list is a ListView).
4. **Documents (task 3, `f866351`).** The acceptance script is rewritten to the window as built, `ui-main-window.md` and `ui-dialogs.md` give every entry its test, script item, "superseded" or "deferred (Phase 8)", SPEC.md and DECISIONS.md carry the v2 decisions, and UI-SPEC section 16 collects the draft texts of 07-05 to 07-12.

## Measured start times

The 1-second target is read from the `window usable` line on the reference machine at 07-14. These numbers are **modelled**: the fake engine (100 games) was given a real delay for the scan, so they show the order of the start and not the speed of a real network share. A real-engine measurement with several slow volumes is not possible on one drive. Measured with a real clock on this machine, cold JIT, Release.

| Case | List shown | First game checked | Start ended |
|------|------------|--------------------|-------------|
| Before the fix, scan delayed 4 x 3 s = 12 s | about 100 ms | **12146 ms and 12162 ms** | about 12.2 s |
| After the fix, no unreachable volume | 155 to 224 ms | 155 to 224 ms | about 200 ms |
| After the fix, 4 volumes (12 s scan) | about 100 ms | about 138 ms | 12020 ms (the reminder waits for the scan) |
| After the fix, 8 volumes (24 s scan) | about 100 ms | about 190 ms | 24014 ms |
| Committed held-check test, 100 games | filled | about 150 ms | search, selection and Back up worked at about 860 ms |
| Committed held-scan test, 100 games | filled | about 184 ms | usable at about 490 ms |

The committed tests write times to the test output only and wait on states, so they are not flaky.

## Verification as printed

- `dotnet build SavegameBunker.sln -c Release -warnaserror` after the Task 2 feat: `0 Warning(s)`, `0 Error(s)`.
- Full solution after the last edit: `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults/07-13-t3` exit 0:
  - `Passed!  - Failed:     0, Passed:   420, Skipped:     6, Total:   426 - SavegameBunker.Acceptance.dll`
  - `Passed!  - Failed:     0, Passed:   348, Skipped:    25, Total:   373 - SavegameBunker.Acceptance.V1.dll`
  - `Passed!  - Failed:     0, Passed:  1000, Skipped:     8, Total:  1008 - SavegameBunker.App.Tests.dll`
  - `Passed!  - Failed:     0, Passed:  1468, Skipped:    22, Total:  1490 - SavegameBunker.Core.Tests.dll`
- `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/07-13-t3 -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 357`: exit 0, `Skip gate: 3297 result(s), 3236 passed, 61 skipped, 0 failed.` and `V2 progress: 354 of 357 _V2 result(s) pass.` (the plan asks for at least 354).
- Linux leg (docker SDK container, `scripts/test-linux-leg.ps1`) for the drill: `UpgradeDrillTests` 3 passed, 0 failed, `Skip gate: 3 result(s), 3 passed, 0 skipped, 0 failed`.
- Acceptance subset `UpgradeDrillTests|FixtureIntegrityTests|ContractCompletenessV2Tests`: Passed 10, Failed 0. Core `CompositionTests`: Passed 5.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: `Wiki lint: 0 error(s), 0 warning(s).`
- `grep -q "logLevel" SPEC.md` and `grep -q "StatusChecked" docs/DECISIONS.md` both hold; `git diff` shows no line of CLAUDE.md changed.
- Red runs: Task 1 and the pitfall batch of Task 2 were tests of behaviour that already works (stated in their commits). The Task 2 red commit failed 3 of 4 tests on assertions.

## Deviations from Plan

### The plan text and the code disagree

**1. [Finding, not a defect] Status after a restore of a v1 archive reads Changed.** The plan expected "not Changed". The drill shows Changed, which is the known limit of SPEC section 4 and `BHV-STATUS-146` ("a restored legacy archive still reads changed"): the safety copy is the first archive with a manifest and a v1 archive has no manifest to match against. One Back up press settles it and no data is at risk. The drill pins Changed. **Open question for the owner:** is that acceptable on the upgrade path, or should a restored v1 archive read "up to date"? Changing it is a Core change (Rule 4), so none was made.

### Auto-fixed

**2. [Rule 1 - Test] The order assertions of `StartupFlowTests` changed with the new order.** The damaged-report test now expects `[load, scan, dialog:Damaged]` while the dialog is open and `[check, leftovers]` in any order after it; the whole-start test was renamed to say the leftover scan runs beside the check. My first version of the dialog-order test expected a reminder after the report dialog, which is wrong: G1 skips the reminder after any earlier dialog. Fixed before the green commit.

**3. [Rule 3 - Blocking] A held-check fake needed a state that follows the backup.** `FakeEngine.StatusResult` is dynamic (game001 is Never backed up until `BackUpCalls > 0`), because the test must reach Current after a real press of Back up. Harness only.

**4. [Plan wording] UIA-009 has no Phase 8 part.** Change save folder, Browse… and the live check were all built in 07-11, so the item is v2 in full. UIA-010, 035 to 043, 049, 051 and 053 are marked Phase 8 as the plan says.

**5. [Rule 2 - Documents] BHV-BACKUP-355 was reworded** from "found by the drill" to "known limit" after I saw BHV-STATUS-146 and the SPEC sentence that already name it.

## Assumptions

- The leftover scan and the check run at the same time. A restore started by the player during that window could in theory get a "left behind" notice for its own staging folder. The window is narrow, the notice is transient and `CompleteRestore` replaces a row's leftovers, so no guard was built. Noted for 07-14.
- `BoundedCanonicalizer` keeps its state in a `ConcurrentDictionary`, so the scan and the sweep may share it.
- The title bar and About show the version helper's form (for example 2.0), as in 07-12.
- The acceptance script writes dates and sizes as "read off the screen in the machine's culture" and never as a literal.
- UIA-047 needs a diagnostic hook that the Phase 7 build does not have; the item says to record it as blocked and names BHV-UI-227 and 228 as the in-process evidence.

## Known Stubs

None. The Phase 8 entry points are visible and disabled by plan (PA-01) and the script says so.

## UNOWNED / left out

- No item is without an owner. The F row "This folder contains links" (PA-11) and the G14 scan hit time are Phase 8 or 07-14 (see the ledger). UIA-047's hook has the owner 07-14 only as a question; if the owner wants it run, a hook is a small Phase 8 or later task.

## New window states and dialogs

None. The only visible change is the order and timing of the start (the list is usable at once and a slow volume no longer delays the first check) and the `window usable` line in the log.

## Threat Flags

None new. The concurrent leftover scan is the edge named under Assumptions. T-07-50 held (the drill copies only; `FixtureIntegrityTests` ran in the same command), T-07-51 (every claim in the ledger names a test or says open) and T-07-52 (real restores before and after the folder change).

## Phase ledger

### A. The 24 probe rows

| # | Row | Plan | Disposition and evidence |
|---|-----|------|--------------------------|
| 1 | APP-01 unclassified | 07-01 | Flagged assumption (PA-19, PA-02); BHV-UI-100 to 106, 144, 145. Owner confirms at 07-14. |
| 2 | APP-03 unclassified | 07-01 | Flagged assumption (PA-19); BHV-UI-110 to 120, 127, 150. Owner confirms at 07-14. |
| 3 | APP-09 adjacency | 07-04 | Done: `SettingsStoreTests` limits, BHV-SETTINGS-007. |
| 4 | APP-09 empty | 07-04 | Done: BHV-SETTINGS-001 (missing file, `{}`, zero bytes do not parse). |
| 5 | APP-09 ordering | 07-04 | Done: BHV-SETTINGS-004 (unknown entries keep their order). |
| 6 | APP-09 idempotency | 07-04 | Done: BHV-SETTINGS-005 (equal saves, equal bytes). |
| 7 | APP-09 concurrency | 07-04 | Done: BHV-SETTINGS-006 (the later of two saves wins, complete). |
| 8 | APP-10 concurrency | 07-04 | Done: BHV-LOG-003 (whole lines, per-thread order, across a rotation). |
| 9 | APP-02 adjacency | 07-06 | Done: `RowListViewModelTests`, BHV-UI-125 and 122 (neighbouring rows that swap keep state and selection). |
| 10 | APP-02 empty | 07-06 | Done: BHV-UI-120 and 121 (empty catalog, no match, empty group). |
| 11 | APP-02 ordering | 07-06 | Done: BHV-UI-125 and 120 (order independent of result order, ties by id). |
| 12 | APP-05 unclassified | 07-06 | Flagged assumption (PA-19, PA-09); BHV-UI-133 and 134. Owner confirms at 07-14. |
| 13 | APP-04 unclassified | 07-08 | Flagged assumption (PA-19); BHV-UI-152 and 161. Owner confirms at 07-14. |
| 14 | APP-06 boundary | 07-08, 07-09 | Done: BHV-UI-161 (cancel before the first and in the last game), BHV-UI-180, 183, 184 (close at the end of an operation and during a sweep). |
| 15 | APP-06 precision | 07-08 | Done: BHV-UI-158 (the five counts add up to the games of the run). |
| 16 | APP-12 adjacency | 07-09 | Done: BHV-UI-179 (back-to-back runs do not mix). |
| 17 | APP-12 empty | 07-09 | Done: BHV-UI-178 and 248 (no restorable backup starts no run). |
| 18 | APP-12 ordering | 07-09 | Done: BHV-UI-176 (prompts in the order fixed at the start). |
| 19 | RST-08 unclassified | 07-10 | Flagged assumption (PA-19); BHV-UI-188 to 192, 196. Owner confirms at 07-14. |
| 20 | APP-11 unclassified | 07-10, 07-13 | In-process proof done: BHV-UI-230 and 231 (this plan). The 1-second time on the reference machine is **open**, 07-14. |
| 21 | APP-07 adjacency | 07-11 | Done: `OverlapNoticeTests.A_save_folder_that_only_shares_a_name_prefix...`, BHV-UI-200. |
| 22 | APP-07 empty | 07-11 | Done: BHV-UI-205 (no backup folder, no choice). |
| 23 | APP-07 ordering | 07-11 | Done: BHV-UI-202 (one notice with a fixed precedence). |
| 24 | APP-08 unclassified | 07-11, 07-13 | Flagged assumption (PA-19); BHV-UI-206 to 208, 212, BHV-BACKUP-351 to 355 and the drill. Owner confirms at 07-14. |

### B. Owner decisions E, F and G, review rule O-01

| Item | Plan | Test or phase | Note |
|------|------|---------------|------|
| E1 Put old saves back (old folder, else verified safety archive) | 07-10 | BHV-UI-188 | Cards come from the 05-01 table. |
| E2 Backup note is session-only (D-06) | 07-06, 07-09 | BHV-UI-128, 172 | |
| E3 Leftover, restore failure and "safety copy stopped it" texts | 07-09, 07-10 | BHV-UI-173, 174, 193 | |
| E4 Open folder of the recovery dialog (D-07) | 07-10 | BHV-UI-188, 192 | |
| E5 Status after a restore (D-04) | 02 Core, 07-09 | BHV-STATUS-143, BHV-UI-172 | The v1 case is the known limit, see deviation 1. |
| F restored with a leftover (RST-12) | 07-09 | BHV-UI-173 | InfoBar, never a startup dialog. |
| F leftover found at startup (RST-10) | 07-10 | BHV-UI-193 | |
| F restore failure title, RecoveryPending, RestoreStopped, SavesChangedDuringRestore, ArchiveGameMismatch | 07-09 | BHV-UI-174, 197 | Texts verbatim. |
| F KeepFolders link; Finish restore with the old folder kept | 07-10 | BHV-UI-188, 191 | |
| F JournalFolderUnavailable | 07-10 | BHV-UI-192 | |
| F "This folder contains links" (PA-11) | none | **Open, left out by PA-11** | Needs a Core walker change no plan makes; owner confirms at 07-14. |
| F rules: safe sentence only when verified; recovery is a queue item | 07-10 | BHV-UI-189, 196 | |
| G1 Reminder once per launch; last game is window state | 07-10, 07-12 | BHV-UI-194, 221 | |
| G2 Overlap notice names both paths, one guided fix | 07-11 | BHV-UI-200, 204 | |
| G3 Back up anyway | 07-08 | BHV-UI-151 | |
| G4 Restore without a safety copy | 07-09 | BHV-UI-172 | |
| G5 Times and sizes | 07-05 | BHV-UI-110 to 112 | |
| G6 Not fully checked | 07-05 | BHV-UI-115 | |
| G7 Path error is Attention | 07-05, 07-11 | BHV-UI-116, 201 | |
| G8 LayoutUnknown | 07-05, 07-11 | BHV-UI-115, 201 | |
| G9 Partial: snackbar, incomplete count, five paths | 07-05, 07-08 | BHV-UI-117, 119, 150, 158 | |
| G10 Games list not loaded | 07-10 | BHV-UI-187 | |
| G11 Unparsable settings file | 07-12 | BHV-UI-222 | |
| G12 End of a backup-folder copy | 07-11 | BHV-UI-209, 210 | |
| G13 Typed note cut, computed notes stay | 07-06 | BHV-UI-119 | Cut by the owner; wishlist. |
| G14 Scan hit time, progress, dropped admin-rights reason | **Phase 8** | none yet | Goes with the Find games dialog (PA-06). |
| G15 Copy progress and the operation kind | 07-03, 07-11 | BHV-BACKUP-349, 350, BHV-UI-209 | |
| G16 Partial without a number for a v1 archive | 07-02 | BHV-STATUS-150, 151 | |
| G17 When the copy is offered | 07-03, 07-11 | BHV-BACKUP-351 to 353, BHV-UI-206, 207 | In SPEC and DECISIONS since this plan. |
| R-01 Restore off, Back up on, while an interrupted restore is open | 07-09, 07-10 | BHV-UI-236, 197, 178 | Script item UIA-064. |
| O-01 Nothing starts behind a dialog | 07-07, 07-09 | BHV-UI-235 | Script item UIA-065. |
| PA-23 Closing during a question or a recovery run | 07-09 | BHV-UI-180 to 184 | Script item UIA-063. |

### C. Process notes of the ROADMAP

| Note | Evidence |
|------|----------|
| Built against a fake engine, accepted against the real one through `EngineServices.Create`; the main-window script and `/gsd-ui-review` close the phase | Real engine: BHV-UI-100 (`ShellTracerTests`), BHV-UI-151, 152, 160, 212, the drill (BHV-BACKUP-355). Script: rewritten here, run at 07-14. `/gsd-ui-review` **open**: the orchestrator runs it before 07-14 Task 2. |
| XAML only after its view model and with a binding check; `CommandGate` the only command factory; the boundary test green before XAML | BHV-UI-101 (`ViewModelBoundaryTests`), BHV-UI-102 to 104 (`CommandGateTests`), BHV-UI-140 (`MainWindowBindingTests`); the boundary test is in 07-01, the XAML in 07-07. |
| Settings and log in Core with paths from App; the logger gets the unwrapped file operations; OD1, OD2, OD23, OD24; the copy offer is idempotent and never overwrites | BHV-SETTINGS-001 to 009, BHV-LOG-001 to 010, 07-12 wiring; BHV-BACKUP-352 (never overwritten), 353, BHV-UI-206, 207, 212. "First v2.0 item to move to v2.1" is a scheduling note, not built here. |
| Measure the 1-second target on the reference machine; the DataGrid spike | In-process proof and the modelled numbers above (BHV-UI-230, 231). The reference-machine time is **open**, 07-14. The DataGrid spike is dismissed by PA-20 (ListView, UI-SPEC section 5). |
| "Complete" means the owner ran the window and accepted it against `06-UI-SPEC.md` | **Open**, 07-14. The acceptance script is the checklist. |
| UAT restore cases 7, 9 and 10 for real | **Open**, 07-14 (OneDrive and a mounted volume cannot be built by an agent). |

### D. The APP-12 list (ROADMAP criterion 2)

| Required test | Test |
|---------------|------|
| Actions blocked mid-bulk | `BulkBackupTests.Mid_run_every_command_that_starts_something_is_disabled...`, BHV-UI-159 |
| Per-game confirmation in order | `BulkRestoreTests.The_questions_come_one_game_at_a_time_in_list_order...`, BHV-UI-176 |
| Cancel | `BulkBackupTests.A_cancel_during_game_two_of_four...`, BHV-UI-161; `BackupActionsTests.A_cancel_inside_each_engine_phase...`, BHV-UI-152 |
| Window close during an operation | `CloseFlowTests.Every_kind_and_phase_has_exactly_one_answer...`, BHV-UI-180 |
| Rescan with the selection kept | `StatusSweepTests.Refresh_during_the_sweep...`, BHV-UI-138; `MenuAndShortcutTests.Refresh_reads_the_list_again_and_keeps_the_selection`, BHV-UI-147 |
| Partial failure in a bulk run | `BulkBackupTests.A_full_run_on_the_real_engine_backs_up_three_games_fails_one_and_blocks_one`, BHV-UI-160 |
| Late progress ignored | `VerdictBandViewModelTests.A_report_of_another_operation_or_after_the_end_changes_nothing`, BHV-UI-134 |
| Menu target versus selection | `MenuAndShortcutTests.A_right_click_on_an_unselected_row_selects_it...`, BHV-UI-144 |
| Every UI pitfall of the wiki has a test or a dated deferral | The five pitfall pages ("v2 coverage"), BHV-UI-232, 233, 234; deferral: modal child window, 2026-12-16, Phase 8; PA-20 dismisses the DataGrid pitfall |

### E. Review findings

| Finding | Plan | Evidence |
|---------|------|----------|
| R-01 Recovery leaves the queue idle while a journal owns the folder | 07-09, 07-10 | BHV-UI-196 (one `Recovery` operation across the questions), BHV-UI-197 and 236 (Restore off, Back up on); in SPEC and DECISIONS since this plan. |
| R-02 ProbeRoot: access denied cannot be told from a missing folder | 07-02 | BHV-BACKUP-346 and 347 (`ArchiveStoreTests`): a thrown error is a volume offline, a false answer with an existing root is a missing folder. |
| R-03 A settings file with a comment is rewritten | 07-04 | BHV-SETTINGS-003 (comments and a trailing comma do not parse and the bytes stay), BHV-UI-222; in SPEC and DECISIONS since this plan. |
| R-04 The sweep body calls `ReportGameCompleted` with the wrong shape | 07-06 | It compiles; `StatusSweepTests` (BHV-UI-126) and BHV-STATUS-148. |
| R-05 The flush requirement can pass with no failing test | 07-03 | **Open in part:** BHV-BACKUP-348 and the source check of 07-03 (`grep -c 'FlushToDiskAsync(target'` is 1). No test fails when the flush is removed, because process death is not power loss. |
| O-01 Dialog rule | 07-07, 07-09 | BHV-UI-235; in SPEC and DECISIONS since this plan. |

### F. Open at the end of this plan

1. The 1-second start time on the reference machine and the owner's acceptance of the window, with the script (07-14).
2. `/gsd-ui-review` against `06-UI-SPEC.md` (the orchestrator, before 07-14 Task 2).
3. The OneDrive and mounted-volume restore cases 7, 9 and 10 (07-14).
4. The status after a restore of a v1 archive reads Changed (deviation 1): owner decides.
5. The F row "This folder contains links" (PA-11) and G14 (Phase 8).
6. R-05: no test fails when the flush is removed.
7. UIA-047 cannot run without a diagnostic hook.
8. The leftover scan beside the check could in theory warn about a restore started in the same moment (assumption above).
9. The draft texts of section 16 are drafts until the owner confirms them.

## Self-Check: PASSED

- Created files exist: `UpgradeDrillTests.cs`, `StartupTimeTests.cs`, `MultiSelectStateTests.cs`, `UiPitfallTests.cs` (checked with `[ -f ]`).
- Commits are ancestors of HEAD: f36cce6, 249f73f, 51fa2ac, d43bcfa, f866351.

## After the plan

The orchestrator ran the whole suite. Two tests failed once under load and passed alone and in three further loaded runs:

- `UiPitfallTests.An_exception_in_any_flow_leaves_no_command_disabled_afterwards(flow: "refresh")`. Refresh runs as `RefreshTask`, but
  the test waited only for `FlowTask`, so a load still running on the thread pool was asserted on too early. A load held for 300 ms made
  it fail every time (no unexpected-error dialog reported yet). The test now waits for `RefreshTask` too (`a7d2547`).
- `RestoreContract_V2.A_restore_that_needs_no_safety_backup_still_reports_all_three_steps` (Acceptance, from 02-15, not changed here).
  The message was not kept and it did not come back. It is recorded in STATE as seen once.

The leftover notice the executor named (a restore started during the scan might see its own staging folder reported as left behind)
was checked: the notice only offers Open folder and deletes nothing, so the worst case is a wrong hint until the next start. It goes to
owner acceptance, not to a fix.
