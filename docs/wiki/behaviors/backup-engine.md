---
type: behavior
description: "The v2 backup engine's own behaviours: the archive manifest (round trip, fail-closed refusals, size cap, deterministic bytes, no archive kind), the metadata-only walk of a save folder, the exception classifier and the SHA-256 hasher"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
---

# Backup engine

Entries for the v2 backup engine as it is built in phase 4, in the order the plans land them. BHV-BACKUP-201 to 208 are the
manifest format (BAK-01); the shape itself is on [Archive manifest](../concepts/archive-manifest.md). BHV-BACKUP-220 to 237 are the
readers every action shares: the walk, the exception classifier, the hasher and the free-space figure. The tests hold the
behaviour and this page maps each ID to its test. Later plans add BHV-BACKUP-238 to 319 here. The v1 archive behaviours
stay on [Backup archive](backup-archive.md).

### BHV-BACKUP-201 — A snapshot survives the manifest round trip
- **Test:** `ManifestTests.A_snapshot_survives_manifest_serialization_and_parsing_with_content_level_equality` (Core tests)
- **Why it matters:** The manifest is the record of what an archive holds, so reuse and status compare it with a live folder through `Diff.Compare`; if a snapshot did not come back equal at content level, every later comparison would be wrong.

### BHV-BACKUP-202 — A malformed, unsupported or hostile manifest is refused
- **Test:** `ManifestTests.A_manifest_that_is_malformed_unsupported_or_hostile_is_refused_and_never_throws` (Core tests, one row per refusal)
- **Why it matters:** A manifest inside an archive is untrusted input. Traversal and reserved names, duplicate spellings of one file, bad hashes, lengths and times, an unknown version and a completeness flag that contradicts the skipped list are all refused with `ArchiveManifestInvalid`, and the parser never throws. The duplicate rows include an NFC/NFD pair, so they hold on Linux too.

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
- **Why it matters:** One denied folder costs only itself, and a save folder whose files all sit in such a folder is not empty (MILESTONE-CONTEXT section 5, acceptance case 2).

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

### BHV-BACKUP-232 — A subset fill leaves the other hashes alone
- **Test:** `HasherTests.Fill_with_an_only_subset_hashes_just_those_paths_and_leaves_the_rest_null` (Core tests)
- **Why it matters:** Reuse can verify only the files whose metadata changed; the subset is matched with the Windows path comparer.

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
