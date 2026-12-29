---
type: behavior
description: "What restore refuses before it writes anything: archives over 100,000 files or 32 GB declared, and layouts where replacing the save folder would delete archives (refused for more layouts in v2, OD1)"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L22-L27@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L67-L92@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L242-L310@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L236-L254@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L758-L945@v1.0.2
  - SPEC.md#4-restore
  - SPEC.md#known-limits-of-the-promise
  - docs/DECISIONS.md#backup-and-restore
---

# Restore limits

Entries for the two things restore refuses before it extracts or writes anything: an archive that declares more than
100,000 files or more than 32 GB uncompressed (a zip-bomb guard, not a size limit on legitimate saves), and a layout in
which replacing the save folder would delete the archives themselves. In v1 both refusals come before the stale sweep and
the safety backup, and the outcome is `Failed` (never `Declined`). A layout refusal also comes before the question, so no
question is recorded and nothing below the test's root changes; the limit tests assert the failure, the untouched saves and
the absence of staging folders, and leave open whether a later engine asks first. See [Untrusted archive limits](../invariants/untrusted-archive-limits.md) for why an archive is
untrusted input and [Destination is the user's choice](../invariants/destination-is-the-users-choice.md) for the layouts.

The v1 tests of the limits called an internal helper with a cap of two files or nine bytes, because a real archive over the
cap is expensive to write. The contract tests the cap the user meets, through a restore. An archive over the entry cap is a
real archive of 100,001 empty files, which costs a fraction of a second. An archive over the size cap is a well-formed zip
whose central directory declares nine stored files of just under 4 GiB each (33.75 GiB) and holds none of their data, which
is what a zip bomb is: the declared sizes are all a limit check may trust before it extracts. Entries stay below 4 GiB so no
ZIP64 record is needed. The edge of each cap is held by a restore that is declined at the question, so nothing is extracted
and the edge costs no extraction.

Two layouts that v1 restored into are refused by v2 (OD1, requirement CAT-03: the check runs again before every backup and
every restore swap). The archive in every layout test of this page is a copy of `Fixtures/archives/v1/plain.zip` placed in the
game's archive folder, because v2 refuses the backup that v1 used to make one in these layouts. The refusal itself matches
v1's for the layouts v1 also refused.

### BHV-RESTORE-007 — A backup folder inside the save folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): restore replaces the save folder wholesale, and every archive of the game, the safety copy included, would go with it. The result is `LayoutOverlap`, no question is asked and no file below the root changes. v1 made its archive by backing up into the layout, which OD1 refuses; the archive here is the fixture, so the assertion is v1's own.

### BHV-RESTORE-029 — A normal backup is within the limits
- **Test:** `RestoreContract.ExceedsArchiveLimits_is_false_for_a_normal_backup` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_is_false_for_a_normal_backup@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the caps are a guard against bombs and never refuse an archive this engine wrote. Held through a restore of a backup the driver just made, which ends `Restored`, not `ArchiveTooLarge`.

### BHV-RESTORE-030 — An archive over 100,000 files is refused before extraction
- **Test:** `RestoreContract.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a decompression bomb must not fill the save volume during extraction. A 100,001-file archive fails with `ArchiveTooLarge` naming the game, the save folder is byte-identical and no staging folder appears. v1's own tests asserted the helper's boolean with a cap of two; the SPEC number is what a user meets.

### BHV-RESTORE-031 — An archive declaring more than 32 GB is refused before extraction
- **Test:** `RestoreContract.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the check reads declared sizes from the central directory without extracting, so a few bytes on disk can claim 33.75 GiB and are refused. Same end state as BHV-RESTORE-030.

### BHV-RESTORE-032 — A refused restore with the backup folder inside the save folder deletes nothing
- **Test:** `RestoreContract.A_refused_restore_with_the_backup_folder_inside_the_save_folder_deletes_nothing` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_refused_restore_with_the_backup_folder_inside_the_save_folder_deletes_nothing@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the archive, every other archive, the save files and the backup folder itself survive a refused restore, and no restore folder appears beside the save folder.

### BHV-RESTORE-033 — A backup folder equal to the save folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_backup_folder_is_the_save_folder_and_every_archive_survives` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_backup_folder_is_the_save_folder_and_every_archive_survives@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the game's archive folder lies inside a save folder that is also the backup folder, so replacing it would delete every archive.

### BHV-RESTORE-034 — A save folder that is the game's own archive folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): v1 supports backing up in this layout, but replacing the folder that holds the archives is refused before the first write, so the safety backup never happens either.

### BHV-RESTORE-035 — A save folder that is another game's archive folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_save_folder_is_another_games_archive_folder` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_save_folder_is_another_games_archive_folder@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): a save folder directly in the backup root that holds archives this app wrote would lose them with the folder, so restore refuses it; a save folder that merely sits in the backup root and holds none stays restorable in v1.

### BHV-RESTORE-036 — A save folder inside the backup folder is refused
- **Test:** `RestoreContract.A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore` (acceptance suite; skipped on v1 with `decision:OD1`)
- **Ported from:** `RestoreServiceTests.A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore@v1.0.2`
- **Replaced v1 behaviour:** v1 restored into a save folder `Documents/My Games/X` with the backup folder `Documents`, handing back every subfolder, because the archives lay outside the folder it replaced (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L903-L922@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L288-L310@v1.0.2`). v2 refuses the layout (OD1): `LayoutOverlap`, no question, and the saves, the subfolder files and the archive are byte-identical
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): CAT-03 narrows "honoured without comment" to layouts that do not overlap, because a backup folder that contains a save folder can be swept with it.

### BHV-RESTORE-037 — A save folder inside its own archive folder is refused
- **Test:** `RestoreContract.A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore` (acceptance suite; skipped on v1 with `decision:OD1`)
- **Ported from:** `RestoreServiceTests.A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore@v1.0.2`
- **Replaced v1 behaviour:** v1 restored into `b3/x/saves` with the archive folder `b3/x`, kept the original archive and wrote a second one for the safety backup (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L925-L945@v1.0.2`). v2 refuses the layout (OD1): `LayoutOverlap`, no question, and the saves and the one archive are untouched
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the same containment rule as BHV-RESTORE-036, one level down.

### BHV-RESTORE-038 — An archive at exactly 100,000 files is not refused for its size
- **Test:** `RestoreContract.An_archive_with_exactly_the_entry_cap_is_not_refused_as_too_large` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the cap is "more than" 100,000, so an archive at the cap restores. v1's second half asserted that a cap of three accepts three entries; this is the SPEC-sized version, with the question declined so no 100,000 files are extracted.

### BHV-RESTORE-039 — An archive declaring just under the size cap is not refused for its size
- **Test:** `RestoreContract.An_archive_declaring_just_under_the_size_cap_is_not_refused_as_too_large` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the size cap is "more than" 32 GB. Eight entries of just under 4 GiB declare 30 GiB and are accepted; v1's second half asserted that a cap of ten bytes accepts ten. The exact edge of 32 GiB needs a ZIP64 record and is not built.

### BHV-RESTORE-080 — A legacy archive restores through the same order and is verified
- **Test:** `RestoreLegacyArchiveTests.A_v1_archive_is_inspected_asked_about_extracted_verified_and_swapped_in_and_leaves_nothing_behind` (Core tests, both legs; the archive is the v1 fixture `Fixtures/archives/v1/plain.zip`, linked into the test output)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): an archive without `.savegamebunker/manifest.json` (a v1 archive, or one the user renamed) is not refused. `RestoreArchiveInspector` reads only its central directory and plans the extraction from it (each entry's declared length, no time of its own: the extractor keeps the ZIP time), the question is asked, and the staging tree is checked against the central directory by CRC-32 and length (BHV-RESTORE-086) before the swap. The saves equal the fixture's entries, and no sibling folder and no journal remain.

### BHV-RESTORE-086 — Legacy verification compares the CRC-32 of each extracted file with the central directory
- **Test:** `Crc32Tests.The_check_value_of_the_standard_test_string_is_0xCBF43926_and_empty_input_is_zero`, `An_input_split_into_three_calls_gives_the_value_of_one_call`, `The_crc_of_a_stream_equals_the_crc_a_zip_writer_stored_in_the_central_directory`, `RestoreLegacyArchiveTests.A_stored_entry_with_one_flipped_payload_byte_fails_the_crc_check_after_extraction_and_nothing_is_swapped` and `A_deflated_entry_with_one_flipped_payload_byte_is_never_restored` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a legacy archive has no hashes, and .NET 10 does not check an entry's CRC while it reads the entry (measured on 10.0.16: a stored entry with one flipped byte reads without error). Hashing the entry stream against the file extracted from that same stream could therefore never catch a damaged byte. `ExtractionVerifier.VerifyLegacyAsync` computes the CRC-32 and length of each extracted file with a small table-driven `Crc32` (polynomial `0xEDB88320`; no package, the two-package rule) and compares them with `ZipArchiveEntry.Crc32` and `Length` from the central directory. A CRC detects damage, not deliberate tampering, which is enough because the archive itself is the user's source of truth.

The flipped-byte row uses a stored entry on purpose: the file extracts without any error, so `VerificationFailed` naming the entry, with the staging folder removed, the live folder untouched and the journal deleted, proves the CRC-32 comparison and not the deflate decoder. Disabling the comparison makes the row fail. The deflated row accepts `VerificationFailed` or `ArchiveCorrupt`, because a damaged deflate stream may be refused by the decoder first; it is never `Restored`.

### BHV-RESTORE-081 — The declared limits are checked first, from the central directory, and their edges are exact
- **Test:** `RestoreArchiveInspectorTests.More_than_100000_file_entries_is_ArchiveTooLarge_and_no_name_is_looked_at`, `Exactly_100000_file_entries_plus_folder_entries_reach_the_question`, `Nine_entries_declaring_33_75_GiB_are_too_large_and_eight_declaring_30_GiB_are_usable_without_reading_a_payload_byte` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the engine's inspection (`RestoreArchiveInspector`) counts file entries and sums declared lengths before it looks at one name, and stops at the first entry past a cap, so a crafted archive cannot make the refusal itself expensive. The caps are "more than": 100,000 files and 32 GiB reach the question, 100,001 files (even when one of them has a refused name) and 33.75 GiB are `ArchiveTooLarge`. The size test holds an archive of a few hundred bytes that declares 30 GiB: it is usable, so no payload byte can have been read. The acceptance rows BHV-RESTORE-030, 031, 038 and 039 are the same limits through the driver.

### BHV-RESTORE-082 — A name the name rule refuses, a backslash and two names that collide are refused before the question
- **Test:** `RestoreArchiveInspectorTests.A_name_the_name_rule_refuses_is_refused_with_its_cause_and_nothing_is_created` (six names, among them `CON`, `a.`, `a `, `C:x`, `../x`), `A_raw_backslash_in_a_name_is_VerificationFailed_naming_the_entry_in_zip_form`, `Two_names_that_are_equal_under_the_windows_comparison_are_refused_naming_the_pair` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): every entry name goes through `ArchiveEntryPath.Validate` before the question (T-05-13), and the refusal carries the `ArchiveEntry*` cause the rule reports; the seam's `ResolveInside` stays the second line. Two names equal under `WindowsPathComparer` (a duplicate, or `Save.dat` beside `save.dat`) would land on one file on NTFS, so they are `ArchiveCorrupt` naming both spellings. A raw backslash is refused as `VerificationFailed` with the archive as the subject and the name in ZIP form (`sub/file.dat`) in the detail, as v1 reported it. The inspection creates nothing: the folder holding the archive is the same before and after.

