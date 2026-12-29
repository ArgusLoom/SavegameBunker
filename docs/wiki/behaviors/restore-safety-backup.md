---
type: behavior
description: "The safety copy a restore takes first, the question it asks, and how v2 changes both: ask first (OD13), plain safety archives (OD15), a readability probe (OD20), reuse (OD8), and two v1 defects closed by design (OD17)"
last_verified: 2026-12-16
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L96-L136@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L138-L141@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L168-L232@v1.0.2
  - src/SavegameBunker/Services/ReparseFile.cs#L33-L76@v1.0.2
  - src/SavegameBunker/Models/RestorePrompt.cs#L1-L16@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L104-L325@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L357-L383@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L679-L715@v1.0.2
  - SPEC.md#4-restore
  - docs/DECISIONS.md#backup-and-restore
---

# Restore safety backup

Entries for what a restore does before it touches the save folder: the safety copy that makes the swap defensible, the
question the user is asked, and what happens when the saves have nothing to protect. Deleting the current save set is only
defensible because the step before it put that set on the backup volume
([Restore ordering](../invariants/restore-ordering.md)). The extract, verify and swap stages are on
[Restore swap](restore-swap.md); the refusals that come before any of this are on [Restore limits](restore-limits.md).

How the tests see it: the question is a `PromptRecord` in `RestoreOutcome.Prompts`, holding what was shown (`PromptInfo`:
the save folder, the safety archive if one was written, and the archives that existed at that moment) and the answer. A
declined restore is `OutcomeKind.Declined` and always has a recorded "no"; a restore that changed nothing for any other
reason is `Failed` or `Cancelled`, never `Declined`, so the two cannot be confused. `RestoreOutcome.SafetyArchivePath` is the
archive that served as the safety copy and still exists, `SafetyNameKind` how its name classifies it.

Four owner decisions of 2026-12-07 change the front of the sequence, and a fifth closes two suspected v1 defects; the tests
they change assert the v2 expectation and were skipped on v1 with `decision:`:

- **OD13**, restore asks first: confirm, then the shared `EnsureBackup` step, then extract. v1 took the safety backup
  first, asked, and deleted the archive again when the answer was no. v2 writes nothing before the answer, so the question
  shows no safety archive, a declined restore reports no progress step, and an unreadable save file is reported after the
  question rather than before it.
- **OD15**, a safety copy is an ordinary backup: v1's `-pre-restore` suffix goes, and the result names the archive that
  served (`ArchiveNameKind.Plain`).
- **OD20**, a readability probe runs first and stops before any write, naming the file it could not read.
- **OD8**, the safety step may be `Reused`: when the saves are unchanged since the newest archive, that archive is the safety
  copy and no new one is written.
- **OD17**, two suspected v1 defects are closed by design and each has a new test (BHV-RESTORE-040 and 041): "access denied" is
  never "empty", and a save folder that is a link is replaced at its target.

### BHV-RESTORE-002 — A save file the safety step cannot read stops the restore before any write
- **Test:** `RestoreContract.Restore_aborts_when_the_safety_backup_could_not_read_every_file` (acceptance suite; skipped on v1 with `decision:OD13,OD20`)
- **Ported from:** `RestoreServiceTests.Restore_aborts_when_the_safety_backup_could_not_read_every_file@v1.0.2`
- **Replaced v1 behaviour:** v1 took the safety backup first. When a file was locked the safety archive was written without it, then deleted again, the restore failed with the file named, and the question was never asked (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L104-L125@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L111-L122@v1.0.2`). v2 asks once, then probes readability before any write and stops, naming the file as a `SkippedPath` warning with `SafetyBackupIncomplete`, with no archive written (OD13, OD20)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a safety copy that skipped a file protects nothing, so restoring over it would delete files that exist in no backup. The test holds the file's bytes, the unchanged archive folder and the single recorded question.

### BHV-RESTORE-003 — The safety copy is named by the result and is an ordinary backup
- **Test:** `RestoreContract.Restore_writes_a_pre_restore_safety_backup_before_swapping_in_the_restored_contents` (acceptance suite; skipped on v1 with `decision:OD15`)
- **Ported from:** `RestoreServiceTests.Restore_writes_a_pre_restore_safety_backup_before_swapping_in_the_restored_contents@v1.0.2`
- **Replaced v1 behaviour:** v1 wrote exactly one archive ending in `-pre-restore.zip` holding the saves as they stood (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L128-L147@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L107@v1.0.2`). v2's safety copy is a plain archive that the result names, and no new archive carries the suffix (OD15)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the archive named by the result holds the replaced set, here the `current-before-restore` content of `save.dat`.

