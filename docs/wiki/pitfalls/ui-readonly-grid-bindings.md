---
type: pitfall
description: "Why a CheckBox inside a read-only DataGrid cell template never writes its TwoWay binding back to the view model on its own, and the flush that fixes it"
last_verified: 2026-12-23
status: stable
applies_to: both
sources:
  - src/SavegameBunker/MainWindow.xaml#L360-L376@v1.0.2
  - src/SavegameBunker/MainWindow.xaml.cs#L50-L74@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L360-L410@v1.0.2
verified_by:
  - BHV-UI-013
  - BHV-UI-232
---

# Read-only grid bindings

## Trap

Binding a `CheckBox` in a `DataGridTemplateColumn.CellTemplate` with `Mode=TwoWay` on a grid with `IsReadOnly="True"` and expecting a click to reach the view model.

## Symptom

A row ticked while a search hid its neighbours came back unticked once the search was cleared. The check box showed the tick, but `GameRowViewModel.IsSelected` was never written, so the next `GamesView.Refresh()` rebuilt the row from the real, still-unset value. It took three attempts to find (`RETROSPECTIVE.md` in the planning files of tag `v1.0.2`, lesson 6).

## Why it happens

A `DataGrid` commits the bindings of a cell-template control only on incidental triggers (cell or row navigation, `CellEditEnding`). A read-only grid with no `CellEditingTemplate` does not reliably raise them, so the pending value is held in the binding expression and lost when the container is discarded.

## What works

- Handle the check box's own `Checked` and `Unchecked` events and call `GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateSource()`; the lookup is null-conditional because a container discarded by a view refresh can still raise the event after its binding is gone (`src/SavegameBunker/MainWindow.xaml.cs#L50-L74@v1.0.2`).
- Keep the authoritative tick state in a set owned by the view model, seed rows from it and write back to it, so a rebuilt row cannot lose a tick (`tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L360-L410@v1.0.2` pins the survival across hiding and clearing).

## Rebuild checklist

- [ ] No control in a read-only grid's cell template relies on the grid to commit a TwoWay binding; each flushes its own source.
- [ ] A test ticks a game under a search filter, clears the filter, and asserts the tick is still there (BHV-UI-013).

## v2 coverage

The v2 app (Phase 7) holds each line of the checklist above as follows. Dated 2026-12-18 unless a line says otherwise.

- Line 1, no control in a read-only grid's cell template relies on the grid to commit: dismissed (2026-12-16, PA-20). The v2 list is a `ListView` with no edit mode and no `DataGrid` is in the app, so there is no cell template whose binding a grid has to commit; the tick is drawn from `RowViewModel.IsChecked`, which only the view model writes.
  The results of Find games (2026-12-23) have a `CheckBox` per hit in an `ItemsControl`, not in a grid: `FindGamesViewTests.The_results_dialog_shows_each_hit_and_the_button_follows_the_ticks` unticks one and sees the add button follow (BHV-UI-280).
- Line 2, a tick under a search filter survives the clear: `RowListViewModelTests.Tick_state_is_kept_per_game_id_hidden_ticked_games_stay_ticked_and_count_and_a_plain_click_ends_it`, and for a check result and a reload as well `MultiSelectStateTests.Ticks_survive_a_search_a_clear_the_results_of_a_check_and_a_reload` and, in a window, `MultiSelectStateTests.The_ticks_the_window_shows_are_the_ticks_of_the_view_model_after_a_search_and_a_clear` (BHV-UI-232).
  Find games has no search filter; an open row under the results hides the list the same way. Deferred (2026-12-23): no test unticks a hit, opens a row, closes it and reads the tick again. The tick is view model state (`FindGamesHit.IsTicked`), and `FindGamesViewTests.The_results_dialog_has_two_closed_rows_for_what_was_left_out` holds only that the list comes back. Script item UIA-042 step 2 checks the tick by hand.

## Distilled from

- [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-013)
- `RETROSPECTIVE.md` in the planning files of tag `v1.0.2` (Key Lessons 6)
