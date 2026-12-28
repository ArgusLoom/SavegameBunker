---
type: behavior
description: "The v2 archive relocator: copying each game's archives to a new backup folder through staging, verifying every copy, never overwriting, idempotent, with its fault rows; the engine half of 'change backup folder'"
last_verified: 2026-12-18
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
  - .planning/phases/04-backup-and-status/04-09-SUMMARY.md
---

# Archive relocation

Entries for `ArchiveRelocator` (BAK-15, reached as `EngineServices.Relocator`): the engine half of "change backup folder". Phase 7 wires it to the UI; until then only tests call it. The tests hold the behaviour and this page maps each ID to its test. The relocator has no acceptance driver member and no contract: it exists only in v2, so the Core tests are its proof. The one acceptance test that uses it is the upgrade drill (BHV-BACKUP-355), which tells a story across the engine and so takes the engine from the driver.

The relocator only adds files to the new folder. For each game it lists the source archives; a game with none stops there and creates nothing. Otherwise it creates the game's folder at the new root, sweeps the engine's stale staging files (`.<32 hex>.zip.tmp`, BHV-BACKUP-343) there, and handles each archive in listing order. When the name is free it copies to a hidden `.<guid>.zip.tmp`, verifies the copy like a fresh backup (the same verifier), compares the copy's whole-file SHA-256 with its original's, and only then publishes without replacing. When the name is taken, the same hash comparison decides between "already present" and a conflict. The originals are never passed to a mutating call, and an existing archive is never replaced. An old root that does not exist (an unplugged drive, an offline share) is refused with `BackupRootUnavailable` before any write, because it would otherwise list as "no archives" and end as an empty success. A problem with one archive or game is in the report (`GameRelocation.Problems`) and the rest still run.

A fault run counts 8 mutating file calls for one game with three archives and one stale staging file: create the game folder, delete the stale file, then a copy and a publish per archive. The crash, I/O-error and cancel rows run the relocator with a fault at each of them. The error texts for `RelocationConflict` and `RelocationSameRoot` are placeholders; Phase 7 owns the wording.

The two roots are compared on resolved paths (BHV-BACKUP-354), so a link or a junction that makes one root reach into the other is refused by name before any write. This replaces the earlier limit that compared absolute paths only; a same-named archive is still compared by content and never overwritten, so the check costs a copy nothing it did not already guard.

### BHV-BACKUP-320 — Each game's archives are copied with identical bytes, and a game without archives creates no folder
- **Test:** `ArchiveRelocatorTests.Each_games_archives_are_copied_with_identical_bytes_and_a_game_without_archives_creates_no_folder` (Core tests)
- **Why it matters:** BAK-15. Two games, three and zero archives: the three appear at the new root byte-identical and pass the verifier, the originals are unchanged and still there, no staging file is left and the second game gets no folder.

### BHV-BACKUP-321 — A same-named archive with identical bytes is already present and is not copied again
- **Test:** `ArchiveRelocatorTests.A_same_named_archive_with_identical_bytes_counts_as_already_present_and_is_not_copied_again` (Core tests)
- **Why it matters:** Idempotence for a partly finished relocation. The fault seam sees copies only for the two archives that were missing.

### BHV-BACKUP-322 — A same-named archive with other bytes is a reported conflict and both files stay
- **Test:** `ArchiveRelocatorTests.A_same_named_archive_with_other_bytes_is_a_reported_conflict_and_both_files_stay_as_they_are` (Core tests)
- **Why it matters:** T-04-28. `RelocationConflict` carries the archive's path at the new folder; neither file changes, and the other archives of the game are still copied.

### BHV-BACKUP-323 — A second run copies nothing, and the target lists exactly like the source
- **Test:** `ArchiveRelocatorTests.A_second_run_copies_nothing_and_the_target_lists_exactly_like_the_source` (Core tests)
- **Why it matters:** Idempotence and ordering. The second run reports every archive as already present and makes no copy or publish call; the new folder's listing names equal the old folder's, in listing order.

### BHV-BACKUP-324 — A new root that is the old root, or inside or around it, is refused before any write
- **Test:** `ArchiveRelocatorTests.A_new_root_that_is_the_old_root_or_inside_or_around_it_is_refused_before_any_write` (Core tests, four cases: the same root, the same root in other letter case with a trailing separator, a folder inside it, its parent)
- **Why it matters:** T-04-30. The result is a failure with `RelocationSameRoot` and the fault seam sees no counted call at all.

