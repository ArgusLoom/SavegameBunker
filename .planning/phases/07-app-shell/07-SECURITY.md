---
phase: "7"
slug: "app-shell"
status: verified
threats_open: 0
asvs_level: 1
created: "2026-12-28"
---

# Phase 7 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail. Trust boundaries are defined in each plan's `<threat_model>`.

## Threat Register

ASVS level 1: each mitigation was looked up in the code, or in the named test, which runs in CI. T-07-SC stands in every plan and is listed once.

| Threat ID | Category | Component | Severity | Disposition | Mitigation found | Status |
|---|---|---|---|---|---|---|
| T-07-01 | Tampering | a second write action started during a run | high | mitigate | `CommandGate`, `OperationQueue`; `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` | closed |
| T-07-02 | Denial of service | an observer callback that throws or blocks | medium | mitigate | `QueueBridgeTests.Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending` | closed |
| T-07-03 | Tampering | format strings built from game names | low | mitigate | every `string.Format` in the App takes a `Strings.resx` template; names are arguments (`Messages.Format` and the `Format` helpers, all looked up) | closed |
| T-07-04 | Tampering | skipped count from a crafted manifest | low | mitigate | `StatusEngine.WithSkippedCountAsync` takes the count of the list in the manifest it read | closed |
| T-07-05 | Data loss | a wrong disk under the same letter taken for a new backup folder | medium | mitigate | `GameStateTests.An_offline_or_missing_root_is_Unknown_and_keeps_the_last_backup_time_seen_in_this_session`; `RootChangeFlowTests.An_old_folder_that_is_offline_or_gone_switches_at_once_with_no_offer_and_the_words_for_it` | closed |
| T-07-06 | Data loss | a copy that only looked complete after a power cut | high | mitigate | `ArchiveRelocator.CopyAsync` copies with `CopyNewAsync`, verifies, compares and only then publishes; `PhysicalFileOperationsTests.CopyNew_through_the_interface_reports_growing_byte_counts_that_end_at_the_source_length` (BHV-BACKUP-348) | closed |
| T-07-07 | Tampering | overwriting a same-named archive at the new root | high | mitigate | `RootComparisonTests.A_same_named_archive_with_other_bytes_counts_as_present_and_is_never_overwritten_by_the_copy` | closed |
| T-07-08 | Tampering | copying a folder into itself through a link | high | mitigate | `RootComparisonTests.One_folder_under_two_spellings_is_refused_as_the_same_root_by_the_comparison_and_the_copy` | closed |
| T-07-09 | Denial of service | a dead share stalls the comparison | medium | mitigate | `LayoutChecker.ResolveTimeLimit` (3 s) in `BoundedCanonicalizer`; `RootComparisonTests.A_root_that_does_not_resolve_in_time_is_unknown_and_names_that_root` | closed |
| T-07-10 | Tampering | hand-edited settings with wrong types or huge numbers | medium | mitigate | `SettingsStoreTests.An_invalid_entry_falls_back_alone_and_is_named`, `SettingsStoreTests.A_size_at_the_limit_is_valid_and_one_beside_it_is_not` | closed |
| T-07-11 | Data loss | overwriting a settings file the user is editing | medium | mitigate | `SettingsStoreTests.A_file_that_does_not_parse_is_reported_and_stays_byte_identical`, `SettingsStoreTests.Unknown_entries_survive_a_save_with_their_values_and_their_order`, `SettingsStoreTests.An_error_or_a_crash_at_every_counted_call_of_a_save_leaves_the_old_or_the_new_file_always_parsable` | closed |
| T-07-12 | Repudiation | log injection through line breaks in a game name | low | mitigate | `FileLogTests.A_line_is_a_utc_timestamp_a_level_and_a_message_and_line_breaks_become_spaces` | closed |
| T-07-13 | Information disclosure | personal data in a shared log | medium | mitigate | every `Write` of the log looked up: ids, paths, counts, codes; one exception, see R-07-02 | closed |
| T-07-14 | Denial of service | a log that grows without end | low | mitigate | `FileLogTests.Passing_one_megabyte_rotates_and_seven_rotations_leave_the_active_file_and_the_four_newest` | closed |
| T-07-15 | Repudiation | a state that overstates safety (path error or not-fully-checked shown as fine) | high | mitigate | `GameStateTests.Every_verdict_with_every_root_presence_and_save_state_has_exactly_one_state`, `GameStateTests.Only_Current_counts_as_backed_up_and_each_state_has_its_group_and_urgency` | closed |
| T-07-16 | Denial of service | a missing resource key that renders a default without an error | low | mitigate | `ThemeTokensTests.Both_themes_define_the_same_keys_and_every_colour_has_its_brush`, `ResourceKeyTests.Every_SavegameBunker_owned_palette_resource_referenced_in_XAML_is_also_defined` | closed |
| T-07-17 | Tampering | a late report or result written to the wrong row | medium | mitigate | `VerdictBandViewModelTests.A_report_of_another_operation_or_after_the_end_changes_nothing`, `QueueBridgeTests.An_outcome_for_a_game_that_is_not_listed_changes_no_row_and_throws_nothing` | closed |
| T-07-18 | Repudiation | a count that hides unknown or blocked games | high | mitigate | `VerdictBandViewModelTests.A_game_that_cannot_be_checked_is_counted_in_words_and_never_in_the_backed_up_number`, `VerdictBandViewModelTests.Several_blocked_games_are_counted_not_named_and_so_are_several_games_without_save_data` | closed |
| T-07-19 | Denial of service | a dead share during the probe or the list read | medium | mitigate | `ShellViewModel.ReadGames` and `ShellActions.ListThen` run in `Task.Run`; `RestoreActionsTests.A_backup_folder_that_does_not_answer_holds_neither_the_window_nor_a_later_start` | closed |
| T-07-20 | Elevation of privilege | opening a crafted path runs a program | high | mitigate | `ShellPlatform.Classify`; `MenuAndShortcutTests.The_platform_opens_a_folder_and_a_json_file_and_only_shows_any_other_file` | closed |
| T-07-21 | Tampering | Restore or Back up on the wrong game through a menu | high | mitigate | `MenuAndShortcutTests.A_menu_acts_on_the_game_it_was_opened_for_and_Ctrl_B_on_the_selection` | closed |
| T-07-22 | Denial of service | a dialog awaited by blocking the UI thread | medium | mitigate | `DialogHostTests.A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button` | closed |
| T-07-23 | Tampering | a destructive default button | medium | mitigate | `DialogHostTests.Enter_gives_the_default_button_and_Esc_the_dismissing_one`; the restore question as T-07-30 | closed |
| T-07-24 | Data loss | overwriting outside edits of the games list | high | mitigate | `CatalogChangesTests.A_file_changed_outside_is_not_overwritten_names_the_refused_act_and_shows_the_reloaded_list`. **Gap found and closed by this audit** (`e94b56d`): `CatalogChangesTests.A_list_that_was_opened_while_the_change_looked_at_the_disk_does_not_get_the_games_of_the_list_before` | closed |
| T-07-25 | Repudiation | a failed or partial game counted as backed up without a word | high | mitigate | `BulkSummaryTests.Every_error_code_of_a_failure_adds_exactly_one_count_and_only_the_layout_codes_and_a_missing_backup_folder_block` | closed |
| T-07-26 | Tampering | a backup folder inside a save folder | high | mitigate | `BackupFolderChooserTests.On_the_real_engine_a_folder_holding_a_save_folder_or_lying_in_one_is_an_overlap_and_a_sibling_is_not` | closed |
| T-07-27 | Denial of service | a cancel that leaves staging files | low | mitigate | `BackupActionsTests.A_cancel_inside_each_engine_phase_leaves_no_new_file_and_the_row_as_it_was` | closed |
| T-07-28 | Tampering | refusing or redirecting a destination by volume | medium | mitigate | the drive kind reaches the status line and the start folder of the picker only (`BackupFolderChooser.DescribeDrive`, `DriveHints`); `BackupFolderChooserTests.A_folder_on_the_same_drive_as_the_saves_is_accepted_without_a_remark` | closed |
| T-07-29 | Tampering / data loss | closing during the swap | high | mitigate | `CloseFlowTests.In_the_final_step_the_notice_is_shown_and_the_window_stays`; `MainWindow.OnClosing` asks `IsInFinalStep` again; `RecoveryDrillTests.A_restore_killed_mid_swap_is_finished_by_a_fresh_process` | closed |
| T-07-30 | Tampering | restore confirmed by accident | high | mitigate | `RestoreActionsTests.The_question_leads_with_what_is_lost_then_names_the_backup_and_the_folder_and_the_safety_copy_and_defaults_to_Cancel` | closed |
| T-07-31 | Repudiation | claiming a safety copy that does not exist | high | mitigate | `RestoreActionsTests.A_restore_that_had_no_saves_to_protect_does_not_claim_the_current_saves_were_backed_up` | closed |
| T-07-32 | Tampering | an answer applied to the next game's prompt | high | mitigate | `BulkRestoreTests.The_questions_come_one_game_at_a_time_in_list_order_with_the_place_and_the_next_game_named_and_nothing_else_can_start_meanwhile` | closed |
| T-07-33 | Denial of service | a hung engine call keeps the window open forever | low | mitigate | `CloseFlowTests.The_wait_ends_after_ten_seconds_for_work_that_does_not_stop` | closed |
| T-07-34 | Tampering / data loss | a recovery action on a stale picture of the disk | high | mitigate | `RecoveryFlowTests.A_folder_that_changed_while_the_question_was_open_is_read_again_and_asked_again_in_the_same_operation` | closed |
| T-07-35 | Repudiation | a false "your saves are safe" | high | mitigate | `RecoveryFlowTests.The_sentence_that_the_old_saves_are_safe_is_shown_only_when_the_decision_says_so_and_nothing_else_differs` | closed |
| T-07-36 | Tampering | a choice the state does not allow | high | mitigate | `RestoreRecovery.ExecuteAsync` checks `Decision.Choices`; `RecoveryFlowTests.Each_row_of_the_table_runs_its_silent_action_without_a_dialog_or_draws_exactly_the_choices_of_its_decision` | closed |
| T-07-37 | Denial of service | one broken journal or step blocks the start | medium | mitigate | `StartupFlowTests.A_step_that_throws_is_reported_and_the_later_steps_still_run`, `RecoveryFlowTests.An_unreadable_journal_says_so_names_no_game_and_opens_the_journals_folder` | closed |
| T-07-38 | Elevation of privilege | Open folder with a path from a crafted journal | medium | mitigate | `RecoveryFlow.Question` hands over `OpenFolderPath` only; `ShellPlatform.OpenFolder` refuses what is no folder | closed |
| T-07-39 | Tampering | a new save folder that overlaps the backups | high | mitigate | `ChangeSaveFolderFlowTests.Cancel_writes_nothing_and_a_folder_that_overlaps_the_backup_folder_cannot_be_used`; the writer checks again | closed |
| T-07-40 | Data loss | old backups lost from view after a folder change | high | mitigate | `RootChangeFlowTests.On_the_real_engine_Start_empty_leaves_every_byte_of_the_old_folder_and_switching_back_finds_the_old_backups`. **Gap found and closed by this audit** (`e94b56d`): `RootChangeFlowTests.A_game_whose_old_folder_cannot_be_read_is_named_before_the_switch_also_when_nothing_else_is_missing` | closed |
| T-07-41 | Tampering | overwriting a same-named archive | high | mitigate | `CopyBackupsTests.On_the_real_engine_a_same_named_archive_with_other_bytes_is_reported_and_left_alone_and_the_folder_is_kept` | closed |
| T-07-42 | Repudiation | switching after an incomplete copy without saying so | high | mitigate | `CopyBackupsTests.A_copy_that_left_backups_behind_lists_each_with_its_reason_and_Keep_current_folder_is_the_default` | closed |
| T-07-43 | Denial of service | a network folder that stalls the live check | medium | mitigate | the check runs in `Task.Run` (`FolderChoiceViewModel`), each path within `LayoutChecker.ResolveTimeLimit`; `BackupFolderChooserTests.The_live_check_runs_off_the_thread_that_typed_and_an_answer_for_older_text_is_dropped` | closed |
| T-07-44 | Tampering | a stale check result enables the button for another folder | medium | mitigate | generation guard in `FolderChoiceViewModel` and the text-to-folder map in `ChangeSaveFolderFlow`; `ChangeSaveFolderFlowTests.Use_this_folder_with_a_folder_that_is_not_checked_yet_or_refused_stores_nothing` | closed |
| T-07-45 | Tampering | a settings file that makes another games list load | high | mitigate | `ReopenTests.A_recorded_list_is_never_read_at_the_start` | closed |
| T-07-46 | Denial of service | a placement that puts the window off screen | medium | mitigate | `WindowPlacerTests.A_place_that_is_on_no_screen_gives_the_default_size_centred` | closed |
| T-07-47 | Information disclosure | personal data in the log | medium | mitigate | `CrashReportTests.One_backup_and_one_failure_on_the_real_engine_leave_lines_with_ids_paths_and_codes_and_no_content_and_no_sentence`; the remainder is R-07-02 | closed |
| T-07-48 | Repudiation | an error that disappears | medium | mitigate | `UnexpectedErrorHooks`; `CrashReportTests.A_fault_of_an_operation_shows_the_dialog_keeps_the_status_text_and_writes_the_exception_to_the_log` | closed |
| T-07-49 | Denial of service | a slow disk delays start or close | low | mitigate | `SettingsKeeper.LoadBound` (500 ms), the 2 s wait in `App.OnExit`; `SettingsKeeperTests.A_load_that_runs_out_of_time_gives_the_defaults_and_the_start_goes_on` | closed |
| T-07-50 | Tampering | a drill that changes the v1 fixtures | medium | mitigate | `FixtureIntegrityTests.Every_listed_file_matches_its_hash_and_no_unlisted_file_exists` | closed |
| T-07-51 | Repudiation | a claim of coverage without a test | medium | mitigate | `scripts/lint-wiki.ps1`: 0 errors, 0 warnings on 2026-12-28 | closed |
| T-07-52 | Data loss | v1 archives that v2 lists but cannot restore | high | mitigate | `UpgradeDrillTests.A_v1_backup_folder_is_listed_and_restored_and_stays_usable_after_a_move_to_a_new_folder`; a copy of the owner's v1 folder in the acceptance | closed |
| T-07-53 | Data loss | a restore case run on real saves | high | mitigate | the acceptance used test folders; the v1 folder was tested as a copy with every save folder redirected, and the original was unchanged afterwards (`07-UAT.md`) | closed |
| T-07-54 | Spoofing | an agent records an acceptance the owner did not give | high | mitigate | steps that Claude ran at the owner's request are marked as such in `07-UAT.md`; the acceptance is the owner's own answer of 2026-12-28 | closed |
| T-07-55 | Information disclosure | personal paths in a tracked file | medium | mitigate | a search for drive paths in `07-UAT.md` finds none | closed |
| T-07-56 | Tampering | a shortcut or menu command starts work behind an open dialog | medium | mitigate | `MenuAndShortcutTests.While_a_dialog_is_open_no_shortcut_and_no_menu_command_starts_anything_over_an_idle_queue` | closed |
| T-07-57 | Tampering / data loss | a new restore of a game whose interrupted restore is still open | high | mitigate | `RestoreActionsTests.An_open_interrupted_restore_disables_Restore_of_that_game_and_never_Back_up`; `RestoreEngine` answers `RestoreInterrupted` | closed |
| T-07-58 | Tampering / data loss | a backup or restore started while a recovery question is open or between two of them | high | mitigate | `RecoveryFlowTests.All_questions_of_a_start_are_one_operation_the_older_first_and_every_start_command_is_off_meanwhile` | closed |
| T-07-SC | Tampering | package installs | low | accept | No package was added in the phase: the App has its two shipped packages. | closed |

## Threat Flags of the Summaries

| Plan | Flag | Answer |
|---|---|---|
| 07-10 | `disk-mutation-from-ui` in `RecoveryFlow` | Runs only for a choice the player pressed, with the assessment that was shown (T-07-34, T-07-36). |
| 07-12 | `log-content` in `ShellViewModel` | An unexpected exception is written whole, so a path in its message reaches the log (R-07-02). |

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---|---|---|---|---|
| R-07-01 | T-07-SC | No package was added in the phase: the App has its two shipped packages. | plan (accept) | 2026-12-28 |

## Residual Notes

- **R-07-02** (T-07-13, T-07-47): paths are allowed in the log by plan, and a path can hold the Windows user name. The same is true for the text of an unexpected exception. The log stays on the PC; nothing sends it. The player should read it before attaching it to a public report. Not separately put to the owner.

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|---|---|---|---|---|
| 2026-12-28 | 59 | 59 | 0 | orchestrator, level 1 lookup, no separate auditor |

Two mitigations (T-07-24, T-07-40) had a gap when the audit began. Both were reproduced by a failing test, fixed in `e94b56d` and are counted as closed.

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
