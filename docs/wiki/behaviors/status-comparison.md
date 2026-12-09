---
type: behavior
description: "How a save folder's state is compared with the newest backup to give the status verdict, including partial archives and the hint after a restore"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupComparer.cs@v1.0.2
  - tests/SavegameBunker.Tests/BackupComparerTests.cs@v1.0.2
  - SPEC.md#2-save-status-and-backup-comparison
---

# Status comparison

Entries for the pure rule that turns "what the save folder holds" and "which archives exist" into the verdict the status
column shows: up to date, saves changed since the backup, never backed up, last backup partial, no save data, or backup
folder unavailable. The tests hold the behaviour; this page maps each ID to its test and does not restate the
Given/When/Then. How the save folder itself is scanned has its own page, [Save status scan](save-status-scan.md), and
which verdicts make a bulk run back a game up is on [Bulk runs](bulk-runs.md).

The rule is exposed as a pure driver member, `IStatusDriver.Compare(SaveSnapshot, backupRootReachable, archives,
restoredArchiveTakenAt)`, so these tests build in-memory values and touch no filesystem, and v2 has to satisfy the same
truth table. It returns a `ComparisonResult` (the verdict, when the newest archive was taken, and how much play is
unbacked) because the ported assertions read all three. The order of the checks matters: an unreachable backup folder
wins over everything, then the save side (no saves, a path error, or found saves with no write time all fold into "no save
data"), then "never backed up", then the restored-archive hint, then the timestamp comparison. A path error is not a sixth
verdict: the Game cell already names it, and a second sentence in the same row could contradict it.

The archives are supplied newest first, as the listing returns them, and the rule reads position zero without sorting
again. v1 judges "partial" from the archive's file name, so a test archive's file name and its name kind agree. The
"still checking" state of a row that has not reported yet is not a verdict and has no driver kind; v1's rule returns it only
for a scan that has not finished. Both times in the comparison are local wall-clock values with no offset; an archive from
another machine or written under a wrong clock can invert the verdict, which is an accepted limit of the heuristic.

### BHV-STATUS-001 — An unreachable backup folder hides every other verdict
- **Test:** `StatusContract.Unreachable_backup_folder_returns_BackupFolderNotAvailable_even_with_found_saves_and_backups` (acceptance suite)
- **Ported from:** `BackupComparerTests.Unreachable_backup_folder_returns_BackupFolderNotAvailable_even_with_found_saves_and_backups@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the backup state is unknown, not "missing", whatever the save side looks like.

### BHV-STATUS-002 — A backup newer than the last change is up to date and carries its time
- **Test:** `StatusContract.Found_saves_with_a_strictly_later_backup_returns_UpToDate_and_carries_its_TakenAt` (acceptance suite)
- **Ported from:** `BackupComparerTests.Found_saves_with_a_strictly_later_backup_returns_UpToDate_and_carries_its_TakenAt@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a backup taken at or after the last change already holds the current state.

### BHV-STATUS-003 — A newer partial archive does not make the game up to date
- **Test:** `StatusContract.A_newer_partial_archive_does_not_make_the_game_up_to_date` (acceptance suite)
- **Ported from:** `BackupComparerTests.A_newer_partial_archive_does_not_make_the_game_up_to_date@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): a backup that missed files never counts as the copy that protects the saves, and its own verdict still tells the user to back up.

### BHV-STATUS-004 — After restoring a partial archive the elapsed time is never negative
- **Test:** `StatusContract.After_restoring_a_partial_archive_the_elapsed_time_is_never_negative` (acceptance suite)
- **Ported from:** `BackupComparerTests.After_restoring_a_partial_archive_the_elapsed_time_is_never_negative@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): the "play not backed up" span must be a real amount of time, never a negative one. The test also pins that a span exists exactly for a "changed since backup" verdict: such a verdict without a span, or any other verdict with one, fails it.

### BHV-STATUS-005 — A backup taken exactly at the last change is up to date
- **Test:** `StatusContract.Found_saves_with_a_backup_taken_at_exactly_LastModified_returns_UpToDate` (acceptance suite)
- **Ported from:** `BackupComparerTests.Found_saves_with_a_backup_taken_at_exactly_LastModified_returns_UpToDate@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): "at or after" includes the boundary.

### BHV-STATUS-006 — A backup one tick earlier than the last change reports the saves as changed, with the span
- **Test:** `StatusContract.Found_saves_with_a_backup_one_tick_earlier_returns_SavesChangedSinceBackup_with_elapsed` (acceptance suite)
- **Ported from:** `BackupComparerTests.Found_saves_with_a_backup_one_tick_earlier_returns_SavesChangedSinceBackup_with_elapsed@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the span between the backup and the last change is what the user reads as "play not backed up yet".

