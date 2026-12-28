---
type: behavior
description: "The recovery state table of an interrupted restore as one pure function (which row the journal and the four folders fall into, what is silent, what is asked, why no prompt is a dead end) and the write-once journal it reads (RST-06, RST-07, RST-09)"
last_verified: 2026-12-16
status: stable
applies_to: v2
sources:
  - .planning/phases/05-restore/05-01-PLAN.md
  - .planning/phases/05-restore/05-DECISION-INPUTS.md
  - .planning/phases/05-restore/05-REVIEWS.md
---

# Restore recovery

Entries for `RestoreRecoveryTable.Decide` (RST-07, RST-09): the one function that says what happens after a restore was
interrupted. It reads only what the journal and the disk show (the journal condition, whether the save folder existed
before, the presence of the save folder and of its `-old-`, `-tmp-` and `-trash-` siblings, the state of the safety
archive and whether that archive holds everything in the aside folder) and never the catalog. The state table that is its
specification lives in `.planning/phases/05-restore/05-01-PLAN.md`; the plan was written before any restore code, so
the engine and the recovery facade can only agree with it. The tests hold the behaviour and this page maps each ID to its
test. The sentence a user reads is Phase 7's; the decision carries no text.

The function is pure: the same input gives the same decision, with no I/O, no clock and no catalog. A decision is either
exactly one silent action and no choice, or no silent action and a list of choices that always contains `KeepFolders`,
the choice that deletes only the journal file and leaves every folder under its marker name for the startup leftover
report. The order of the entries below follows the table: classification first, then the rows.

### BHV-RESTORE-042 — Decide is total, pure and never a dead end
- **Test:** `RestoreRecoveryTableTests.Decide_is_total_over_all_13608_inputs_and_every_decision_has_no_dead_end` (Core tests; the same class holds the unobservable, unpublished and coverage-normalisation cases)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the recovery table is only a safety argument if it answers for every state the disk can be in. The test walks all 13608 combinations of journal condition (4), `LiveExistedBefore` (2), the four folder presences (3 each, one of them Unknown), the seven safety states and the three coverages, and requires a non-null decision that is either silent with no choice or a prompt that contains `KeepFolders`. A folder whose presence cannot be read, an unreadable journal and two journals for one target offer `KeepFolders` and nothing else, and a lone journal tmp file that the strict reader refuses is deleted silently, because the process stopped before the publish and no restore step had run. A coverage value counts only when the safety archive is verified and exactly one aside folder exists; for every other input `Decide` returns what it returns for coverage NotChecked.

### BHV-RESTORE-043 — Every input falls into the row the table names
- **Test:** `RestoreRecoveryTableTests.Every_input_maps_to_the_row_the_table_names` (Core tests; `R1_a_journal_beside_an_intact_save_folder_is_discarded_silently` and `The_row_list_covers_all_16_combinations_and_every_row_is_reachable` sit beside it)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): each of the 16 present/absent combinations of the save folder, the old folder, the staging folder and the trash folder is listed once and maps to rows R1 to R12 (R10 holds two combinations and R11 four), with the four rows outside the grid (a folder that cannot be observed, an unreadable journal, an unpublished journal and two journals for one target). R1 is the case where only the journal is left beside an intact save folder: it is discarded silently, for both values of `LiveExistedBefore` and every safety state.

### BHV-RESTORE-044 — Only the rows that cannot lose the previous saves are silent
- **Test:** `RestoreRecoveryTableTests.R2_staging_beside_the_live_folder_is_cleaned_silently_for_every_safety_state_and_coverage`, `RestoreRecoveryTableTests.R8_and_R9_with_no_live_folder_to_protect_clean_silently` and `RestoreRecoveryTableTests.R5_and_R6_clean_silently_only_when_the_archive_is_verified_and_covers_the_aside_folder` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): recovery acts without asking in the states where nothing is at risk (staging beside an intact live folder, a journal beside an intact folder, a staging folder or an empty disk when the save folder never existed) and in the two states where the swap was complete and the old folder is a leftover (R5 live and old, R6 live and trash) when, and only when, the safety archive is verified and every file in that aside folder is provably in it (RST-09, one deletion rule). Every other safety state or coverage turns the cleanup into a prompt whose only choice keeps the folders.

### BHV-RESTORE-045 — The prompt rows offer the choices the table lists
- **Test:** `RestoreRecoveryTableTests.R3_offers_FinishRestore_and_PutOldBack_from_the_old_folder_and_drops_Finish_only_for_a_known_uncovered_folder`, `R3_with_a_verified_archive_and_unchecked_coverage_still_offers_FinishRestore`, `R4_offers_PutOldBack_from_the_old_folder_for_all_seven_safety_states_and_all_coverages`, `R8_and_R9_with_a_live_folder_to_protect_offer_the_safety_archive_only_when_it_is_verified`, `R10_offers_the_safety_archive_only_with_a_live_folder_to_protect_a_verified_archive_and_a_covered_trash` and `R7_R11_and_R12_only_offer_KeepFolders` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): R3 (live moved aside, staging not yet in) offers finishing the restore and putting the old saves back from the old folder; finishing is withdrawn only when the old folder is known not to be in the safety archive. R4 (only the old folder left) offers putting it back for every safety state, including a volume that is not found and a corrupt archive, because its source is the folder on the save volume. R8, R9 and R10 can bring the previous saves back only from a verified safety archive, and R10 also needs the trash folder covered by it. The states the swap never produces, and the one where the game recreated the folder mid-swap, offer nothing but keeping the folders.