### BHV-RESTORE-004 — A save folder holding only a symlinked file owes no safety backup
- **Test:** `RestoreContract.A_save_dir_containing_only_a_symlinked_file_still_restores_without_a_doomed_safety_backup` (acceptance suite; skipped with `platform:` where symlinks cannot be created)
- **Ported from:** `RestoreServiceTests.A_save_dir_containing_only_a_symlinked_file_still_restores_without_a_doomed_safety_backup@v1.0.2`
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): the safety backup skips a symlinked file, so counting it as something to protect would make the backup refuse the folder as empty and abort the restore before extraction. The check that decides whether a safety copy is owed and the walk that writes it must give the same answer.

### BHV-RESTORE-005 — The question is asked once, before anything is written
- **Test:** `RestoreContract.Confirm_is_invoked_once_with_a_safety_backup_already_on_disk_and_save_dir_still_pre_restore` (acceptance suite; skipped on v1 with `decision:OD13`)
- **Ported from:** `RestoreServiceTests.Confirm_is_invoked_once_with_a_safety_backup_already_on_disk_and_save_dir_still_pre_restore@v1.0.2`
- **Replaced v1 behaviour:** v1 invoked the question exactly once, after the safety archive was on disk, so the question named it and the archive existed while the question was open (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L177-L206@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L125@v1.0.2`). v2 asks once while the archive folder holds only the archive being restored and the save folder is unchanged, so the question names no safety archive (OD13)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a question asked before anything is written can be declined at no cost, and the save folder is still the pre-restore folder when the user answers.

### BHV-RESTORE-006 — A declined restore changes nothing and is a result of its own
- **Test:** `RestoreContract.Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): "declining changes nothing" (SPEC) is asserted as an end state, which holds in v1 and v2 alike: the outcome is `Declined` with one recorded "no", the saves are as before, no archive is left behind (v1 wrote a safety archive and deleted it again; v2 never writes it) and no restore folder sits beside the save folder. The tag-free form is deliberate: OD13 changes how the end state is reached, not the end state.

### BHV-RESTORE-008 — A restore that cannot reach its archive aborts before the question
- **Test:** `RestoreContract.Safety_backup_failure_aborts_before_confirm_and_leaves_the_save_directory_untouched` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Safety_backup_failure_aborts_before_confirm_and_leaves_the_save_directory_untouched@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): v1 wrote this test around an unwritable backup folder, but the archive it restored lay in another folder than the catalog's, so restore refused it as "not a backup of this game" (`ArchiveNotInBackupFolder`) before any safety backup was tried (`src/SavegameBunker/Services/RestoreService.cs#L87-L89@v1.0.2`). The call is ported exactly as v1 made it: failed, no question asked, saves untouched. The safety backup that really fails is BHV-RESTORE-026. The provenance guard is also the reason restore cannot be pointed at an arbitrary zip ([Untrusted archive limits](../invariants/untrusted-archive-limits.md)).

### BHV-RESTORE-009 — A missing save folder skips the safety backup
- **Test:** `RestoreContract.Restoring_into_a_missing_save_directory_skips_the_safety_backup_and_completes` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restoring_into_a_missing_save_directory_skips_the_safety_backup_and_completes@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): restoring into a missing save folder is the classic restore on a new machine. A safety backup is owed only when something would be replaced, so the question names none and the archive folder keeps only the archive.

### BHV-RESTORE-010 — An empty save folder skips the safety backup
- **Test:** `RestoreContract.Restoring_into_an_existing_empty_save_directory_skips_the_safety_backup_and_completes` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restoring_into_an_existing_empty_save_directory_skips_the_safety_backup_and_completes@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the abort rule is for a safety backup that failed, not for one with nothing to capture.

