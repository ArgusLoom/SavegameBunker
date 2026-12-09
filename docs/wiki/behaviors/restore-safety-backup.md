---
type: behavior
description: "The safety copy a restore takes first, the question it asks, and how v2 changes both: ask first (OD13), plain safety archives (OD15), a readability probe (OD20), reuse (OD8), and two v1 defects closed by design (OD17)"
last_verified: 2026-12-08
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
they change assert the v2 expectation and are skipped on v1 with `decision:`:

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