### BHV-RESTORE-046 — The safety state changes only the sentence and the silence
- **Test:** `RestoreRecoveryTableTests.PreviousSavesAreSafe_holds_exactly_for_a_valid_journal_a_verified_archive_and_no_uncovered_aside_folder`, `Varying_the_safety_state_and_coverage_changes_only_the_safe_flag_and_the_choices_the_table_names`, `NeedsSafetyVerdict_is_false_for_a_bad_journal_an_unknown_folder_no_archive_and_the_silent_rows_that_never_read_it` and `NeedsCoverage_is_true_only_for_a_valid_journal_a_verified_archive_and_exactly_one_aside_folder` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): for a fixed journal and folders, the safety state and the aside coverage may change `PreviousSavesAreSafe` (the sentence Phase 7 chooses), silent versus prompted in R5 and R6, whether finishing is offered at R3 and whether the put-back from the safety archive is offered at R8, R9 and R10, and nothing else; `KeepFolders` and the put-back from the old folder never depend on them. `NeedsSafetyVerdict` and `NeedsCoverage` tell the recovery facade when verifying the archive, or hashing the aside folder, can change the answer, so neither runs for a row that does not read it.

### BHV-RESTORE-047 — No put-back from the trash, no move-in without an old folder
- **Test:** `RestoreRecoveryTableTests.Put_old_back_comes_from_the_old_folder_or_the_verified_archive_and_never_from_the_trash_folder` and `FinishRestore_is_offered_only_in_R3_with_the_old_folder_present_and_the_live_folder_absent` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the put-back from the old folder needs the live folder absent, the old folder present and no trash; the put-back from the archive needs the live and old folders absent, a live folder before the restore and a verified archive, in R8, R9 or a covered R10; a trash folder is never a source. Finishing the restore needs the old folder present and the live folder absent, so the staging folder is trusted only when the previous saves exist beside it.

### BHV-RESTORE-049 — No dead end, and no choice deletes an aside folder that is not covered
- **Test:** `RestoreRecoveryTableTests.A_silent_cleanup_of_an_aside_folder_needs_R5_or_R6_a_verified_archive_and_covered_coverage` and `No_choice_deletes_an_aside_folder_that_is_not_covered_and_every_prompt_can_be_ended` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): one deletion rule (review round 5): Core deletes an aside folder only when the safety archive is verified and holds every file in it, silently or after a click; a click never replaces the proof. Every prompt offers `KeepFolders`, which deletes only the journal file and leaves every folder under its marker name for the startup leftover report, so no recovery state blocks further restores of a game for good. The step sequences that delete an aside folder (finishing at R3 with the folder covered, the cleanup at R5 and R6, the put-back at R10) compute the coverage again by content as the last read-only step before their first mutation and stop with no change when the result is not covered; the facade that runs them is plan 05-09 (review round 2).

## The journal (RST-06)

The recovery table reads the journal and the disk and never the catalog, so everything it needs is written into one record,
`RestorePlan`, before the restore changes a folder. `JournalStore` publishes it, lists it and deletes it, all through
`IFileOperations`. The journals folder is `<LocalDataRoot>/journals`, handed to Core through the `AppLocations` that
`EngineServices.Create` already takes (App gives `%LOCALAPPDATA%\SavegameBunker`; tests give a temp folder), so there is no
sixth parameter and everything runs on Linux too.

### BHV-RESTORE-050 — A journal is published whole, listed through the strict reader and deleted only on request
- **Test:** `JournalStoreTests.A_published_plan_is_one_json_file_under_the_local_data_root_and_reads_back_equal`, `Delete_removes_the_journal_and_deleting_it_again_succeeds` and `A_folder_that_does_not_exist_lists_as_readable_and_empty` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): recovery acts on the journal, so a visible `<restoreId>.json` must always be complete. The store creates the folder, writes `<restoreId>.json.tmp` flushed and moves it to `<restoreId>.json` without overwriting, three counted calls, so a crash leaves either no `.json` or a whole one. A published plan reads back equal, sub-second ticks included. A missing folder lists as readable and empty, and deleting a journal that is already gone succeeds.

