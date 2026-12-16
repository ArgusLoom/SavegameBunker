---
type: behavior
description: "Restore's extract, verify and swap stages seen as observable state after each failure point, the leftovers of an earlier run, and the three progress steps"
last_verified: 2026-12-16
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

### BHV-RESTORE-090 — A folder the game recreates between the aside and the move-in is left untouched
- **Test:** `RestoreFailureTests.A_move_in_that_fails_because_the_game_recreated_the_folder_ends_in_row_R7_and_touches_nothing` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the move-in fails when a live folder is already there (a game that restarted, spike E5, row R7). The engine reads the four folders through `FolderObserver` and calls `RestoreRecoveryTable.Decide`; R7 offers only `KeepFolders`, so the engine touches nothing. The recreated file is unchanged, the old folder and the staging folder both keep their content, and the journal stays and lists Valid. The result is `FailedPendingRecovery(SwapFailed)`. Startup recovery is what asks the user; the running restore does not guess. The code is chosen after the decision: whatever is left for recovery is `SwapFailed`, whichever step failed, because `SaveFolderInUse` and `SavesChangedDuringRestore` say the saves were left untouched or put back.

### BHV-RESTORE-099 — Folder presence is read with GetAttributes, never Directory.Exists
- **Test:** `FolderObserverTests.A_folder_is_present` (Core tests, both legs; the symlink row skips with `platform: symlink` where a directory symlink cannot be created, and the deny-list row skips with `platform: deny-acl` off Windows)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): `Directory.Exists` returns false both when access is denied and when a file sits at the path, and either of those read as absent would let a recovery decision delete the only copy of the saves (T-05-44). `FolderObserver.Observe` is the one presence rule, shared by the engine and by startup recovery. A directory is Present, including a directory symlink to a folder. A missing child of an existing folder is Absent. A file at the path, a child of a missing parent, and a child of a folder with a deny-list ACE are Unknown. Unknown never counts as absent.

### BHV-RESTORE-091 — A failed move-aside leaves the live folder and removes the staging folder
- **Test:** `RestoreFailureTests.A_failed_move_aside_leaves_the_live_folder_and_removes_the_staging_folder_and_the_journal` and `A_save_folder_that_vanished_before_the_move_aside_is_not_reported_as_in_use` (Core tests, both legs; the held-file row skips with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the move-aside is the first mutation of the swap. When it fails, the four folders are row R2 and `Decide` says silent `CleanStaging`. The engine deletes the staging folder and the journal, returns `Failed(SaveFolderInUse)` and leaves the live folder byte-identical. A file held open with `FileShare.ReadWrite | FileShare.Delete` is the same row on Windows. No sibling remains, and the old saves are never deleted because they never left the live folder. A save folder that vanished before the move-aside is not that row: nothing is in use and nothing is untouched, so the result is `FailedPendingRecovery(SwapFailed)`.

### BHV-RESTORE-092 — A failed move-in puts the old folder back, unless that also fails
- **Test:** `RestoreFailureTests.A_failed_move_in_puts_the_old_folder_back_and_keeps_no_journal` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): a move-in that fails while the live folder is absent is row R3. The engine runs `PutOldBack` itself: the old folder moves back, the staging folder and the journal are deleted, and the result is `Failed(SwapFailed)` with nothing pending. When the move back fails too, the old folder and the staging folder stay intact with their content, the journal stays, and the result is `FailedPendingRecovery(SwapFailed)`. The old saves are never deleted on this path.

### BHV-RESTORE-093 — A restore that cannot finish deleting the old folder still succeeded
- **Test:** `RestoreFailureTests.A_failed_rename_to_trash_is_restored_with_the_old_folder_named_and_the_journal_deleted` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the restored saves are already live when the trash rename or the trash delete fails (RST-12). The result is `Restored`, `LeftoverPath` names the folder that stayed (the old folder, or the trash folder once the rename succeeded), and the journal is deleted. No text may call that folder safe to delete.

