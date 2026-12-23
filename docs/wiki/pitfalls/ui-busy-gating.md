---
type: pitfall
description: "Why one row's action, a bulk run, a Refresh and a folder pick must gate each other through counted state that every command reads, and why a busy flag must be released on every exit path"
last_verified: 2026-12-23
status: stable
applies_to: both
sources:
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L1336-L1364@v1.0.2
  - src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L21-L172@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelGuardPinTests.cs@v1.0.2
  - tests/SavegameBunker.Tests/BulkBackupCoordinatorTests.cs#L78-L130@v1.0.2
  - tests/SavegameBunker.Tests/RestorePickerViewModelTests.cs#L152-L170@v1.0.2
  - fb63563
  - be8169b
  - e343991
  - 4b1fa61
verified_by:
  - BHV-UI-002
  - BHV-UI-012
  - BHV-UI-019
  - BHV-UI-020
  - BHV-UI-233
---

# Busy gating

## Trap

Treating "is something running?" as a property of one command. A row's Back up, a bulk run, Refresh, Backup folder and a first-backup folder pick all touch the same backup folder and games list, so each must know about the others.

## Symptom

- A row backup starts on a game that a bulk run is about to claim; each run's stale-staging-file cleanup can then delete the other's staging file (the data-corrupting overlap that `fb63563` closed for the window in which a bulk run was still asking for its backup folder).
- A button looks enabled while its click is silently ignored, because nothing told the button to re-evaluate when the state flipped (the restore picker's delete buttons in `tests/SavegameBunker.Tests/RestorePickerViewModelTests.cs#L152-L170@v1.0.2`).
- A row stays disabled for good after an unexpected exception, because the release sat on the success path only (`be8169b`: a bulk restore loop that threw left rows busy and the step display showing).

## Why it happens

Each command has its own enabled rule, and WPF re-reads it only when the command raises `CanExecuteChanged`. A hand-rolled `bool` flag changes silently, so the buttons bound to it do not move. State set before an `await` and cleared after it is skipped when the awaited work throws. A guard that flips late leaves a window in which a second command passes its check.

## What works

- One counted source of truth per kind of work (a row's own busy flag, a bulk-run total, a "preparing" flag, a Refresh and a folder-change state), read by every command's enabled rule, so the rule for "may this start" is written once (`src/SavegameBunker/ViewModels/MainViewModel.cs#L1344-L1364@v1.0.2`).
- Commands that track their own in-flight state and raise `CanExecuteChanged` themselves (CommunityToolkit.Mvvm's `AsyncRelayCommand.IsRunning`) instead of a flag a developer must remember to announce; flags that stay hand-written raise a re-query on both transitions (`e343991`).
- Flip the guard before the first `await` and claim target rows in a fixed order, so no second command can pass between the check and the claim (pinned by `MainViewModelGuardPinTests`).
- Release in a `finally`, and clear byte, step and bulk counters in the same place, so an exception cannot strand a row (`tests/SavegameBunker.Tests/BulkBackupCoordinatorTests.cs#L78-L130@v1.0.2`).
- Serialise the file writes themselves as well, so a command race that gets past the gates still cannot interleave two writes (`4b1fa61`).

## Rebuild checklist

- [ ] Every command that starts work reads the same gate set; none has a private rule that omits a running bulk run, Refresh, a folder pick or its own row.
- [ ] A state change that flips any gate raises a re-query for every command that reads it, and the test host asserts the raise.
- [ ] Every busy flag and progress counter is cleared on every exit path, including an exception, and a test forces the exception.

## v2 coverage

The v2 app (Phase 7) holds each line of the checklist above as follows. Dated 2026-12-18 unless a line says otherwise.

- Line 1, every command reads the same gate set: `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` writes the whole table out, and `CommandGateTests.An_open_dialog_refuses_every_start_over_an_idle_queue_and_a_running_sweep_and_leaves_cancel_alone` holds the dialog rule. Every start command is made by the one `CommandGate`; none has a rule of its own.
  The commands of Phase 8 (2026-12-23), each off while something runs or a dialog is open: `MainWindowBindingTests.The_Add_a_game_entry_points_are_off_while_a_backup_runs_and_when_the_games_list_could_not_be_loaded` and `MainWindowBindingTests.Each_Add_a_game_entry_point_opens_the_dialog_and_the_others_are_off_while_it_is_open` (BHV-UI-257), `MainWindowBindingTests.Both_Find_games_entry_points_are_off_while_a_backup_runs_while_a_dialog_is_open_and_without_a_games_list` (BHV-UI-283), `RemoveGameFlowTests.Remove_from_list_is_off_without_a_row_while_something_runs_and_while_a_dialog_is_open` (BHV-UI-278) and `DeleteBackupFlowTests.The_delete_button_is_off_while_something_runs_and_while_a_dialog_is_open` (BHV-UI-288). The theme entries start nothing and stay usable while an operation runs (BHV-UI-294).
- Line 2, a flipped gate raises a re-query for every command: `CommandGateTests.Every_refresh_raises_CanExecuteChanged_once_on_every_command_also_when_nothing_changed` and `CommandGateTests.A_change_of_the_open_flag_raises_every_command_and_the_same_value_raises_nothing`. In the window, the delete button of a backup goes off and on again around a backup: `RestoreWindowTests.The_delete_button_is_off_while_a_backup_runs` (2026-12-23).
- Line 3, a busy flag is cleared on every exit path and a test forces the exception: `UiPitfallTests.An_exception_in_any_flow_leaves_no_command_disabled_afterwards` (BHV-UI-233) throws inside a backup, a bulk backup, a restore and a refresh and compares every command with its state before; `QueueBridgeTests.A_body_that_throws_ends_in_a_status_text_the_queue_is_idle_again_and_the_commands_are_enabled` holds the queue side.
  Deferred for the flows of Phase 8 (2026-12-23): no test forces an exception inside Add a game, Remove from list, Find games or deleting a backup and then compares every command with its state before. These flows keep no busy flag of their own: they are gated by the queue state, which the queue test above covers, and by the open-dialog flag, which the dialog host clears in a `finally`. `FindGamesFlowTests.A_scan_that_fails_closes_its_dialog_and_is_reported_as_an_unexpected_error` holds that a failing scan is reported and writes nothing.

## Distilled from

- [Bulk runs](../behaviors/bulk-runs.md), [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-002, BHV-UI-012, BHV-UI-020)
- Commits `fb63563`, `be8169b`, `e343991`, `4b1fa61`