### BHV-RESTORE-051 — The strict reader refuses every malformed or foreign journal
- **Test:** `RestorePlanJsonTests.A_plan_survives_serialization_and_parsing_with_and_without_a_safety_archive`, `RestorePlanJsonTests.A_file_one_byte_over_64_KiB_is_refused_before_it_is_parsed`, `RestorePlanJsonTests.A_truncated_file_the_torn_case_is_refused`, `RestorePlanJsonTests.An_unknown_member_is_refused`, `RestorePlanJsonTests.A_missing_member_is_refused_for_every_member_including_the_nullable_ones`, `RestorePlanJsonTests.An_unknown_format_or_version_is_refused`, `RestorePlanJsonTests.A_restore_id_that_is_not_32_lower_case_hex_digits_is_refused`, `RestorePlanJsonTests.A_relative_path_is_refused`, `RestorePlanJsonTests.A_target_with_a_trailing_separator_is_refused_because_its_names_would_sit_inside_it`, `RestorePlanJsonTests.A_folder_name_that_is_not_target_plus_marker_plus_id_beside_the_target_is_refused`, `RestorePlanJsonTests.A_safety_archive_for_a_save_folder_that_did_not_exist_is_refused` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): recovery moves and deletes folders on the strength of what the journal says, and the journal sits in a user-writable folder where a crash can tear it and a person can edit it. The reader therefore refuses a file over 64 KiB before parsing it, an unknown or missing member (the nullable ones included), an unknown format or version, a restore id that is not 32 lower-case hex digits, a relative path and a target that ends in a separator. It also refuses any staging, old or trash name that is not exactly `target + marker + restoreId`, so a journal can never point recovery at a folder it did not derive from the target, and a safety archive recorded for a save folder that did not exist. A refused file is reported, never repaired, and never deleted by the reader (T-05-04).

### BHV-RESTORE-052 — Listing reports what it cannot trust and deletes nothing
- **Test:** `JournalListingTests.A_torn_json_is_invalid_and_listing_leaves_its_bytes_alone`, `A_json_over_the_size_limit_is_invalid_and_stays_on_disk`, `Two_valid_plans_for_the_same_target_in_another_case_are_both_conflicting_and_a_third_is_not`, `A_tmp_file_beside_its_json_is_ignored` and `A_journals_folder_that_cannot_be_observed_is_not_readable_rather_than_empty` (Core tests; the last one skips with `platform: deny-acl` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a torn or oversized `.json` is `Invalid` and stays byte for byte on disk until the user's KeepFolders choice deletes it through `DeleteAsync`; listing never deletes. Two valid plans naming the same target under the Windows path comparer are both `Conflicting`, because recovery cannot say which of them describes the folders. A `.json.tmp` beside its `.json` is a finished publish and is ignored. The journals folder is looked at with `File.GetAttributes`: only not-found (the first run has no parent folder either) is readable and empty; a denial or an I/O error is not readable, never "no journals".

### BHV-RESTORE-053 — A lone tmp that parses is a journal, and one question decides whether a target is taken
- **Test:** `JournalListingTests.A_lone_tmp_holding_a_complete_plan_is_a_valid_journal_whose_path_is_the_tmp_file`, `A_lone_tmp_holding_half_a_plan_is_staging_only_and_stays_on_disk`, `A_valid_or_conflicting_journal_naming_the_target_blocks_it`, `A_journal_naming_another_target_an_invalid_journal_and_a_torn_lone_tmp_block_nothing`, `A_missing_journals_folder_blocks_nothing_and_a_file_in_its_place_cannot_be_listed`, `A_journal_that_cannot_be_read_is_never_StagingOnly_and_blocks_a_restore` and `A_lone_tmp_that_cannot_be_read_is_prompted_and_never_deleted_silently` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the journal content is flushed before it is published, but the publish rename is not, and .NET has no portable way to flush a folder. A power loss can therefore leave a complete `<id>.json.tmp` beside restore steps that did reach the disk. A lone tmp that the strict reader accepts is listed `Valid` with the tmp file as its path, so recovery acts on it by its row; only a lone tmp the reader refuses is `StagingOnly`, which means the process stopped before the publish and no restore step had run. `CheckTargetAsync` is the one question a restore asks before it starts: `OpenJournal` when a valid or conflicting journal names the target (compared ignoring case), `CannotList` when the journals folder cannot be listed or a journal in it cannot be read, `None` otherwise; a file the reader refuses names no trusted target and never blocks, and KeepFolders is always the user's way out of a block. A file that cannot be read (a lock, access denied) was not refused: tmp or not, it is `Invalid` with `Unreadable` set, so recovery only ever prompts for it and never deletes it without asking (T-05-33).

## The recovery facade (RST-07, RST-09, RST-10)

`EngineServices.Recovery` is the startup side of the table. It lists journals, observes the four folders with the same `FolderObserver.Observe` the running restore uses, verifies the safety archive only when `NeedsSafetyVerdict` says the verdict can change the decision, and hashes the aside folder only when `NeedsCoverage` says so. It holds no catalog and never resolves a save template. `EngineServices.Leftovers` is separate on purpose: the leftover report must walk the catalog, and recovery must not.

### BHV-RESTORE-110 — An interrupted mid-swap can be finished from Core
- **Test:** `RestoreRecoveryTests.A_mid_swap_journal_is_scanned_assessed_and_finished_through_EngineServices_Recovery` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a crash after the move-aside leaves row R3. Scan finds the journal, Assess returns MidSwap with FinishRestore, PutOldBack and KeepFolders, coverage Covered and PreviousSavesAreSafe when the verified safety archive holds the old folder. Execute(FinishRestore) moves the staging folder in, removes the old folder and deletes the journal, and the save folder holds the staging files.

### BHV-RESTORE-111 — Silent rows run without a prompt and delete the journal
- **Test:** `RestoreRecoveryTests.Silent_rows_leave_the_disk_as_the_tables_last_step_and_delete_the_journal` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): DiscardJournal (R1, and R9 when the save folder never existed), CleanStaging (R2, and R8 when there was nothing to protect), DeleteUnpublishedJournal (a lone tmp the reader refuses) and CleanLeftover (R5 and R6 only when the safety archive is verified and covers the aside folder, including a half-deleted trash whose remaining files are all in the archive) run with a null choice. Afterwards the journal is gone and no restore sibling remains.

