---
type: behavior
description: "The v2 backup engine's own behaviours: the archive manifest (round trip, fail-closed refusals, size cap, deterministic bytes, no archive kind), the metadata-only walk of a save folder, the exception classifier, the SHA-256 hasher, and the archive writer and verifier (manifest from packed bytes, exact membership, SHA-256 check, UTF-8 names, Zip64), the create path of EnsureBackup (outcomes, sweep, name ladder, fault harness, progress), and the reuse decision with the session cache of proven-equal content"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - docs/DECISIONS.md#backup-and-restore
  - docs/DECISIONS.md#owner-decisions-od-numbers
  - docs/wiki/sources/dotnet-zip-and-file-apis.md
---

# Backup engine

Entries for the v2 backup engine as it is built in phase 4, in the order the plans land them. BHV-BACKUP-201 to 208 are the
manifest format (BAK-01); the shape itself is on [Archive manifest](../concepts/archive-manifest.md). BHV-BACKUP-220 to 237 are the
readers every action shares: the walk, the exception classifier, the hasher and the free-space figure (BHV-BACKUP-232, the hasher subset fill, is retired: no production caller used it, so the parameter and its test were removed in review finding IN-04, and the number is not reused). BHV-BACKUP-260 to 277 are
the archive writer and verifier: an archive staged from the packed bytes and held to its manifest on the way back. The tests hold
the behaviour and this page maps each ID to its test. BHV-BACKUP-280 to 299 are the create path of `EnsureBackup` (plan 04-06): outcomes, the sweep, the name ladder, the fault harness and progress. BHV-BACKUP-300 to 315 are the reuse decision of `EnsureBackup` (plan 04-07) and the session memory of what it proved equal; later plans add BHV-BACKUP-316 to 319 here. The v1 archive behaviours
stay on [Backup archive](backup-archive.md).

### BHV-BACKUP-201 — A snapshot survives the manifest round trip
- **Test:** `ManifestTests.A_snapshot_survives_manifest_serialization_and_parsing_with_content_level_equality` (Core tests)
- **Why it matters:** The manifest is the record of what an archive holds, so reuse and status compare it with a live folder through `Diff.Compare`; if a snapshot did not come back equal at content level, every later comparison would be wrong.

### BHV-BACKUP-202 — A malformed, unsupported or hostile manifest is refused
- **Test:** `ManifestTests.A_manifest_that_is_malformed_unsupported_or_hostile_is_refused_and_never_throws` (Core tests, one row per refusal)
- **Why it matters:** A manifest inside an archive is untrusted input. Traversal and reserved names, duplicate spellings of one file, bad hashes, lengths and times (a time before 1601, which the file system cannot hold, is refused here so a verified archive never makes extraction throw), an unknown version and a completeness flag that contradicts the skipped list are all refused with `ArchiveManifestInvalid`, and the parser never throws. The duplicate row is a case pair; an NFC/NFD pair is two names and is accepted (BHV-BACKUP-336).

### BHV-BACKUP-203 — The size cap applies before parsing
- **Test:** `ManifestTests.A_manifest_over_the_size_limit_is_refused_before_it_is_parsed` (Core tests)
- **Why it matters:** A reader that took any size could be stalled by a crafted archive. The cap is 64 MiB (`Manifest.MaxBytes`), far above any real manifest.

### BHV-BACKUP-204 — A manifest with no files can still be valid
- **Test:** `ManifestTests.A_manifest_with_no_files_is_accepted_when_it_holds_an_empty_directory_or_a_skipped_entry` (Core tests)
- **Why it matters:** A save set made only of an empty folder, or of files that were all unreadable, is a real partial or minimal archive; refusing it would hide a backup that exists.

### BHV-BACKUP-205 — The bytes do not depend on walk order
- **Test:** `ManifestTests.The_bytes_do_not_depend_on_the_order_the_folder_was_walked_in` (Core tests)
- **Why it matters:** Files, empty directories and skipped paths are sorted by path with an ordinal comparison, so two backups of one unchanged folder write the same manifest.

### BHV-BACKUP-206 — Serializing again never changes a byte
- **Test:** `ManifestTests.Serializing_a_parsed_manifest_gives_the_same_bytes_and_so_does_a_second_serialization` (Core tests)
- **Why it matters:** Read-then-write must be a no-op, or a tool that only verifies an archive could still alter what it checks.

### BHV-BACKUP-207 — UTF-8 without a BOM, non-ASCII paths survive
- **Test:** `ManifestTests.The_manifest_is_utf8_without_a_byte_order_mark_and_non_ascii_paths_survive` (Core tests)
- **Why it matters:** A path with a non-ASCII letter and a surrogate pair is a normal save file name on a Windows machine, and it has to come back as the same name.

### BHV-BACKUP-208 — No archive kind and no pre-restore marker
- **Test:** `ManifestTests.The_manifest_names_no_archive_kind_and_no_pre_restore_marker` (Core tests)
- **Why it matters:** OD15: the file name carries the kind, so the manifest never has a second statement of it that could disagree.

### BHV-BACKUP-220 — The walk lists a folder by metadata only
- **Test:** `SnapshotWalkerTests.A_missing_root_walks_as_Missing_and_is_provably_empty`, `A_root_with_no_file_is_provably_empty_and_lists_its_leaf_folders` and `A_file_is_recorded_with_a_forward_slash_path_its_length_and_its_UTC_write_time` (Core tests)
- **Why it matters:** A missing folder is Missing and is never created. An empty tree is provably empty and names its leaf folders. A file is recorded with a forward-slash path, its length and a UTC write time taken from the directory listing, so a status sweep never opens a file.

