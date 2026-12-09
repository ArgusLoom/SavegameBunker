---
type: pitfall
description: "Why a CheckBox inside a read-only DataGrid cell template never writes its TwoWay binding back to the view model on its own, and the flush that fixes it"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/MainWindow.xaml#L360-L376@v1.0.2
  - src/SavegameBunker/MainWindow.xaml.cs#L50-L74@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L360-L410@v1.0.2
  - .planning/RETROSPECTIVE.md@v1.0.2
verified_by:
  - BHV-UI-013
---

# Read-only grid bindings

## Trap

Binding a `CheckBox` in a `DataGridTemplateColumn.CellTemplate` with `Mode=TwoWay` on a grid with `IsReadOnly="True"` and expecting a click to reach the view model.

## Symptom

A row ticked while a search hid its neighbours came back unticked once the search was cleared. The check box showed the tick, but `GameRowViewModel.IsSelected` was never written, so the next `GamesView.Refresh()` rebuilt the row from the real, still-unset value. It took three attempts to find (`.planning/RETROSPECTIVE.md@v1.0.2`, lesson 6).

## Why it happens

A `DataGrid` commits the bindings of a cell-template control only on incidental triggers (cell or row navigation, `CellEditEnding`). A read-only grid with no `CellEditingTemplate` does not reliably raise them, so the pending value is held in the binding expression and lost when the container is discarded.

## What works

- Handle the check box's own `Checked` and `Unchecked` events and call `GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateSource()`; the lookup is null-conditional because a container discarded by a view refresh can still raise the event after its binding is gone (`src/SavegameBunker/MainWindow.xaml.cs#L50-L74@v1.0.2`).
- Keep the authoritative tick state in a set owned by the view model, seed rows from it and write back to it, so a rebuilt row cannot lose a tick (`tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L360-L410@v1.0.2` pins the survival across hiding and clearing).

## Rebuild checklist

- [ ] No control in a read-only grid's cell template relies on the grid to commit a TwoWay binding; each flushes its own source.
- [ ] A test ticks a game under a search filter, clears the filter, and asserts the tick is still there (BHV-UI-013).

## Distilled from

- [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-013)
- `.planning/RETROSPECTIVE.md@v1.0.2` (Key Lessons 6)