### BHV-RESTORE-112 — A safety archive that is not verified never makes a delete silent
- **Test:** `RestoreRecoveryTests.A_safety_archive_that_is_not_verified_only_changes_the_sentence_and_never_deletes`, `RestoreRecoveryTests.A_locked_safety_archive_is_Unavailable_and_deletes_nothing`, `RestoreRecoveryTests.A_safety_archive_path_that_cannot_be_opened_is_Unavailable_not_Missing` (Core tests; the locked-archive row skips with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): an unreachable backup root is VolumeNotFound, a reachable root without the file is Missing, a lock or an offline file is Unavailable, and a failed verification is Corrupt. Each of those on R5 offers only KeepFolders, PreviousSavesAreSafe is false, coverage is not computed and Assess deletes nothing. R4 with VolumeNotFound still offers PutOldBack from the old folder, and executing it returns that folder to the save folder.

### BHV-RESTORE-113 — Rows the swap never produces offer only KeepFolders
- **Test:** `RestoreRecoveryTests.Rows_the_swap_never_produces_end_in_KeepFolders_and_nothing_else` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): R7 (the game recreated the folder), R11 (old and trash together) and R12 (live, staging and trash) have no silent action. The only choice keeps every folder and deletes the journal, so the startup report can name the folders and a later restore is not blocked forever.

### BHV-RESTORE-114 — Recovery will not act on a disk the user did not see
- **Test:** `RestoreRecoveryTests.A_disk_that_changed_since_the_assessment_is_not_acted_on` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): Execute re-reads the four folders and the safety archive's length and last-write time before the first step. The old folder disappearing, or the safety archive being touched, returns StateChanged with no mutation and the journal kept, so the next assessment decides from the new disk.

### BHV-RESTORE-115 — Recovery does not depend on the catalog
- **Test:** `RestoreRecoveryTests.RestoreRecovery_constructor_and_fields_include_no_catalog_type` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the journal already records every path. RestoreRecovery's constructor parameters and instance fields include no CatalogService, CatalogLoad, PathResolver or IPathCanonicalizer, so a hand-edited catalog cannot point a recovery action at a different folder (RST-07).

### BHV-RESTORE-116 — Open folder is derived once, in Core
- **Test:** `RestoreRecoveryTests.Open_folder_is_the_target_when_it_exists_its_parent_otherwise_and_the_journals_folder_for_an_unreadable_journal` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the UI must not invent the folder (D-07). It is the save folder when that folder exists, otherwise the parent where the siblings sit, and for an unreadable journal it is the journals folder.

### BHV-RESTORE-117 — Leftovers beside cataloged save folders are reported and not touched
- **Test:** `LeftoverScannerTests.Leftovers_beside_a_cataloged_save_folder_are_reported_and_left_byte_for_byte`, `LeftoverScannerTests.A_game_whose_save_folder_does_not_resolve_is_skipped_and_the_rest_are_reported` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): startup lists every `-tmp-`, `-old-` and `-trash-` sibling of a cataloged save folder and leaves the bytes alone (RST-10). A sibling of a leaf that is not in the catalog is not reported. A game whose path does not resolve is skipped; the others are still reported. While the journals folder cannot be listed, nothing is reported (`LeftoverScannerTests.Nothing_is_reported_while_the_journals_cannot_be_listed`), because recovery may own any of the folders. A leftover whose catalog entry was removed is not reported, because the walk is cataloged games only.

