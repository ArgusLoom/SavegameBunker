---
phase: 08-remaining-ui
plan: 09
subsystem: ui
tags: [wpf, find-games, command-gate, cancel, dialog-keys, tests]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: FindGamesFlow, the two dialogs and the FakeEngine scan members (08-08)
provides:
  - "Proof that Find games starts only when it may, stops on Cancel or Esc without a write and offers no added game again (BHV-UI-283, extended 279 to 281)"
  - "Enter on a ticked row of the results dialog presses the add button"
affects: [08-10, 08-18]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 503f5dff88185d9554bb371f2e24ec3ebc1a2a43
plan_head_after: 3f7727f0c66bf6d2d24b51c396bb6da97bb04cbf
commits: 2
actuals:
  tokens: 5000
  tasks: 1
  commits: 2

tech-stack:
  added: []
  patterns:
    - "A tick box is a button to WPF, so a dialog that leaves Enter to buttons has to take it back for a tick box"

key-files:
  created: []
  modified:
    - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
    - tests/SavegameBunker.App.Tests/ViewModels/FindGamesFlowTests.cs
    - tests/SavegameBunker.App.Tests/Views/FindGamesViewTests.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "The verdict band shows no scan (UI-SPEC section 4 has no such state); the plan line that says it does was not built"
  - "Enter on a tick box in a dialog presses the default button, because a tick box does nothing on Enter"

coverage:
  - id: D1
    description: "Both Find games entry points are off while a backup runs, while a dialog is open and without a games list"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "MainWindowBindingTests.Both_Find_games_entry_points_are_off_while_a_backup_runs_while_a_dialog_is_open_and_without_a_games_list (BHV-UI-283)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Cancel and Esc stop the scan and nothing is written"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "FindGamesFlowTests (BHV-UI-281)"
        status: pass
      - kind: integration
        ref: "FindGamesViewTests.The_scanning_dialog_shows_the_counts_and_the_game_and_Cancel_closes_it, Cancel and Esc (BHV-UI-279)"
        status: pass
    human_judgment: true
    rationale: "Cancel on the scanning dialog was not reached in the real app; owner check"
  - id: D3
    description: "A second scan offers no added game again"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "FindGamesFlowTests.A_second_scan_is_given_the_list_as_it_is_now_and_offers_no_added_game_again (BHV-UI-283)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Enter adds from a ticked row and writes nothing at zero ticks"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "FindGamesViewTests.Enter_with_the_focus_on_a_ticked_row_adds_the_ticked_games and The_results_dialog_shows_each_hit_and_the_button_follows_the_ticks (BHV-UI-280)"
        status: pass
    human_judgment: false

duration: 15min
completed: 2026-12-23
---

# Phase 8 Plan 09: Find games gating, cancel and second scan Summary

**Find games is shown to be gated, cancellable without a write and free of repeat offers, and Enter on a ticked result row now adds the games.**

## Performance

- Duration: about 15 minutes (estimated; the clock was started after the first reading).
- Tasks: 1. Commits: 2 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `5a4dfa1` | test(08-09): Find games gating, cancel and the second scan |
| `3f7727f` | fix(08-09): Enter on a ticked result row adds the ticked games |

## TDD Gate Compliance

- **RED** (`5a4dfa1`): one test failed, `FindGamesViewTests.Enter_with_the_focus_on_a_ticked_row_adds_the_ticked_games`, with "Enter on a row did not press the add button."; `RED_EVIDENCE_OK` (JUnit report of the class: 6 tests, 1 failed). Semantic assessment: the target ran and failed on the planned assertion.
- **GREEN** (`3f7727f`): one condition in `ShellDialog.xaml.cs`.
- **All other new tests are characterization tests.** 08-08 had built the behaviour, so they passed at once. No RED is claimed for them.
- No refactor commit.

Each characterization test was seen to fail under a short local change that was taken back:

