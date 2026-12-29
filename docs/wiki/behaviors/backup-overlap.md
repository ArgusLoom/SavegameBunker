---
type: behavior
description: "Backups in layouts where the backup folder and a save folder are equal, nested or containing: refused in v2 (OD1), honoured by stepping over the backup folder in v1"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L125-L176@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L302-L361@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L932-L960@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L777-L881@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1289-L1626@v1.0.2
  - SPEC.md#3-backup
  - SPEC.md#backup-destination
  - docs/DECISIONS.md#backup-and-restore
---

# Backup overlap

Entries for every layout in which a backup folder, a game's archive folder `<backupRoot>/<id>` and a save folder
are equal to, inside or contain one another. v1 honoured all of them: the archive walk stepped over the folders that
hold backups, so an archive never packed an earlier one, and the success message named what it had left out. v2
refuses them (OD1, requirement CAT-03): the check runs on resolved paths before every backup.

Each OD1 entry below carries the v2 expectation, asserted through `IBackupDriver`: the backup ends `Failed` with
`BackupFailureCode.LayoutOverlap`, returns no archive path, and every file that existed before, the earlier archive and
the saves included, is byte-identical afterwards. No test asserts what v1 did; each entry records that in its
**Replaced v1 behaviour** line instead, and the tests were skipped on v1 with `decision:OD1`. Several v1 tests with the
same v2 expectation are held by one contract test whose **Ported from** line names all of their keys.

What v2 does not state here: how an overlapping game shows in the status scan, and what its save-data size is. v1 had
tests for both (the scan left the backup folder out, the size excluded the archives), and v2's wording for such a row
belongs to the UI (APP-07). The contract asserts only that the backup refuses, and each entry names what v1 showed.
Message wording is not part of the contract either; v1's "Left out: ... (backup folder)." note and its "NOT in this
backup" warning are UI text of a layout v2 no longer allows. The driver of v1 maps neither the pruned-subfolders warning
nor the oversized-archive warning to a `BackupWarning`, because no test that runs on v1 asserts either.

Unchanged by OD1: the volume rule. A backup folder on the save data's own volume, a removable drive and a network
share stay valid as long as the folders do not overlap, as [The destination is the user's choice](../invariants/destination-is-the-users-choice.md)
says. Where v1 refused a layout, it was restore, for a different reason; see [Restore ordering](../invariants/restore-ordering.md).

### BHV-BACKUP-121 — A backup folder that only shares a name prefix is not an overlap
- **Test:** `BackupLayoutContract.A_backup_folder_that_only_shares_a_name_prefix_with_the_save_folder_is_not_an_overlap` (acceptance suite)
- **Ported from:** none (new test; `PathCompareTests` pins the same segment rule on the helper, not on a backup)
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): OD1 compares resolved paths on segment boundaries, so save folder `Backup` and backup folder `Backups` back up normally in v1 and in v2 and no decision is involved.

### BHV-BACKUP-122 — A backup folder equal to, inside or containing the save folder is refused
- **Test:** `BackupLayoutContract.A_backup_folder_equal_to_containing_or_inside_the_save_folder_is_refused_and_writes_nothing` (acceptance suite; Equal, BackupInsideSave and SaveInsideBackup)
- **Ported from:** `BackupServiceTests.A_backup_folder_inside_or_equal_to_the_save_folder_is_honoured_and_never_archived@v1.0.2`, `BackupServiceTests.A_backup_root_inside_the_save_folder_still_succeeds_and_packs_no_archives@v1.0.2`, `BackupServiceTests.A_save_folder_inside_the_backup_folder_is_archived_with_all_its_subfolders@v1.0.2`, `BackupServiceTests.A_skipped_path_warning_and_the_left_out_note_are_separate_sentences@v1.0.2`, `BackupServiceTests.A_backup_folder_inside_the_save_folder_is_named_as_left_out_not_as_unreadable@v1.0.2`, `BackupServiceTests.The_status_scan_leaves_out_a_backup_folder_inside_the_save_folder@v1.0.2`, `BackupServiceTests.ComputeSaveDataSize_with_the_backup_root_counts_only_what_gets_archived@v1.0.2`
- **Replaced v1 behaviour:** v1 honoured the layout. With the backup folder inside or equal to the save folder, the first backup succeeded and a second one packed only the save files (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L777-L794@v1.0.2`, `#L864-L881@v1.0.2`); with the save folder inside the backup folder it archived every subfolder (`#L1289-L1307@v1.0.2`). The success message ended in a note "Left out: backups (backup folder)." that was not a warning and never raised the warning flag (`#L1333-L1372@v1.0.2`, `src/SavegameBunker/Services/BackupService.cs#L343-L351@v1.0.2`). The status scan counted one file because it left the backup folder out, and the size excluded the earlier archives (`#L1509-L1532@v1.0.2`). v2 refuses the backup instead (OD1)
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): CAT-03 narrows "honoured without comment" to layouts that do not overlap, so no archive can ever pack an archive.