### BHV-RESTORE-118 — A folder a valid or conflicting journal names is recovery's, not a leftover
- **Test:** `LeftoverScannerTests.A_sibling_a_valid_journal_names_is_not_reported` and `LeftoverScannerTests.A_sibling_two_conflicting_journals_name_is_not_reported` (Core tests)
- **Test:** `LeftoverScannerTests.Nothing_is_reported_while_a_journal_cannot_be_read` (Core tests, skipped with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the scanner drops any path a valid or conflicting journal lists as its staging, old or trash folder. Recovery owns those. A stray sibling of the same save folder, with an id no journal names, is still reported. While one journal cannot be read (another program holds it), nothing is reported at all: the folder may be the one that journal names, and the warning would invite the player to delete the old saves.

### BHV-RESTORE-119 — KeepFolders deletes the journal and nothing else
- **Test:** `RestoreRecoveryTests.KeepFolders_deletes_only_the_journal_and_any_other_choice_is_a_caller_bug`, `RestoreRecoveryTests.A_parent_that_cannot_be_read_offers_only_KeepFolders` (Core tests; the deny-read row skips with `platform: deny-acl` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): every prompted row offers KeepFolders, including R7, an unreadable journal, two journals for one target, a folder that cannot be observed, and R6 when the safety archive is missing. Executing it deletes only that journal file. Every folder, and every other journal file, stays byte for byte, so the leftover report can name the folders and a new restore of the game is no longer blocked. Any other choice on those rows throws, because the caller offered something the table does not.

### BHV-RESTORE-139 — Aside coverage is the safety manifest's content, and an uncovered file wins
- **Test:** `RestoreRecoveryTests.Coverage_is_by_content_against_the_verified_safety_manifest`, `RestoreRecoveryTests.An_uncovered_file_wins_over_a_file_that_cannot_be_read` (Core tests; the unreadable-file row skips with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): when the archive is verified and exactly one aside folder is present, recovery hashes every file against the manifest. A file the manifest lacks, or whose length or SHA-256 differs, is NotCovered, and that wins over another file that could not be read. An unreadable file with nothing known to be uncovered is NotChecked. R5 with a late write is NotCovered and offers only KeepFolders. A half-deleted trash whose remaining files are all in the archive is Covered and cleans up silently. Missing plus a late write stays KeepFolders, and the late file is still there after KeepFolders.

### BHV-RESTORE-140 — A safety archive of another game is corrupt
- **Test:** `RestoreRecoveryTests.A_safety_archive_of_another_game_is_Corrupt` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a manifest whose game id is not the journal's game is Corrupt, the same as a failed verification. PutOldBack from that archive is not offered, so one game's backup cannot be written over another's saves.

### BHV-RESTORE-141 — FinishRestore re-checks staging before it moves anything
- **Test:** `RestoreRecoveryTests.FinishRestore_at_R3_refuses_staging_whose_bytes_no_longer_match_the_archive` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): at R3, FinishRestore first reads the staging folder against the archive that was being restored. A flipped byte, or an archive that cannot be read, returns Failed with VerificationFailed, no folder moved and the journal kept. A second assessment still offers FinishRestore, PutOldBack and KeepFolders.

### BHV-RESTORE-142 — Recovery does not act on a restore this process is still running
- **Test:** `RestoreRecoveryTests.Recovery_skips_a_restore_that_is_still_running_in_this_process` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): Scan omits a journal whose restore id is registered in the shared ActiveRestores, and Execute on an assessment of that journal returns StateChanged with no mutation. After the restore ends, nothing of it is listed.

### BHV-RESTORE-143 — Long actions report bytes and can be cancelled until the first move
- **Test:** `RestoreRecoveryTests.A_cancel_before_the_first_move_stops_and_a_cancel_after_it_does_not`, `RestoreRecoveryTests.Cancelling_during_extraction_of_PutOldBack_leaves_row_R8_and_a_second_run_finishes`, `RestoreRecoveryTests.PutOldBack_from_the_safety_archive_reports_the_extracted_bytes`, `RestoreRecoveryTests.A_failed_move_in_of_PutOldBack_from_the_archive_leaves_row_R8_and_a_second_run_finishes`, `RestoreRecoveryTests.A_second_call_does_not_make_a_committed_one_cancellable_again` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the token is checked before each step until the first folder move, and the extraction receives it. Cancelled before Execute writes nothing. Cancelled during the extraction of PutOldBack at R9 returns Cancelled, the disk is row R8 and a second Execute finishes. Cancelled after the first move, the action completes. PutOldBack from the safety archive reports extracted bytes and ends at the archive's total. A move-in that fails leaves row R8 with the journal kept, and a second Execute finishes it. What a call has done (committed or not, the leftover it names) belongs to that call, so a second Execute on the shared facade cannot reset it.

### BHV-RESTORE-144 — Leftovers are looked for beside a link and beside its target
- **Test:** `LeftoverScannerTests.A_folder_found_beside_both_the_cataloged_path_and_its_resolved_target_is_reported_once`, `LeftoverScannerTests.A_v1_leftover_beside_a_junction_is_reported_together_with_one_beside_the_target` (Core tests; the junction row skips with `platform: junction` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): v1 moved a link itself, so its leftovers sit beside the cataloged path, which can differ from the resolved target. The scanner looks beside both and reports a folder found from both sides once. A save folder written with a trailing separator is looked beside, not inside. A v1 `-old-` sibling of the link is reported together with one beside the resolved target.

