---
phase: 08-remaining-ui
plan: 08
subsystem: ui
tags: [wpf, find-games, known-games, scan, operation-queue, catalog]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: ShellContext and the flow shape (08-01), ScanProgress, ScanHit.LastPlayedUtc and the reporting scan (08-03)
provides:
  - "Find games on this PC from the footer and from the first run: scan dialog, results dialog, one write (BHV-UI-279 to 282)"
  - "IShellEngine.ScanKnownGamesAsync; FindGamesFlow, ScanProgressViewModel, FindGamesViewModel; ShellViewModel.FindGames"
  - "DialogButtonState.Text (a button label worded by the dialog content); ShellContext.Clock"
  - "FakeEngine.GamesScan, GamesScanHold, GamesScanToken"
affects: [08-09, 08-10, 08-17, 08-18]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 002b5e05d137988be1d0a04298ee132c54545e60
plan_head_after: af98982362a79a46813486c1f31a5a90af5fdad1
commits: 3
actuals:
  tokens: 21000
  tasks: 1
  commits: 3

tech-stack:
  added: []
  patterns:
    - "A progress source that reports from a lock on its own threads posts at most once at a time, and the post takes the newest report"
    - "A dialog over a queued operation that may still be waiting for the background check has its own cancel source beside CancelCurrent"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/FindGamesFlow.cs
    - src/SavegameBunker.App/ViewModels/ScanProgressViewModel.cs
    - src/SavegameBunker.App/ViewModels/FindGamesViewModel.cs
    - tests/SavegameBunker.App.Tests/ViewModels/FindGamesFlowTests.cs
    - tests/SavegameBunker.App.Tests/Views/FindGamesViewTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellContext.cs
    - src/SavegameBunker.App/ViewModels/DialogButtonState.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ShellTracerTests.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - tests/SavegameBunker.App.Tests/Harness/HoldingEngine.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "In '‹n› of ‹m› known games checked', ‹m› is the size of the bundled table and ‹n› is Checked + (table size - ScanProgress.Total); Core is unchanged"
  - "A scan that throws is reported once, by the queue, as any operation that throws; the flow only ends its wait"
  - "Cancel wins over a scan that ends in the same moment: no results dialog, nothing written"
  - "The results list holds five rows, not about six: at 500 high six rows gave a second scroll bar around the list"

coverage:
  - id: D1
    description: "The scan runs as a queue operation behind 'Looking for games on this PC' with counts, current game and Cancel"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "FindGamesFlowTests (BHV-UI-279, 281)"
        status: pass
      - kind: integration
        ref: "FindGamesViewTests.The_scanning_dialog_shows_the_counts_and_the_game_and_Cancel_closes_it (BHV-UI-279)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The results list every hit ticked, and Add writes the ticked games to games.json in one write; they appear in the list"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "ShellTracerTests.Find_games_lists_the_known_game_on_this_PC_and_Add_1_game_writes_it_to_the_games_list, both entry points, real engine (BHV-UI-280)"
        status: pass
      - kind: unit
        ref: "FindGamesFlowTests (BHV-UI-280, 282)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A hit whose id or resolved folder the list holds is not written"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "FindGamesFlowTests.A_hit_whose_id_or_folder_the_list_holds_already_is_not_written (BHV-UI-282)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Adding a hit in the real app on a real PC"
    requirement: "APP-13"
    verification: []
    human_judgment: true
    rationale: "The results dialog was not reached in the real app; it needs an owner check"

duration: 35min
completed: 2026-12-23
---

# Phase 8 Plan 08: Find games Summary

**Find games on this PC scans the bundled table as a queue operation with its own dialog, offers every hit ticked and adds the ticked games to games.json in one write, from the footer and from the first run.**

## Performance

- Duration: about 35 minutes (estimated; the start was not recorded).
- Tasks: 1. Commits: 3 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `3499629` | test(08-08): Find games, failing |
| `69c4e4e` | feat(08-08): Find games on this PC |
| `af98982` | fix(08-08): five result rows, so the dialog does not scroll around the list at 500 high |

