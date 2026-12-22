---
phase: 08-remaining-ui
plan: 01
subsystem: ui
tags: [wpf, add-game, tracer, dialog, catalog-writer, layout-check]
status: complete

requires:
  - phase: 07-app-shell
    provides: CommandGate, DialogHost, CatalogChanges, FolderChoiceViewModel, ChangeSaveFolderFlow
provides:
  - "Add a game from the list footer: dialog, live folder check, the one catalog writer, the new row selected, snackbar (APP-13, BHV-UI-254)"
  - "ShellContext, the one bundle of shell services every Phase 8 flow takes"
  - "SaveFolderCheck.Describe, the probe-to-status map of Add a game and Change save folder"
  - "ShellEngine.ProbeSaveFolderAsync checks a game the catalog does not hold as one more game (CAT-03)"
affects: [08-02, 08-04, 08-05, 08-06, "every later Phase 8 flow"]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 1608514340ce14dae937cee83fab7c635b9f6f53
plan_head_after: 1caa58a25cf07bcaff476a8126be08d31de9eda5
commits: 2
actuals:
  tokens: 11300
  tasks: 1
  commits: 2

tech-stack:
  added: []
  patterns:
    - "A Phase 8 flow is a sealed class over ShellContext with a gate command, a DialogRequest and CatalogChanges; ShellStartup and ShellActions are not widened"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/ShellContext.cs
    - src/SavegameBunker.App/ViewModels/AddGameFlow.cs
    - src/SavegameBunker.App/ViewModels/AddGameViewModel.cs
    - src/SavegameBunker.App/ViewModels/SaveFolderCheck.cs
  modified:
    - src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ShellTracerTests.cs
    - tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "The new game is checked through the existing ProbeSaveFolderAsync with an unused id (new-game, new-game-2, ...); no IShellEngine member is added"
  - "ShellViewModel raises AddGame.Command's state after a list is shown, as it does for BackUpCommand"

coverage:
  - id: D1
    description: "A game added from the footer is in games.json with its portable save folder, listed, selected, with the snackbar"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ShellTracerTests.cs#A_game_added_in_the_dialog_is_written_to_the_games_list_and_selected_in_the_list"
        status: pass
    human_judgment: false
  - id: D2
    description: "A save folder inside the backup folder is refused for a new game by the real engine before Add game is enabled"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ShellTracerTests.cs#A_folder_inside_the_backup_folder_is_refused_for_a_new_game_by_the_real_engine"
        status: pass
    human_judgment: false
  - id: D3
    description: "The Add a game dialog looks like artboard 29 and fits the smallest window in both themes"
    verification: []
    human_judgment: true
    rationale: "Seen in the real app in the dark theme only; the fit test in both themes is 08-02 (ScalingTests)"

duration: 25min
completed: 2026-12-22
---

# Phase 8 Plan 01: Add a game, tracer Summary

**Add game in the list footer now opens a dialog that checks the save folder as the writer will, writes the game through `CatalogChanges`, and selects the new row.**

## Performance

- Duration: about 25 minutes, of which about 12 were lost to a command of mine that waited on stdin (ended by killing its `cat`).
- Tasks: 1. Commits: 2.

## Accomplishments

- `AddGameFlow` over the new `ShellContext`; `AddGameViewModel` enables Add game only for a name whose derived id is valid and free, and a usable folder.
- `ShellEngine` adds a game the catalog does not hold to the layout check.
- `SaveFolderCheck` holds the map that `ChangeSaveFolderFlow` had privately; its tests pass unchanged.

## TDD Gate Compliance

- RED (`6576571`): both new tracer cases failed on the assertion "Add game is off." The content view model was a stub so the tests compiled.
- Evidence: xUnit v3 JUnit report of `ShellTracerTests`, classified `RED_EVIDENCE_OK` (`target_test_failed`) for the write case. The record is under `.gsd/tdd-evidence/08-01/` (ignored).
- Semantic assessment: the target ran and failed on the planned assertion, because the footer button had no command. The overlap case failed for the same reason, not yet for the engine rule.
- The engine rule was therefore proven after GREEN: with the append in `ShellEngine` disabled, the overlap case failed with "Folder found · 1 file" in place of the overlap sentence. The line was then restored.
- GREEN (`1caa58a`). No refactor commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| App tests, plan filter (`ShellTracerTests`, `ChangeSaveFolderFlowTests`, `AppCompositionTests`) | 19 passed, 0 failed |
| App tests, whole project | 1009 passed, 0 failed, 8 skipped (of 1017) |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `Phase8_NotAvailable` count in `MainWindow.xaml` | 7, as expected |
| Diff of `ShellStartup`, `ShellActions`, `FakeEngine`, `HoldingEngine` against df61c49 | empty |

## Real app check

Started the Release build on temp catalogs and drove it with UI Automation. No other instance was running.

- Three games: the start reminder appeared, "Not now" closed it, Add game opened the dialog, "Beta Quest" with a folder showed "Folder found · 1 file", Add game wrote the entry, the row was selected and the snackbar read "Added Beta Quest.". Seen in the dark theme.
- Empty catalog: **adding a game is not usable yet.** The footer is not shown on the first-run screen and "Add a game manually…" is still disabled (08-02).
- Also not usable yet: the no-match "Add game…" button (08-02), name and id messages (08-02), known-game suggestions (08-04), PCGamingWiki link (08-05), drop (08-06), Find games, Remove from list, delete of a backup, theme, guide link.
- The run wrote to the real `%LOCALAPPDATA%\SavegameBunker`. `settings.json` and `open-catalog.txt` were saved before and restored after; the log keeps the lines of these runs.

## Deviations from Plan

**1. [Rule 2] Label above the folder field.** Artboard 29 shows "Save folder"; the plan's string list had none. Added `AddGame_FolderLabel`. Commit `6576571`.

**2. [Rule 3] `MainWindowBindingTests` and BHV-UI-142.** The test asserted that `AddGameButton` is disabled. Removed it from `EntryButtons` and reworded the wiki entry. 08-02 had planned this same edit. Commit `1caa58a`.

**3. [Rule 2] Command state after a list is shown.** Added `AddGame.Command.NotifyCanExecuteChanged()` in `ShellViewModel`, so the button does not depend on a later queue change. Commit `1caa58a`.

The tracer test types into the dialog's two text boxes instead of setting the view model, so it also covers the bindings.

## Known Stubs

| File | What | Resolved by |
|---|---|---|
| `src/SavegameBunker.App/ViewModels/AddGameViewModel.cs` | `IdMessage` is bound in the template but never set, so an unusable or taken name only keeps Add game off, without words | 08-02 (BHV-UI-255) |

## Next Phase Readiness

- `ShellContext.Detail` and `ShellContext.Sweep` are passed as the plan lists them; this plan's flow does not read them.
- `AddGameFlow.Command` takes an optional folder for the drop of 08-06; no test passes one yet.
- The STATE blocker "an empty games list allows nothing" stays open until 08-02 wires the first-run button.

## Self-Check: PASSED

The four created files exist, and commits `6576571` and `1caa58a` are ancestors of HEAD.