### BHV-BACKUP-221 — Locked, denied and offline cloud files are kept apart
- **Test:** `UnreadableClassifierTests.A_sharing_or_lock_violation_is_SharingViolation_and_a_transient_lock`, `An_offline_cloud_file_is_CloudUnavailable_and_not_a_transient_lock`, `An_access_denied_exception_is_AccessDenied` and `Everything_else_is_Other_and_never_a_transient_lock` (Core tests)
- **Why it matters:** Access denied, a sharing or lock violation, an offline cloud placeholder and every other failure get four different reasons (BAK-12). Only 0x8007016A counts as cloud unavailable until a machine with an offline OneDrive confirms other values (assumption A3); anything unrecognised is Other, which is still partial and never empty.

### BHV-BACKUP-222 — A root that cannot be listed is unreadable, never empty
- **Test:** `SnapshotWalkerTests.A_root_the_account_cannot_list_is_Present_with_an_unreadable_dot_and_never_empty` (Core tests, Windows deny-ACL; platform skip elsewhere)
- **Why it matters:** Access denied must not read as nothing to protect (BAK-08): the root is Present with the unreadable path `.`, and the snapshot is not provably empty.

### BHV-BACKUP-223 — An unreadable subfolder is recorded and the walk goes on
- **Test:** `SnapshotWalkerTests.A_subfolder_the_account_cannot_list_is_recorded_and_the_rest_of_the_walk_continues` and `A_folder_whose_files_sit_only_in_an_unreadable_subfolder_is_not_provably_empty` (Core tests, Windows deny-ACL)
- **Why it matters:** One denied folder costs only itself, and a save folder whose files all sit in such a folder is not empty (v2.0 acceptance case 2).

### BHV-BACKUP-224 — The walk opens no file
- **Test:** `SnapshotWalkerTests.A_file_held_with_no_sharing_is_listed_with_its_true_length_because_the_walk_opens_no_file` (Core tests, Windows; platform skip elsewhere)
- **Why it matters:** A file another process holds with no sharing is listed with its real length and is not unreadable, so a status sweep neither fails on a running game nor downloads a OneDrive placeholder (BAK-09).

### BHV-BACKUP-225 — The top-level .savegamebunker entry is left out with a note
- **Test:** `SnapshotWalkerTests.The_top_level_reserved_folder_in_any_case_is_left_out_with_one_note` (Core tests, two spellings)
- **Why it matters:** The archive's own bookkeeping folder is never save data (BAK-05, OD12): it is excluded in any case and named once in a `LeftOutFolder` note.

### BHV-BACKUP-226 — Only the top-level reserved entry is left out
- **Test:** `SnapshotWalkerTests.Only_the_top_level_reserved_entry_is_left_out_a_nested_one_and_a_name_prefix_are_save_data` (Core tests)
- **Why it matters:** `sub/.savegamebunker/x.dat` and `.savegamebunkerx/y.dat` are ordinary save files; leaving them out would silently drop data from every backup.

### BHV-BACKUP-227 — Links are skipped and never followed
- **Test:** `SnapshotWalkerTests.A_symlinked_file_and_a_symlinked_folder_are_skipped_and_never_followed` and `A_junction_is_skipped_and_never_followed` (Core tests; symlinks need a privilege on Windows, junctions exist only there)
- **Why it matters:** A junction must not pull another folder, or the backup root, into an archive (T-04-06). A OneDrive placeholder is content, not a link.

### BHV-BACKUP-228 — Names that differ only by case give one file and one unreadable path
- **Test:** `SnapshotWalkerTests.Two_names_that_differ_only_in_case_give_one_file_and_one_unreadable_Other` (Core tests, case-sensitive file system, which is the Linux leg)
- **Why it matters:** Windows restore cannot hold both names, so the second is reported instead of listed, and the snapshot builder never throws on a duplicate.

### BHV-BACKUP-229 — A name the archive rules refuse is recorded, never listed
- **Test:** `SnapshotWalkerTests.A_name_the_archive_rules_refuse_is_recorded_unreadable_Other_and_never_listed_as_a_file` (Core tests, Linux leg: a trailing dot and a colon cannot exist on Windows)
- **Why it matters:** A name `ArchiveEntryPath` refuses cannot be packed (T-04-07). It is recorded as unreadable Other under its raw name so the user can see which file it is; turning that into something a manifest accepts is the writer's job (plan 04-05).

### BHV-BACKUP-230 — A cancelled walk stops
- **Test:** `SnapshotWalkerTests.A_cancelled_token_stops_the_walk_with_OperationCanceledException` (Core tests)
- **Why it matters:** The token is checked once per directory, so a cancel does not wait for a large tree.

### BHV-BACKUP-231 — The hasher fills lowercase SHA-256
- **Test:** `HasherTests.Fill_hashes_every_file_as_lowercase_hex_of_its_SHA256` (Core tests)
- **Why it matters:** Hashes are read through the shared-read seam and equal the SHA-256 of the file bytes in lowercase hex, which is the form the manifest stores.

### BHV-BACKUP-233 — The fill stops at the first hash that differs
- **Test:** `HasherTests.Fill_stops_at_the_first_hash_that_differs_without_reading_the_remaining_files` and `Fill_with_every_expected_hash_matching_returns_the_filled_snapshot` (Core tests)
- **Why it matters:** A reuse check needs one differing file to say no, so the remaining files are not read.

### BHV-BACKUP-234 — A file that fails to open is recorded and not retried
- **Test:** `HasherTests.A_file_that_fails_to_open_is_recorded_with_its_classified_reason_and_opened_once` (Core tests)
- **Why it matters:** A live save tree that stays locked would cost MaxAttempts times 200 ms per file if opens were retried (T-04-09). Only archive opens retry.

### BHV-BACKUP-235 — Hashing progress is cumulative
- **Test:** `HasherTests.Progress_is_cumulative_monotonic_and_ends_at_the_sum_of_the_hashed_lengths` (Core tests)
- **Why it matters:** The progress bar counts bytes across all files, so the reports never decrease and end at the total.

### BHV-BACKUP-236 — A cancelled fill leaves no stream open
- **Test:** `HasherTests.A_cancelled_token_stops_the_fill_with_OperationCanceledException_and_leaves_no_stream_open` (Core tests)
- **Why it matters:** A cancel must not leave a save file held open, because the game may still need to write it.