### BHV-RESTORE-094 — Leftovers beside the save folder are reported and never swept
- **Test:** `RestoreFailureTests.Siblings_already_beside_the_save_folder_are_reported_and_never_swept` (Core tests, both legs; the deny-list row skips with `platform: deny-acl` off Windows)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): v1 swept `-tmp-` siblings and v2 does not (RST-10, research D13). `LeftoverFinder` lists the parent's directories whose name starts with this save folder's leaf plus one of the three markers, compared with `WindowsPathComparer`, and excludes the three names of the running restore. `FoundLeftovers` names each that still exists, with its kind. A sibling of another game is never named and is untouched. A sibling deleted before the restore ends is not named. A sibling whose listing is denied does not stop the restore. Nothing is deleted because it was found.

### BHV-RESTORE-098 — A failed move-in with no live folder before cleans the staging folder silently
- **Test:** `RestoreFailureTests.A_failed_move_in_with_no_live_folder_before_cleans_the_staging_folder_silently` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): with `LiveExistedBefore` false there is nothing to put back. The target still absent is row R8, and a folder the game created before the move-in is row R2; both are silent `CleanStaging`. The engine deletes the staging folder and the journal, never touches the target, and returns `Failed(SwapFailed)` with `RecoveryPending` false. When the staging delete itself fails, the journal stays and the result is `FailedPendingRecovery(SwapFailed)`, which startup recovery finishes silently.

### BHV-RESTORE-135 — A failed extraction cleans up, or keeps the journal when that cleanup fails
- **Test:** `RestoreFailureTests.A_failed_extraction_leaves_the_live_folder_and_removes_the_staging_folder_and_the_journal` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): an extraction that throws `IOException` (a full disk) returns `Failed(WriteFailed)` with the live folder byte-identical, and the staging folder and the journal are deleted. The same cleanup after a verification failure returns `Failed(VerificationFailed)`. When that staging delete itself fails, the journal stays and the result is `FailedPendingRecovery` with the original code, which lands in a silent row at startup (R2, R8 or R1).

### BHV-RESTORE-136 — A failed final journal delete still returns Restored and blocks the target until recovery
- **Test:** `RestoreFailureTests.A_failed_final_journal_delete_still_returns_restored_and_blocks_the_next_restore` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the saves are already restored when the last journal delete fails (row R1, T-05-45). The result is `Restored` and names the safety copy; the journal file stays and lists Valid. Until startup recovery discards it, a second restore of the same target returns `FailedPendingRecovery(RestoreInterrupted)` and asks no question.

### BHV-RESTORE-137 — A throwing confirm or onSwapBegin is the caller's bug, not an engine failure
- **Test:** `RestoreFailureTests.A_throwing_confirm_callback_propagates_and_writes_nothing` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the confirm callback runs before any write, so its exception propagates unchanged and leaves no journal, no archive and no sibling. `onSwapBegin` runs after the safety copy and before anything moves; its exception deletes the staging folder and the journal under `CancellationToken.None` and is then rethrown. The live folder is byte-identical and the safety copy stays in the archive folder.

### BHV-RESTORE-095 — A cancel before the swap cleans up and leaves the saves untouched
- **Test:** `RestoreCancelTests.A_cancel_while_the_question_is_open_writes_nothing` and `RestoreFailureTests.A_cancel_whose_cleanup_fails_says_that_recovery_is_pending` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the token is checked at each stage boundary before the swap (RST-06). A cancel while the question is open, from the Walking report, during the safety copy, after the journal is published, after extraction, or during the staging verification returns `Cancelled`. The staging folder and the journal are deleted under `CancellationToken.None`. The live folder is byte-identical. A cancel before the safety copy creates no archive; a cancel after it leaves at most that safety copy. When the cleanup of a cancelled attempt fails (a scanner holds a file in the staging folder), the journal stays and `Cancelled` carries `RecoveryPending`, so the refusal of the next restore does not come without warning.

