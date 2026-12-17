---
type: behavior
description: "What the v2 main window does through the operation queue: a backup from the window, the view-model boundary, when a command may start or cancel, one writer of row state, and a faulted body"
last_verified: 2026-12-17
status: stable
applies_to: v2
sources:
  - .planning/phases/07-app-shell/07-01-PLAN.md
  - .planning/phases/06-design/06-UI-SPEC.md
  - 52fbd5a
---

# UI shell (v2 window)

Entries for the v2 main window of Phase 7 (APP-01 to APP-03). The rule behind all of them is "the queue is the
state": whether a command may run and what a row says come from the operation queue through one observer, and
a view model never touches a window type. The v1 window is in [ui-main-window.md](ui-main-window.md). The tests
hold the behaviour; this page maps each ID to its test and does not restate the assertions. IDs 100 to 109 belong
to plan 07-01; later plans of the phase take the next free ranges.

### BHV-UI-100 — A game is backed up from the window through the queue and the real engine
- **Test:** `ShellTracerTests.A_game_is_backed_up_from_the_window_and_its_row_changes_from_never_to_just_now` (App tests)
- **Why it matters:** APP-03. One real path through window, view model, command gate, queue, engine, observer and row, with a real archive on disk and no binding error in the trace, so a fault in the architecture shows after one slice and not after twelve plans.

### BHV-UI-101 — No view model references a window type other than ICommand
- **Test:** `ViewModelBoundaryTests.No_view_model_type_references_a_window_type_other_than_ICommand` (App tests)
- **Why it matters:** APP-02. A view model that names a `System.Windows` or `Wpf.Ui` type needs a UI thread to be tested and lets a window decision leak into logic. The scan reads signatures and method bodies, and its own sample violations prove it can fail.

### BHV-UI-102 — A start command is enabled when the queue is idle or sweeping, and in no other state
- **Test:** `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` (App tests)
- **Why it matters:** APP-01, PA-13. Enablement comes from the queue state alone. A running status sweep that nobody cancelled does not lock the commands, because the queue pre-empts it; every other running, waiting or finishing operation does. A start the queue refuses as busy changes no row and throws nothing.

### BHV-UI-103 — Cancel is enabled for a running user operation until it is asked to stop or finishes
- **Test:** `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` (App tests)
- **Why it matters:** APP-01. A sweep stops by itself when a start pre-empts it, a restore past its point of no return only finishes, and a second cancel request has nothing to add.

### BHV-UI-104 — Every queue state change is raised to every command the gate made
- **Test:** `CommandGateTests.Every_refresh_raises_CanExecuteChanged_once_on_every_command_also_when_nothing_changed` (App tests)
- **Why it matters:** APP-01, T-07-01. `RelayCommand` does not requery by itself, so a missed raise leaves a menu item enabled during a run, the failure class of v1.

### BHV-UI-105 — Row state is written only from queue callbacks, one post each, in version order
- **Test:** `QueueBridgeTests.Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending` (App tests)
- **Why it matters:** APP-01, T-07-02. The observer is called from engine threads, so the bridge posts and returns; nothing changes before the dispatcher runs, and the posts keep the order the queue delivered.

### BHV-UI-106 — A body that throws releases the gate and shows a plain status text
- **Test:** `QueueBridgeTests.A_body_that_throws_ends_in_a_status_text_the_queue_is_idle_again_and_the_commands_are_enabled` (App tests)
- **Why it matters:** APP-01. A fault never leaves the commands disabled and is never silent; the text carries no exception detail. The dialog and the log line follow in plan 07-12.