| Local change | Test that failed |
|---|---|
| flow no longer checks that the add button is on | `With_every_tick_off_an_add_answer_writes_nothing` |
| flow keeps the games list of the first scan | `A_second_scan_is_given_the_list_as_it_is_now_...` |
| "added" message after a refused write | `A_games_list_changed_outside_before_Add_...` |
| start no longer asks for a loaded list | `Both_Find_games_entry_points_are_off_...` |
| command made outside the command gate | `Both_Find_games_entry_points_are_off_...` |
| verdict band treats a scan as a run | `The_scan_reports_to_the_dialog_...` |
| Enter presses a button that is off | `The_results_dialog_shows_each_hit_...` |
| Esc does nothing | `The_scanning_dialog_...(escape: True)` |

## Cases already covered by 08-08 (no second test)

| Case | Existing test in `FindGamesFlowTests` unless named |
|---|---|
| Progress line follows two reports in order | `The_progress_counts_against_the_whole_table_and_only_the_newest_report_waits_for_the_UI_thread` |
| Cancel stops the scan, no results, nothing written, asserted on the token | `Cancel_stops_the_scan_and_writes_nothing` |
| Cancel while the scan waits for the background check | `Cancel_reaches_a_scan_that_still_waits_for_the_background_check_to_stop` |
| Scan ends in the same moment as Cancel | `Cancel_pressed_as_the_scan_ends_shows_no_results_and_writes_nothing` |
| Scan throws: dialog closes, reported once | `A_scan_that_fails_closes_its_dialog_and_is_reported_as_an_unexpected_error` |
| Window closed during a scan | `FindGamesViewTests.The_window_closes_while_the_scan_runs_and_while_the_results_are_shown` |
| "Add 0 games" and the button off | `The_results_list_every_hit_ticked_...` and `FindGamesViewTests.The_results_dialog_shows_each_hit_and_the_button_follows_the_ticks` |
| First-run Find button is Primary | `MainWindowBindingTests.The_first_run_shows_the_centre_message_without_a_band_and_offers_Find_games_first` |

At zero ticks the button reads "Add 0 games" (the real string) and is off; Enter on the row or elsewhere in the dialog writes nothing.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| plan filter on App tests | 132 passed, 0 failed |
| `dotnet test tests/SavegameBunker.App.Tests -c Release` (whole project) | 1174 passed, 0 failed, 8 skipped (of 1182) |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c "EntryButtons" .../MainWindowBindingTests.cs` | 0 |

The full solution tests, the Linux leg and CI were not run.

## Real app check

Release app on temporary games lists with made-up data; `settings.json` and `open-catalog.txt` were saved and restored, and no other instance was running.

- **Find games while a backup runs:** off while the backup of a large made-up folder ran, on again afterwards.
- **Cancel on the scanning dialog:** not reached in the real app, owner check. The empty games list was unchanged after the attempt.

## Deviations from Plan

**1. [Rule 1 - Bug] Enter on a result row did nothing.** With the focus on a tick box (the case after the space key), the dialog left Enter to the control, and a tick box does nothing on Enter. UI-SPEC section 9 says Enter is the default button. Fixed in `ShellDialog.xaml.cs`, a file the plan does not list. The results dialog is the only dialog with tick boxes. Commit `3f7727f`.

**2. "The band shows the Scan operation" was not built.** The verdict band shows running work for backups, restores and recovery only, and UI-SPEC section 4 has no scan state; the scan has its own dialog. The test asserts that the queue runs a Scan and that the band does not word it as a backup. If the owner wants a band state for a scan, it is new UI and UNOWNED.

**3. `FindGamesFlow.cs` is unchanged.** The plan expected fixes there; the tests needed none.

**4. Already done by 08-08:** `EntryButtons` removed, BHV-UI-142 and 143 rewritten.

## Open for later

- **08-10:** as listed in 08-08-SUMMARY (order, Select all and none, left out, nothing found, taken meanwhile, "Scan cancelled.").
- **Owner acceptance (08-18):** Cancel and Esc on the scanning dialog in the real app.

## Known Stubs

None.

## Self-Check: PASSED

The modified files exist, and both commits are ancestors of HEAD.