### BHV-BACKUP-237 — Free space answers null quietly and creates nothing
- **Test:** `FreeSpaceTests.A_fully_qualified_local_path_gives_a_positive_figure_and_a_missing_folder_is_not_created`, `Empty_whitespace_relative_and_UNC_input_gives_no_value` and `An_unmounted_drive_letter_gives_no_value` (Core tests); BHV-BACKUP-115 to 120 hold the same rules through the V2 driver
- **Why it matters:** It is a display figure: empty, relative, UNC and unmounted input give no value, a folder that does not exist yet is asked about through its volume root, and nothing is ever created.

### BHV-BACKUP-260 — A walked tree is staged with its files at the root and verifies
- **Test:** `ArchiveWriterTests.A_walked_tree_is_staged_with_its_files_at_the_root_and_a_manifest_of_the_packed_hashes_and_verifies` (Core tests)
- **Why it matters:** The writer stages a hidden `.<guid>.zip.tmp` in the game's archive folder, never a final name, with the files at the archive root and `.savegamebunker/manifest.json` built inside the seam call. Every manifest length and SHA-256 equals the file's, and the verifier accepts the result, which is the path every backup takes.

### BHV-BACKUP-261 — A file rewritten between the walk and the pack is archived as packed
- **Test:** `ArchiveWriterTests.A_file_rewritten_between_the_walk_and_the_pack_is_archived_with_the_packed_bytes_and_listed_as_changed_and_the_archive_still_verifies` (Core tests)
- **Why it matters:** BAK-02. The manifest holds the length and hash of the bytes the pack read, never the walk's view, so the archive always verifies. A file whose length or time differs from the walk, or whose packed length differs from the walk length, is listed in `changedWhileRead`: a valid copy that says it may be inconsistent. The walk's last-write time stays the file's recorded time.

### BHV-BACKUP-262 — A source that cannot be opened is skipped before its entry exists
- **Test:** `ArchiveWriterTests.A_source_that_cannot_be_opened_is_skipped_with_its_reason_and_the_manifest_is_incomplete_and_the_archive_verifies` (Core tests, Windows lock; skips elsewhere with `platform:`); the seam side is `PhysicalFileOperationsTests.CreateArchive_skips_a_source_deleted_between_payload_and_pack_and_creates_no_entry_for_it`
- **Why it matters:** One game holding one file must not cost the whole backup. The seam guards only the open of the source, so no half entry exists; the writer names the file in the manifest's `skipped` list with its classified reason, and the manifest is incomplete. A failure after an entry was created still fails the whole call.

### BHV-BACKUP-263 — When every source fails to open nothing is left behind
- **Test:** `ArchiveWriterTests.When_every_source_fails_to_open_the_result_is_all_unreadable_and_no_staging_file_is_left` (Core tests, Windows lock)
- **Why it matters:** An archive with no file in it would look like a backup. The writer deletes its staging file and reports `AllUnreadable` with the skipped paths, so the archive folder is exactly as it was.

### BHV-BACKUP-264 — Entry names are UTF-8 with bit 11 set and round trip
- **Test:** `ArchiveWriterTests.Entry_names_are_UTF_8_with_the_language_encoding_flag_and_round_trip_through_write_and_verify` (Core tests)
- **Why it matters:** The seam passes an explicit UTF-8 encoding without a BOM on create and extract, never the machine's code page. A name with a BMP character and one with a surrogate pair survive, and the test reads the raw local file headers: general-purpose bit 11 is set on every entry, the ASCII manifest entry included.

### BHV-BACKUP-265 — Empty folders and a zero-byte file archive and verify
- **Test:** `ArchiveWriterTests.A_save_set_of_only_an_empty_folder_and_a_zero_byte_file_are_archived_and_verify` (Core tests)
- **Why it matters:** A save set of only an empty folder is a real archive (a directory entry plus `emptyDirectories`), and a zero-byte file hashes to the SHA-256 of the empty input.

### BHV-BACKUP-266 — A name no archive path can spell becomes the unrepresentable marker
- **Test:** `ArchiveWriterTests.A_name_no_archive_path_can_spell_is_written_as_the_unrepresentable_marker_so_the_manifest_stays_parseable` (Core tests)
- **Why it matters:** The walk keeps a name the archive rules refuse (a trailing dot, a device name, `.` for an unreadable root) under its raw spelling, and the manifest parser refuses the same names in every path list. The writer therefore writes `.savegamebunker/unrepresentable` once in their place, with reason `other`, so every written manifest parses. The raw names still reach the user through the walk and `AllUnreadable`.

### BHV-BACKUP-267 — A cancel while packing removes the staging file
- **Test:** `ArchiveWriterTests.Cancelling_while_files_are_packed_removes_the_staging_file_and_rethrows_the_cancellation` (Core tests)
- **Why it matters:** A cancelled backup must leave nothing in the archive folder. The staging file is removed under `CancellationToken.None` through the shared `Cancellable` helper, then the cancellation is rethrown.

### BHV-BACKUP-268 — A write failure is a result, not an exception
- **Test:** `ArchiveWriterTests.A_missing_archive_folder_is_a_write_failure_not_an_exception` (Core tests)
- **Why it matters:** An I/O error while writing is `Failed(WriteFailed)` naming the staging path; the staging file is removed on a best-effort basis and the engine sweeps any leftover.

### BHV-BACKUP-269 — A payload that is not exactly what the manifest lists is corrupt
- **Test:** `ArchiveVerifierTests.A_payload_that_is_not_exactly_what_the_manifest_lists_is_corrupt_and_names_its_reason` (Core tests, one row per shape)
- **Why it matters:** T-04-14. An extra payload entry, a manifest file missing from the payload, an `a.dat` and `A.dat` pair, an unlisted or missing empty folder and a name the archive rules refuse are all `ArchiveCorrupt`, with the reason in the error's detail. Names are compared under `WindowsPathComparer` after decoding as UTF-8. Membership uses that comparer, but an entry must also carry the manifest's exact spelling (an `A.dat` entry for a manifest `a.dat` is corrupt), because the extractor looks the planned name up ordinally and would fail on an archive that verified.

