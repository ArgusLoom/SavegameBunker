---
type: behavior
description: "How a game's archives are listed: order, parsing of the name, size, and the difference between none yet and cannot look"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L396-L470@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L517-L524@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L623-L756@v1.0.2
  - SPEC.md#3-backup
---

# Backup listing

Entries for the read-only query that restore and the status row consume: which archives of a game exist, newest first,
and when "none" means "none yet" and when it means "cannot look". The tests hold the behaviour; this page maps each ID
to its test and does not restate the Given/When/Then. Writing archives has its own page, [Backup archive](backup-archive.md).

The driver reports a listing as `ArchiveListing(Readable, Archives)`. v1 has two queries, `ListBackups` (an empty list for
any problem) and `TryListBackups` (adds whether the folder could be read); both are observed through the one driver member,
because `Readable` is the second query's result and `Archives` is the first's.

### BHV-BACKUP-024 — Archives are listed newest first
- **Test:** `BackupContract.ListBackups_returns_archives_newest_first` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_archives_newest_first@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the restore list shows the latest backup on top.

### BHV-BACKUP-025 — Staging files are not listed
- **Test:** `BackupContract.ListBackups_ignores_temp_files` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_ignores_temp_files@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a half-written staging file is never offered as a backup.

### BHV-BACKUP-026 — The timestamp is read from the file name
- **Test:** `BackupContract.ListBackups_parses_the_timestamp_out_of_the_file_name` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_parses_the_timestamp_out_of_the_file_name@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the target path `<id>\<yyyy-MM-dd_HHmmss>.zip` is also the record of when the backup was taken.

### BHV-BACKUP-027 — An unparseable name falls back to the write time
- **Test:** `BackupContract.ListBackups_falls_back_to_the_write_time_for_a_name_it_cannot_parse` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_falls_back_to_the_write_time_for_a_name_it_cannot_parse@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a hand-renamed archive stays listed instead of vanishing.

### BHV-BACKUP-028 — The listed size is the size on disk
- **Test:** `BackupContract.ListBackups_reports_the_archive_size_on_disk` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_reports_the_archive_size_on_disk@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the list shows what the archive occupies, not the size of its contents.

### BHV-BACKUP-029 — An unreachable backup root lists as empty
- **Test:** `BackupContract.ListBackups_returns_empty_for_an_unreachable_backup_root` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_for_an_unreachable_backup_root@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): listing is read-only and never throws, and it does not create the missing folder.

### BHV-BACKUP-030 — A game never backed up lists as empty
- **Test:** `BackupContract.ListBackups_returns_empty_for_a_game_that_has_never_been_backed_up` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_for_a_game_that_has_never_been_backed_up@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): looking at a game creates no folder for it.

### BHV-BACKUP-031 — An unreadable archive folder lists as empty without throwing
- **Test:** `BackupContract.ListBackups_returns_empty_rather_than_throwing_for_a_folder_it_cannot_read` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_rather_than_throwing_for_a_folder_it_cannot_read@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a read-only query reports an empty list instead of an exception.

### BHV-BACKUP-032 — A game never backed up is readable
- **Test:** `BackupContract.TryListBackups_returns_true_for_a_game_that_has_never_been_backed_up` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryListBackups_returns_true_for_a_game_that_has_never_been_backed_up@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "none yet" is a readable, empty answer.

### BHV-BACKUP-033 — An unreadable archive folder is reported as not readable
- **Test:** `BackupContract.TryListBackups_returns_false_for_a_folder_it_cannot_read` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryListBackups_returns_false_for_a_folder_it_cannot_read@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "none yet" and "cannot look" differ, so the user is not sent to make a first backup into a folder the app cannot read.