### BHV-RESTORE-096 — A cancel after the swap began is ignored
- **Test:** `RestoreCancelTests.A_cancel_after_the_swap_began_is_ignored_and_onSwapBegin_ran_once_before_the_move_aside` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): `onSwapBegin` runs once, right before the move-aside (RST-13). From that call on every file call uses `CancellationToken.None`, so a cancel requested on the move-aside does not stop the swap. The restore ends `Restored`.

### BHV-RESTORE-097 — The queue records a cancel during the swap and still finishes
- **Test:** `RestoreCancelTests.A_cancel_during_the_swap_is_recorded_while_the_queue_phase_stays_Finishing` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): under `OperationQueue`, `onSwapBegin` is `OperationContext.EnterFinishing`. A `CancelCurrent` from that point leaves the phase `Finishing` with `CancelRequested` true, and the body's token stays live, so the restore ends `Restored`. A `CancelCurrent` during the confirmation cancels the token, the restore ends `Cancelled`, and the queue drains. The disabled button and its reason are Phase 7, bound to this phase.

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

### BHV-RESTORE-077 — The journal is published after the safety copy and before the first restore mutation
- **Test:** `RestoreJournalOrderTests.With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order` and `Without_a_live_folder_the_same_order_runs_without_the_aside_the_trash_rename_and_the_trash_delete` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): recovery acts on what the journal says, so it must exist before anything it describes. The test wraps the real file seam and reads the call log: no counted call is made before the question returns, every call before the journals folder is created is `EnsureBackup`'s own and lies under the backup root, and then come `CreateDirectoryAsync` (journals folder), `WriteDurableAsync` (`<id>.json.tmp`), `PublishNewAsync` (to `<id>.json`) and only after them `ExtractArchiveAsync` into `<target>.savegamebunker-restore-tmp-<id>` (RST-06, A2).

### BHV-RESTORE-078 — The swap moves the live folder aside, moves the new one in, renames the old one to trash and only then deletes it
- **Test:** `RestoreJournalOrderTests.With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order` and `Without_a_live_folder_the_same_order_runs_without_the_aside_the_trash_rename_and_the_trash_delete` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): with a live folder the calls after the extraction are exactly `MoveDirectoryAsync` (target to `-old-<id>`), `MoveDirectoryAsync` (staging to target), `MoveDirectoryAsync` (`-old-<id>` to `-trash-<id>`), `DeleteDirectoryAsync` (trash) and `DeleteFileAsync` (`<id>.json`); the rename comes first so a delete that fails half way never leaves a half-deleted folder under a name recovery would trust (D-01). With no live folder only the move-in and the journal delete run, because there is nothing to move aside and nothing to rename.