### BHV-BACKUP-325 — A new root that only shares a name prefix with the old one is a different folder
- **Test:** `ArchiveRelocatorTests.A_new_root_that_only_shares_a_name_prefix_with_the_old_one_is_a_different_folder` (Core tests)
- **Why it matters:** The overlap rule compares whole path segments, so `backups` and `backups-new` do not refuse each other.

### BHV-BACKUP-326 — A legacy archive is copied and verified by its names and lengths
- **Test:** `ArchiveRelocatorTests.A_legacy_archive_with_no_manifest_is_copied_and_verified_by_its_names_and_lengths` (Core tests)
- **Why it matters:** Every v1 archive moves with no migration (BAK-11); the verifier holds it to v1's rule because it has no manifest.

### BHV-BACKUP-327 — A torn copy fails that archive with VerificationFailed and is never published
- **Test:** `ArchiveRelocatorTests.A_torn_copy_fails_that_archive_with_VerificationFailed_and_is_never_published` (Core tests)
- **Why it matters:** T-04-29. A copy cut to half its length does not verify, and the problem keeps the verifier's code as its cause (`ArchiveCorrupt`); the staging file is deleted, the name is never published and the other archives still copy.

### BHV-BACKUP-328 — A copy that still verifies but differs from its source is never published
- **Test:** `ArchiveRelocatorTests.A_copy_that_still_verifies_but_differs_from_its_source_is_never_published` (Core tests)
- **Why it matters:** T-04-29. The verifier alone is not the proof: a copy with one trailing byte still verifies (the row asserts that first), and only the byte comparison with the original catches it.

### BHV-BACKUP-329 — A crash after any counted call leaves no unverified archive, and the next run completes
- **Test:** `ArchiveRelocatorTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_completes` (Core tests)
- **Why it matters:** CONT-08. After a crash at each of the 8 counted calls, every archive at the new folder verifies and equals its original, the originals are unchanged, and a clean run then ends with all three archives present and no staging file. The row checks the harness total equals the dry run's 8.

### BHV-BACKUP-330 — An I/O error at any counted call publishes nothing unverified, and the next run completes
- **Test:** `ArchiveRelocatorTests.An_io_error_at_any_counted_call_publishes_nothing_unverified_and_the_next_run_completes` (Core tests)
- **Why it matters:** An error is a problem in the report and never a failed relocation; the failed archive leaves no staging file of this run, and the failure of the stale-file sweep alone costs nothing.

### BHV-BACKUP-331 — A cancel after any counted call returns cancelled with no staging file and nothing unverified
- **Test:** `ArchiveRelocatorTests.A_cancel_after_any_counted_call_returns_cancelled_with_no_staging_file_and_nothing_unverified` (Core tests)
- **Why it matters:** CONT-06. A cancel deletes the staging file under `CancellationToken.None`; what was published before it is whole and verified, and a cancel after the last call cannot undo a finished relocation.

### BHV-BACKUP-332 — Progress counts the bytes of every archive handled and ends with one final report
- **Test:** `ArchiveRelocatorTests.Progress_counts_the_bytes_of_every_archive_handled_and_ends_with_one_final_report` (Core tests)
- **Why it matters:** The total is every listed archive's size across all requested games; each archive adds its size (copied, already present or failed alike), no report ever shows fewer bytes than the one before, and exactly the last report is final. The test no longer pins the number of reports: reports from inside a copy (BHV-BACKUP-350) and a first report at zero (BHV-BACKUP-349) join the one per archive.

### BHV-BACKUP-333 — An old root that cannot be reached is refused instead of reporting nothing to copy
- **Test:** `ArchiveRelocatorTests.An_old_root_that_cannot_be_reached_is_refused_instead_of_reporting_nothing_to_copy` (Core tests)
- **Why it matters:** BAK-15. A caller that switches the catalog to the new root on success would abandon every archive on a missing old root with no signal. The result is a failure with `BackupRootUnavailable` naming the old root, the fault seam sees no counted call and the new root is not created.