### BHV-STATUS-007 — Found saves with no archive are never backed up, with no time
- **Test:** `StatusContract.Found_saves_with_an_empty_backup_list_returns_NeverBackedUp_with_no_newest_timestamp` (acceptance suite)
- **Ported from:** `BackupComparerTests.Found_saves_with_an_empty_backup_list_returns_NeverBackedUp_with_no_newest_timestamp@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): without a backup a restore is not possible, and the row says so.

### BHV-STATUS-008 — No saves and no archive is no save data, with no time
- **Test:** `StatusContract.NoSaves_with_an_empty_backup_list_returns_NoSaveData_with_no_newest_timestamp` (acceptance suite)
- **Ported from:** `BackupComparerTests.NoSaves_with_an_empty_backup_list_returns_NoSaveData_with_no_newest_timestamp@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a game that has no saves yet is a normal state, not a warning.

### BHV-STATUS-009 — No saves with an archive still shows when the newest archive was taken
- **Test:** `StatusContract.NoSaves_with_a_backup_available_returns_NoSaveData_but_still_carries_the_newest_TakenAt` (acceptance suite)
- **Ported from:** `BackupComparerTests.NoSaves_with_a_backup_available_returns_NoSaveData_but_still_carries_the_newest_TakenAt@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a player with an empty save folder most needs to see that an archive exists, so a restore stays actionable.

### BHV-STATUS-010 — A path error folds into no save data
- **Test:** `StatusContract.PathError_folds_into_NoSaveData_with_no_backups` (acceptance suite)
- **Ported from:** `BackupComparerTests.PathError_folds_into_NoSaveData_with_no_backups@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the comparison column does not grow a sixth kind; the Game cell already names the path error.

### BHV-STATUS-011 — A path error with archives still carries the newest archive's time
- **Test:** `StatusContract.PathError_folds_into_NoSaveData_and_still_carries_the_newest_TakenAt_when_backups_exist` (acceptance suite)
- **Ported from:** `BackupComparerTests.PathError_folds_into_NoSaveData_and_still_carries_the_newest_TakenAt_when_backups_exist@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): fixing the template and restoring remain possible, so the archive's time is not hidden.

### BHV-STATUS-012 — Found saves with no write time fold into no save data instead of throwing
- **Test:** `StatusContract.Found_with_a_null_LastModified_folds_into_NoSaveData_rather_than_throwing` (acceptance suite)
- **Ported from:** `BackupComparerTests.Found_with_a_null_LastModified_folds_into_NoSaveData_rather_than_throwing@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a row the rule cannot judge gets a verdict, never an exception in the sweep.

### BHV-STATUS-013 — With two archives at the same time the newest is read from position zero
- **Test:** `StatusContract.Two_archives_sharing_a_TakenAt_reads_position_zero_and_never_the_last_element` (acceptance suite)
- **Ported from:** `BackupComparerTests.Two_archives_sharing_a_TakenAt_reads_position_zero_and_never_the_last_element@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the listing is newest first and the rule has no second ordering of its own.

### BHV-STATUS-014 — The newest archive is the first of the list, never the last
- **Test:** `StatusContract.Given_a_list_supplied_newest_first_the_result_never_reads_the_last_element` (acceptance suite)
- **Ported from:** `BackupComparerTests.Given_a_list_supplied_newest_first_the_result_never_reads_the_last_element@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): "newest backup" is the first archive the listing returns.

### BHV-STATUS-015 — After restoring an older archive the saves count as changed against the newer safety backup
- **Test:** `StatusContract.Restoring_an_older_archive_reports_SavesChangedSinceBackup_against_the_newer_safety_backup_despite_the_mtime_comparison_alone_reading_UpToDate` (acceptance suite)
- **Ported from:** `BackupComparerTests.Restoring_an_older_archive_reports_SavesChangedSinceBackup_against_the_newer_safety_backup_despite_the_mtime_comparison_alone_reading_UpToDate@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the safety backup holds the previous content, not what is on disk now, so reading it as "up to date" would hide a real difference.

### BHV-STATUS-016 — Restoring the newest archive itself is still up to date
- **Test:** `StatusContract.Restoring_the_newest_archive_itself_still_returns_UpToDate` (acceptance suite)
- **Ported from:** `BackupComparerTests.Restoring_the_newest_archive_itself_still_returns_UpToDate@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): when the disk content matches the newest backup, the restored-archive hint changes nothing.

### BHV-STATUS-017 — Without a restored-archive hint the plain time comparison decides
- **Test:** `StatusContract.A_null_restoredArchiveTakenAt_leaves_the_plain_mtime_comparison_unaffected` (acceptance suite)
- **Ported from:** `BackupComparerTests.A_null_restoredArchiveTakenAt_leaves_the_plain_mtime_comparison_unaffected@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the hint exists only for the moment right after a restore.

### BHV-STATUS-018 — Equal inputs give equal results
- **Test:** `StatusContract.Compare_called_twice_with_equal_inputs_returns_two_equal_results` (acceptance suite)
- **Ported from:** `BackupComparerTests.Compare_called_twice_with_equal_inputs_returns_two_equal_BackupComparison_values@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the sweep runs many rows at once, so the rule must hold no state.
