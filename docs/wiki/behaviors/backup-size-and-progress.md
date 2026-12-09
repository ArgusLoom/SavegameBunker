---
type: behavior
description: "What a backup reports while it runs and what it can tell before it runs: the pre-restore archive name, save-data size, byte progress, entry times and free space"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L70-L245@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L932-L990@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L757-L772@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L884-L1173@v1.0.2
  - SPEC.md#3-backup
---

# Backup size and progress

Entries for the numbers around a backup: the size of what would be archived, the byte progress a running backup
reports, the last-write time each archive entry keeps, the free space of the backup volume and the name of a
safety archive. The tests hold the behaviour; this page maps each ID to its test and does not restate the
Given/When/Then. What a backup writes is on [Backup archive](backup-archive.md), how archives are listed on
[Backup listing](backup-listing.md), and the layouts in which the backup folder overlaps a save folder (OD1) on
[Backup overlap](backup-overlap.md).

The driver reaches these numbers through `IBackupDriver.ComputeSaveDataSizeAsync` (the save-data size, zero when the
save folder cannot be resolved or does not exist), the optional progress argument of `BackupAsync` and
`IBackupDriver.TryGetAvailableFreeSpace` (the free bytes, or no value when they cannot be known). Progress is
cumulative bytes archived; a test records it on the calling thread because the framework's `Progress<T>` posts to the
thread pool in a test host with no synchronization context.

Not covered here: v1's rename-collision limit (`MaxRenameRetries = 100`) is a mechanism, not a promise; its two tests
are listed in `unmapped-v1-tests.md` as implementation detail.

### BHV-BACKUP-101 — A safety archive written by v1 is listed with its kind
- **Test:** `BackupLayoutContract.A_pre_restore_archive_written_by_v1_is_listed_with_its_kind` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_a_suffix_writes_a_suffixed_archive_that_ListBackups_still_returns@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): an archive carrying a suffix stays visible in the list instead of vanishing, and its kind is what the restore list shows. The test reads the archive v1 wrote itself (`Fixtures/archives/v1/pre-restore.zip`) because the driver has no suffix parameter.

### BHV-BACKUP-102 — A backup never writes a pre-restore archive
- **Test:** `BackupLayoutContract.A_backup_never_writes_a_pre_restore_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_a_suffix_writes_a_suffixed_archive_that_ListBackups_still_returns@v1.0.2`
- **Replaced v1 behaviour:** v1 wrote the safety backup of a restore through the backup service's suffix overload and asserted the archive name ended in `-pre-restore.zip` (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L757-L772@v1.0.2`); v2 asks before it replaces anything and writes no such archive (OD15)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the order of restore changes with OD15, and no backup, whatever called it, leaves a safety-kind archive behind.

### BHV-BACKUP-103 — A plain backup writes an unsuffixed archive
- **Test:** `BackupLayoutContract.Backup_two_argument_overload_still_writes_an_unsuffixed_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_two_argument_overload_still_writes_an_unsuffixed_archive@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the target path is `<id>\<yyyy-MM-dd_HHmmss>.zip` with nothing appended for an ordinary backup.

### BHV-BACKUP-104 — Asking whether the backup folder is reachable creates nothing
- **Test:** `BackupLayoutContract.IsBackupRootReachable_reflects_existence_without_creating_anything` (acceptance suite)
- **Ported from:** `BackupServiceTests.IsBackupRootReachable_reflects_existence_without_creating_anything@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): drawing a status row must not create a folder for every catalogued game, and a malformed path answers "not reachable" instead of throwing.

### BHV-BACKUP-105 — A backup the service wrote is listed by it
- **Test:** `BackupLayoutContract.A_backup_written_by_this_service_is_listed_by_it` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_backup_written_by_this_service_is_listed_by_it@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the name is the record of when the backup was taken, so the list reads the same moment the writer stamped.

### BHV-BACKUP-106 — The save-data size is the sum of the archived files
- **Test:** `BackupLayoutContract.ComputeSaveDataSize_sums_the_lengths_of_every_archived_file` (acceptance suite)
- **Ported from:** `BackupServiceTests.ComputeSaveDataSize_sums_the_lengths_of_every_archived_file@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the figure behind the progress bar and the space advisory counts exactly what the archive walk takes.

### BHV-BACKUP-107 — An unresolvable template has size zero
- **Test:** `BackupLayoutContract.ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_template_does_not_resolve` (acceptance suite)
- **Ported from:** `BackupServiceTests.ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_template_does_not_resolve@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): both consumers only display the number, so a failure is an absent figure and never an error.

