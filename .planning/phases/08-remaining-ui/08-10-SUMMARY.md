---
phase: 08-remaining-ui
plan: 10
subsystem: ui
tags: [wpf, find-games, dialogs, scaling, catalog]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: FindGamesFlow, the scanning and results dialogs (08-08), their gating and cancel cases (08-09), the Scaling helper (08-02)
provides:
  - "Results ordered by last played, counted, with Select all and Select none (BHV-UI-284)"
  - "Two closed rows for what was left out (BHV-UI-285); a nothing-found dialog with Add a game manually… (BHV-UI-282)"
  - "Games taken meanwhile named in a dialog, a refused write adds none (BHV-UI-286); Scan cancelled. message"
  - "CatalogChanges: a change that returns null writes nothing (CatalogChangeOutcome.Unchanged)"
  - "The three Find games dialogs checked at 1.0, 1.25 and 1.5 in both themes (BHV-UI-258)"
affects: [08-18]

requirements: [APP-13, APP-14]
requirements-completed: []
plan_head_before: 70d94c090d4ed1220522af9f246d24cf04337b92
plan_head_after: bc06b8a6754c0c04238d9cdbaffcf1392399cbc8
commits: 8
actuals:
  tokens: 26000
  tasks: 3
  commits: 8

tech-stack:
  added: []
  patterns:
    - "Dialog content that lays itself out in the height there is switches the dialog's own scrolling off; the middle of the dialog is a grid whose third row then gets the rest"

key-files:
  created: []
  modified:
    - src/SavegameBunker.App/ViewModels/FindGamesFlow.cs
    - src/SavegameBunker.App/ViewModels/FindGamesViewModel.cs
    - src/SavegameBunker.App/ViewModels/CatalogChanges.cs
    - src/SavegameBunker.App/ViewModels/RowViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
    - src/SavegameBunker.App/Views/DialogHost.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ViewModels/FindGamesFlowTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CatalogChangesTests.cs
    - tests/SavegameBunker.App.Tests/Views/FindGamesViewTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/log.md

key-decisions:
  - "The two rows for what was left out share one line under the list, and an open row tells in the place of the list: two stacked Expanders do not fit beside one game at 150 percent in the smallest window"
  - "A change of the games list that returns null writes nothing, so picks that were all taken meanwhile leave the file alone"
  - "The content of a dialog asks for 497 units instead of 498, so it is not cut at a display scale of 150 percent"

coverage:
  - id: D1
    description: "Results listed by last played, games without a time last, ties by name; counted heading, Select all and none"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "FindGamesFlowTests.The_results_list_the_last_played_game_first_games_without_a_time_last_and_equal_times_by_name (BHV-UI-284)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Left-out games, nothing found, games taken meanwhile, refused write"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "FindGamesFlowTests, FindGamesViewTests (BHV-UI-282, 285, 286)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The three dialogs inside the window at 1.0, 1.25 and 1.5 in both themes"
    requirement: "APP-14"
    verification:
      - kind: integration
        ref: "ScalingTests (BHV-UI-258)"
        status: pass
    human_judgment: true
    rationale: "The scale is a layout transform; real Windows text scaling stays the owner's check"
---

# Phase 8 Plan 10: Find games dialogs finished Summary

The Find games results list the last played game first with Select all and none, tell what was left out, name games taken meanwhile, and a scan with no new hit offers Add a game in its own dialog.

## Performance

- Tasks: 3 of 3. Commits: 8. Duration not measured (the run had a pause of about an hour).

## Commits

| Hash | Subject |
|------|---------|
| c6ac42a | test(08-10): failing tests for the order, the heading and Select all of the Find games results |
| 52f7661 | feat(08-10): Find games results ordered by last played, with a count and Select all and none |
| c2477c9 | test(08-10): failing tests for what Find games left out, nothing found and games taken meanwhile |
| fbf018c | feat(08-10): Find games tells what it left out, offers Add a game when nothing is found and names games taken meanwhile |
| 9eae065 | test(08-10): the unchanged-write test carries the trait of the wiki entry that names it |
| cda5620 | test(08-10): Find games at 125 and 150 percent, red where the results dialog scrolls around its list |
| e30cf38 | fix(08-10): a dialog with content of its own is not cut at its right edge at a display scale of 150 percent |
| bc06b8a | feat(08-10): Find games keeps its count, rows and buttons in view at 150 percent and only its list scrolls |