### BHV-BACKUP-270 — A payload that differs from the manifest hash or length is corrupt
- **Test:** `ArchiveVerifierTests.A_payload_whose_bytes_differ_from_the_manifest_hash_at_the_same_length_is_corrupt` and `A_payload_longer_or_shorter_than_the_manifest_length_is_corrupt` (Core tests)
- **Why it matters:** T-04-15. .NET 10 does not check an entry's CRC on read, so the manifest SHA-256 is what catches a flipped byte. The read of an entry stops at its declared length plus one, so a hostile stream cannot stall the verifier.

### BHV-BACKUP-271 — A damaged or foreign file is an outcome, never an exception
- **Test:** `ArchiveVerifierTests.A_damaged_or_foreign_file_is_an_outcome_never_an_exception` (truncated, random bytes, a flipped compressed byte, an empty file), `A_missing_archive_passes_the_opener_code_through` and `A_broken_manifest_is_a_manifest_failure_and_a_reserved_folder_without_one_is_never_read_as_legacy` (Core tests)
- **Why it matters:** T-04-16. Every read error maps to `ArchiveCorrupt` or the opener's code, a broken manifest is `ArchiveManifestInvalid`, and a damaged v2 archive is never read as a legacy one.

### BHV-BACKUP-272 — Entry order does not matter
- **Test:** `ArchiveVerifierTests.Verification_does_not_depend_on_entry_order` (Core tests)
- **Why it matters:** A manifest entry first and one last verify alike, so an archive written or repacked by another tool still checks out.

### BHV-BACKUP-273 — Names without the UTF-8 flag are still decoded as UTF-8
- **Test:** `ArchiveVerifierTests.Entry_names_without_the_UTF_8_flag_are_decoded_as_UTF_8_and_matched_to_the_manifest` (Core tests)
- **Why it matters:** The test clears bit 11 in every header of a valid archive. The verifier still matches the names to the manifest, so the result never depends on the machine's code page.

### BHV-BACKUP-274 — An archive with only empty folders verifies
- **Test:** `ArchiveVerifierTests.A_v2_archive_with_only_empty_folders_verifies` (Core tests)
- **Why it matters:** Zero files is a valid save set when the folders are the point; the verifier must not read it as an empty or damaged archive.

