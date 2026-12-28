## Deferred Items

- Language switch of the guide depends on the folder the download was unpacked to
  status: open
  **What:** `docs/userguide/overrides/partials/alternate.html` replaces the first `/en/` or `/de/` segment of
  the page path. If a folder above `help/` is named `en` or `de`, the switch changes that folder instead and
  the page is not found. Seen by reading the script during 09-10, not tried. The file predates this plan.

- A second test of `BackupFolderChooserTests` failed once in a whole-solution run
  status: resolved
  **What:** `Cancelling_the_first_backup_dialog_changes_no_file_starts_no_backup_and_says_so` failed during
  09-11 at `Assert.True(Shell.BackUpCommand.CanExecute(null))` in `Rig.BackUpFirstRowAsync`, while the other
  suites ran beside it. It passed in two earlier full runs, in a run of its class and in the rerun of the
  whole solution. The rig selects the row and looks once at the command instead of waiting for it; that this
  is the cause is read from the code, not proven. STATE.md names another test of the class with one failure.
  **Resolved:** the rig now waits until the command is enabled. The class passed 15 of 15 runs, three at a
  time. The cause of the other failure in STATE.md stays unknown.

- The skip gate script still speaks of v1
  status: open
  **What:** the comments of `scripts/check-test-skips.ps1` say that CI passes `-MinV1Results 1` and name the
  deleted class `DecisionSkipReason`. 09-11 was not allowed to change the script. Its behaviour is unaffected.