## TDD Gate Compliance

Each task has its `test(08-10)` commit before its `feat(08-10)` commit.

- Task 1 red: 3 tests failed on assertions.
- Task 2 red: 16 failed.
- Task 3 red: 6 failed (the results theory). The scanning and nothing-found theories passed at red: those dialogs already fitted.
- The green step of Task 3 changed two tests that had been written for `Expander` rows (the results theory and `The_results_dialog_has_two_closed_rows_for_what_was_left_out`); the rows are toggle buttons now. The checks of the closed state are unchanged, and the opened state asserts that what a row tells is in view.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- `dotnet test tests/SavegameBunker.App.Tests -c Release` (whole project, covers the three filters of the plan): Passed 1204, Skipped 8, Failed 0. The 8 skips are in `WindowsPathCanonicalizerContractTests` and `LayoutWindowsFixtureTests`, which this plan does not touch.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings. One commit (fbf018c) went in with a lint error because the exit code was lost in a pipe; 9eae065 fixes it.
- `git diff df61c49 -- ShellStartup.cs ShellActions.cs`: empty.
- `ScalingTests` gained 18 results.
- Not run: the Core tests and the two acceptance suites (no Core or v1 file changed).
- **Display scale.** This machine ran at 150 percent during Task 3 (at the start of the plan the window tests measured whole units). The final layout was therefore not run at 100 percent. At 150 percent scaling factor 1.5 the list is 46.7 units high and the test asks for 44.

## Real app check

The Release app was started on an empty and on a three-game temp catalog at 1000 x 500, Find games was run and its dialog closed again. Which dialog followed depends on this PC and is not recorded. The results dialog in the real app is an owner check. The app followed the system theme; the other theme was checked in the test window only. `settings.json` and `open-catalog.txt` were saved before and restored after.

Renders of the test window with a fake engine (results closed and with each row open, nothing found; both themes, 1.0 to 1.5) were looked at.

## Deviations from Plan

**1. [Rule 1 - Bug] Content dialogs were cut at a display scale of 150 percent**
- **Found during:** Task 3. 12 `ScalingTests` of About and Add a game failed on this machine, also on commit 9eae065 in a clean worktree, so before the Task 3 changes.
- **Cause:** `DialogHost` asked for 498 units of width; at 150 percent the border takes two device pixels and leaves 497.33.
- **Fix:** 497. **Commit:** e30cf38.

**2. [Layout] The two left-out rows are not `Expander` controls**
- Plan and artboard 31 show two stacked rows that expand downward. Two stacked Expanders take about 100 units; at 150 percent the results have about 97. The rows are toggle buttons with a chevron on one line, and an open row shows its text where the list is. Closed at first, one open at a time.

**3. [Rule 2] `CatalogChanges` can write nothing**
- With every pick taken meanwhile the plan asks for no write. `ApplyAsync` takes a change that may return null (`CatalogChangeOutcome.Unchanged`). `CatalogChanges.cs` was not in the plan's file list.

**4. [Rule 1] Singular of "Please add the games again."**
- It read "the 1 games" for one pick. New string `Edit_Again_AddGames_One`.

**5. The refusal of an overlapping folder ends with "Please add the ‹n› games again."**
- The plan's behaviour line asks for it; only the changed-outside dialog said it before.

**6. Names of strings**
- `Find_Found_One` instead of `Find_FoundOne`, so `UiPitfallTests` checks the pair. Added beyond the plan: `Find_AlreadyNote`, `Find_NothingReason`, `Find_NothingBody_One`, `Find_TakenTitle_One`, `Find_TakenTitle_Nothing`.

**7. Nothing found says why**
- UI-SPEC section 9 asks for an honest reason; the plan's body had the count only. Second line: "No save data for a game that could be added was found." The wording is the executor's.

**Flow detail:** Add a game manually… runs the Add game command, so the gate is asked and `FlowTask` follows the add flow. The count of known games is the size of the bundled table, not the last progress report, which a short scan may not send.

## Open for the owner

- The layout of the two rows (deviation 2) and the wording of deviation 7.
- Artboard 31 also shows "Most recently played first." and a note at the right of each row; the plan's copy has neither and they were not built.
- A refused overlap names the backup folder but not which of the picked games overlaps it.
- At 150 percent in the smallest window the list shows one game.

## Known Stubs

None.

## Self-Check: PASSED

The 8 commits above are ancestors of HEAD; the listed files exist.
