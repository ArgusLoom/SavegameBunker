---
type: pitfall
description: "Why dialogs and message surfaces are called from background threads, why only one WPF-aware dialog service may marshal them, and why a blocking confirmation must never run on the UI thread"
last_verified: 2026-12-23
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/DialogService.cs#L12-L60@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs#L118-L158@v1.0.2
  - src/SavegameBunker/ViewModels/RestorePickerViewModel.cs#L96-L136@v1.0.2
  - tests/SavegameBunker.Tests/StartupUnsecuredPromptTests.cs@v1.0.2
  - tests/SavegameBunker.Tests/BulkBackupCoordinatorTests.cs#L219-L242@v1.0.2
  - .planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2
  - 1156099
  - 987b131
  - d742409
verified_by:
  - BHV-UI-049
  - BHV-UI-053
  - BHV-UI-054
  - BHV-UI-055
  - BHV-UI-233
---

# Dialog thread marshalling

## Trap

Letting a view model, or a service it calls, show a window, a picker or a confirmation directly, or waiting for a confirmation on the UI thread.

## Symptom

- Services run off the UI thread and call back for a folder pick or a question; touching a window from there throws.
- A `Confirm` that blocks its caller until the user answers deadlocks if it is waited on from the UI thread, because the dialog needs that thread's message pump to resolve.
- The restore picker's delete confirmation rendered in the main window's dialog host, underneath the modal picker, unreachable by a real mouse click (`1156099`, UAT item G-02-6 in `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2`).
- A dialog that failed to show blocked the queued ones behind it.

## Why it happens

WPF objects belong to the thread that created them. A modal window owns input for its own tree, so a dialog hosted by another window cannot be answered. A synchronous question from a worker thread is only safe if the worker, not the UI thread, waits.

## What works

- View models talk to one interface (`IDialogService`) and never to `MessageBox`, a picker or a window; one WPF-aware implementation marshals every call to the UI thread itself, so no dispatcher leaks into a view model and tests substitute a recording double (`src/SavegameBunker/Services/DialogService.cs#L12-L60@v1.0.2`).
- Make the blocking calls from `Task.Run`, never on the UI thread; the implementation asserts that contract instead of carrying a dead branch (`987b131`, `src/SavegameBunker/Services/DialogService.cs#L118-L158@v1.0.2`).
- Give each modal window its own dialog host and hand its view model that host's service, so a question is asked where the user can answer it (`1156099`).
- Queue failures and show them one after another, discarding the fault of a dialog that failed to show.
- Route row writes made by background loops through the same UI-thread hop (`d742409`, `tests/SavegameBunker.Tests/BulkBackupCoordinatorTests.cs#L219-L242@v1.0.2` counts the hops).

## Rebuild checklist

- [ ] No view model references a window, a picker or a message box; an architecture test or a ban list enforces it.
- [ ] Every call of the dialog service is safe from any thread, and a blocking question is never waited on from the UI thread.
- [ ] Each modal window has its own dialog host, and a test or UAT step answers the question with a real click while the modal window is open (BHV-UI-049).

## v2 coverage

The v2 app (Phase 7) holds each line of the checklist above as follows. Dated 2026-12-18 unless a line says otherwise.

- Line 1, no view model references a window, a picker or a message box: `ViewModelBoundaryTests.No_view_model_type_references_a_window_type_other_than_ICommand` scans the view models, and the ban lists of `build/BannedSymbols.*.txt` (checked by `UiBanListGuardTests.Every_entry_of_the_Ui_list_resolves`) keep `MessageBox` out of everything but the start error box. The view models of the Phase 8 dialogs are in the same namespace, so the scan covers them (2026-12-23).
- Line 2, every call of the dialog service is safe from any thread and no blocking question waits on the UI thread: `DialogHostTests.A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button` and `DialogHostTests.Two_requests_at_once_are_shown_one_after_the_other_in_order_and_a_failing_show_does_not_block_the_next`. The v2 dialogs are asynchronous and awaited, so nothing blocks a thread for the answer. The Phase 8 dialogs (Add a game, Remove from list, the delete question and its refusals, Find games, About) are shown through the same host (2026-12-23).
- Line 3, a modal window with its own dialog host and a real click while it is open: dismissed (2026-12-23). v2 has no modal child window: the restore picker is the Backups card of the main window, and its delete question goes through the window's one host. The real click is `RestoreWindowTests.A_click_on_delete_and_on_Delete_backup_removes_that_file_from_the_disk`.

## Distilled from

- [UI behaviour of the dialogs and message surfaces](../behaviors/ui-dialogs.md) (BHV-UI-049, BHV-UI-053 to BHV-UI-055), [no silent failure](../invariants/no-silent-failure.md)
- Commits `1156099`, `987b131`, `d742409`