### BHV-RESTORE-145 — A lone tmp that parses is recovered by its row
- **Test:** `RestoreRecoveryTests.A_lone_parseable_tmp_journal_is_recovered_by_its_row_and_the_tmp_file_is_deleted` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the publish rename is not flushed. A lone `.json.tmp` that the strict reader accepts is a valid journal whose path is the tmp file. Assess gives its row, and the action deletes that tmp file when it finishes.

### BHV-RESTORE-146 — An aside folder is checked again immediately before it would be deleted
- **Test:** `RestoreRecoveryTests.A_file_written_into_the_aside_folder_after_the_assessment_stops_the_delete`, `RestoreRecoveryTests.A_file_written_into_the_old_folder_during_the_staging_check_stops_FinishRestore_before_any_move`, `RestoreRecoveryTests.A_trash_file_rewritten_with_the_same_length_and_its_old_time_is_kept`, `RestoreRecoveryTests.An_aside_file_that_cannot_be_read_at_execution_stops_a_silent_cleanup`, `RestoreRecoveryTests.An_unreadable_old_folder_is_not_deleted_when_FinishRestore_keeps_it` (Core tests; the two held-file rows skip with `platform: file-lock` off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): FinishRestore at R3 with coverage Covered, and CleanLeftover at R5 and R6, compute coverage again by content as the last read-only step before the first mutation. Anything but Covered returns StateChanged, the journal stays, and no folder is moved. A file written into the old folder during the staging check is the same stop, and no MoveDirectoryAsync is logged. A file that cannot be read makes the second assessment NotChecked, whose choices delete nothing, so the stop cannot loop. The window left starts for each file when the re-check has hashed it and ends when that file is deleted. At R10 the same check runs after the move-in: a trash file rewritten with the same length and its old last-write time comes back Completed with LeftoverPath naming the trash, the save folder holding the archive, and the rewritten bytes still in the trash.

### BHV-RESTORE-148 — Nothing deletes an aside folder that is not covered, and R10 deletes the trash last
- **Test:** `RestoreRecoveryTests.FinishRestore_without_proof_keeps_the_old_folder_and_names_it`, `RestoreRecoveryTests.PutOldBack_at_R3_puts_the_old_folder_back_and_deletes_staging`, `RestoreRecoveryTests.PutOldBack_from_a_verified_archive_leaves_exactly_that_content`, `RestoreRecoveryTests.An_uncovered_trash_and_an_unverified_archive_offer_only_KeepFolders_at_R10`, `RestoreRecoveryTests.PutOldBack_at_R10_deletes_the_trash_only_after_the_move_in`, `RestoreRecoveryTests.A_failed_trash_delete_names_the_leftover_and_a_failed_move_keeps_the_journal` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): one deletion rule. FinishRestore at R3 with the safety archive missing, or the backup root gone, still offers finishing, moves the staging folder in, keeps the old folder byte for byte, names it as LeftoverPath and does not move or delete it. R5 and R6 without a verified archive offer no FinishRestore. PutOldBack at R3 puts the old folder back and deletes staging. PutOldBack from a verified archive at R8, R9 and a covered R10 leaves the save folder holding the archive's content with the manifest's times. An uncovered trash, or a missing or corrupt archive, offers only KeepFolders at R10. PutOldBack at R10 deletes the trash last: a failed extraction leaves the trash byte-identical and the journal kept, and deleting the archive afterwards leaves only KeepFolders; a failed move-in leaves staging and trash, a second assessment is TrashAlone, and a second Execute finishes. The call log shows the move-in before the trash delete. A failed trash delete returns Completed with that folder as LeftoverPath and the journal gone. A failed move returns Failed and keeps the journal.

### BHV-RESTORE-149 — A failed rename to trash after the restore is complete ends with a leftover
- **Test:** `RestoreRecoveryTests.A_failed_rename_to_trash_after_the_restore_is_complete_names_the_leftover_and_ends_the_journal` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): in CleanLeftover at R5 and FinishRestore at R3 the restored saves are already in place. A held lock on the old folder must not keep the journal, which would refuse every later restore of the game. The result is Completed and names the old folder.

## The drill and the crash sweeps

RST-11: the table is only a safety argument if every state a crash can leave is one of its rows. The drill runs each step in
a process of its own over a real directory (`tests/SavegameBunker.Drill`, started with `dotnet exec`), and a crash is a real
process death (the drill kills itself), so nothing recovery needs can have lived in memory. The sweeps inject a fault after every mutating
call in-process.

### BHV-RESTORE-120 — A process that dies mid-swap is finished by a fresh process
- **Test:** `RecoveryDrillTests.A_restore_killed_mid_swap_is_finished_by_a_fresh_process` and `RecoveryDrillTests.A_restore_killed_outside_the_swap_is_settled_silently` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a restore killed between the move-aside and the move-in leaves row R3 (MidSwap). A second process assesses it from the journal and the disk alone, offers FinishRestore, PutOldBack and KeepFolders, and a third finishes it: the save folder holds the archive's content, no sibling and no journal remain. A restore killed right after the journal publish (R1) or right after the trash rename (R6) is settled silently. A process death is not a power loss: the drill proves that nothing lives in memory, not that unflushed data survives. The power-loss measures are elsewhere: the extractor flushes every file (plan 05-03), a lone parseable `.json.tmp` counts as a journal because the publish rename is not flushed (plan 05-02), and FinishRestore checks the staging folder again before it moves it in (plan 05-09).

