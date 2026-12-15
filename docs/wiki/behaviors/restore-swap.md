---
type: behavior
description: "Restore's extract, verify and swap stages seen as observable state after each failure point, the leftovers of an earlier run, and the three progress steps"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L7-L21@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L138-L240@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L312-L352@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L77-L96@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L328-L354@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L386-L755@v1.0.2
  - SPEC.md#4-restore
  - docs/DECISIONS.md#backup-and-restore
---

# Restore swap

Entries for the part of a restore that replaces the save folder: extract into a sibling of the save folder, verify the
extraction against the archive, move the old folder aside, move the new one in. The order is the safety argument of the
app's only destructive operation ([Restore ordering](../invariants/restore-ordering.md)) and is never reordered or
short-circuited by an assertion or a driver. Each failure test asserts observable state after the step it breaks: the
save folder is byte-identical to what it was, no staging folder is left beside it, and the result carries a
`RestoreFailureCode`. The step before the swap, the safety copy and the question, has its own page,
[Restore safety backup](restore-safety-backup.md); what restore refuses before it writes anything is in
[Restore limits](restore-limits.md).

How the tests see a restore: `IRestoreDriver.RestoreAsync` returns a `RestoreOutcome` whose `Kind` is `Restored`,
`Declined`, `Cancelled` or `Failed`, with `Failure`, `Subject` (what the failure names) and `Detail` (the cause it
gives). Failure wording is v1 prose and is not part of the contract; the v1 driver maps it through a table that fails
closed on text it does not know. v1 reports a leftover folder nowhere, so the v1 driver never returns
`RestoreWarningKind.LeftoverFolder`; a later engine may.

The sibling folders keep the names v1 gave them: `<saveDir>.savegamebunker-restore-tmp-<guid>` for the extraction and
`<saveDir>.savegamebunker-restore-old-<guid>` for the folder moved aside. Both are what a later engine meets as leftovers
of a v1 run, which is why the leftover tests seed exactly these names.

### BHV-RESTORE-001 — A backup round-trips through restore
- **Test:** `RestoreContract.Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): a restore replaces the folder wholesale, so a file added after the backup is gone and every archived file, nested ones included, is back.

### BHV-RESTORE-011 — An archive holding a zero-byte file round-trips and verifies
- **Test:** `RestoreContract.An_archive_containing_a_zero_byte_file_round_trips_and_verifies` (acceptance suite)
- **Ported from:** `RestoreServiceTests.An_archive_containing_a_zero_byte_file_round_trips_and_verifies@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): verification hashes every entry, and an empty file is a legitimate entry that must not read as a mismatch.

### BHV-RESTORE-013 — A truncated archive fails extraction and changes nothing
- **Test:** `RestoreContract.A_truncated_archive_fails_extraction_leaves_the_save_dir_unchanged_and_removes_the_temp_dir` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_truncated_archive_fails_extraction_leaves_the_save_dir_unchanged_and_removes_the_temp_dir@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): extraction happens beside the live folder, so a cut-off archive fails with `ArchiveUnreadable` naming the game and leaves the saves and the folder around them as they were. The safety backup v1 wrote before the failure stays in the archive folder; no test asserts either way.

### BHV-RESTORE-014 — A text file renamed to .zip fails extraction and changes nothing
- **Test:** `RestoreContract.A_plain_text_file_renamed_to_zip_fails_extraction_and_leaves_the_save_dir_unchanged` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_plain_text_file_renamed_to_zip_fails_extraction_and_leaves_the_save_dir_unchanged@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): an archive is untrusted input, and one that is not a zip is an `ArchiveUnreadable` failure, never a half-restore.

### BHV-RESTORE-015 — A zero-byte archive file fails extraction and changes nothing
- **Test:** `RestoreContract.A_zero_byte_archive_file_fails_extraction_and_leaves_the_save_dir_unchanged` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_zero_byte_archive_file_fails_extraction_and_leaves_the_save_dir_unchanged@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): an empty file in the archive folder is offered like any other, and restoring it fails safely.