### BHV-RESTORE-083 — An archive that is not exactly what its manifest lists, or holds nothing, is refused
- **Test:** `RestoreArchiveInspectorTests.A_manifest_that_lists_a_file_the_zip_lacks_is_refused`, `A_zip_file_the_manifest_does_not_list_is_refused`, `A_manifest_with_an_unsupported_format_version_is_ArchiveManifestInvalid_before_the_question`, `A_v2_archive_that_matches_its_manifest_is_usable_with_the_manifests_order_times_and_empty_folders`, `An_archive_with_no_entries_and_one_with_only_the_reserved_folder_are_ArchiveEmpty`, `A_zero_byte_file_entry_alone_is_a_usable_archive` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a v2 archive is held to its manifest in both directions with the check the backup verifier uses (`ArchiveVerifier.CheckMembership`); the one exception is a v1 backup that carries the stale list of a v2 archive (BHV-RESTORE-156 to 158 and, for what else passes with it, BHV-RESTORE-162). A manifest of an unsupported version is `ArchiveManifestInvalid`, so a restore never starts from an archive this build cannot read as a whole. The plan follows the manifest's ordinal order and carries its times and empty folders. An archive with no file and no folder entry outside `.savegamebunker/` (nothing at all, or only the app's own folder) is `ArchiveEmpty`: it could only replace the saves with nothing. A zero-byte file entry is a save like any other.