### BHV-BACKUP-342 — A read-only source whose copy fails leaves no staging file behind
- **Test:** `ArchiveRelocatorTests.A_read_only_source_whose_copy_fails_leaves_no_staging_file_behind` (Core tests)
- **Why it matters:** Review finding IN-07. The copy keeps the source's read-only flag (so a published copy stays as protected as the original), which made the staging file undeletable after a failed check. The file seam now clears the flag when it deletes (BHV-BACKUP-341), so the discard removes the staging file and the other archives still copy.

### BHV-BACKUP-348 — A copied archive is flushed to disk before it is verified and published, and its bytes are reported on the way
- **Test:** `PhysicalFileOperationsTests.CopyNew_through_the_interface_reports_growing_byte_counts_that_end_at_the_source_length` (Core tests)
- **Why it matters:** Review R2-IN-02. `IFileOperations.CopyNewAsync` takes an `IProgress<long>?` and flushes the target to disk before its handle closes, so the verify and publish that follow cannot bless a copy that only looked complete after a power cut (process death is not power loss: a kill leaves the bytes the OS already holds, a power cut does not). No test can observe a flush, so the test proves the progress half (more than one report for a source larger than the copy buffer, never falling, ending at the source length) and the flush is held by the call in `CopyNewAsync` itself, which the plan's source check reads.

### BHV-BACKUP-349 — Progress says how many archives are done of how many
- **Test:** `ArchiveRelocatorTests.Progress_says_how_many_archives_are_done_of_how_many_and_an_archive_already_present_counts_as_done` (Core tests)
- **Why it matters:** G15. `OperationProgress.ItemsDone` and `ItemsTotal` let the copying dialog say "6 of 14 backups". For three archives of two games every report has `ItemsTotal` 3 and `ItemsDone` goes 0, 1, 2, 3, never falling; the report that ends an archive always reaches the caller. An archive that is already present at the new folder (a second run) or that failed counts as done and adds its size once. Reports of other operations leave both members null, and `OperationKind.Relocation` names the operation in the queue.

### BHV-BACKUP-350 — Bytes move inside one archive and never fall
- **Test:** `ArchiveRelocatorTests.Bytes_move_inside_one_archive_larger_than_the_copy_buffer_and_never_fall` (Core tests)
- **Why it matters:** PA-18. One archive can be several gigabytes, so a figure that moves only when an archive ends would look stuck. The bytes the running copy has written count on top of the finished sum, pass through the producer's throttle, and are replaced by the archive's listed size when it ends, so the sum is exact whatever the copy reported and a second pass over the same archive cannot take it back.

### BHV-BACKUP-351 — The comparison names what the new folder lacks, by game and file name, with the old folder's totals
- **Test:** `RootComparisonTests.An_empty_or_missing_new_root_lacks_every_archive_with_the_totals_of_the_old_root`, `RootComparisonTests.An_archive_the_new_root_holds_by_game_and_file_name_is_not_missing_and_all_present_means_no_offer` and `RootComparisonTests.After_a_copy_cancelled_behind_the_first_archive_the_comparison_names_the_others_and_choosing_again_resumes` (Core tests)
- **Why it matters:** G17. `ArchiveRelocator.CompareRootsAsync(fromRoot, toRoot, games, ct)` answers with a `RootComparison`: the old folder's total archives, bytes and games with archives, and how many archives and bytes the new folder lacks. A new folder that is empty or does not exist lacks everything, and the query creates nothing and makes no counted file call. When the new folder holds all of them nothing is missing, so no copy is offered. After a copy cancelled behind its first archive the comparison names exactly the archives still missing, so choosing the folder again resumes the copy, and after a full copy none.

### BHV-BACKUP-352 — A same-named archive counts as present and is never overwritten
- **Test:** `RootComparisonTests.A_same_named_archive_with_other_bytes_counts_as_present_and_is_never_overwritten_by_the_copy` and `RootComparisonTests.A_case_difference_in_the_file_name_is_the_same_archive` (Core tests)
- **Why it matters:** T-07-07. Presence is the game folder and the file name, compared with the store's own rule that ignores case. An archive of the same name with other bytes is not offered, and the copy that follows reports `RelocationConflict` for it and leaves the existing file as it is, so the comparison can never lead to a replaced archive.

