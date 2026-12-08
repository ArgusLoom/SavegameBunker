---
type: behavior
description: "What the status scan reports about a save folder: found, no saves or path error, its counts and write time, skipped paths, and the size warning"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/SaveStatusScanner.cs@v1.0.2
  - src/SavegameBunker/Models/SaveStatus.cs@v1.0.2
  - tests/SavegameBunker.Tests/SaveStatusScannerTests.cs@v1.0.2
  - SPEC.md#2-save-status-and-backup-comparison
---

# Save status scan

Entries for the read-only scan that the status row and the startup reminder start from: does the save folder exist, how
many files and bytes does it hold, when was it last written, and what could not be read. The tests hold the behaviour;
this page maps each ID to its test and does not restate the Given/When/Then. What the scan's result is compared with is on
[Status comparison](status-comparison.md).

The driver reports a scan as part of `StatusOutcome` (`GetStatusAsync`): the kind (`Found`, `NoSaves`, `PathError`), the
file count, the total size, the newest write time, the oversized flag and the skipped paths. It does what the status
sweep does: it scans with the backup folder, so this app's own archives are never counted as saves, then lists the archives
only when the backup folder is reachable, then compares. Free text is not part of the contract, so the scan's explanation of
a path error is not carried; the kind already says what the user has to fix. The one v1 assertion that read it (the error
text is not null) therefore has no counterpart in BHV-STATUS-023; it was implied by the kind, because v1 builds a path
error only together with a text. A template the resolver rejects is a
configuration mistake and must never read as the unremarkable "no saves yet" (BHV-STATUS-023). Every save folder is built
inside the test's own world; no real save folder is read.

Skipped paths are the unreadable subtrees the scan walked past, relative to the save folder, with `"."` for the folder
itself. They are the same paths a backup of this folder reports, which is what keeps the status row from looking more
complete than the backup is (BHV-STATUS-028 to 031). v1 words a long list as "a, b, c, d, e, and 2 more"; that wording is
a presentation detail of the message and is listed in `unmapped-v1-tests.md`. Links are never followed, so a junction that
points back at its own parent cannot make the walk loop (BHV-STATUS-025). Tests that need an unreadable folder or a junction
skip with a `platform:` reason when the machine cannot build one.

### BHV-STATUS-019 — A folder with three files reports their count, total size and newest write time
- **Test:** `StatusContract.A_directory_holding_three_files_reports_found_with_their_total_size_and_newest_write_time` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_directory_holding_three_files_reports_found_with_their_total_size_and_newest_write_time@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the row reports file count, total size and the newest modification time inside the folder.

### BHV-STATUS-020 — Files in nested subfolders are counted
- **Test:** `StatusContract.Files_in_nested_subdirectories_are_included_in_the_totals` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.Files_in_nested_subdirectories_are_included_in_the_totals@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the scan counts what a backup of the folder would archive.

### BHV-STATUS-021 — A folder that does not exist reports no saves with zero counts
- **Test:** `StatusContract.A_resolved_directory_that_does_not_exist_reports_no_saves_with_zero_counts` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_resolved_directory_that_does_not_exist_reports_no_saves_with_zero_counts@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a game with no save folder yet is a normal state.

### BHV-STATUS-022 — An empty folder reports no saves with zero counts
- **Test:** `StatusContract.A_resolved_directory_that_exists_but_is_empty_reports_no_saves_with_zero_counts` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_resolved_directory_that_exists_but_is_empty_reports_no_saves_with_zero_counts@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a folder with nothing in it has nothing to protect.

### BHV-STATUS-023 — A template the resolver rejects is a path error, never no saves
- **Test:** `StatusContract.A_template_the_resolver_rejects_reports_a_path_error_and_never_no_saves` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_template_the_resolver_rejects_reports_a_path_error_and_never_no_saves@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the two states read as opposite next steps, so collapsing them would hide the one that needs action.

### BHV-STATUS-024 — A subfolder that cannot be listed does not hide the files that can be read
- **Test:** `StatusContract.A_subdirectory_the_process_cannot_enumerate_still_reports_the_files_it_could_read` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_subdirectory_the_process_cannot_enumerate_still_reports_the_files_it_could_read@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): an unreadable subtree is not a failure of the whole scan, and the next entries make sure it is not hidden either.

### BHV-STATUS-025 — A junction pointing back at its parent is not followed
- **Test:** `StatusContract.A_self_referencing_directory_junction_is_not_followed_so_the_walk_terminates` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_self_referencing_directory_junction_is_not_followed_so_the_walk_terminates@v1.0.2`
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): a loop in the save folder must end the walk, not hang the sweep.

### BHV-STATUS-026 — The size warning needs strictly more than the limit
- **Test:** `StatusContract.Oversized_thresholds_are_strictly_greater_than_not_greater_or_equal` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.Oversized_thresholds_are_strictly_greater_than_not_greater_or_equal@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the unusually-large warning fires above 20,000 files or above 5 GiB, and a save set exactly at a limit is not flagged. The test asks the driver's pure `IsOversized` member, so it needs no 5 GiB file.

### BHV-STATUS-027 — Scanning an unchanged folder twice gives equal results
- **Test:** `StatusContract.Scanning_the_same_unchanged_directory_twice_returns_equal_results` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.Scanning_the_same_unchanged_directory_twice_returns_equal_results@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): the scan only reads, so repeating it cannot change what it finds.

### BHV-STATUS-028 — An unreadable subfolder is reported as a skipped path next to the readable totals
- **Test:** `StatusContract.An_unreadable_subdirectory_is_reported_as_a_skipped_path_alongside_the_readable_totals` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.An_unreadable_subdirectory_is_reported_as_a_skipped_path_alongside_the_readable_totals@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the row never looks more complete than it is, and it names the same paths a backup of this folder would skip.

### BHV-STATUS-029 — A fully readable folder reports no skipped paths
- **Test:** `StatusContract.A_fully_readable_directory_reports_no_skipped_paths` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.A_fully_readable_directory_reports_no_skipped_paths@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a complete scan carries no warning.

### BHV-STATUS-030 — Scanning twice names the same unreadable path both times
- **Test:** `StatusContract.Scanning_twice_reports_the_same_unreadable_path_both_times` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.Scanning_twice_reports_the_same_unreadable_path_both_times@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the warning is a fact about the folder, not about one scan.

### BHV-STATUS-031 — An unreadable save folder root reports no saves with the folder itself as the skipped path
- **Test:** `StatusContract.An_unreadable_save_folder_root_reports_no_saves_with_the_root_as_the_skipped_path` (acceptance suite)
- **Ported from:** `SaveStatusScannerTests.An_unreadable_save_folder_root_reports_no_saves_with_the_root_as_the_skipped_path@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a folder the user cannot read must surface as a skipped `"."` and not vanish into an unremarkable "no saves".