### BHV-RESTORE-084 — A definitive refusal stops before the question; a read failure does not
- **Test:** `RestoreArchiveInspectorTests.A_zero_byte_file_text_renamed_to_zip_and_half_an_archive_are_ArchiveCorrupt_and_a_missing_file_is_ArchiveNotFound`, `An_archive_another_process_holds_is_inconclusive_not_refused` (Core tests; the lock row skips with `platform: file-lock` off Windows)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a missing file, a zero-byte file, text renamed to `.zip` and a truncated archive are facts about the archive, so the inspection refuses them before the question. Access denied, a sharing lock and an offline cloud file are facts about the moment, not the archive: a sync client or a scanner releases the file in a second, and v1 asked anyway. The verdict is `Inconclusive`, the question is still asked, and the engine inspects again after the safety copy and before the journal is written; anything but a usable archive then returns `Failed` with no journal (research Pitfall 1).

### BHV-RESTORE-087 — The folder cap, the manifest outside the count, a sum that cannot wrap and the file/folder clash
- **Test:** `RestoreArchiveInspectorTests.More_than_100000_folder_entries_and_no_file_entry_is_ArchiveTooLarge`, `A_v2_archive_with_100000_save_files_plus_its_manifest_is_not_over_the_cap`, `Two_entries_declaring_nearly_long_MaxValue_never_wrap_the_sum_and_never_throw`, `A_file_entry_that_is_also_the_folder_of_another_file_entry_is_refused_naming_both`, `A_folder_entry_beside_a_file_below_it_is_usable_the_layout_7_zip_writes` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): folder entries are capped at 100,000 like files, and the app's own manifest is not a save file, so an archive with exactly 100,000 saves plus its manifest reaches the question. The declared sizes are summed as `length > MaxTotalBytes - sum` before adding, so two entries declaring nearly `long.MaxValue` in ZIP64 fields cannot wrap the sum: the archive is refused as `ArchiveTooLarge` (or `ArchiveCorrupt` when `ZipArchive` rejects the sizes itself) and nothing throws. A file `a` beside a file `a/b` cannot be extracted and is `ArchiveCorrupt`; a folder entry `sub/` beside `sub/file.dat` is the ordinary layout of 7-Zip and similar tools and stays usable.

