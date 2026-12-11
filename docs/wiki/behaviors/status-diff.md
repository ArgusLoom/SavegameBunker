---
type: behavior
description: "The v2 status rules that run on snapshots: Diff.Compare over manifest and live files, the pure BackupNeed rule, bulk targets and outcomes and the oversize limit, with three recorded owner assumptions"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
---

# Status diff and need rules

Entries for the v2 status rules that are pure functions of in-memory values: `Diff.Compare` (BAK-09), the "needs a
backup" rule and the bulk-run rules built on it (BAK-14), and the oversize limit. The v1 mtime verdict lives on
[Status comparison](status-comparison.md) and runs unchanged on v2 as `LegacyComparer`, for archives that carry no
manifest. The tests hold the behaviour; this page maps each ID to its test and does not restate the assertions.

Three owner assumptions are recorded here, each conservative and one line to change if the owner decides otherwise.
A1: a v2 manifest is compared with exact times (`DiffOptions.ManifestMetadata`, tolerance zero), because a false alarm
costs one Backup press and a false "up to date" costs a save. A8: a game whose data was not fully read
(`NotFullyChecked`) counts as needing a backup, so a bulk run never skips it. A11: `Diff` compares empty directories as
well as files, because a restore of the archive would not reproduce a folder only the live side has.

### BHV-STATUS-101 — Content level ignores the write time
- **Test:** `DiffTests.Content_level_ignores_the_write_time_and_compares_hashes_case_insensitively` (Core tests)
- **Why it matters:** Skip decisions use content only; a time stamp that moved without the bytes changing must not cause a rewrite, and the hex spelling of a hash must not matter.

### BHV-STATUS-102 — A length difference is modified at either level
- **Test:** `DiffTests.A_length_difference_is_modified_at_either_level_without_needing_a_hash` (Core tests)
- **Why it matters:** A different length is different content whatever the hash state, so no hash is needed to say so and the result stays determinate.

### BHV-STATUS-103 — A missing hash is indeterminate, never equal
- **Test:** `DiffTests.A_missing_hash_at_content_level_is_indeterminate_never_equal` (Core tests)
- **Why it matters:** Equality is never claimed over content that was not hashed; the file is neither unchanged nor modified, so a skip decision cannot rest on it.

### BHV-STATUS-104 — Metadata level has a time tolerance
- **Test:** `DiffTests.Metadata_level_treats_a_time_difference_within_the_tolerance_as_equal_and_one_tick_beyond_as_modified` (Core tests)
- **Why it matters:** A v1 archive's times come from ZIP entries with two-second resolution, so the legacy preset forgives two seconds and not one tick more.

### BHV-STATUS-105 — The manifest preset compares times exactly
- **Test:** `DiffTests.The_manifest_preset_compares_times_exactly_so_one_tick_is_modified` (Core tests)
- **Why it matters:** Assumption A1: a false alarm is preferred to a false "up to date".

### BHV-STATUS-106 — A case-only rename or an NFC/NFD pair is the same path
- **Test:** `DiffTests.A_case_only_rename_or_an_NFC_NFD_pair_is_the_same_path_never_added_and_removed` (Core tests)
- **Why it matters:** Paths are keyed with the Windows path comparer, so a spelling difference cannot pose as an extra and a missing file. The rows run on the Linux leg too, which proves the comparer and not the file system.

### BHV-STATUS-107 — An empty directory on one side only is added or removed
- **Test:** `DiffTests.An_empty_directory_on_one_side_only_counts_as_added_or_removed` (Core tests)
- **Why it matters:** Assumption A11: a restore would not reproduce a folder that only the live side has, so status calls it a change.

### BHV-STATUS-108 — An unreadable live path makes the result indeterminate
- **Test:** `DiffTests.Any_unreadable_live_path_makes_the_result_indeterminate_even_when_everything_else_is_equal` (Core tests)
- **Why it matters:** Access denied is not unchanged: status shows "not fully checked" instead of "up to date" over data it could not read.

### BHV-STATUS-109 — Two empty snapshots are equal, an unreadable-only live one never is
- **Test:** `DiffTests.Two_snapshots_with_nothing_in_them_are_equal_but_a_live_snapshot_with_only_an_unreadable_path_never_is` (Core tests)
- **Why it matters:** Emptiness and unreadability are different facts; a folder whose only content sits behind a denied path is not an empty one.

### BHV-STATUS-110 — A missing live folder shows every baseline file as removed
- **Test:** `DiffTests.A_missing_live_folder_shows_every_baseline_file_as_removed` (Core tests)
- **Why it matters:** A save folder that vanished is a change against a backup that holds files, not an equal state.

### BHV-STATUS-111 — Which verdicts need a backup
- **Test:** `BackupNeedTests.A_game_needs_a_backup_when_it_changed_was_never_backed_up_has_a_partial_newest_or_was_not_fully_checked` (Core tests)
- **Why it matters:** One rule for the bulk run, the startup prompt and the space advisory. Assumption A8 adds `NotFullyChecked` to the v1 set, so a game whose data was not fully read is never skipped.

### BHV-STATUS-112 — A newest partial archive needs a backup despite an older complete one
- **Test:** `BackupNeedTests.A_newest_partial_archive_needs_a_backup_even_when_an_older_complete_archive_exists` (Core tests)
- **Why it matters:** A partial archive misses files, so the newest archive decides and the game is not up to date (BAK-14).

### BHV-STATUS-113 — Changed targets keep row order and drop busy rows
- **Test:** `BackupNeedTests.Changed_targets_keep_row_order_include_not_fully_checked_and_drop_busy_and_unneeded_rows` (Core tests)
- **Why it matters:** A row already on its own backup or restore is never claimed twice, and the run follows the order the user sees.

### BHV-STATUS-114 — Selected targets keep row order and drop busy rows
- **Test:** `BackupNeedTests.Selected_targets_keep_row_order_and_drop_busy_rows_whatever_the_verdict` (Core tests)
- **Why it matters:** A ticked game is an explicit choice, so the verdict does not filter it; only a busy row is dropped.

### BHV-STATUS-115 — A bulk backup closes as single, all or partial failure
- **Test:** `BackupNeedTests.A_bulk_backup_closes_as_single_all_or_partial_failure` (Core tests)
- **Why it matters:** Core returns the kind, the counts and the names; Phase 7 turns them into text.

### BHV-STATUS-116 — A bulk restore can be cancelled and a failure wins over a decline
- **Test:** `BackupNeedTests.A_bulk_restore_is_cancelled_when_nothing_was_restored_and_a_failure_wins_over_a_decline` (Core tests)
- **Why it matters:** A run that restored nothing and failed nothing reads as cancelled, and a run with a declined game never claims "all".

### BHV-STATUS-117 — Oversized only strictly above a limit
- **Test:** `BackupNeedTests.A_save_set_is_oversized_only_strictly_above_either_limit` (Core tests)
- **Why it matters:** The limits are 20,000 files and 5 GiB as in v1, and a set exactly at either limit is not flagged (BHV-STATUS-026 holds the same rule through the driver).
