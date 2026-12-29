# Phase 9 UAT: what only the owner can do

This file is the owner's. An agent wrote the gate section and the proofs. It filled in no result and no answer.

## Gate before this file

Run on 2026-12-29 at commit `fcc599a1d17fa3a9dc0f8eb6a04923b18957dc2f` (the state without v1), Release configuration.

- `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s).
- `dotnet test`, one call per test project at the same time, no failure:
  - Acceptance: Passed 423, Failed 0, Skipped 6, Total 429.
  - App.Tests: Passed 1424, Failed 0, Skipped 8, Total 1432.
  - Core.Tests: Passed 1547, Failed 0, Skipped 22, Total 1569.
- `scripts/check-test-skips.ps1 -MinV2Results 359` over that run: 3430 results, 3394 passed, 36 skipped, 0 failed. V2 progress: 356 of 359 `_V2` results pass.
- Linux leg (`scripts/test-linux-leg.ps1`): Acceptance Passed 376, Skipped 53, Total 429; Core.Tests Passed 1499, Skipped 70, Total 1569; 1998 results, 1875 passed, 123 skipped, 0 failed. V2 progress: 317 of 359.
- `scripts/test-scripts.ps1`: 67 passed, 0 failed.
- `scripts/lint-wiki.ps1` (exit-gate rules on): 0 error(s), 0 warning(s).
- CI for that commit, pushed to `dev/refactoring`: `test` run 184 and `wiki-lint` run 157, both green.

### The packed download

- Release workflow dispatched twice for that commit (runs 19 and 20, one after the other; .NET SDK 10.0.405, image ubuntu24 20261129.29.1 both times): same exe, SHA-256 `d9fc83defc29486b86e2b538ffa44f7070cf739365b81b34206f7933321318bd`. The two zips are equal too, SHA-256 `b894fc5e99c5c26556e1df35f39dfae37eb3f7ef8aa7c9eeafcaf45ded2bf978`.
- Two fresh local clones in folders of different length, published with the workflow's flags and the CI setting (`GITHUB_ACTIONS=true`): the same exe. Without that setting the two exes differ (generated regular-expression types carry a hash of the folder path). The reproducibility claim covers the CI image only.
- Unzipped over a copy of a 1.0.2 folder with an invented games list: games.json unchanged, SHA-256 `837c5f41ccc8d4e25004605ea3a4f98dfd48d41fb6bebbe568926715a943688c` before and after. Started without an argument on this PC, used with invented games and fixture backups; the app's data folder was set aside for the run and was the same afterwards.
upgrade commit: fcc599a1d17fa3a9dc0f8eb6a04923b18957dc2f

A green gate is not your acceptance. The steps and questions below are.

## Success criteria of the milestone

One row for each point of section 5 of the milestone context. "Run above" is the run of the gate section.

| # | Criterion | Proof | State |
|---|---|---|---|
| M1 | The acceptance suite passes against `V2Driver` (and passed against `V1Driver` until phase 5) | Run above: Acceptance 423 passed, 0 failed; V2 progress 356 of 359, the other 3 are skips the gate allows. The V1 adapter passed its last run before 09-11 deleted it (`09-11-SUMMARY.md`: 375 results, 0 failed) | met |
| M2 | Wiki lint clean with the exit-gate rules | `scripts/lint-wiki.ps1` above, `ExitGatePassed = $true` in `scripts/test-vocabulary.psd1`; CI `wiki-lint` run 157 | met |
| M3 | The UI acceptance script passes completely against the current copy; every UI pitfall has an App test or a dated deferral | Script: 66 items, 53 answered in `07-UAT.md` and 13 in `08-UAT.md`. UIA-036 stands there as `fail`: its gap G-08-3 was fixed, the item was not walked again. Commit `746d6cd` (14 fixes) came after both walk-throughs. Pitfalls: table below | **open: part A of this file** |
| M4 | Every guarantee of the Backup and Restore sections of `SPEC.md` has a test; restore is covered for every crash point; the recovery drill passes | Table below; `RestoreCrashSweepTests.Every_fault_of_a_restore_over_a_live_folder_recovers_without_losing_a_save`, `RecoveryCrashSweepTests.Every_fault_of_a_recovery_action_lands_in_a_row_the_next_recovery_settles`, `RecoveryDrillTests` (all passed in the run above) | met |
| M5 | The two named cases pass in the normal flow | (1) `RestoreContract.A_newest_backup_with_a_matching_manifest_and_a_corrupt_payload_is_never_the_safety_copy` and `ReuseTests.A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept`; (2) `RestoreContract.Restore_with_saves_only_in_an_unreadable_subfolder_stops_before_the_swap` | met |
| M6 | The upgrade drill passes: a real v1 backup folder is listed and restored, also after a change of backup root | `UpgradeDrillTests.A_v1_backup_folder_is_listed_and_restored_and_stays_usable_after_a_move_to_a_new_folder`; `07-UAT.md` section 6 (`pass`) | met |
| M7 | The known limits of `SPEC.md` are removed or corrected as listed | `SPEC.md` "Known limits of the promise": entries for wall-clock comparison, checking a backup later, a game that writes during a backup, what an archive does not carry, unzipping by hand, the folder `.savegamebunker/`, three folders apart. The FAT32 catalog guard window, the catalog write race and "never a checksum" are no longer in `SPEC.md` | met (read, no test) |
| M8 | Core tests and the V2 acceptance suite build and run on Linux | Linux leg above; job `test-linux` of CI `test` run 184 | met |
| M9 | No service returns preformatted UI text | `ResxCoverageTests.Every_error_code_declares_its_parameters_and_has_a_matching_resx_text`, `MessagesTests.Diagnostic_detail_is_never_part_of_the_text`. Search of Core: English sentences exist only as `Detail` of an error, which the App puts in the log and never in a text | met |
| M10 | Performance targets measured on the reference machine and recorded in `SPEC.md` | `SPEC.md` "Performance" (measured figures); `07-UAT.md` section 5 (`pass`); `StartupTimeTests.With_100_games_and_a_check_that_is_held_open_the_window_is_shown_filled_and_usable`; `VerdictBandViewModelTests.Other_phases_show_the_percent_the_bytes_the_speed_and_the_time_left`. The hardware wording is still a draft, and the figures were not measured again for this commit | met, one wording open (part B) |
| M11 | `SPEC.md` and README say that a portable run still writes under `%LOCALAPPDATA%` on each machine | `SPEC.md` "This machine"; `README.md`, "The app keeps a few files on each PC" | met |
| M12 | A user upgrading from 1.0.x does nothing and sees no new prompt unless something needs one | Upgrade run above: games list untouched, old backups listed, the only dialog at the start was the reminder to back up (1.0.2 has one too) | met |

### UI pitfalls (M3)

| Page under `docs/wiki/pitfalls/` | App test or dated deferral (section "v2 coverage" of the page) |
|---|---|
| `ui-busy-gating.md` | `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase`, `UiPitfallTests.An_exception_in_any_flow_leaves_no_command_disabled_afterwards` |
| `ui-dialog-thread-marshalling.md` | `ViewModelBoundaryTests.No_view_model_type_references_a_window_type_other_than_ICommand`, `DialogHostTests.A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button`; line 3 dismissed, dated 2026-12-23 |
| `ui-progress-on-the-thread-pool.md` | `QueueBridgeTests.Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending` |
| `ui-readonly-grid-bindings.md` | line 1 dismissed, dated 2026-12-16; `MultiSelectStateTests.Ticks_survive_a_search_a_clear_the_results_of_a_check_and_a_reload` |
| `ui-silent-resource-failures.md` | `ResourceKeyTests.Every_SavegameBunker_owned_palette_resource_referenced_in_XAML_is_also_defined`, `UiPitfallTests.Every_string_read_from_eight_threads_at_once_gives_the_text_one_read_gives` |

### Guarantees of the Backup and Restore sections of `SPEC.md` (M4)

| # | Guarantee | Test |
|---|---|---|
| B1 | A missing or empty save folder writes nothing | `BackupContract.Backup_reports_an_empty_save_folder_and_writes_nothing` |
| B2 | Unchanged saves give no new archive, decided by content only | `ReuseTests.A_file_with_the_same_length_and_time_but_other_content_is_a_new_archive_and_hashing_stops_at_the_first_mismatch` |
| B3 | Only a complete, verified v2 archive can stand in; "Back up anyway" writes a new one | `ReuseTests.Only_the_newest_complete_v2_archive_is_a_candidate_so_any_other_newest_archive_leads_to_a_new_one`, `ReuseTests.Back_up_anyway_writes_a_new_archive_for_an_unchanged_game` |
| B4 | A failed, cancelled or interrupted backup leaves no partial `.zip` | `BackupEngineFaultTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_cleans_up`, `BackupEngineFaultTests.A_cancel_after_any_counted_call_returns_cancelled_with_nothing_new_or_a_complete_verified_archive` |
| B5 | Every archive is verified by content; one that fails is removed | `BackupEngineTests.An_archive_that_fails_verification_is_deleted_and_nothing_is_published` |
| B6 | The name's time is taken after verification; no archive replaces another | `BackupEngineTests.The_archive_name_is_taken_after_verification_not_before`, `BackupContract.Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive` |
| B7 | Only exact staging names are swept | `ArchiveStoreTests.The_sweep_removes_only_the_exact_staging_name_and_leaves_a_foreign_zip_tmp_alone` |
| B8 | An unreadable file makes a partial archive that names it; nothing readable writes nothing | `BackupEngineTests.A_file_another_process_holds_open_makes_a_partial_archive_that_names_it_and_leaves_no_staging_file`, `BackupContract.Backup_with_every_file_locked_fails_and_writes_no_archive` |
| B9 | The reserved folder `.savegamebunker` is never packed | `BackupEngineTests.A_reserved_folder_is_left_out_of_every_backup_and_each_archive_holds_only_its_own_manifest_in_it` |
| B10 | Overlapping folders are refused; the same volume is fine | `RestoreContract.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder`, `BackupContract.Backup_accepts_a_destination_on_the_save_data_own_volume` |
| B11 | A copy to a new backup folder only adds verified archives | `ArchiveRelocatorTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_completes`, `ArchiveRelocatorTests.A_torn_copy_fails_that_archive_with_VerificationFailed_and_is_never_published` |
| R1 | A delete asks, defaults to Cancel and removes exactly that file | `DeleteBackupFlowTests.The_question_names_the_date_the_size_the_game_and_the_folder_and_Cancel_is_the_default`, `ArchiveStoreTests.Deleting_an_archive_removes_exactly_that_file` |
| R2 | A delete is refused while a restore may be unfinished | `DeleteBackupFlowTests.While_a_restore_is_or_may_be_unfinished_the_delete_is_refused_and_says_why` |
| R3 | A bad archive, an oversized one and another game's archive are refused before the question | `RestoreArchiveInspectorTests.A_zip_file_the_manifest_does_not_list_is_refused`, `RestoreContract.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap`, `RestoreEngineTests.An_archive_of_another_game_copied_into_this_games_folder_is_refused_before_the_question_and_nothing_is_written` |
| R4 | Ask first; a declined restore writes nothing | `RestoreContract.Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind` |
| R5 | A safety copy that fails or would be partial stops the restore | `RestoreEngineTests.A_safety_copy_that_fails_stops_the_restore_and_reports_only_step_one`, `RestoreContract.Restore_aborts_when_the_safety_backup_could_not_read_every_file` |
| R6 | The journal is written after the safety copy and before the first mutation | `RestoreJournalOrderTests.With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order` |
| R7 | The staging folder is checked before anything moves | `RestoreEngineTests.A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails` |
| R8 | A save written after the read check puts the old folder back | `RestoreJournalOrderTests.A_file_added_after_the_safety_copy_is_put_back_with_the_old_folder_and_never_deleted` |
| R9 | The old folder is deleted only when the safety copy holds it | `RestoreJournalOrderTests.An_old_folder_is_kept_when_the_safety_archive_is_gone_by_the_time_it_is_checked`, `RestoreLinkTests.A_link_inside_the_save_folder_keeps_the_old_folder_so_no_link_is_lost` |
| R10 | A linked save folder is swapped at its target and the link stays | `RestoreLinkTests.A_junction_save_folder_is_restored_at_its_target_and_stays_a_junction` |
| R11 | Cancel works up to the swap and is ignored after | `RestoreCancelTests.A_cancel_after_the_swap_began_is_ignored_and_onSwapBegin_ran_once_before_the_move_aside` |
| R12 | A v1 backup with a stale list is restored only when recognised, and asks | `RestoreStaleManifestTests.A_v1_backup_of_changed_saves_is_asked_about_with_the_extra_line_and_restored`, `RestoreStaleManifestTests.What_cannot_be_told_to_be_a_v1_backup_is_refused_before_the_question` |
| R13 | An interrupted restore is offered again; "Not now" changes nothing | `RecoveryDrillTests.A_restore_killed_mid_swap_is_finished_by_a_fresh_process`, `RecoveryFlowTests.Not_now_changes_nothing_and_the_next_journal_is_still_asked` |
| R14 | Recovery deletes only what is proven | `RecoveryCrashSweepTests.A_save_the_safety_archive_lacks_survives_every_allowed_action_and_fault` |