### BHV-RESTORE-088 — A v2 archive of another game is refused in the inspector
- **Test:** `RestoreArchiveInspectorTests.A_v2_archive_of_another_game_is_ArchiveGameMismatch_and_a_legacy_archive_is_accepted` (Core tests, both legs); the engine-level row of the same refusal is in `restore-safety-backup.md`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a copy of another game's archive in this game's folder would replace these saves with that game's (RST-03, review finding 2). The check moved from the engine into the inspector, so it runs in the same pass as the other structural checks and before the question. A legacy archive has no game id; it is accepted because it sits in the game's own archive folder.

### BHV-RESTORE-085 — A refused archive writes nothing, and a legacy archive round-trips
- **Test:** `RestoreLegacyArchiveTests.A_refused_archive_fails_before_the_question_and_leaves_the_folders_the_journals_and_the_saves_as_they_were` (too large, hostile names, empty, corrupt, missing), `A_legacy_archive_with_a_zero_byte_file_and_an_empty_folder_restores_both`, `Restoring_the_same_legacy_archive_twice_gives_two_Restored_outcomes_and_identical_contents` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): through one `RestoreAsync` a refused archive returns `Failed` with the code of its cause, the question is never asked, and the archive folder (names and sizes), the save tree, the journals folder and the folder beside the save folder are the same afterwards, with no sibling folder. A legacy archive with a zero-byte file, an empty folder and a folder entry beside a file below it restores all of them, and restoring one archive twice gives two `Restored` outcomes and the same saves.