### BHV-BACKUP-108 — A missing save folder has size zero
- **Test:** `BackupLayoutContract.ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_save_directory_does_not_exist` (acceptance suite)
- **Ported from:** `BackupServiceTests.ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_save_directory_does_not_exist@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the same never-throw rule as for an unresolvable template.

### BHV-BACKUP-109 — The size skips links exactly as the archive does
- **Test:** `BackupLayoutContract.ComputeSaveDataSize_skips_a_symlinked_file_and_a_junction_exactly_as_the_archive_does` (acceptance suite; junction and symlink probes)
- **Ported from:** `BackupServiceTests.ComputeSaveDataSize_skips_a_symlinked_file_and_a_junction_exactly_as_the_archive_does@v1.0.2`
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): a link the archive walk steps over is not counted, so the progress bar never reaches a total the archive does not hold.

### BHV-BACKUP-110 — Progress is cumulative and ends at the save-data size
- **Test:** `BackupLayoutContract.Backup_with_a_progress_sink_reports_cumulative_bytes_matching_ComputeSaveDataSize` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_a_progress_sink_reports_cumulative_bytes_matching_ComputeSaveDataSize@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the reports never go backwards and the last one equals the computed size, so a bar shown against that size completes.

### BHV-BACKUP-111 — A single large file reports progress several times
- **Test:** `BackupLayoutContract.Backup_with_a_progress_sink_reports_multiple_times_during_a_single_large_file` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_a_progress_sink_reports_multiple_times_during_a_single_large_file@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a save dominated by one large file would show a frozen bar if progress came once per file.

### BHV-BACKUP-112 — Each entry keeps its file's last-write time
- **Test:** `BackupLayoutContract.Backup_preserves_each_entrys_source_last_write_time` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_preserves_each_entrys_source_last_write_time@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the entry time is the one archive property a user can see after a restore. It is compared with the ZIP format's two-second resolution; the source times are fixed with `lastWriteUtc` instead of sleeping between writes.

### BHV-BACKUP-113 — A backup without a progress sink is still verified
- **Test:** `BackupLayoutContract.Backup_with_no_progress_sink_still_writes_a_verified_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_no_progress_sink_still_writes_a_verified_archive@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): reporting is display only and its absence changes nothing about what is written.

### BHV-BACKUP-114 — A refused backup reports no progress
- **Test:** `BackupLayoutContract.Backup_reports_no_progress_when_the_save_directory_check_fails` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_no_progress_when_the_save_directory_check_fails@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): no bar starts for a backup that was refused before it began.

### BHV-BACKUP-115 — Free space is reported for a local path
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_reports_a_positive_figure_for_a_fully_qualified_local_path` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_reports_a_positive_figure_for_a_fully_qualified_local_path@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): the figure is advice about the chosen volume and never a rule that refuses a backup.

### BHV-BACKUP-116 — Asking for free space creates nothing
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_creates_nothing_on_disk` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_creates_nothing_on_disk@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): merely showing a number must not touch the disk, so a folder that does not exist yet stays absent.

### BHV-BACKUP-117 — An unmounted drive has no free-space figure
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_an_unmounted_drive_letter` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_returns_false_without_throwing_for_an_unmounted_drive_letter@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "unknown" renders as an absent figure, never as an error or a dialog.

### BHV-BACKUP-118 — A UNC path has no free-space figure
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_a_unc_path` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_returns_false_without_throwing_for_a_unc_path@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): a network share is a valid destination, so the query gives up quietly and no connection is attempted.

### BHV-BACKUP-119 — An empty string has no free-space figure
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_an_empty_string` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_returns_false_without_throwing_for_an_empty_string@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): an unset backup folder is an absent figure, not an exception.

### BHV-BACKUP-120 — A path with no drive has no free-space figure
- **Test:** `BackupLayoutContract.TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_a_string_with_no_drive_letter` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryGetAvailableFreeSpace_returns_false_without_throwing_for_a_string_with_no_drive_letter@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a string that is not shaped like a drive path is the case the drive-query constructor's own argument check guards against.