### BHV-RESTORE-012 — Restoring twice names two safety copies and never deletes one
- **Test:** `RestoreContract.Restoring_the_same_archive_twice_succeeds_twice_with_two_distinct_safety_backups_and_identical_final_contents` (acceptance suite; skipped on v1 with `decision:OD8,OD15`)
- **Ported from:** `RestoreServiceTests.Restoring_the_same_archive_twice_succeeds_twice_with_two_distinct_safety_backups_and_identical_final_contents@v1.0.2`
- **Replaced v1 behaviour:** v1 wrote one distinct `-pre-restore.zip` per restore, so two restores left two such archives, after waiting 1.1 seconds so the names differed (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L357-L383@v1.0.2`). In v2 the second restore's saves equal the first's, so its safety step may be `Reused` and name the same archive (OD8), and no archive carries the suffix (OD15). What stays: each result names a plain archive that holds the replaced set, the first safety copy still exists after the second restore, and both restores end with identical contents
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a restore never deletes an archive.

### BHV-RESTORE-025 — A declined restore reports no step
- **Test:** `RestoreContract.A_restore_cancelled_at_the_confirmation_reports_step_one_and_no_further_step` (acceptance suite; skipped on v1 with `decision:OD13`)
- **Ported from:** `RestoreServiceTests.A_restore_cancelled_at_the_confirmation_reports_step_one_and_no_further_step@v1.0.2`
- **Replaced v1 behaviour:** v1 reports step 1 before the safety backup and asks afterwards, so a restore declined at the question had already reported step 1 and nothing after it (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L679-L693@v1.0.2`). v2 asks before any stage begins, so a declined restore reports no step at all (OD13)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the progress steps are stage markers, and a stage that never began is not announced.

### BHV-RESTORE-026 — A failed safety backup reports step one and nothing after it
- **Test:** `RestoreContract.A_restore_whose_safety_backup_fails_reports_step_one_and_no_further_step` (acceptance suite; skipped with `platform:` where a deny ACE does not block enumeration)
- **Ported from:** `RestoreServiceTests.A_restore_whose_safety_backup_fails_reports_step_one_and_no_further_step@v1.0.2`
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a safety backup that fails aborts before anything else is written. The archive folder is made unreadable for the current user, which fails the safety backup (`SafetyBackupFailed`); the steps recorded are exactly `[1]` and the saves are byte-identical. v1 returned early when the ACL could not be applied; the contract skips through the probe.

### BHV-RESTORE-040 — Saves only in an unreadable subfolder stop the restore before the swap
- **Test:** `RestoreContract.Restore_with_saves_only_in_an_unreadable_subfolder_stops_before_the_swap` (acceptance suite; skipped on v1 with `decision:OD17`, and with `platform:` where a deny ACE does not block enumeration)
- **Ported from:** none (new test; no v1 test covers it)
- **Replaced v1 behaviour:** v1's `ReparseFile.HasAnyFile` treats a subfolder that throws while it is listed as holding no file (the `continue` statements at `src/SavegameBunker/Services/ReparseFile.cs#L53@v1.0.2`, `#L63@v1.0.2` and `#L72@v1.0.2`), and restore asks it whether a safety backup is owed (`src/SavegameBunker/Services/RestoreService.cs#L105@v1.0.2`). A save folder whose only file sits in an unreadable subfolder therefore reads as "nothing to protect": the safety backup is skipped and the swap goes ahead. This was a suspected defect that no v1 test covered and that v1 was not investigated for; running the test body against `V1Driver` while porting ended `Restored`, not `Failed`. v2 treats "access denied" as never "empty" (OD17): the restore ends `Failed` with `SafetyBackupIncomplete` (or `SafetyBackupFailed`), before the swap
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the swap deletes the current save set, which is only defensible because a verified copy of it exists first. The test holds that the folder still holds only the unreadable subfolder, nothing of the archive is in it, no restore folder sits beside it and no archive was deleted.

### BHV-RESTORE-041 — A save folder that is a junction is replaced at its target and the link stays
- **Test:** `RestoreContract.Restore_into_a_save_folder_that_is_a_junction_replaces_the_target_and_keeps_the_link` (acceptance suite; skipped on v1 with `decision:OD17`, and with `platform:` where junctions cannot be created)
- **Ported from:** none (new test; no v1 test covers it)
- **Replaced v1 behaviour:** v1 swaps by moving the save folder path itself aside (`src/SavegameBunker/Services/RestoreService.cs#L175-L180@v1.0.2`) and renaming the extracted folder into that path (`#L199@v1.0.2`). When the save folder is a junction, the link is what moves, and a plain folder takes its place. This was a suspected defect that no v1 test covered and that v1 was not investigated for; running the test body against `V1Driver` while porting ended `Restored` with the save folder no longer a link. v2 swaps at the resolved target (OD17, requirement RST-04): the result is `Restored`, the path is still a reparse point to the same target, the target holds the archive's files and not the file it held before, and the safety copy the result names holds what the target held
- **Why it matters:** [Links are never followed](../invariants/links-are-never-followed.md): the link is the user's own arrangement (a save folder kept on another drive, say) and a restore must replace what it points at, not the arrangement. The junction and its target are built below the test's root by `LayoutGenerator.LinkedSaveFolder`, and the temporary root is removed without following the link.