### BHV-RESTORE-156 — A v1 backup of saves changed since is recognised, asked about and restored
- **Test:** `RestoreStaleManifestTests.A_v1_backup_of_changed_saves_is_asked_about_with_the_extra_line_and_restored`, `A_stale_archive_is_never_reused_as_the_safety_copy_even_when_the_saves_equal_its_files`, `A_recognised_archive_whose_name_says_partial_also_says_that_files_are_missing`, `Cancel_on_the_question_about_a_stale_archive_writes_nothing`, `A_v2_archive_and_a_legacy_archive_get_no_extra_line` (Core tests, both legs; the archives are the ones v1.0.2 wrote, `Fixtures/archives/v1-over-v2/`), `StaleManifestDrillTests.A_backup_1_0_2_made_over_a_restored_v2_archive_is_asked_about_and_restored` (acceptance suite, v2 only)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): v1.0.2 restoring a v2 archive extracts `.savegamebunker/manifest.json` into the save folder and packs it into its next backup, so that backup carries a list of files that is about another backup (D-04, owner 2026-12-28). `RestoreArchiveInspector` recognises it only when the ZIP is built the way v1 builds one (no folder entry; the files of a folder first, then its subfolders one after the other) and at least one save is newer than the list and not newer than the time in the archive's name, which must be a name the app gives. All times are compared as wall-clock digits. The list is then dropped: the plan comes from the central directory, each file is checked by CRC-32 and length as in a legacy archive, the archive is never counted as verified against its manifest and never reused as a safety copy, and `.savegamebunker/` stays out of the save folder. The question says that the list does not match and is ignored (BHV-UI-330); when the name says partial it also says that files are missing. The restore order does not change.

### BHV-RESTORE-157 — An unchanged v1 backup restores, with or without a lost empty folder, and keeps its SHA-256 check
- **Test:** `RestoreStaleManifestTests.An_unchanged_v1_backup_that_lost_an_empty_folder_keeps_the_hashes_and_is_restored`, `An_unchanged_v1_backup_without_empty_folders_matches_its_list_and_gets_no_extra_line`, `Other_bytes_of_the_same_length_are_never_restored_from_an_archive_that_only_lost_its_folder_entries` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): v1 writes no folder entry, so an unchanged v1 backup of saves that had an empty folder misses one the list names (D-04). It is recognised when the list names at least one empty folder, no save is newer than the list, and every file matches it in name, spelling, count and length. Only the empty folders of the list are ignored: the files are still checked against their SHA-256, so other content of the same length is never restored, and the empty folder is not made up. The question has the extra line. A backup of saves without empty folders matches its list completely and restores as a v2 archive, without that line.

