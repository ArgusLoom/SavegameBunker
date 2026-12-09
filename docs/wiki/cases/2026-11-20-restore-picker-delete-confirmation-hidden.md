---
type: case
description: "The restore picker's delete confirmation rendered behind the modal picker where no mouse click could reach it, and a UI Automation check first reported it as working"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - 1156099
  - .planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2
  - .planning/phases/02-audit-follow-ups/02-10-SUMMARY.md@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs@v1.0.2
  - CHANGELOG.md#L75-L77@v1.0.2
---

# The restore picker's delete confirmation was hidden behind the picker

- **Status:** fixed in v1
- **Severity:** major (UAT item 6 was recorded as `severity: major`)
- **Found:** 2026-11-19, in phase 02 manual verification of the restore picker's delete button
- **Fixed in:** `1156099` (2026-11-20)
- **Area:** dialogs, restore picker

## Symptom

In the restore list, pressing a row's delete button should ask "Delete this archive permanently?" with Delete and
Cancel. The question was drawn, but underneath the restore list window, so a real mouse click landed on the list and
neither answer could be given. The list stayed open and the archive stayed on disk.

## Root cause

The app had exactly one dialog service, bound to the main window's dialog host. The restore picker is a separate modal
window, and its view model was handed that same service, so its question was drawn in the main window's host, on a
window the modal picker sits above. UAT gap G-02-6 records the chain from `DialogService.ShowRestorePickerDialog` to
`RestorePickerViewModel.DeleteArchiveAsync` (`.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2`, Gaps).

## How it was found

The first manual check passed. It drove the confirmation's Cancel and Delete buttons with UI Automation's
`InvokePattern`, which runs a control's command inside the process and does not need the control to be visible or
reachable. A follow-up with a simulated real mouse click (`SetCursorPos` plus `mouse_event`), `WindowFromPoint` and
screenshots showed the click resolved to the picker's window and that the archive count did not change
(`.planning/phases/02-audit-follow-ups/02-10-SUMMARY.md@v1.0.2`, plan 02-10 finding). The check had been run with the
wrong instrument; the defect was the view, not the command.

## Reproduction

1. Open Restore on a game with two or more backups, so the picker lists them.
2. Press a row's delete button.
3. Try to click Cancel or Delete with the mouse. v1 before the fix: nothing answers, because the question is behind
   the picker.

## Fix

`RestorePickerWindow` got its own dialog host. `DialogService.ShowRestorePickerDialog` builds a service bound to that
host and gives it to the picker's view model instead of the main window's service. The picker's constructor became
parameterless and the dialog service assigns its data context (`1156099`). The same pattern was applied to About in
later review passes (`f5bcaf8`, `5c10aac`), and the picker refuses to close while its own question is pending.

## Regression guard

BHV-UI-049 in [UI behaviour of the dialogs](../behaviors/ui-dialogs.md), which requires the question to appear inside
the picker and be answerable with a real click, and UIA-035 in the
[UI acceptance script](../behaviors/ui-acceptance-script.md). No v1 unit test can hold it: a view-model test calls the
same command that `InvokePattern` did, which is exactly the check that passed while the defect was present.

## How to spot this class of problem

A dialog host belongs to one window. Any modal window that asks a question needs its own host, and the question has to
be answered with a real pointer in the check, not with an automation call that reaches the command directly.

## Related

- [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md)
- [UI behaviour of the dialogs](../behaviors/ui-dialogs.md)