### BHV-BACKUP-275 — Legacy archives verify by names and lengths
- **Test:** `ArchiveVerifierTests.A_legacy_archive_without_a_manifest_verifies_by_its_names_and_lengths` (every v1 fixture and `crafted/empty.zip`) and `A_legacy_archive_with_a_colliding_or_refused_name_is_corrupt` (`case-pair.zip`, `nfc-nfd.zip`, `hostile-names.zip`) (Core tests)
- **Why it matters:** A v1 archive has no hash. It is read to the end, each entry must be as long as its header says (v1's rule), and a name that collides or that the archive rules refuse is corrupt. An empty ZIP verifies as a legacy archive with no entries.

### BHV-BACKUP-276 — Verification reports bytes and stops on a cancel with no handle open
- **Test:** `ArchiveVerifierTests.Progress_reports_the_cumulative_payload_bytes_read` and `Cancelling_mid_verify_throws_and_leaves_no_handle_open` (Core tests)
- **Why it matters:** The progress bar counts payload bytes across entries, and a cancelled verify closes the archive before it throws, so the file can be deleted at once.

### BHV-BACKUP-277 — 65,536 files write and verify as Zip64
- **Test:** `LargeArchiveTests.A_save_set_of_65536_files_is_written_and_verified_as_a_Zip64_archive` (Core tests)
- **Why it matters:** Assumption A4. `ZipArchive` writes Zip64 on its own above 65,535 entries; the test generates the tree, checks for the Zip64 end-of-central-directory record in the file and verifies every entry. The tree is made at run time and never committed. It ran in about 51 s on Windows and 16 s in the Linux container.

### BHV-BACKUP-280 — A backup of a readable save folder is created, listed, verified and complete
- **Test:** `BackupEngineTests.A_backup_writes_a_verified_complete_archive_with_a_plain_name_the_store_lists_and_no_note` (Core tests)
- **Why it matters:** The create path is the backup button's engine: walk, write to a staging file, verify it, name it, publish it. The archive appears in the game's folder under the stamped name and lists as complete.

### BHV-BACKUP-281 — A file held open makes a partial archive that names it
- **Test:** `BackupEngineTests.A_file_another_process_holds_open_makes_a_partial_archive_that_names_it_and_leaves_no_staging_file` (Core tests, Windows lock)
- **Why it matters:** A save with one locked file is still worth keeping. The result is `Partial` with the skipped path, the name carries the partial marker and no staging file is left.

### BHV-BACKUP-282 — A missing save folder is nothing to protect
- **Test:** `BackupEngineTests.A_missing_save_folder_is_nothing_to_protect_and_the_backup_root_stays_untouched` (Core tests)
- **Why it matters:** Nothing exists to lose, so nothing is written, not even the archive folder.

### BHV-BACKUP-283 — An empty save folder or an empty tree is nothing to protect
- **Test:** `BackupEngineTests.An_empty_save_folder_and_a_tree_of_empty_folders_are_nothing_to_protect_and_nothing_is_created` (Core tests, one row per shape)
- **Why it matters:** Only a folder that provably holds nothing is "nothing to protect"; any unreadable entry changes the answer (BHV-BACKUP-286).

### BHV-BACKUP-284 — A folder that holds only the reserved folder says so
- **Test:** `BackupEngineTests.A_save_folder_holding_only_the_reserved_folder_is_empty_and_names_the_folder_it_left_out` (Core tests)
- **Why it matters:** `.savegamebunker` at the save root is left out of every walk, so a folder that holds only it reports nothing to protect and carries the `LeftOutFolder` note instead of staying silent.

### BHV-BACKUP-285 — The reserved folder is left out and noted on every backup
- **Test:** `BackupEngineTests.A_reserved_folder_is_left_out_of_every_backup_and_each_archive_holds_only_its_own_manifest_in_it` (Core tests)
- **Why it matters:** A game's own `.savegamebunker` folder would collide with the archive's manifest folder. It is left out, the result says so, and a second backup says so again.

### BHV-BACKUP-286 — Unreadable is never nothing to protect
- **Test:** `BackupEngineTests.A_save_folder_that_cannot_be_listed_is_unreadable_and_never_nothing_to_protect` and `Files_that_sit_only_in_an_unreadable_subfolder_fail_as_all_unreadable_with_that_path` (Core tests, Windows deny ACL)
- **Why it matters:** BAK-08. A folder the walk cannot list is `SaveFolderUnreadable`; files only in an unreadable subfolder are `AllUnreadable` naming it. Neither is ever reported as an empty folder.

### BHV-BACKUP-287 — Every file held open is all unreadable
- **Test:** `BackupEngineTests.When_every_file_is_held_open_the_backup_fails_as_all_unreadable_and_the_archive_folder_holds_nothing` (Core tests, Windows lock)
- **Why it matters:** An archive with no file in it would look like a backup. The result is `Failed(AllUnreadable)` with the skipped paths and the archive folder is as it was.

### BHV-BACKUP-288 — An overlap fails before anything is written, swept or reported
- **Test:** `BackupEngineTests.A_save_folder_inside_the_backup_root_fails_before_any_write_sweep_or_progress` and `A_save_folder_that_contains_the_backup_root_fails_as_well` (Core tests)
- **Why it matters:** CAT-03. The overlap check is the first step: a stale staging file is not swept, no folder is created and no progress report is made.

### BHV-BACKUP-289 — The sweep removes this game's stale staging files only
- **Test:** `BackupEngineTests.A_stale_staging_file_in_the_games_own_folder_is_removed_and_another_games_is_left_alone` (Core tests)
- **Why it matters:** A killed process leaves its staging file (`.<32 hex>.zip.tmp`, BHV-BACKUP-343). The next create removes them in the game's own folder, and never touches another game's folder, a real archive or a foreign `*.zip.tmp`.

### BHV-BACKUP-290 — A name collision takes the next sequence, to a limit
- **Test:** `BackupEngineTests.A_taken_name_moves_on_to_the_next_collision_number_and_never_replaces_the_existing_file` and `When_the_bare_name_and_one_to_one_hundred_are_all_taken_the_backup_fails_and_deletes_its_staging_file` (Core tests)
- **Why it matters:** `PublishNew` fails on an existing name, so a verified archive never replaces another (BAK-03). The ladder is the bare name, then `-1` to `-100`; after that the result is `RenameLimitReached` and the staging file is deleted.

### BHV-BACKUP-291 — The archive name is taken after verification
- **Test:** `BackupEngineTests.The_archive_name_is_taken_after_verification_not_before` (Core tests)
- **Why it matters:** BHV-BACKUP-023. A long pack and verify must not stamp the archive with a time older than the files it holds. The test advances the clock inside a Verifying report and expects the later name.

### BHV-BACKUP-292 — An archive that fails verification is deleted and nothing is published
- **Test:** `BackupEngineTests.An_archive_that_fails_verification_is_deleted_and_nothing_is_published` (Core tests)
- **Why it matters:** Only a verified archive gets an archive name. A damaged staging file ends as `Failed(VerificationFailed)` with the verifier's reason in the detail and the archive folder holds no `.zip` and no staging file.

### BHV-BACKUP-293 — A cancel before anything exists returns Cancelled
- **Test:** `BackupEngineTests.A_token_that_is_cancelled_before_the_call_returns_cancelled_and_touches_nothing` (Core tests)
- **Why it matters:** A cancel is an outcome, not an exception, and nothing is written.

### BHV-BACKUP-294 — A crash, an I/O error or a cancel at any counted call leaves no unverified archive
- **Test:** `BackupEngineFaultTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_cleans_up`, `An_io_error_at_any_counted_call_fails_or_completes_without_publishing_anything_unverified` and `A_cancel_after_any_counted_call_returns_cancelled_with_nothing_new_or_a_complete_verified_archive` (Core tests)
- **Why it matters:** CONT-08. The create path makes four counted calls (sweep delete, create directory, create archive, publish new). After a fault at any of them the earlier archive is byte-identical, every `*.zip` present verifies, a cancelled run leaves no staging file, and the next clean run succeeds and leaves no `*.zip.tmp`. A stale file that cannot be swept does not stop the backup.

### BHV-BACKUP-295 — A caller that accepts no partial archive gets none
- **Test:** `BackupEngineTests.A_caller_that_accepts_no_partial_archive_stops_before_any_write_when_a_folder_is_unreadable` and `A_caller_that_accepts_no_partial_archive_publishes_none_when_a_file_is_skipped_at_pack_time` (Core tests, Windows)
- **Why it matters:** OD20. The restore safety copy is never partial (`AllowPartial` false): an unreadable file stops the backup before any write, and a file skipped at pack time deletes the staging file, both with `SaveFilesUnreadable` naming the file.

### BHV-BACKUP-296 — An unusable backup root is a result naming it
- **Test:** `BackupEngineTests.A_file_where_the_archive_folder_belongs_is_a_backup_root_that_cannot_be_used`, `A_catalog_with_no_backup_root_fails_as_unavailable_and_names_the_catalog` and `A_save_template_that_does_not_expand_fails_with_the_path_error_and_writes_nothing` (Core tests)
- **Why it matters:** Nothing throws across the boundary. A file in the place of the archive folder, no root at all and an unexpandable template each end as a typed failure.

### BHV-BACKUP-297 — The same volume is honoured and a backup is never a pre-restore archive
- **Test:** `BackupEngineTests.A_backup_root_on_the_save_folders_own_volume_is_accepted_and_no_archive_is_ever_named_pre_restore` (Core tests)
- **Why it matters:** The destination is whatever the user chose; no rule refuses it by volume. The create path names `Complete` or `Partial` and never `-pre-restore`.

### BHV-BACKUP-298 — Progress is throttled by time and by byte step, and a phase end is stated
- **Test:** `ProgressTests.With_steps_a_report_is_forwarded_once_the_bytes_advanced_by_a_step_although_the_interval_has_not_passed`, `ProgressTests.A_step_is_measured_per_phase_and_a_phase_change_still_forwards`, `ProgressTests.A_phase_end_is_forwarded_inside_the_interval_and_with_no_byte_advance`, `ProgressTests.A_phase_end_is_forwarded_without_steps_and_as_the_first_report`, `ProgressTests.The_next_step_is_measured_from_a_phase_end`, `ProgressTests.Zero_steps_behave_exactly_as_the_three_argument_constructor` and `ProgressTests.An_unknown_total_with_steps_forwards_only_by_the_existing_rules` (Core tests)
- **Why it matters:** Decision D-P1. A time-only throttle drops nearly every report of a fast pack. A producer may ask for a byte step (`stepsPerPhase`): a report is also forwarded when the bytes advanced by one step of the total, which bounds a phase to about `stepsPerPhase` reports. The producer states a phase end with `ReportPhaseEnd`; nothing is inferred from the byte counts. Zero steps behave as before, so every earlier throttle row is unchanged. See [Threading and progress](../concepts/threading-and-progress.md).

### BHV-BACKUP-299 — A 5 MB single-file backup reports a moving bar that ends at the total
- **Test:** `BackupEngineTests.A_five_megabyte_file_reports_at_least_four_monotonic_packing_steps_ending_at_the_total_and_one_final_publishing_report` (Core tests)
- **Why it matters:** The engine uses a 100 ms interval and 16 steps. One 5 MB file gives between 4 and 24 Packing reports, monotonic, ending at the packed total; the phases arrive in order and exactly one report, the Publishing one, is final.

### BHV-BACKUP-300 — An unchanged game is reused and nothing is written
- **Test:** `ReuseTests.An_unchanged_game_is_reused_with_the_same_archive_and_nothing_is_written` (Core tests)
- **Why it matters:** BAK-06, OD8; the acceptance side is BHV-BACKUP-034 in [Backup archive](backup-archive.md). A second backup of unchanged saves returns `Reused` with the existing archive, writes no new file and makes no counted mutation. The decision is full SHA-256 equality of every live file with the newest archive's manifest, and only after that archive's payload was read back and verified.

### BHV-BACKUP-301 — Same length and time with other content is a new archive, and hashing stops at the first mismatch
- **Test:** `ReuseTests.A_file_with_the_same_length_and_time_but_other_content_is_a_new_archive_and_hashing_stops_at_the_first_mismatch` (Core tests)
- **Why it matters:** OD18. Length and time never prove "unchanged". A file edited to the same length with its time put back is found by its hash, and the fill stops there: one live open when the first file in path order differs, three when the last one does.

### BHV-BACKUP-302 — A structural change is proven with no live file read
- **Test:** `ReuseTests.A_structural_change_is_a_new_archive_and_no_live_file_is_read_to_prove_it` (Core tests, five cases)
- **Why it matters:** An added, removed or resized file, or an added or removed empty folder, shows "changed" from the walk and the manifest alone. The row counts live-file opens through the fault seam and expects exactly 0.

### BHV-BACKUP-303 — A new time with the same content is reused and remembered
- **Test:** `ReuseTests.A_file_with_a_new_time_and_the_same_content_is_reused_and_the_proof_is_remembered_for_the_session` (Core tests)
- **Why it matters:** BAK-10, OD24. A touched file is hashed (metadata never proves "unchanged"), found equal and reused. The proof is kept under the new time, and the walk from before the touch is a different key.

### BHV-BACKUP-304 — Only the newest complete v2 archive is a candidate (decision D-R1)
- **Test:** `ReuseTests.Only_the_newest_complete_v2_archive_is_a_candidate_so_any_other_newest_archive_leads_to_a_new_one` (Core tests, five cases: `-partial`, a legacy archive, a broken manifest, a renamed `.zip`, a `-pre-restore` archive)
- **Why it matters:** An older complete archive behind a newer `-partial` one is not reused: that would leave the newest archive partial, status would keep saying so and "back up all changed" would loop. Writing a new complete archive ends that state. Every one of these leaves the newer file byte-identical. D-R1 is reversible: searching back for the newest complete v2 archive is a one-condition change in `TryReuseAsync`.

### BHV-BACKUP-305 — A matching manifest over a corrupt payload is never reused and never deleted
- **Test:** `ReuseTests.A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept` (Core tests)
- **Why it matters:** v2.0 acceptance case 1, T-04-22. The manifest is a claim until the payload is read back. One flipped payload byte with the manifest untouched makes the live hashes match and the verification fail, so a new archive is written and the damaged one stays on disk, byte-identical, for the user to decide about. Nothing is remembered.

### BHV-BACKUP-306 — A live file that cannot be read is never reused
- **Test:** `ReuseTests.A_live_file_that_cannot_be_read_is_never_reused_and_the_new_archive_is_partial` (Core tests, Windows lock)
- **Why it matters:** Equality is never claimed over data that was not read. A file held open without sharing fails the hash step, the create path runs and writes a `-partial` archive naming it.

### BHV-BACKUP-307 — "Back up anyway" skips only the reuse decision
- **Test:** `ReuseTests.Back_up_anyway_writes_a_new_archive_for_an_unchanged_game` and `Back_up_anyway_still_verifies_the_new_archive_before_publishing_it` (Core tests)
- **Why it matters:** BAK-07. `EnsureBackupOptions.ForBackupAnyway` (AllowReuse false) writes a new archive for an unchanged game, and a damaged staging file still ends as `Failed(VerificationFailed)` with nothing published. The row-menu entry and its text are Phase 7; the exact meaning of the option is an owner assumption recorded in the plan.

### BHV-BACKUP-308 — A cancel while hashing returns Cancelled and writes nothing
- **Test:** `ReuseTests.A_cancel_while_hashing_returns_cancelled_and_writes_nothing` (Core tests)
- **Why it matters:** A large save set can take a while to hash, and an online-only OneDrive file is downloaded by the read (OD18, accepted). The cancel is an outcome: no new archive, no staging file, nothing remembered.

### BHV-BACKUP-309 — Reuse reports hashing and then verifying progress
- **Test:** `ReuseTests.Reuse_reports_hashing_and_then_verifying_progress_that_ends_at_the_totals_and_no_packing` (Core tests)
- **Why it matters:** The wait for a "nothing changed" answer is two reads, so both are shown through the operation's throttle: Walking, Hashing and Verifying in that order, each monotonic and ending at its total, with no Packing and no final Publishing report.

### BHV-BACKUP-310 — A reused result carries the notes of the walk
- **Test:** `ReuseTests.A_reused_result_carries_the_notes_of_the_walk` (Core tests)
- **Why it matters:** BAK-05. A left-out `.savegamebunker` folder is told on every backup, including one that wrote nothing.

### BHV-BACKUP-311 — Only a reuse by content enters the memory of proofs
- **Test:** `ReuseTests.Only_a_reuse_by_content_is_remembered_and_no_other_result_enters_the_cache` (Core tests)
- **Why it matters:** BAK-10. `Created`, `NothingToProtect`, `Failed` and a changed game leave the cache empty, and so does a cancel that arrives after the content was proven equal but before the archive was read back. Only the finished `Reused` of a game with a changed file time remembers (an untouched one needs no proof and writes nothing), so a hit always means "equal by content".

### BHV-BACKUP-312 — A remembered proof matches the same archive and the same live set
- **Test:** `ProvenEqualCacheTests.A_remembered_proof_matches_the_same_game_archive_and_live_set` and `Nothing_is_proven_before_a_proof_is_remembered` (Core tests)
- **Why it matters:** OD24. Status asks the memory before it reads anything. One proof is kept per game and archive, also for the next launch (BHV-BACKUP-357).

### BHV-BACKUP-313 — A changed live set or archive is a miss
- **Test:** `ProvenEqualCacheTests.A_live_set_that_differs_in_any_file_or_folder_is_not_proven` (seven cases) and `A_different_archive_or_game_is_not_proven` (four cases) (Core tests)
- **Why it matters:** The key is the game, the archive (path, size and moment) and, for the live set, every file's path, length and last write time plus every empty folder. A miss costs one re-check; a false hit would say "backed up" about files that changed.

### BHV-BACKUP-314 — Paths are keyed the way Windows compares them
- **Test:** `ProvenEqualCacheTests.A_case_only_respelling_of_the_same_live_set_hits_the_remembered_proof` and `An_nfc_and_nfd_spelling_are_two_keys_because_they_are_two_names` (Core tests)
- **Why it matters:** `WindowsPathComparer` treats a case-only respelling as the same name and an NFC/NFD respelling as another one, so the cache does too (through its internal `Canonical`, the name in upper case); otherwise a walk that spells a name in a different case would never hit.

### BHV-BACKUP-315 — A newer proof for the same archive replaces the older one
- **Test:** `ProvenEqualCacheTests.A_newer_proof_for_the_same_archive_replaces_the_older_one` (Core tests)
- **Why it matters:** The cache holds the latest proven live set per game and archive, so it cannot grow with every touched file and an older live set is not vouched for after a newer one was proven.

### BHV-BACKUP-357 — A content proof outlives the session
- **Test:** `ProvenEqualCacheTests.A_proof_is_still_known_after_a_restart_and_its_file_names_no_game_and_no_path`, `ProvenEqualCacheTests.A_damaged_file_proves_nothing_and_the_next_proof_replaces_it`, `ProvenEqualCacheTests.A_file_that_cannot_be_written_leaves_the_proof_to_the_session` and `ProvenEqualCacheTests.The_oldest_proof_goes_when_the_file_is_full` (Core tests)
- **Why it matters:** Owner decision 2026-12-24, which changes OD24. A game whose files a sync client only touched read "Changed" at every start and came up in the reminder, although Back up had nothing to write. The proofs are kept in `%LOCALAPPDATA%\SavegameBunker\proven-equal.txt`: per game and archive one line of two SHA-256 values, no name and no path, at most 1000. The key still holds every length and last write time, so a changed file is a miss. A missing, damaged or unwritable file costs one re-check and is never reported.

### BHV-BACKUP-335 — A game that is not in the catalog is a failed result, never a throw
- **Test:** `BackupEngineTests.A_game_that_is_not_in_the_catalog_fails_with_GameNotInCatalog_instead_of_throwing_and_creates_nothing` (Core tests)
- **Why it matters:** WR-06, owner decision 2026-12-11. `IBackupEngine` never throws across its boundary, and a row that outlives a catalog reload (or a damaged entry the load dropped) would otherwise surface an `ArgumentException` on the UI thread from inside a command's task. The result is `Failed(GameNotInCatalog)` carrying the game id, and no backup folder is created. `LayoutChecker` keeps its throw for the same case, because its callers resolve the game first.

### BHV-BACKUP-336 — Names that differ only in normalization form are two files, and both are backed up
- **Test:** `SnapshotWalkerTests.Two_names_that_differ_only_in_normalization_form_are_two_files_and_both_are_listed`, `BackupEngineTests.Two_save_files_whose_names_differ_only_in_normalization_form_are_both_packed_and_the_archive_is_complete_and_verifies`, `ArchiveVerifierTests.A_legacy_archive_holding_the_nfc_and_the_nfd_spelling_verifies_because_they_are_two_files` and `A_v2_archive_holding_the_nfc_and_the_nfd_spelling_verifies_against_its_manifest`, `ManifestTests.Two_names_that_differ_only_in_normalization_form_are_two_files_and_both_are_accepted`, `DiffTests.An_NFC_and_an_NFD_spelling_are_two_paths_because_NTFS_keeps_both_names` (Core tests; the walker and engine rows skip with `platform: case-sensitive-fs` on a file system that folds the forms)
- **Why it matters:** WR-07, owner decision 2026-12-11 (amends ARCH-07, recorded in `docs/DECISIONS.md`). NTFS stores UTF-16 names and folds case only, so `é` (U+00E9) and `e` plus U+0301 are two files that both extract. `WindowsPathComparer` used to fold them into one name, so the walker reported the second as unreadable `Other`, the game was always `-partial` and a restore of it could never start. The rule is now one for every duplicate check, ordinal and ignoring case, so the pair is packed, the archive is complete and verifies, and its manifest and status comparison keep both names. A case pair still collides (BHV-BACKUP-228) and every other untrusted-archive check is unchanged.

### BHV-BACKUP-340 — A failed verification names the archive folder and keeps the verifier's cause
- **Test:** `BackupEngineTests.A_failed_verification_names_the_archive_folder_and_keeps_the_verifiers_cause` (Core tests)
- **Why it matters:** Review finding IN-05. `VerificationFailed` carried the staging file's name, a hidden `.<guid>.zip.tmp` the user never saw, and the verifier's code only inside the log text, so a scanner holding the new file read the same as a damaged archive. The argument is now the game's archive folder, and `OperationError.Cause` holds the verifier's own `ErrorCode` (locked, corrupt, unreadable) for a view to word; `Detail` still holds the reason for the log. The relocator's `VerificationFailed` (BHV-BACKUP-327) carries the same cause. No text changed: wording the causes apart is Phase 7.

### BHV-BACKUP-359 — A v1 backup with a stale list never stands in for the saves
- **Test:** `ReuseTests.A_v1_backup_with_a_stale_list_never_stands_in_for_the_saves` (Core tests; the archive's files equal its list and the saves by content, and only the time of one save is newer than the list)
- **Why it matters:** D-04. A backup that was never checked against a list could otherwise stand in for the current saves. The reuse decision reads the list the way the status does (`ArchiveStore.ReadFittingManifestAsync`), so "Back up" writes a new archive instead of answering "already backed up", the game reads up to date afterwards, and the old archive stays byte-identical. Without that rule the row never settled: "Back up" reused the archive the status passes over. A restore's safety copy goes the same way ([BHV-RESTORE-156](restore-limits.md)).

### BHV-BACKUP-361 — A backup is measured against the limits restore refuses, counted the same way
- **Test:** `RestoreArchiveInspectorTests.A_backup_warns_about_the_count_of_files_and_empty_folders_the_inspector_refuses` and `A_backup_warns_about_the_size_the_inspector_refuses` (Core tests; exactly at each limit and one above it)
- **Why it matters:** Owner decision 2026-12-29: a backup too large to be restored gets a warning. A warning that counted differently from the refusal would be silent about an archive the app will not restore, or alarm about one it will. The numbers are the constants of `RestoreArchiveInspector`; the list of files a backup writes is measured (files, empty folders as folder entries, bytes), and "more than" is the rule on both sides ([restore limits](restore-limits.md)).

### BHV-BACKUP-362 — A backup over a restore limit is written and verified, and its result says so
- **Test:** `BackupEngineTests.A_backup_over_a_restore_limit_is_written_and_verified_and_its_result_says_so` and `An_unchanged_game_and_a_partial_backup_over_a_restore_limit_say_so_too` (Core tests, with lowered limits)
- **Why it matters:** It is a warning, never a refusal and never a question: the archive is the same as below the limit. `Created`, `Partial` and `Reused` carry the limits in `OverRestoreLimits`; an unchanged game says it too, from the manifest the reuse decision has read anyway. The safety copy of a restore is such a result as well, and the restore carries its limits on ([BHV-RESTORE-163](restore-limits.md)).

### BHV-BACKUP-363 — A complete v2 archive is still reused, whatever the times of its saves say
- **Test:** `ReuseTests.A_v2_archive_is_reused_whatever_the_times_of_its_saves_say` (Core tests; save times from an hour before the backup to a year after it, to the second and the odd second) and `RestoreStaleManifestTests.The_backup_a_restore_came_from_is_still_reused_afterwards` (Core tests)
- **Why it matters:** A v2 archive of files at the top of the save folder has the shape of a v1 one: no folder entry, the files of a folder first. Only the times keep it from being taken for a stale v1 backup: the list entry carries the time the backup began, and a save that was newer than that then is no sign of play. Without this every such game would get a new archive on every "Back up". One rare case remains, as in the status: in the repeated hour after summer time ends, a save written in the first pass can carry later wall-clock digits than the list; that costs one more archive.

### BHV-BACKUP-365 — A file that opens but cannot be read is left out and named
- **Test:** `ArchiveWriterTests.A_file_that_opens_but_cannot_be_read_is_left_out_and_named_and_the_others_are_archived` (Core tests, Windows; two files with a locked byte range)
- **Why it matters:** BAK-08. A program can share a file and still lock a part of it, a disk can have a bad sector, and a cloud file can fail to arrive after the open. The whole backup used to fail and to blame the hidden staging file. The half entry cannot be taken out of a ZIP, so `ArchiveWriter` writes the staging file again without that file, which is then listed as unreadable like one that could not be opened (BHV-BACKUP-262). Each turn has one file less, so it ends. A safety copy made this way still stops the restore.
