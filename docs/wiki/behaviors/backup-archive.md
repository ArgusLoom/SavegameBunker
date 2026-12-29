---
type: behavior
description: "What a backup writes, verifies and warns about: archive contents, skipped paths, empty and unreadable folders, links, collisions"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L78-L245@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L261-L300@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L586-L606@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L78-L756@v1.0.2
  - SPEC.md#3-backup
---

# Backup archive

Entries for what a backup does to the backup folder and what it tells the user: the archive and its
contents, verification, the warning for paths that were left out, empty and unreadable save folders,
links, name collisions, and the reuse of an unchanged archive. The tests hold the behaviour; this page
maps each ID to its test and does not restate the Given/When/Then. How archives are listed has its own
page, [Backup listing](backup-listing.md).

A backup ends in one of a few outcomes (`BackupOutcome`): created, partial (some paths skipped), failed with a
code, or, in v2, reused. v1 reported a failure as prose only, so its driver mapped it to the code with the rule
table `BackupRules` in `V1Driver.Backup.cs`; the message wording itself is not part of the contract. Archive
contents are compared as sets of entry names at the archive root and a `.savegamebunker/` folder is ignored (OD12),
so no test depends on entry order, compression, archive size, entry times or the number of a collision suffix.

Not covered here: the four `DescribeVerificationFailure_*` tests pin v1's internal verification message builder
and are listed in `unmapped-v1-tests.md` as implementation detail; BHV-BACKUP-007 holds the outcome. The tests
at line 757 and later (the safety-backup suffix, overlapping backup and save folders, progress, free space) belong
to the second half of the slice. No acceptance test depends on a writer holding a file open while a backup reads it
(UD-3), because v1 opens sources with `FileShare.Read` and no decision covers the change.

### BHV-BACKUP-001 — A backup is written to the configured folder
- **Test:** `BackupContract.Backup_writes_to_the_configured_folder_on_an_ordinary_fixed_volume` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_writes_to_the_configured_folder_on_an_ordinary_fixed_volume@v1.0.2`
- **Replaced v1 behaviour:** v1 asserted the archive held exactly the listed entries (`Assert.Single(zip.Entries)` or an entry count); the contract asserts that the game files are present at the archive root and ignores a `.savegamebunker/` folder, so an engine that adds a manifest holds the same assertion and the test stays decision-free (OD12)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup) and [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): the configured folder receives one archive per backup, whatever volume it is on.

### BHV-BACKUP-002 — The archive timestamp is Gregorian in any culture
- **Test:** `BackupContract.Backup_names_the_archive_with_a_gregorian_timestamp_in_any_culture` (acceptance suite; three cultures)
- **Ported from:** `BackupServiceTests.Backup_names_the_archive_with_a_gregorian_timestamp_in_any_culture@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the listing reads the name back, so a non-Gregorian year (th-TH, fa-IR, ar-SA) would date a backup centuries ahead and the game would read "up to date" forever.

### BHV-BACKUP-003 — The destination folder is created when it does not exist
- **Test:** `BackupContract.Backup_creates_the_destination_folder_when_it_does_not_exist_yet` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_creates_the_destination_folder_when_it_does_not_exist_yet@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the folder is created if missing, so a first backup needs no manual setup.

### BHV-BACKUP-004 — A destination on the save data's own volume is accepted
- **Test:** `BackupContract.Backup_accepts_a_destination_on_the_save_data_own_volume` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_accepts_a_destination_on_the_save_data_own_volume@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): the backup folder is honoured wherever it points, including beside the saves.