### BHV-RESTORE-016 — A missing archive path fails extraction and changes nothing
- **Test:** `RestoreContract.A_missing_archive_path_fails_extraction_and_leaves_the_save_dir_unchanged` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_missing_archive_path_fails_extraction_and_leaves_the_save_dir_unchanged@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): an archive deleted between the picker and the restore is a failure, not a swap.

### BHV-RESTORE-017 — A verification mismatch names the archive and the file
- **Test:** `RestoreContract.A_verification_mismatch_names_the_archive_path_and_detail_and_removes_the_temp_dir` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_verification_mismatch_names_the_archive_path_and_detail_and_removes_the_temp_dir@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): corruption is caught after extraction and before the swap. The test builds a structurally valid archive with one backslash-named entry, which extraction lands at `sub/file.dat` while the archive-side key stays raw, so the two disagree without any binary damage. The failure is `VerificationFailed`, `Subject` is the archive and `Detail` names `sub/file.dat`. The wording around them is v1 prose and is not asserted; v1 asserted the whole sentence.

### BHV-RESTORE-018 — A failed restore repeats the same error and leaves no growing debris
- **Test:** `RestoreContract.Repeating_a_failed_restore_produces_the_identical_error_twice_with_no_growing_debris` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Repeating_a_failed_restore_produces_the_identical_error_twice_with_no_growing_debris@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): a retry hits the same failure and finds nothing piling up beside the save folder. v1 compared the two messages; the contract compares the failure, its subject and its detail, and waits for the next backup moment instead of sleeping so the two safety backups never share a name.

### BHV-RESTORE-019 — A held file blocks the swap and leaves the old folder whole
- **Test:** `RestoreContract.A_locked_save_folder_fails_the_remove_old_step_leaves_the_save_dir_intact_and_removes_the_temp_dir` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_locked_save_folder_fails_the_remove_old_step_leaves_the_save_dir_intact_and_removes_the_temp_dir@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md) and [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the old folder is moved aside by one rename, never a recursive delete, so a locked file stops the swap before anything is deleted. A handle opened with `FileShare.ReadWrite | FileShare.Delete` on a file inside the folder blocks the rename of the folder while still allowing the reads the safety backup and the extraction need; an ACL deny was tried first in v1 and does not block a rename. The result is `SwapFailed`, naming the game, and the extracted copy is removed.

### BHV-RESTORE-020 — A leftover extraction folder is cleared or reported, a leftover old folder is never deleted
- **Test:** `RestoreContract.CleanStaleRestoreTemp_clears_leftover_tmp_siblings_but_never_old_siblings` (acceptance suite)
- **Ported from:** `RestoreServiceTests.CleanStaleRestoreTemp_clears_leftover_tmp_siblings_but_never_old_siblings@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): an `-old-` sibling is the user's only remaining copy when an earlier swap failed to put it back, so no sweep may match it. A `-tmp-` sibling is disposable. v1 deletes it before the next restore writes anything; the assertion is "gone, or reported as a `LeftoverFolder` warning", because requirement RST-10 has a later engine report such folders without touching them. The v1 driver reports none, so there the assertion is v1's own: gone.

### BHV-RESTORE-021 — The sweep reaches only this game's own leftovers
- **Test:** `RestoreContract.CleanStaleRestoreTemp_is_scoped_to_this_games_own_leftover_siblings` (acceptance suite)
- **Ported from:** `RestoreServiceTests.CleanStaleRestoreTemp_is_scoped_to_this_games_own_leftover_siblings@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the sweep matches by the save folder's own leaf name, per game and never as a startup sweep, so another game's staging folder next to it keeps its content.

### BHV-RESTORE-022 — Housekeeping adds no event to a successful restore
- **Test:** `RestoreContract.A_successful_restores_message_never_mentions_the_stale_temp_sweep` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_successful_restores_message_never_mentions_the_stale_temp_sweep@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md) has its counterpart here: housekeeping the user never knew about is not an event they can act on. v1 asserted the success message names the game and not the archive path; the neutral outcome has no message, so the test holds that a success carries no failure subject or detail and no warning about a folder that is already gone. The message wording is UI text and belongs to the UI acceptance script.