### BHV-RESTORE-121 — Every fault of a restore lands in a named row and loses no save
- **Test:** `RestoreCrashSweepTests.Every_fault_of_a_restore_over_a_live_folder_recovers_without_losing_a_save` and `RestoreCrashSweepTests.Every_fault_of_a_restore_with_no_live_folder_is_settled_silently_except_a_torn_publish` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): each mutating call of a restore is failed, crashed after, torn and cancelled after. A fresh engine then runs the silent action or every offered choice from the same disk. The saves from before the restore stay complete in the save folder, an old folder or a verified archive, never only in a trash folder, and no archive changes. With a live folder the landings are no journal, R1, R2, R3, R5, R6, RT (torn journal write) and RJ (torn publish); a crash right after the journal write lands in R1 through the lone-tmp rule, and a crash during the extraction lands in R2, whose silent action removes the staging folder. With no live folder the landings are no journal, R1, R8 and R9 with `LiveExistedBefore` false, RT and RJ; all are silent except RJ, which offers KeepFolders, and there were no saves to lose.

### BHV-RESTORE-122 — Every fault of a recovery action lands in another row and the next recovery settles it
- **Test:** `RecoveryCrashSweepTests.Every_fault_of_a_recovery_action_lands_in_a_row_the_next_recovery_settles` and `RecoveryCrashSweepTests.The_sweep_holds_every_action_by_name` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the step sequences are prefix-restartable. FinishRestore at R3 (covered and not checked), CleanLeftover at R5 and R6, PutOldBack at R3 and R4, PutOldBack from the safety archive at R8, R9 and R10, CleanStaging, DiscardJournal, the unpublished tmp and KeepFolders are swept over every mutating call and fault mode. The disk left behind is a row of the table, and one more recovery, by any choice it offers, completes and leaves no journal. R3, R5 and R6 are also swept with the safety archive gone: the previous saves stay complete in the live, old or trash folder. PutOldBack at R10 keeps a complete local copy, without counting the archive, at every fault up to and including the move-in.

### BHV-RESTORE-123 — The restore's mutating calls are pinned, so a new one cannot go unswept
- **Test:** `RestoreCrashSweepTests.The_restore_makes_exactly_these_nine_mutating_calls_after_the_safety_copy` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): after `EnsureBackup` a restore over a live folder makes exactly CreateDirectory (journals), WriteDurable (journal tmp), PublishNew, ExtractArchive, MoveDirectory three times (target to old, staging to target, old to trash), DeleteDirectory (trash) and DeleteFile (journal). The sweep also requires the number of swept indices to equal the dry run's count.

### BHV-RESTORE-124 — A fresh process puts the previous saves back
- **Test:** `RecoveryDrillTests.A_restore_killed_after_the_move_aside_is_put_back_by_a_fresh_process` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): row R3 (MidSwap). PutOldBack in a new process moves the old folder back, removes the staging folder and the journal, and leaves the saves exactly as they were before the restore.

### BHV-RESTORE-125 — A process that dies during recovery is settled by the next one
- **Test:** `RecoveryDrillTests.A_recovery_killed_after_the_move_in_is_cleaned_up_silently_by_the_next_process` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): FinishRestore killed after its move-in leaves row R5 (OldLeftAfterSwap). The next process verifies the safety archive and cleans the old folder silently; the save folder holds the archive's content.

### BHV-RESTORE-126 — A torn journal is never trusted and never blocks
- **Test:** `RecoveryDrillTests.A_torn_journal_is_reported_kept_and_deleted_alone_by_KeepFolders`, `RecoveryDrillTests.A_torn_unpublished_journal_is_deleted_silently` and `RecoveryDrillTests.A_publish_rename_lost_to_a_power_loss_still_assesses_MidSwap` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a truncated `.json` is row RJ: the file is kept byte for byte, "Open folder" is the journals folder, and KeepFolders deletes that file only, leaving both sibling folders. A truncated lone `.json.tmp` is row RT and is deleted silently. A complete journal renamed back to `.json.tmp`, as a lost publish rename would leave it, still assesses MidSwap.

### BHV-RESTORE-127 — A missing folder leaves the other source of the previous saves
- **Test:** `RecoveryDrillTests.A_missing_old_folder_is_put_back_from_the_safety_archive`, `RecoveryDrillTests.A_missing_old_folder_without_the_backup_volume_can_only_be_kept` and `RecoveryDrillTests.A_missing_staging_folder_leaves_the_old_folder_to_put_back` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): with the old folder gone the disk is row R8 (StagingAlone) and PutOldBack restores the previous saves from the verified safety archive; with the backup volume gone too, only KeepFolders is offered. With the staging folder gone instead, the disk is row R4 (OldOnly) and PutOldBack uses the old folder.