### BHV-RESTORE-079 — Restore never deletes an archive, and restoring twice works twice
- **Test:** `RestoreJournalOrderTests.Restoring_the_same_archive_twice_succeeds_twice_names_a_safety_copy_each_time_and_deletes_no_archive` and the call-log assertion of the two tests of BHV-RESTORE-077 (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the engine has no member that deletes an archive (OD13), and the call log proves no call did: across every logged call no `DeleteFileAsync` or `DeleteDirectoryAsync` path lies under the backup root, except `EnsureBackup`'s own staging file (`*.zip.tmp`). Restoring the same archive twice ends in the same contents both times, each restore names a safety copy that exists, and every archive that existed after the first restore still exists after the second (RST-01, RST-05).

### BHV-RESTORE-131 — A save written after the safety copy is put back with the old folder, never deleted
- **Test:** `RestoreJournalOrderTests.A_file_added_after_the_safety_copy_is_put_back_with_the_old_folder_and_never_deleted`, `A_file_changed_after_the_safety_copy_is_put_back_with_the_bytes_it_has_now`, `A_file_written_into_a_save_folder_that_held_nothing_survives_the_restore_that_owed_no_safety_copy`, `A_save_deleted_after_the_safety_copy_does_not_stop_the_restore_because_the_safety_copy_holds_it` and `An_empty_folder_created_after_the_safety_copy_is_no_save_and_does_not_stop_the_restore`, and `RestoreFailureTests.A_late_write_that_cannot_be_put_back_does_not_claim_the_saves_were_put_back` (Core tests, both legs)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the safety copy protects the saves as they were when `EnsureBackup` read them, and a game that is still running can write after that (review finding 1, T-05-37). Right after the move-aside the engine compares the old folder with the metadata snapshot of the readability probe (path, length and exact last-write time, `DiffOptions.ManifestMetadata`): a file added, or changed in length or time, or a walk that cannot read everything, makes it move the folder back, delete the staging folder and the journal and return `Failed(SavesChangedDuringRestore)` naming the first changed path. That code is returned only when the folder was put back; when it cannot be (the game recreated the live folder), the result is `FailedPendingRecovery(SwapFailed)` with the same path as detail. The rows use `FaultPlan.RunAfter` on the extraction call to write after the safety copy, assert the bytes in the target after the outcome and the exact calls after the move-aside (move back, delete staging, delete journal). This also holds when `EnsureBackup` returned `NothingToProtect`. A file removed since the probe is fine, because the safety copy holds it, and an empty folder created late is no save: an `Added` path counts only when the walk lists it as a file. The check is on metadata, not content, because a hash pass would lengthen the window in which no live folder exists; it is conservative in one direction (a write between the probe and `EnsureBackup` also puts back). A writer that keeps both length and time passes it and is caught by BHV-RESTORE-147.

### BHV-RESTORE-133 — A running restore is registered, so startup recovery skips its journal
- **Test:** `RestoreJournalOrderTests.A_running_restore_is_registered_from_before_its_journal_until_it_ends_whatever_the_outcome` (Core tests, both legs; one row ends `Restored`, one `Failed`)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): nothing else stops recovery from acting on a journal while its restore is still running in the same process (T-05-40, plan 05-09). `ActiveRestores` holds the restore id from before the journal is published until the restore ends, whichever way it ends; inside a side effect run after the extraction the id of the journal file on disk is registered, and after the outcome it no longer is, also when the swap was put back. A journal from a crashed process is never in the registry, so recovery still finds it.

### BHV-RESTORE-100 — A linked save folder is restored at its target and stays a link
- **Test:** `RestoreLinkTests.A_junction_save_folder_is_restored_at_its_target_and_stays_a_junction` and `RestoreLinkTests.A_directory_symlink_save_folder_is_restored_at_its_target_and_stays_a_link` (Core tests; the junction row skips with `platform: junction` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): v1 moved the junction itself aside and left a plain folder in its place (OD17). v2 swaps at the resolved target, so staging, the old folder and the trash folder are siblings of that target. Restoring twice through the link succeeds both times and the link is still a link to the same target, which holds the archive's files (RST-04).

### BHV-RESTORE-101 — No mutating call receives the unresolved link path
- **Test:** `RestoreLinkTests.No_mutating_call_of_a_link_restore_receives_the_link_path` (Core tests, both legs; skips with `platform: symlink` where a directory symlink cannot be created)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): a restore that moved or deleted the link would replace it with a plain folder (T-05-20). The call log of a link restore is asserted in full: no logged path equals the unresolved save folder or lies inside it (`WindowsPathComparer`).

### BHV-RESTORE-102 — A link retargeted after extraction is refused before the swap
- **Test:** `RestoreLinkTests.Retargeting_the_link_after_extraction_returns_SaveFolderChanged_and_both_targets_keep_their_files` (Core tests, both legs; skips with `platform: symlink` where a directory symlink cannot be created)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the link can be retargeted by the user, a sync client or anything else between the question and the swap (T-05-19). `FaultPlan.RunAfter` on `ExtractArchiveAsync` (verification makes no counted call, so the retarget lands before it) swings the link. Step 14 resolves the save folder again with `LayoutChecker.RequireDisjointAsync` and returns `Failed(SaveFolderChanged)` when the canonical target differs. Neither target loses a file, and no staging sibling and no journal remain.