### BHV-RESTORE-071 — The question carries the folders, the archive and the time of the newest save
- **Test:** `RestoreEngineTests.The_question_carries_the_cataloged_folder_the_target_the_archive_and_the_newest_save_write`, `RestoreEngineTests.The_question_names_the_archive_as_it_is_on_disk_not_as_the_caller_passed_it`, `RestoreEngineTests.The_question_says_whether_the_manifest_holds_every_file_whatever_the_name_says`, `RestoreEngineTests.The_result_says_whether_the_restored_archive_holds_every_file` and `RestoreEngineTests.The_newest_save_write_is_null_for_a_missing_and_for_an_empty_save_folder` (Core tests, both legs; mirrors the acceptance rows BHV-RESTORE-005, 009 and 010 at engine level)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): Core words nothing (CONT-04), so the question is data: `RestorePrompt` holds the cataloged save folder, the resolved target (they differ only for a link), the archive record as the listing reads it from disk (never the caller's, which may be stale and would then ask about another date or kind than the file has) and the newest last-write time of any live save, null when the folder is missing or holds no file. The view builds the "restoring undoes everything you played since" warning from it (D-05). `ArchiveIsComplete` comes from the manifest, not the file name, so a partial archive renamed by hand still says false; without a manifest that speaks for it, only a name with `-partial` says false (BHV-RESTORE-166) and it is otherwise null, and no view may word null as complete. `RestoreRestored.ArchiveIsComplete` repeats the answer from the inspection the restore used, so an archive that could only be read after the question is still announced as partial. The engine reads the target with a metadata walk before the question and writes nothing.

### BHV-RESTORE-072 — A declined restore writes nothing and reports nothing
- **Test:** `RestoreEngineTests.A_declined_restore_writes_nothing_and_reports_nothing` (Core tests, both legs; mirrors the acceptance rows BHV-RESTORE-006 and 025 at engine level)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): OD13 asks first, so everything before the question only reads. The test wraps the file seam and asserts that the call log of a declined restore is empty (no counted call of any kind), the archive folder holds the same names with the same bytes, no journals folder was created, no sibling folder exists, the saves are unchanged and not one progress report was made.

### BHV-RESTORE-073 — A save file nobody can read stops the restore before any write, naming the file
- **Test:** `RestoreEngineTests.A_save_file_another_process_holds_stops_the_restore_before_any_write_and_names_the_file` (Core tests, skipped with `platform: file-lock` off Windows; mirrors the acceptance row BHV-RESTORE-002 at engine level)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): after the answer and before `EnsureBackup` the engine walks the save folder again and opens every file for shared read (OD20, research D10). A file held without sharing returns `Stopped` with the same shape `EnsureBackup` returns for an unreadable walk: `SaveFilesUnreadable` naming the file's absolute path and an unreadable list holding it with its reason, so one caller maps the probe and `EnsureBackup`'s own second-line check alike. The call log of the run is empty, so not even a staging file exists under the backup root, and the question was asked once.

### BHV-RESTORE-074 — The safety copy gates the restore, is an ordinary archive, and is owed only when something would be replaced
- **Test:** `RestoreEngineTests.A_safety_copy_that_fails_stops_the_restore_and_reports_only_step_one`, `A_safety_copy_that_is_reused_lets_the_restore_continue_and_names_the_archive_that_served`, `A_cancel_inside_the_safety_copy_cancels_the_restore_and_leaves_no_journal_and_no_staging_file`, `A_safety_copy_is_an_ordinary_archive_the_result_names_by_the_path_of_a_file_that_exists` and `A_missing_and_an_empty_save_folder_restore_with_no_safety_copy_and_no_new_archive` (Core tests, both legs; mirror the acceptance rows BHV-RESTORE-003, 008, 009, 010, 012 and 026 at engine level)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the swap deletes the old saves only because a copy of them exists first, and `RestoreGate.MayContinue` is the one place that decides (OD13). `Created` and `Reused` continue (a reused archive is named as the safety copy, OD8), `NothingToProtect` continues with no copy, and a failed safety copy returns `Stopped` after step 1 with the saves, the journals folder and the siblings untouched; a cancel inside `EnsureBackup` returns `Cancelled` with no journal and no staging file. The result's `SafetyCopy.FullPath` equals, under the Windows path comparer, an archive file that exists in the game's folder, its name is not the legacy pre-restore kind and no new name carries the suffix (RST-05, OD15). A missing and an existing empty save folder restore with `SafetyCopy` null and no archive written.