### BHV-BACKUP-005 — A missing save folder is reported and nothing is written
- **Test:** `BackupContract.Backup_reports_a_missing_save_folder_rather_than_writing_an_empty_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_a_missing_save_folder_rather_than_writing_an_empty_archive@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a missing save folder aborts the backup and writes nothing, so no empty archive can become the newest backup.

### BHV-BACKUP-006 — An unresolvable template is reported without throwing
- **Test:** `BackupContract.Backup_reports_an_unresolvable_template_without_throwing` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_an_unresolvable_template_without_throwing@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a template that cannot be resolved ends as a failure that names the game, never an exception.

### BHV-BACKUP-007 — A verified archive with nested files leaves no staging file
- **Test:** `BackupContract.Backup_writes_a_verified_archive_with_nested_files_and_leaves_no_tmp_behind` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_writes_a_verified_archive_with_nested_files_and_leaves_no_tmp_behind@v1.0.2`
- **Replaced v1 behaviour:** v1 asserted the archive held exactly the listed entries (`Assert.Single(zip.Entries)` or an entry count); the contract asserts that the game files are present at the archive root and ignores a `.savegamebunker/` folder, so an engine that adds a manifest holds the same assertion and the test stays decision-free (OD12)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the archive is written under a temporary name and reopened and checked before success is reported, so a finished backup holds every file and no `.zip.tmp` remains.

### BHV-BACKUP-008 — A locked file is skipped and named, the archive is partial
- **Test:** `BackupContract.Backup_of_a_locked_source_file_succeeds_without_it_and_names_the_skipped_path` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_of_a_locked_source_file_succeeds_without_it_and_names_the_skipped_path@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): a file the backup cannot read is left out with a warning naming it, and the archive is marked partial.

### BHV-BACKUP-009 — A backup that skipped a path carries a warning
- **Test:** `BackupContract.A_backup_that_skipped_a_path_is_flagged_as_carrying_a_warning` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_backup_that_skipped_a_path_is_flagged_as_carrying_a_warning@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): a caller that shows only a summary still learns that the archive is incomplete.

### BHV-BACKUP-010 — A clean backup carries no warning
- **Test:** `BackupContract.A_clean_backup_is_not_flagged_as_carrying_a_warning` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_clean_backup_is_not_flagged_as_carrying_a_warning@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): a warning means something was left out, so a complete backup must not raise one.

### BHV-BACKUP-011 — When every file is locked nothing is written
- **Test:** `BackupContract.Backup_with_every_file_locked_fails_and_writes_no_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_with_every_file_locked_fails_and_writes_no_archive@v1.0.2`
- **Why it matters:** [A partial archive is named](../invariants/partial-archive-is-named.md): an empty archive would become the newest backup and could be restored over the real saves.

### BHV-BACKUP-012 — Non-ASCII file names are archived and verified
- **Test:** `BackupContract.Backup_of_a_save_file_with_non_ascii_characters_in_its_name_succeeds_and_verifies` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_of_a_save_file_with_non_ascii_characters_in_its_name_succeeds_and_verifies@v1.0.2`
- **Replaced v1 behaviour:** v1 asserted the archive held exactly the listed entries (`Assert.Single(zip.Entries)` or an entry count); the contract asserts that the game files are present at the archive root and ignores a `.savegamebunker/` folder, so an engine that adds a manifest holds the same assertion and the test stays decision-free (OD12)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): verification compares names, so a name that does not survive the round trip would fail a good backup.

### BHV-BACKUP-013 — Two consecutive backups never lose the first archive
- **Test:** `BackupContract.Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive@v1.0.2`
- **Replaced v1 behaviour:** v1 always wrote a new archive for a second backup; v2 reuses the newest archive when the saves are unchanged (OD8). The test requests "Back up anyway" (`AllowReuse: false`), so it holds under both and stays decision-free (OD8)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): an earlier archive is never replaced by a later backup. When the second backup is refused instead of written, the test requires a failure outcome and no second archive; a reused, empty or declined result does not satisfy it.

### BHV-BACKUP-014 — An empty save folder is reported and nothing is written
- **Test:** `BackupContract.Backup_reports_an_empty_save_folder_and_writes_nothing` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_an_empty_save_folder_and_writes_nothing@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): an empty save folder aborts the backup, names the folder and creates nothing in the backup folder.

### BHV-BACKUP-015 — A tree of empty subfolders counts as empty
- **Test:** `BackupContract.A_tree_of_empty_subfolders_counts_as_empty` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_tree_of_empty_subfolders_counts_as_empty@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): only files count as save data, so folders with nothing in them are refused like an empty folder.

### BHV-BACKUP-016 — An unlistable save folder is not reported as empty
- **Test:** `BackupContract.Backup_reports_a_save_folder_it_cannot_list_separately_from_an_empty_one` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_a_save_folder_it_cannot_list_separately_from_an_empty_one@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "cannot look" and "nothing there" lead the user to different fixes, so they are different failures.

### BHV-BACKUP-017 — An unavailable backup folder is reported and nothing is written
- **Test:** `BackupContract.Backup_reports_an_unavailable_backup_folder_and_writes_nothing` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_reports_an_unavailable_backup_folder_and_writes_nothing@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): when the backup folder is unusable the message names the path the user configured and nothing is written.

### BHV-BACKUP-018 — A stale staging file is removed by the next backup
- **Test:** `BackupContract.A_stale_temp_file_from_a_killed_run_is_removed_by_the_next_backup` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_stale_temp_file_from_a_killed_run_is_removed_by_the_next_backup@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a killed run leaves a staging file behind, and the next backup tidies it without telling the user.

### BHV-BACKUP-019 — A junction in the save folder is not followed
- **Test:** `BackupContract.A_save_folder_containing_a_directory_junction_still_backs_up_successfully` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_save_folder_containing_a_directory_junction_still_backs_up_successfully@v1.0.2`
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): a junction would otherwise archive whatever it points at (Documents, SSH keys).