### BHV-BACKUP-123 — A save folder at or below an archive folder is refused
- **Test:** `BackupLayoutContract.A_save_folder_at_or_below_an_archive_folder_is_refused_and_writes_nothing` (acceptance suite; this game's archive folder, another game's, and a folder below this game's)
- **Ported from:** `BackupServiceTests.A_save_folder_inside_its_own_games_archive_folder_is_archived_in_full@v1.0.2`, `BackupServiceTests.A_save_folder_that_is_its_own_archive_folder_never_packs_earlier_archives@v1.0.2`, `BackupServiceTests.A_games_own_zip_save_in_its_archive_folder_is_backed_up_and_not_deleted@v1.0.2`, `BackupServiceTests.An_archive_folder_save_folder_lists_and_scans_only_real_backups_as_backups@v1.0.2`, `BackupServiceTests.A_save_folder_that_is_another_games_archive_folder_never_packs_its_archives@v1.0.2`, `BackupServiceTests.A_timestamp_prefixed_game_temp_file_in_an_archive_folder_save_folder_is_kept@v1.0.2`, `BackupServiceTests.An_archive_folder_save_folder_with_only_earlier_backups_says_so@v1.0.2`
- **Replaced v1 behaviour:** v1 backed these layouts up and skipped only the names this app writes, so earlier archives were never packed while a game's own `slot1.zip` or a timestamp-prefixed `.zip.tmp` was save data, archived and never swept (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1312-L1328@v1.0.2`, `#L1437-L1504@v1.0.2`, `#L1553-L1588@v1.0.2`; the rules are `src/SavegameBunker/Services/BackupService.cs#L316-L330@v1.0.2`). A folder holding only earlier backups failed with "nothing but backups made by this app" (`#L1593-L1605@v1.0.2`). v2 refuses all of them (OD1), so no name-based exclusion remains
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): a game's own archives and another game's are never save data, which v2 guarantees by refusing the layout instead of guessing from names.

### BHV-BACKUP-124 — A backup folder equal to a save folder shared by two games is refused for both
- **Test:** `BackupLayoutContract.A_backup_folder_equal_to_a_save_folder_shared_by_two_games_is_refused_for_both` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_backup_root_equal_to_a_shared_save_folder_packs_no_other_games_archive_dir@v1.0.2`, `BackupServiceTests.A_backup_root_equal_to_a_shared_save_folder_names_the_other_games_archive_folders_as_left_out@v1.0.2`
- **Replaced v1 behaviour:** v1 backed both games up. The second archive did not contain the first game's archive folder, and its message named the second game's own folder as "Left out ... (backup folder)." and the first game's as a subfolder that is NOT in the backup, because the two cannot be told apart in a shared folder (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L802-L825@v1.0.2`, `#L1377-L1394@v1.0.2`). v2 refuses both games (OD1)
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): every backup would otherwise pack every other game's archives, each new archive amplifying the next.

### BHV-BACKUP-125 — A save folder holding only the backup folder is refused and its archives stay untouched
- **Test:** `BackupLayoutContract.A_save_folder_holding_only_the_backup_folder_is_refused_and_leaves_its_archives_untouched` (acceptance suite)
- **Ported from:** `BackupServiceTests.A_save_folder_holding_only_the_backup_folder_fails_and_writes_no_archive@v1.0.2`
- **Replaced v1 behaviour:** v1 also failed here and wrote no archive, but through its empty-archive check, with a message saying the folder "holds nothing but the backup folder", and left the old archive intact (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L832-L857@v1.0.2`, `src/SavegameBunker/Services/BackupService.cs#L157-L176@v1.0.2`). v2 fails it as an overlap before it looks at the content (OD1)
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md) and [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): an archive with nothing in it would otherwise verify and read as a backup; the refusal names the layout, not the content.

### BHV-BACKUP-126 — A backup folder equal to the save folder is refused whatever the saves look like
- **Test:** `BackupLayoutContract.A_backup_folder_equal_to_a_save_folder_with_saves_in_subfolders_is_refused` (acceptance suite; with and without a file at the top)
- **Ported from:** `BackupServiceTests.A_backup_root_equal_to_the_save_folder_warns_about_save_subfolders_instead_of_calling_them_backup_folders@v1.0.2`, `BackupServiceTests.A_save_folder_that_is_the_backup_folder_with_saves_only_in_subfolders_names_them_in_the_failure@v1.0.2`, `BackupServiceTests.The_status_scan_surfaces_subfolders_pruned_because_the_save_folder_is_the_backup_folder@v1.0.2`
- **Replaced v1 behaviour:** v1 pruned every subfolder of a save folder that is also the backup folder, because other games' archive folders cannot be told apart from save data there. With a top-level file the backup succeeded and warned that the subfolders were "NOT in this backup", flagging a warning; with saves only in subfolders it failed and named them; the status scan reported them as left out (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1399-L1432@v1.0.2`, `#L1537-L1548@v1.0.2`, `src/SavegameBunker/Services/BackupService.cs#L353-L361@v1.0.2`). v2 refuses both shapes (OD1)
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): a subfolder pruned by guesswork may hold real saves, and a backup that silently lacks them is the failure OD1 removes.

### BHV-BACKUP-127 — A backup folder nested deeper inside the save folder is refused
- **Test:** `BackupLayoutContract.A_backup_folder_nested_deeper_inside_the_save_folder_is_refused` (acceptance suite)
- **Ported from:** `BackupServiceTests.Save_files_beside_a_nested_backup_folder_are_archived@v1.0.2`
- **Replaced v1 behaviour:** v1 walked a subfolder that merely contains the backup folder instead of pruning it whole, so `data/slot.sav` beside `data/Backups` was archived and the note said "Left out: data/Backups (backup folder)." (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1610-L1625@v1.0.2`, `src/SavegameBunker/Services/BackupService.cs#L302-L330@v1.0.2`). v2 refuses the layout however deep the backup folder lies (OD1)
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): the depth of the overlap does not change the rule, so the pruning exception for a containing subfolder disappears with the walk's exclusions.