### BHV-RESTORE-158 — What cannot be told to be such a v1 backup is refused as before
- **Test:** `RestoreStaleManifestTests.A_v2_archive_in_which_a_save_was_replaced_is_not_recognised_and_fails_verification`, `What_cannot_be_told_to_be_a_v1_backup_is_refused_before_the_question`, `A_stale_list_of_another_game_is_still_refused_as_another_games_archive`, `A_recognised_archive_with_one_damaged_byte_is_never_restored` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the exception must not swallow the rule. A v2 archive in which a tool replaced a save fails verification: in its place it is newer than the archive's name, and behind the manifest or with the manifest sorted first (7-Zip) the order is one v1 does not write when a save lies at the top level. Refused before the question: files missing or extra with old times, a folder entry, a name the app does not give, a v1 backup whose only change is a deleted file, another game's list, a broken or unsupported list. A recognised archive with a damaged byte is asked about and then fails, with the saves unchanged.

### BHV-RESTORE-159 — A stale list seen only after the safety copy ends the restore before the journal
- **Test:** `RestoreStaleManifestTests.A_stale_list_seen_only_after_the_safety_copy_ends_the_restore_before_the_journal` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): when the archive could not be read before the question (BHV-RESTORE-084), the question said nothing about it. Restoring a stale archive then would be a restore nobody was told about, and asking a second time would change the order ask, safety copy, stage, swap. The restore fails as `ArchiveUnreadable` with a detail, after the safety copy and before the journal; the saves are unchanged and the next try asks properly.

### BHV-RESTORE-162 — What the rule still lets through beyond a v1 backup
- **Test:** `RestoreStaleManifestTests.A_v2_archive_edited_so_that_it_looks_like_a_v1_backup_is_asked_about_and_restored_by_crc`, `A_v2_archive_that_lost_only_its_folder_entries_is_asked_about_and_restored_by_sha_256` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): nothing in a ZIP proves who made it. Three things pass with the same question as a v1 backup. A v2 backup changed later, when its ZIP order still fits, it has no folder entry and the changed save's time lies between the manifest and the file name (renamed to a later app name, a date set by hand, or a file written in the seconds the backup ran). A v2 backup from which a tool removed only the folder entries, with every file unchanged. A v1 backup that somebody edited or that lost files in a repair, because v1 wrote no list of its own. In all three the user gets the extra line and the current saves are backed up first; with changed saves each file is checked by length and CRC-32 instead of SHA-256. Removing the manifest from an archive has always had the same effect.

### BHV-RESTORE-163 — A restore whose safety copy is over a limit says so in its outcome
- **Test:** `RestoreEngineTests.A_restore_whose_safety_copy_is_over_a_restore_limit_says_so` (Core tests, with lowered limits; over and within)
- **Why it matters:** Code review of 2026-12-29. After the swap the old saves are only in the safety copy. When that copy is over a limit of the restore, the app will refuse it, so `RestoreRestored.SafetyCopyOverRestoreLimits` carries the limits that `EnsureBackup` reported. It is a note on a restore that succeeded and changes nothing about the order.

### BHV-RESTORE-164 — A very deep folder tree is deleted without recursion
- **Test:** `PhysicalFileOperationsTests.DeleteTree_needs_no_more_stack_for_a_deep_tree` (Core tests, both legs; 1,500 levels on a thread with a small stack)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a small ZIP can hold thousands of nested folders. When such a restore fails, the staging folder is deleted, and a delete that calls itself once per level ends the process with a stack overflow, which no code can catch. The recovery at the next start would delete the same folder and end the same way. `DeleteTree` keeps its own stack.

### BHV-RESTORE-165 — A very deep entry name costs memory in step with its length
- **Test:** `RestoreArchiveInspectorTests.A_very_deep_name_costs_memory_in_step_with_its_length`, `The_status_check_of_an_archive_with_a_very_deep_name_does_not_use_up_the_memory` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the status check reads the names of an archive at every start, without a click. A text per parent folder grows with the square of the depth: one name of 32,000 characters allocated 3 GB. `FolderTree` stores each folder once below its parent. No name is refused for its depth, because a backup that was written must stay restorable.