### BHV-BACKUP-020 — A save folder holding only a symlinked file is refused as empty
- **Test:** `BackupContract.A_save_folder_containing_only_a_symlinked_file_is_refused_as_empty_not_backed_up_empty` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_save_folder_containing_only_a_symlinked_file_is_refused_as_empty_not_backed_up_empty@v1.0.2`
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): the empty-check and the archive walk must agree, or the backup would succeed with an empty archive.

### BHV-BACKUP-021 — Repeated aborts leave the backup root untouched
- **Test:** `BackupContract.Repeated_aborts_against_an_empty_save_folder_leave_the_backup_root_untouched` (acceptance suite)
- **Ported from:** `BackupServiceTests.Repeated_aborts_against_an_empty_save_folder_leave_the_backup_root_untouched@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a backup refused for its save folder creates nothing, however often the user retries.

### BHV-BACKUP-022 — A name collision on the final rename stores the archive under another name
- **Test:** `BackupContract.Backup_survives_a_final_rename_collision_by_suffixing_the_archive` (acceptance suite)
- **Ported from:** `BackupServiceTests.Backup_survives_a_final_rename_collision_by_suffixing_the_archive@v1.0.2`
- **Replaced v1 behaviour:** v1 asserted the new archive ends in `-1.zip`; the contract does not pin the collision number (it counts the archives and checks that the existing files are intact), and it requests "Back up anyway" so the second backup is not skipped for unchanged saves (OD8)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a verified archive is never overwritten and never thrown away because its name was taken. The test also requires the new archive to take a name other than the plain timestamp name, so a backup that never met the filled names cannot pass. The filled names cover the next 60 seconds, one per second: both drivers read the real clock, and a two-second window failed once under the parallel load of a full run, when the backup landed after both names and took the plain one.

### BHV-BACKUP-023 — The archive timestamp is taken after the write
- **Test:** `BackupContract.Archive_timestamp_is_taken_after_writing_and_verifying_not_before` (acceptance suite)
- **Ported from:** `BackupServiceTests.Archive_timestamp_is_taken_after_writing_and_verifying_not_before@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a backup never dates itself earlier than the save files it just captured, which would read as "changed since backup".

### BHV-BACKUP-034 — Unchanged saves reuse the newest archive
- **Test:** `BackupContract.Backup_of_unchanged_saves_reuses_the_newest_archive` (acceptance suite)
- **Ported from:** none (new test; v1 had no such behaviour)
- **Replaced v1 behaviour:** v1 wrote a new archive on every backup request, with no check whether the saves had changed (OD8)
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a backup of saves that have not changed since the newest archive does not pile up a duplicate.
- **v2 mechanism:** `EnsureBackup` reuses the newest archive only when it is a complete v2 archive, every live file hashes to the manifest's SHA-256 and the archive's payload reads back clean; see [Backup engine](backup-engine.md) (BHV-BACKUP-300 to 311).