## TDD Gate Compliance

- **RED** (`3499629`): stubbed flow, view models and engine member; 16 of 56 cases failed. Target `FindGamesFlowTests.The_results_list_every_hit_ticked_and_Add_writes_the_ticked_ones_once` failed with "Find games is off."; `RED_EVIDENCE_OK`. Semantic assessment: the target ran and failed on the planned assertion; the other failures are new or rewritten cases of the same feature. One of them, the progress case, failed on a timeout because the stub started no scan.
- **GREEN** (`69c4e4e`): two things in the tests changed in this commit. The progress case was split in two, because counting the pending posts of the whole shell raced with other posts; the one-post assertion now runs on the view model alone. A case for Cancel while the scan still waits for the background check was added.
- No refactor commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| plan filter on App tests (`--no-build`) | 65 passed, 0 failed |
| `dotnet test tests/SavegameBunker.App.Tests -c Release` (whole project) | 1168 passed, 0 failed, 8 skipped (of 1176) |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c "Phase8_NotAvailable" .../MainWindow.xaml` | 3 |
| `git diff df61c49 --stat -- ShellStartup.cs ShellActions.cs` | empty |

The full solution, the Linux leg and CI were not run.

The tracer runs over the real engine with the shipped table: the temp `%DOCUMENTS%` holds the folder of one table entry. No scripted scan result was needed for it.

Mutation checks, restored afterwards: each of these made one or two new tests fail: no flag for a pressed Cancel, no own cancel source, no end of the reports, the counts line bound to a fixed text, the button label not taken from its state.

## Looked at

Renders of the test window with made-up games at 1000 x 500, both themes: scanning dialog, results with all ticked, and (dark) with none ticked. Names and paths are cut with an ellipsis, all buttons stay in view, one scroll bar. Not rendered at 125 or 150 percent (08-10).

## Real app check

Release app on an empty temporary games list; `settings.json` and `open-catalog.txt` were saved and restored; no other instance was running.

- The first-run Find button was on. The scan ran on the real profile (the log has its operation) and ended; no dialog stayed open, the button was on again, and the app closed by itself.
- **Not checked in the real app:** the results dialog and adding a hit, Cancel and Esc on the scanning dialog (the scan is too short here), and no screenshot was taken.

## What a scan without hits shows until 08-10

No results dialog. The scanning dialog closes and the snackbar says "No new games found" (`Find_NothingTitle`). 08-10 replaces this with the dialog of the same name.

## Deviations from Plan

**1. [Rule 3] `MainWindowBindingTests` changed, though the plan does not list it.** Its BHV-UI-142 and 143 cases asserted that both Find buttons are off. They now assert that they are on, and `EntryButtons` is gone. BHV-UI-142 and 143 are rewritten. 08-09 has less to do there.

**2. [Rule 2] A cancel source of the flow beside `Queue.CancelCurrent()`.** While the scan still waits for the background check to stop, `CancelCurrent` cannot reach it. Cancel now does.

**3. [Rule 2] A search that would hide an added game is cleared**, as Add a game does, so the added games appear in the list.

**4. Members the plan does not name:** `DialogButtonState.Text`, so the add button follows the ticks; `ShellContext.Clock` for "played ‹time›"; `FindGamesViewTests.cs` for what the window shows and for closing it during a scan and over the results.

**5. [Rule 1] Five result rows instead of about six** (see Looked at).

## Open for later

- **08-10:** monogram and front-cut path in a result row (artboard 31; today the path is cut at its end, the full path is the tooltip), order by last played (today by name), counts heading, Select all and none, "Already in your list", "Left out", the nothing-found dialog, the report of games taken meanwhile, "Scan cancelled.", 125 and 150 percent.
- **08-09:** gating cases; cancel and disabled-at-zero are partly covered already.
- **Owner acceptance (08-18):** Find games on a PC that has known games, and Esc on the scanning dialog.
- **Not usable yet:** delete of a backup, theme switch, user guide link.

## Known Stubs

None.

## Self-Check: PASSED

The five created files exist, and the three commits are ancestors of HEAD.