### BHV-RESTORE-103 — A dangling link and a linked ancestor restore at the resolved path
- **Test:** `RestoreLinkTests.A_dangling_link_is_restored_into_its_target_and_then_resolves` and `RestoreLinkTests.A_save_folder_below_a_linked_ancestor_is_restored_at_the_resolved_path` (Core tests; the ancestor row uses a junction on Windows and a directory symlink otherwise, and skips with `platform: junction` or `platform: symlink` when that link cannot be created)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a dangling link whose target does not exist, but whose target's parent does, is a restore into that target path, and the link then resolves to the restored files. A save folder below a linked ancestor is restored at the resolved path and the ancestor link is left untouched (RST-04).

### BHV-RESTORE-104 — A volume root and a missing parent are refused before the question
- **Test:** `RestoreLinkTests.A_save_folder_whose_parent_is_missing_fails_before_the_question` and `RestoreLinkTests.A_volume_root_save_folder_fails_before_the_question_and_touches_no_drive` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): staging needs a sibling, so a volume root (`Path.GetDirectoryName` null or empty) returns `Failed(SaveFolderNoSibling)` and a target whose parent `FolderObserver` does not report Present returns `Failed(SaveFolderParentMissing)`. Both happen before the question, the confirm callback is not called, and nothing is created. A cataloged volume root is refused before the overlap check, because that root contains every backup on its volume and the overlap check would otherwise hide this error (T-05-21). The volume-root row is a path test: it does not create anything on the root.

### BHV-RESTORE-105 — A layout failure at the re-resolve keeps its own error
- **Test:** `RestoreLinkTests.A_layout_check_that_fails_before_the_swap_keeps_its_own_error` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): step 14 passes the layout error through unchanged (T-05-46). `SaveFolderChanged` is only a different canonical target. The row, hooked with `FaultPlan.RunAfter` on `ExtractArchiveAsync`, replaces the backup root with a link cycle so it no longer resolves (an unplugged volume root fails the same way, because the canonicalizer returns null). The result is `Failed(LayoutUnknown)`, not `SaveFolderChanged`. The save folder is byte-identical, and no sibling and no journal remain.

### BHV-RESTORE-147 — The old folder is deleted only when its content is proven to be in the safety copy
- **Test:** `RestoreJournalOrderTests.A_late_write_that_keeps_length_and_time_keeps_the_old_folder_as_a_leftover_with_the_rewritten_bytes`, `An_old_folder_that_cannot_be_read_back_is_kept_as_a_leftover` (skipped with `platform: file-lock` off Windows), `An_old_folder_is_kept_when_the_safety_archive_is_gone_by_the_time_it_is_checked` and `RestoreFailureTests.A_folder_the_walk_leaves_out_is_not_covered_so_the_old_folder_is_kept` and `RestoreLinkTests.A_link_inside_the_save_folder_keeps_the_old_folder_so_no_link_is_lost` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): after the move-in and before the trash rename the engine hashes every file of the old folder against the manifest of the safety archive (`AsideCoverageCheck`, review round 4). Only a folder in which every file has the same path, length and SHA-256 as the manifest is renamed to trash and deleted. A file that is missing there or differs, a file that cannot be read, a safety archive that is gone and a manifest that cannot be read leave the old folder untouched under its `-old-` name: the journal is deleted, the restored saves are live, and the outcome is `Restored` with `LeftoverPath` naming the old folder, so no text may call it safe to delete. A writer that kept both length and last-write time passes the metadata check of BHV-RESTORE-131 and fails this one, so its bytes survive. The window that is left is a write to a file after the check has hashed it, up to the delete (T-05-37, round 5); the cost is one more read of the whole save set, which cannot be cancelled and runs after the restored saves are live, so no window without a live folder is lengthened. A top-level `.savegamebunker` entry (any letter case, file or folder) is left out of every walk, so neither the safety copy nor this check ever read it: an old folder that holds one is not covered and stays. The same holds for a junction or symlink anywhere inside the save folder: the walk steps over it, so the restored folder does not have it, and the old folder is kept with the link in it (its target is never touched).
