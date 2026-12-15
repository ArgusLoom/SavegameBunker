---
type: behavior
description: "The recovery state table of an interrupted restore as one pure function (which row the journal and the four folders fall into, what is silent, what is asked, why no prompt is a dead end) and the write-once journal it reads (RST-06, RST-07, RST-09)"
last_verified: 2026-12-15
status: stable
applies_to: v2
sources:
  - .planning/phases/05-restore/05-01-PLAN.md
  - .planning/phases/05-restore/05-DECISION-INPUTS.md
  - 18b69dd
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
- **Test:** `JournalListingTests.A_torn_json_is_invalid_and_listing_leaves_its_bytes_alone`, `A_json_over_the_size_limit_is_invalid_and_stays_on_disk`, `Two_valid_plans_for_the_same_target_in_another_case_are_both_conflicting_and_a_third_is_not` and `A_tmp_file_beside_its_json_is_ignored` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): a torn or oversized `.json` is `Invalid` and stays byte for byte on disk until the user's KeepFolders choice deletes it through `DeleteAsync`; listing never deletes. Two valid plans naming the same target under the Windows path comparer are both `Conflicting`, because recovery cannot say which of them describes the folders. A `.json.tmp` beside its `.json` is a finished publish and is ignored.

### BHV-RESTORE-053 — A lone tmp that parses is a journal, and one question decides whether a target is taken
- **Test:** `JournalListingTests.A_lone_tmp_holding_a_complete_plan_is_a_valid_journal_whose_path_is_the_tmp_file`, `A_lone_tmp_holding_half_a_plan_is_staging_only_and_stays_on_disk`, `A_valid_or_conflicting_journal_naming_the_target_blocks_it`, `A_journal_naming_another_target_an_invalid_journal_and_a_torn_lone_tmp_block_nothing` and `A_missing_journals_folder_blocks_nothing_and_a_file_in_its_place_cannot_be_listed` (Core tests)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the journal content is flushed before it is published, but the publish rename is not, and .NET has no portable way to flush a folder. A power loss can therefore leave a complete `<id>.json.tmp` beside restore steps that did reach the disk. A lone tmp that the strict reader accepts is listed `Valid` with the tmp file as its path, so recovery acts on it by its row; only a lone tmp the reader refuses is `StagingOnly`, which means the process stopped before the publish and no restore step had run. `CheckTargetAsync` is the one question a restore asks before it starts: `OpenJournal` when a valid or conflicting journal names the target (compared ignoring case), `CannotList` when the journals folder cannot be listed, `None` otherwise; an invalid file names no trusted target and never blocks, and KeepFolders is always the user's way out of a block.