### BHV-RESTORE-128 — An unplugged backup volume does not take the old folder away
- **Test:** `RecoveryDrillTests.An_unplugged_backup_volume_still_offers_the_old_folder_and_claims_no_safety` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): row R3 with the safety archive in state VolumeNotFound still offers PutOldBack, and `PreviousSavesAreSafe` is false, so no prompt claims a backup that cannot be read.

### BHV-RESTORE-129 — A save written after the safety copy survives every fault
- **Test:** `RestoreCrashSweepTests.A_file_written_during_the_extraction_stays_in_the_live_folder`, `RestoreCrashSweepTests.A_same_length_rewrite_with_its_old_time_ends_Restored_with_the_new_bytes_in_the_old_folder`, `RestoreCrashSweepTests.A_same_length_rewrite_survives_every_fault_after_the_extraction_and_every_choice` and `RecoveryCrashSweepTests.A_save_the_safety_archive_lacks_survives_every_allowed_action_and_fault` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): the safety copy cannot hold what was written after it. A new file ends the restore with `SavesChangedDuringRestore` and stays in the live folder. A rewrite with the same length and last-write time ends Restored with the new bytes in the old folder. For every later fault and every recovery choice, and for R3 and R5 states whose old folder holds a file the archive lacks, those bytes are afterwards in the live folder or the old folder.

### BHV-RESTORE-150 — A file known to be uncovered wins over an entry the walk leaves out
- **Test:** `RestoreRecoveryTests.A_file_the_safety_copy_lacks_stays_not_covered_beside_an_entry_the_walk_leaves_out` (Core tests)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): a link or a `.savegamebunker` entry makes coverage NotChecked only when every compared file is in the safety copy. Otherwise the answer is NotCovered, and recovery does not offer FinishRestore at R3.

### BHV-RESTORE-151 — KeepFolders does not delete a journal that can be read now
- **Test:** `RestoreRecoveryTests.KeepFolders_keeps_a_journal_that_can_be_read_now` (Core tests; skips off Windows)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a short lock at startup shows a journal as unreadable. The file is read again before it is deleted; if it reads, the answer is StateChanged and the next assessment offers the real choices.

### BHV-RESTORE-152 — An interrupted restore blocks every overlapping save folder
- **Test:** `RestoreRecoveryTests.An_interrupted_restore_blocks_a_target_that_contains_it_or_lies_inside_it` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): games may have nested save folders. A restore of the outer one would move the inner restore’s staging and old folders.

### BHV-RESTORE-153 — A question that belongs to no game keeps the queue busy
- **Test:** `OperationQueueTests.A_question_that_belongs_to_no_game_keeps_the_queue_busy_and_has_no_current_game_while_it_is_open` (Core tests)
- **Why it matters:** R-01. `OperationContext.AwaitConfirmationAsync` takes a nullable game so the recovery run can ask about a restore journal that cannot be read, which names no game. While the question is open the phase is `AwaitingConfirmation` and the current game is null, also when a game was set before; afterwards the phase is `Running` and the answer is returned. A user operation that arrives meanwhile gets `Busy`.

### BHV-RESTORE-154 — Restores in separate engines running side by side all succeed
- **Test:** `RestoreContract.Restores_in_separate_engines_running_side_by_side_all_succeed` (Acceptance, V1 and V2)
- **Why it matters:** CI finding, 2026-12-18. The tests run side by side, each with its own engine, but every V2 driver kept its restore journals in one shared folder. One restore then read a journal another was writing or deleting and ended `SwapFailed` or `JournalFolderUnavailable`. Each driver now has its own journals folder. The app is unaffected: one copy runs per user and its queue runs one restore at a time.

### BHV-RESTORE-155 — A file dated 1601-01-01 does not stop a restore
- **Test:** `PhysicalFileOperationsTests.ExtractArchive_sets_the_first_time_Windows_can_hold_instead_of_leaving_the_time_of_the_extraction` (Core tests; the time on disk is asserted on Windows only)
- **Why it matters:** Found in the review of 2026-12-28. Windows takes the file time zero as "leave the time alone", so the extracted file kept the time of its extraction, the check of the staging folder found a difference of more than 2 seconds, and every restore of that backup was refused. The file now gets the next time Windows can hold, 100 ns later.

### BHV-RESTORE-160 — An interrupted restore of a v1 backup with a stale list is finished by recovery
- **Test:** `RestoreRecoveryTests.An_interrupted_restore_of_a_v1_backup_with_a_stale_list_is_finished_only_from_an_intact_staging_folder` (Core tests; both rows)
- **Why it matters:** D-04. Recovery inspects the journal's archive again and must reach the same verdict as the running restore: the list is ignored and the staging folder is checked by CRC-32 and length. If recovery asked the list instead, an interrupted restore of such a backup could never be finished and would block the game. A staging folder changed in between is refused, and the old saves can be put back.