### BHV-RESTORE-023 — An undeletable leftover does not fail the restore
- **Test:** `RestoreContract.CleanStaleRestoreTemp_is_best_effort_and_a_restore_still_succeeds_with_an_undeletable_leftover` (acceptance suite; skipped with `platform:` where a deny ACE does not block enumeration)
- **Ported from:** `RestoreServiceTests.CleanStaleRestoreTemp_is_best_effort_and_a_restore_still_succeeds_with_an_undeletable_leftover@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the sweep is best effort and never replaces the outcome of the restore it precedes. v1's helper returned early when the ACL could not be applied; the contract skips through the capability probe instead.

### BHV-RESTORE-024 — A restore reports its three steps in order, once each
- **Test:** `RestoreContract.A_restore_reports_its_three_steps_in_order_and_exactly_once_each` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_restore_reports_its_three_steps_in_order_and_exactly_once_each@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the steps (safety copy, extraction, swap) are numbered 1, 2 and 3, and only the engine can see the line between extraction and swap, so a caller's guess would be invented progress. The progress object here records on the calling thread, because the framework's `Progress<T>` posts to the pool in a host with no synchronization context.

### BHV-RESTORE-027 — A restore that owes no safety backup still reports all three steps
- **Test:** `RestoreContract.A_restore_that_needs_no_safety_backup_still_reports_all_three_steps` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_restore_that_needs_no_safety_backup_still_reports_all_three_steps@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the stage is walked with no work, so the step display never skips a number.

### BHV-RESTORE-028 — A restore without a progress object behaves the same
- **Test:** `RestoreContract.A_restore_given_no_progress_object_behaves_exactly_as_before` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_restore_given_no_progress_object_behaves_exactly_as_before@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): reporting is optional and never part of the outcome.

### BHV-RESTORE-048 — The swap's exception types and HResults are recorded and pinned
- **Test:** `RestoreSwapHResultProbeTests.A_file_held_open_inside_the_folder_fails_the_move_with_access_denied` (Core tests; five more scenarios sit in the same class, each skipped with a `platform:` reason off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the retry classifier of plan 05-03 decides from the exception type and HResult which swap failures are worth another try, so the values the swap actually meets are recorded through the real `PhysicalFileOperations` (after its current retries) and asserted: a different value on a runner turns the test red with both values in the message (D-03, RST-12). Recorded: a file held open inside the folder fails the move with `System.IO.IOException` `0x80070005`; a child process whose working directory is inside fails it with `System.IO.IOException` `0x80070020`; a parent folder that denies the current user adding and deleting children fails it with `System.IO.IOException` `0x80070005`, not `UnauthorizedAccessException`, so a lasting ACL denial and a held file share one code; a held file behind a directory symlink, moved at its resolved target, is pinned at `System.IO.IOException` `0x80070005` (the local machine could not create a symlink; the windows-latest run created one); a move onto a recreated live folder fails with `System.IO.IOException` `0x800700B7`; a delete of a tree whose second file is held fails with `System.IO.IOException` `0x80070020` and leaves the first file gone. Confirmed on windows-latest by the test.yml run of commit f5cce9d: all six scenarios ran, none was skipped, and every pin held; the local run printed the same five values it could measure.

### BHV-RESTORE-060 — A folder move retries on the recorded codes only, the other operations keep theirs
- **Test:** `PhysicalFileOperationsTests.MoveDirectory_on_a_folder_with_a_held_file_waits_one_retry_delay_then_moves` (Core tests; the never-released hold, the classifier theory and the delete-file row sit in the same class, the two hold rows skip with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the swap's move-aside meets a held file as `IOException` `0x80070005` ([BHV-RESTORE-048](#bhv-restore-048--the-swaps-exception-types-and-hresults-are-recorded-and-pinned)), so a passing scan or a sync client would end the restore at once if only the two sharing codes were retried. `MoveDirectoryAsync` alone retries when the low 16 bits of the `IOException`'s HResult are `0x0005`, `0x0020` or `0x0021` (`FolderMoveLockCodes`); no other bit and no message decides (RST-12, D-03). It makes at most five attempts with 200 ms between them on the injected `TimeProvider`: a hold released after the first failure succeeds with one timer, a hold that lasts ends with the original `IOException` after four timers and the folder still at its source. An existing target (`0x800700B7`) and every `UnauthorizedAccessException` fail at once. Move-in and delete-file keep `{0x80070020, 0x80070021}` compared as whole values, so a denied file delete never waits. A lasting ACL denial ends in the same `0x80070005` as a held file, so it is retried the same way and costs about 0.8 s before it is reported as a held folder (T-05-09, accepted).

### BHV-RESTORE-061 — A tree delete never follows a link, and finishes what an earlier failed delete began
- **Test:** `PhysicalFileOperationsTests.DeleteDirectory_on_a_missing_path_succeeds_and_a_second_delete_finishes_a_half_deleted_tree` (Core tests, skipped with `platform: file-lock` off Windows; the junction, directory symlink and read-only rows of the same class carry the link and attribute half)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the trash folder of a restore is deleted as a tree, and a delete that reached a link target would destroy data the restore never owned (T-05-08). `DeleteTree` removes a junction or directory symlink as a link and never enters it; read-only attributes on files and folders are cleared; a missing path is already deleted; a tree left half-deleted by a failed call (a held file) is finished by the next call (RST-12). IN-04: the reparse flag alone is not a link. A reparse-flagged folder for which `ReparseRules.IsDirectoryLink` is false (a OneDrive Files On-Demand placeholder) is content and is deleted with what it holds; no automated test can create one, so that case is a manual UAT row. A volume mount point is a mount-point reparse point like a junction, `Directory.ResolveLinkTarget` returns its target, so it is removed as a link and the mounted volume is never entered; if Windows refuses that removal, the delete fails and the restore keeps the trash folder as a reported leftover (T-05-36). No automated test mounts a volume (it needs elevation), so that case is a manual UAT row as well.

### BHV-RESTORE-062 — An extracted entry holds exactly its planned length
- **Test:** `PhysicalFileOperationsTests.ExtractArchive_stops_a_highly_compressed_entry_at_its_planned_length` (Core tests, both legs; the larger, smaller, negative-length and null-time rows sit beside it)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): an archive's declared sizes are untrusted, and a deflate bomb with lying sizes would otherwise be written to the end of the disk (T-05-07, RST-03). `ExtractionEntry` carries the expected `Length` (the manifest length, or the central-directory length of a legacy archive). The extractor writes at most `Length + 1` bytes of an entry and fails with `InvalidDataException` unless exactly `Length` arrive, so an entry with more or fewer bytes fails closed and a 20 MB run of zeros against a planned length of 10 leaves an 11-byte file. The bound lives in the extractor alone; the copy that backups share stays unbounded, so a backup is never capped. A negative planned length is refused before anything is written. A null `LastWriteUtc` keeps the ZIP entry's own time, within the 2-second DOS precision (a legacy archive has no manifest time); only the seam reads that time.

### BHV-RESTORE-064 — Extraction opens the archive like inspection does, and flushes every file it writes
- **Test:** `PhysicalFileOperationsTests.ExtractArchive_reads_an_archive_that_another_process_holds_open_for_writing` (Core tests, skipped with `platform: file-lock` off Windows; the exclusive-hold rows, one released and one never released, sit beside it)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): inspection reads the archive with `FileShare.ReadWrite | FileShare.Delete`, so a sync client holding it does not fail inspection; the extractor opens it the same way, and a short exclusive hold (a scanner) is retried on the two sharing codes: released after the first failure it extracts with one timer, never released it fails with the original `IOException` after four timers and no destination exists. Every extracted file is flushed to disk (`Flush(flushToDisk: true)`) before it is closed, so a staging folder verified before the move-aside still holds its data after a power loss (T-05-35). A flush is not observable from a test, because a killed process keeps the page cache and only a power loss loses it: the flush is pinned by a grep gate on the source (`FlushToDiskAsync` is called by the durable write, the archive writer and the extractor) and by the read-only staging check before the swap finishes (plan 05-09), which is tested. The cost is one flush per file; folders are not flushed, because .NET has no portable folder flush.

### BHV-RESTORE-063 — A move onto an existing folder fails on both hosts, empty or not
- **Test:** `PhysicalFileOperationsTests.MoveDirectory_onto_an_existing_non_empty_folder_fails_on_every_host_and_the_empty_case_is_recorded` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the last step of the swap moves the staging folder to the save folder's name, and a folder recreated there between the move-aside and the move-in (a game that restarted) must make that step fail instead of merging or replacing it. Recorded on both legs: `Directory.Move` onto an existing non-empty folder fails with `System.IO.IOException` on Windows (`0x800700B7`, BHV-RESTORE-048) and on Linux, and onto an existing empty folder it also fails with `System.IO.IOException` on both, because .NET refuses an existing target before the OS is asked, although `rename(2)` alone would replace an empty folder on Linux. The source folder and the target's content are untouched after the failure (research A5). The fault wrapper's `FaultPlan.RunAfter` recreates such a folder with a file inside in the crash and race tests of later plans, so the move-in fails on both hosts.

### BHV-RESTORE-070 — A restore through the engine replaces the saves, keeps their times and leaves nothing behind
- **Test:** `RestoreEngineTests.A_backed_up_tree_with_a_zero_byte_file_and_an_empty_folder_is_restored_with_its_times_and_leaves_nothing_behind` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the engine's whole order runs once end to end through `EngineServices.Restore`: the question, the probe, the safety copy, the journal, the extraction into a sibling, the check of that sibling against the manifest, the move-aside, the move-in, the content check of the old folder, the trash rename, the delete and the journal delete (RST-01 to RST-06, D-01). A tree with a nested file, a zero-byte file and an empty folder, backed up and then changed, comes back as it was, every file with the last-write time the manifest holds. The outcome names the safety copy that holds the changed saves, and nothing is left: no `.savegamebunker-restore-` sibling, no journal, and no `.savegamebunker` folder inside the restored save folder (the reserved area is never extracted, RST-03).

### BHV-RESTORE-134 — The staging tree is checked against the manifest by content, and a time may differ by 2 s
- **Test:** `RestoreEngineTests.A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): extracted content is untrusted until it is read back, and the check is independent of the extractor (T-05-11). `ExtractionVerifier` walks the staging folder, hashes every file and compares paths, lengths and SHA-256 with the manifest, empty folders included. The last-write time may differ by up to 2 s (`ExtractionVerifier.TimeTolerance`, the granularity of FAT and exFAT), so a save volume with coarse timestamps does not refuse every archive an NTFS volume made; content decides and the time only guards against a wrong file of equal content. A time 1 s off passes, 3 s off fails with `VerificationFailed` naming the file, and one flipped byte with equal length and time fails on the hash.

### BHV-RESTORE-132 — A damaged entry is a corrupt archive, and no exception crosses the boundary
- **Test:** `RestoreEngineTests.An_entry_damaged_after_its_manifest_is_a_corrupt_archive_and_no_exception_escapes` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the manifest is read before the question, but an entry's bytes are read only by the extractor, so an archive can pass the front gate and still fail in the middle. An `IOException` or `UnauthorizedAccessException` from the extraction returns `Failed(WriteFailed(target))` with the OS message as detail, and a damaged entry (`ArchiveOpener.IsDamagedZip`: `InvalidDataException`, `EndOfStreamException`, `NotSupportedException`) returns `Failed(ArchiveCorrupt(archive path))`; the damaged-entry check comes first because `EndOfStreamException` is an `IOException`. The test sets the block-type bits of one deflated entry to the reserved value, so the inflater refuses it: the outcome is `ArchiveCorrupt` naming the archive, the saves are byte-identical, and no staging folder and no journal remain (T-05-39). The plan keeps the journal, with `FailedPendingRecovery`, only when that cleanup itself fails (plan 05-06 tests those states).