### BHV-BACKUP-353 — Nothing is missing from an old folder that is not there or cannot be listed
- **Test:** `RootComparisonTests.A_missing_old_root_says_so_and_nothing_is_missing`, `RootComparisonTests.An_old_root_on_a_volume_that_is_not_connected_says_so_and_nothing_is_missing` (Windows only) and `RootComparisonTests.An_old_game_folder_that_cannot_be_listed_is_named_and_not_counted_as_empty` (Windows only) (Core tests)
- **Why it matters:** An old folder that is missing or on an offline volume is a success whose `From` says `FolderMissing` or `VolumeOffline` (the answer of `ArchiveStore.ProbeRoot`) with every count zero, so the App words it and makes no offer. A game whose old archive folder cannot be listed is named in `Unreadable` and is not counted as empty: "cannot look" is not "nothing there".

### BHV-BACKUP-354 — One folder under two spellings is refused as the same root, by the comparison and the copy
- **Test:** `RootComparisonTests.One_folder_under_two_spellings_is_refused_as_the_same_root_by_the_comparison_and_the_copy` (a symlink to the old root, a symlink to a folder inside it, a junction to it on Windows, and a trailing separator) and `RootComparisonTests.A_root_that_does_not_resolve_in_time_is_unknown_and_names_that_root` (Core tests)
- **Why it matters:** T-07-08, T-07-09. Both roots are resolved through the bounded canonicalizer before any read or write, in one private rule that `CompareRootsAsync` and `RelocateAsync` share, so the offer and the copy cannot disagree. Equal or nested resolved roots fail with `RelocationSameRoot` and the file seam sees no counted call. A root that does not resolve within the 3 second limit fails with `LayoutUnknown` naming it and never as a pass. A root that does not exist yet resolves through its nearest existing parent. An old root that is missing or offline is not resolved: it holds nothing to copy and keeps its own answers (BHV-BACKUP-333, BHV-BACKUP-353).

### BHV-BACKUP-355 — A v1 backup folder is listed and restored in v2, and stays usable after a move to a new folder
- **Test:** `UpgradeDrillTests.A_v1_backup_folder_is_listed_and_restored_and_stays_usable_after_a_move_to_a_new_folder`, `UpgradeDrillTests.An_archive_the_player_renamed_in_v1_is_listed_without_a_v1_name_and_restores` and `UpgradeDrillTests.Copying_to_a_new_folder_leaves_the_v1_folder_byte_identical_and_a_second_copy_copies_nothing` (acceptance tests, both legs)
- **Why it matters:** APP-08, criterion 4, T-07-52. Two games, three archives written by v1 (one renamed by the player, listed with no v1 name and restorable) are opened by the real engine, listed newest first, restored with a yes (the saves become the two fixture files and the earlier saves are in a new v2 archive), compared with an empty new folder (every archive missing), copied (all copied, the old folder byte-identical by SHA-256), switched through the one catalog writer, listed from the new folder in the same order and restored again. The fixtures are only read; the drill works on copies. **Known limit, which the drill meets on the upgrade path ([BHV-STATUS-146](status-diff.md#bhv-status-146--a-restored-legacy-archive-still-reads-changed), SPEC section 4):** after a restore of a v1 archive the status check reads Changed, because the safety copy is the first archive with a manifest and a v1 archive has no manifest to match the saves against; one Back up press settles it and nothing is at risk. The plan text of 07-13 expected "not Changed", which the limit rules out; the drill pins Changed, and the owner decides whether the upgrade path should say otherwise.

### BHV-BACKUP-358 — An original that cannot be read is named itself, not the file it should have become
- **Test:** `ArchiveRelocatorTests.An_original_that_another_program_holds_is_named_and_not_called_a_failed_write` (Core tests)
- **Why it matters:** Found in the acceptance of Phase 7, 2026-12-28. The copy reads and writes in one call, so a locked archive in the old folder was reported as a file in the new folder that "could not be written", which sends the player to the wrong drive. After a failed copy the original is read once: when that fails too, its own error is reported.

### BHV-BACKUP-360 — A v1 backup with a stale list is not copied by a change of the backup folder
- **Test:** `ArchiveRelocatorTests.A_v1_backup_with_a_stale_list_is_not_copied_stays_where_it_is_and_the_others_are_copied` (Core tests)
- **Why it matters:** D-04. A copy is published only after it verified against its list, and this archive never does. It stays in the old folder, the report names it, and the other archives are copied.