### BHV-RESTORE-075 — A journal that names the target, or a journals folder nobody can list, refuses the restore before the question
- **Test:** `RestoreEngineTests.A_valid_journal_that_names_the_target_refuses_the_restore_before_the_question`, `A_conflicting_pair_of_journals_for_the_target_refuses_the_restore_too`, `A_journals_folder_that_cannot_be_listed_refuses_the_restore_with_its_own_code` and `A_journal_that_names_another_target_does_not_refuse_the_restore` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): an interrupted restore owns its target until recovery settles it (RST-02, RST-06), and a second restore moving the same folders would destroy what the journal protects. `JournalStore.CheckTargetAsync` answers once: a valid or conflicting journal naming the target gives `FailedPendingRecovery(RestoreInterrupted)` with no question, and a journals folder that cannot be listed, or a journal in it that cannot be read (BHV-RESTORE-053), gives `Failed(JournalFolderUnavailable)`, because nobody can say whether a journal owns the target. A journal naming another target does not refuse. The engine holds no lock of its own: two direct callers of `RestoreAsync` can both pass this check before either publishes, and only the single-slot `OperationQueue` keeps two restores apart, for a host that runs them through it (review round 2, T-05-53, accepted).

### BHV-RESTORE-076 — Restore reports three steps once each, and the safety copy's own steps are details of step one
- **Test:** `RestoreEngineTests.A_restore_reports_walking_extracting_and_swapping_once_each_and_nothing_final` and `A_restore_with_nothing_to_protect_reports_exactly_the_three_steps` (Core tests, both legs; mirror the acceptance rows BHV-RESTORE-024 to 028 at engine level)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the user sees step 1 (Walking) after yes, step 2 (Extracting) before the extraction and step 3 (Swapping) before the move-aside. `EnsureBackup`'s own reports reach the caller through a relay that drops its Walking, Publishing and final reports and forwards Hashing, Packing and Verifying, so step 1 does not repeat and the safety copy cannot end the whole restore; extraction byte progress is the same step 2. A declined restore reports nothing (BHV-RESTORE-072), and a failed safety copy reports step 1 and nothing after it (BHV-RESTORE-074).

### BHV-RESTORE-130 — An archive that is not this game's own is refused before the question
- **Test:** `RestoreEngineTests.An_archive_outside_the_games_archive_folder_is_refused_before_the_question` and `An_archive_of_another_game_copied_into_this_games_folder_is_refused_before_the_question_and_nothing_is_written` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the caller's `StoredArchive` is only a path (T-05-10), and a v2 archive carries its game id in the manifest. The engine accepts only a direct child of the game's archive folder (`ArchiveNotInBackupFolder`), reads the manifest from the file, and refuses one that names another game (`ArchiveGameMismatch`, T-05-38), so an archive of game B copied by hand into game A's folder never replaces A's saves. Both refusals come before the question, with the saves, the archive folder, the journals folder and the siblings untouched. Plan 05-05's inspector keeps the check.

### BHV-RESTORE-161 — A backup with a matching manifest and a corrupt payload is never the safety copy
- **Test:** `RestoreContract.A_newest_backup_with_a_matching_manifest_and_a_corrupt_payload_is_never_the_safety_copy` (acceptance suite)
- **Why it matters:** v2.0 acceptance case 1. The list of the newest backup still equals the saves, but one byte of its payload is damaged: taken as the safety copy it would be the only copy of saves about to be replaced, and unreadable. "Back up" writes a new archive instead of answering "already backed up", a restore of an older backup writes a fresh safety copy and names that one, and the damaged archive is left byte-identical. The backup half at engine level is [BHV-BACKUP-305](backup-engine.md).

### BHV-RESTORE-166 — An archive without a list of its own is judged by its name
- **Test:** `RestoreEngineTests.A_v1_backup_named_partial_says_so_in_the_question_and_in_the_result` (Core tests, both legs)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): v1 wrote no manifest and marked a backup that had to leave a locked file out with `-partial` in its name. The question must say that files will be missing. The same holds for an archive that could not be read at the question. A manifest, when there is one that fits, still wins over the name (BHV-RESTORE-071).
