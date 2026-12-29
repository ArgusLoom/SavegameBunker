---
type: behavior
description: "What the v2 main window does through the operation queue: a backup from the window, the view-model boundary, when a command may start or cancel, one writer of row state, and a faulted body"
last_verified: 2026-12-23
status: stable
applies_to: v2
sources:
  - .planning/phases/07-app-shell/07-01-PLAN.md
  - .planning/phases/06-design/06-UI-SPEC.md
  - .planning/phases/07-app-shell/07-01-SUMMARY.md
  - .planning/phases/07-app-shell/07-05-PLAN.md
  - .planning/phases/07-app-shell/07-08-PLAN.md
  - .planning/phases/07-app-shell/07-10-PLAN.md
  - .planning/phases/07-app-shell/07-11-PLAN.md
  - .planning/phases/07-app-shell/07-12-PLAN.md
  - .planning/phases/08-remaining-ui/08-01-PLAN.md
  - .planning/phases/08-remaining-ui/08-02-PLAN.md
  - .planning/phases/08-remaining-ui/08-04-PLAN.md
  - .planning/phases/08-remaining-ui/08-05-PLAN.md
  - .planning/phases/08-remaining-ui/08-06-PLAN.md
  - .planning/phases/08-remaining-ui/08-11-PLAN.md
  - .planning/phases/08-remaining-ui/08-07-PLAN.md
  - .planning/phases/08-remaining-ui/08-08-PLAN.md
  - .planning/phases/08-remaining-ui/08-10-PLAN.md
  - .planning/phases/07-app-shell/07-13-SUMMARY.md
---

# UI shell (v2 window)

Entries for the v2 main window of Phase 7 (APP-01 to APP-03). The rule behind all of them is "the queue is the
state": whether a command may run and what a row says come from the operation queue through one observer, and
a view model never touches a window type. The v1 window is in [ui-main-window.md](ui-main-window.md). The tests
hold the behaviour; this page maps each ID to its test and does not restate the assertions. IDs 100 to 109 belong
to plan 07-01 and 110 to 119 to plan 07-05; plan 07-06 to 120 to 139, and plan 07-07 to 138 to 149, 235 and 240 to 244; plan 07-08 to 150 to 169; plan 07-10 to 185 to 197; plan 07-11 to 200 to 212; plan 07-12 to 220 to 228; later plans of the phase take the next free ranges.

### BHV-UI-100 — A game is backed up from the window through the queue and the real engine
- **Test:** `ShellTracerTests.A_game_is_backed_up_from_the_window_and_its_row_changes_from_never_to_just_now` (App tests)
- **Why it matters:** APP-03. One real path through window, view model, command gate, queue, engine, observer and row, with a real archive on disk and no binding error in the trace, so a fault in the architecture shows after one slice and not after twelve plans.

### BHV-UI-101 — No view model references a window type other than ICommand
- **Test:** `ViewModelBoundaryTests.No_view_model_type_references_a_window_type_other_than_ICommand` (App tests)
- **Why it matters:** APP-02. A view model that names a `System.Windows` or `Wpf.Ui` type needs a UI thread to be tested and lets a window decision leak into logic. The scan reads signatures and method bodies, and its own sample violations prove it can fail.

### BHV-UI-102 — A start command is enabled when the queue is idle or sweeping, and in no other state
- **Test:** `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` (App tests)
- **Why it matters:** APP-01, PA-13. Enablement comes from the queue state alone. A running status sweep that nobody cancelled does not lock the commands, because the queue pre-empts it; every other running, waiting or finishing operation does. A start the queue refuses as busy changes no row and throws nothing.

### BHV-UI-103 — Cancel is enabled for a running user operation until it is asked to stop or finishes
- **Test:** `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase` (App tests)
- **Why it matters:** APP-01. A sweep stops by itself when a start pre-empts it, a restore past its point of no return only finishes, and a second cancel request has nothing to add.

### BHV-UI-104 — Every queue state change is raised to every command the gate made
- **Test:** `CommandGateTests.Every_refresh_raises_CanExecuteChanged_once_on_every_command_also_when_nothing_changed` (App tests)
- **Why it matters:** APP-01, T-07-01. `RelayCommand` does not requery by itself, so a missed raise leaves a menu item enabled during a run, the failure class of v1.

### BHV-UI-105 — Row state is written only from queue callbacks, one post each, in version order
- **Test:** `QueueBridgeTests.Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending` (App tests)
- **Why it matters:** APP-01, T-07-02. The observer is called from engine threads, so the bridge posts and returns; nothing changes before the dispatcher runs, and the posts keep the order the queue delivered.

### BHV-UI-106 — A body that throws releases the gate and shows a plain status text
- **Test:** `QueueBridgeTests.A_body_that_throws_ends_in_a_status_text_the_queue_is_idle_again_and_the_commands_are_enabled` (App tests)
- **Why it matters:** APP-01. A fault never leaves the commands disabled and is never silent; the text carries no exception detail. The dialog and the log line follow in plan 07-12.

### BHV-UI-110 — Relative times follow the section 12.3 table
- **Test:** `RelativeTimeConverterTests.Relative_times_follow_the_section_12_3_table_at_every_boundary` (App tests, one row per boundary)
- **Why it matters:** APP-03, G5. "just now" under a minute, minutes under an hour, hours within the same calendar day, "yesterday" for the day before at any time, days up to 6, weeks for 7 to 34 days, calendar months up to 11 and "over a year ago" after that, with a singular sentence at 1. Days, weeks and months are counted on local dates, so a backup taken at 23:00 reads "yesterday" at 01:00, not "2 hours ago". This replaces the v1 rule (days up to 29, then `yyyy-MM-dd`) from 2026-12-17.

### BHV-UI-111 — An absolute date reads in the order of the culture
- **Test:** `RelativeTimeConverterTests.A_time_in_the_future_reads_as_the_absolute_date_in_the_cultures_order` (de-DE, en-US and en-GB rows)
- **Why it matters:** APP-03, G5. Day, abbreviated month and year take the order of the culture's short date ("25 Nov 2026, 21:14", "Nov 25, 2026, 9:14 PM"), followed by the culture's short time. A moment in the future is shown this way and never as a negative number. The converter passes the culture the binding gives it, so a view binds it with the culture it wants.

### BHV-UI-112 — Sizes and counts follow the section 12.3 rule
- **Test:** `SizeFormatTests.Describes_bytes_in_the_appropriate_unit_with_one_decimal_below_ten_and_none_above` (App tests; the de-DE decimal theory and the count theory sit beside it)
- **Why it matters:** APP-03, G5. KB, MB, GB and TB with one decimal below 10 ("9.9 MB") and none from 10 up ("10 MB", "640 MB"); a value that rounds up to 1024 of a unit moves to the next unit ("1.0 MB"); the decimal separator and the thousands separator ("1,234" or "1.234") are the culture's. Only 0 reads "0.0 KB": a save of a few bytes reads "0.1 KB", because "nothing" would be wrong.

### BHV-UI-113 — The window follows the Windows light or dark setting with the indigo tokens
- **Test:** `ThemeTokensTests.Switching_the_app_theme_changes_the_window_background_the_accent_and_the_severity_brushes` (App tests, through `StaHost`; `Attaching_follows_the_windows_setting_at_start` covers the start)
- **Why it matters:** APP-03. `ThemeTokens.Attach` applies the Windows theme at start, and every change WPF-UI reports swaps the merged token dictionary and gives the controls the indigo accent of the new theme, so the window background, the accent and the two severity brushes of `App.xaml` all resolve to the new column of the UI-SPEC section 2 table. The player can choose a theme for the run in the Settings menu ([BHV-UI-295](#bhv-ui-295--a-chosen-theme-is-applied-at-once-and-follow-windows-takes-the-windows-setting-back)). The Windows accent colour is not taken over. A brush of the library takes the accent once, when it is built, and the library builds its theme dictionary before the new accent is set, so that dictionary is loaded again after the accent changes; without this the primary buttons keep the accent of the theme before.

### BHV-UI-114 — Both themes define the same keys, and every text and background pair reads at 4.5 to 1
- **Test:** `ThemeTokensTests.Both_themes_define_the_same_keys_and_every_colour_has_its_brush` (App tests; the contrast theory runs for Light and Dark)
- **Why it matters:** APP-03, T-07-16. A key that exists in one theme only renders as the default in the other and warns nowhere, so the key sets are compared. Text, secondary text, accent, the status colours on their tints and on the window surfaces, and white on the eight monogram hues are all measured against 4.5 to 1.

### BHV-UI-115 — One state per game, from one function, with its group, urgency and words
- **Test:** `GameStateTests.Every_verdict_with_every_root_presence_and_save_state_has_exactly_one_state` (App tests; `Only_Current_counts_as_backed_up_and_each_state_has_its_group_and_urgency`, `Every_state_has_its_list_text_detail_text_and_icon_of_section_3_and_12_7` and `A_game_that_could_not_be_fully_read_is_in_Needs_you_and_is_not_counted_as_backed_up` sit beside it)
- **Why it matters:** APP-03, T-07-15. `GameState.From` is total over every verdict, root presence and save folder state, so the list, the detail pane, the band and the counts cannot disagree, and a value Core adds later fails the theory. Current is the only state that counts as backed up; Unknown and Attention are counted in words. A game that was not fully read reads "Not fully checked", sits in "Needs you" with the changed games and is not counted (G6). A game that cannot be checked sits in "Can't check right now", not in "Needs you". Nothing says "verified" or "protected" (OD16).

### BHV-UI-116 — A path error and a layout verdict come before the root and the verdict
- **Test:** `GameStateTests.A_path_error_is_Attention_with_every_verdict_every_layout_and_every_root` (App tests; the overlap, unchecked-layout and offline-root theories sit beside it)
- **Why it matters:** APP-03, G7, G8, T-07-15. The order is path error, overlap, root offline, layout unknown, root missing, root not chosen, then the verdict. An offline drive comes before an unknown layout, because no path on it can be resolved: a disconnected drive read "No backups yet" for a game that had backups (found in the acceptance of Phase 7, 2026-12-28). A save folder whose path does not work on this PC reads "Needs attention", never "No saves yet", and wins over a layout that could not be checked; an overlap names its relation and both paths; an offline or missing backup folder keeps the last backup time seen in this session.

### BHV-UI-117 — A partial backup names the number of files it missed when the archive says it
- **Test:** `GameStateTests.A_partial_backup_names_the_number_of_files_it_missed_only_when_the_archive_says_it` (App tests)
- **Why it matters:** APP-03, G16. "Last backup was incomplete · 3 files couldn't be read", the singular for one file, and no number for a v1 archive or an archive whose manifest could not be read, because a number the archive does not hold would be invented.

### BHV-UI-118 — Before a backup folder is chosen a game with save data reads Never backed up
- **Test:** `GameStateTests.Before_a_backup_folder_is_chosen_a_game_with_save_data_reads_Never_backed_up` (App tests)
- **Why it matters:** APP-03, PA-16. With no backup folder configured nothing can be compared; a game with saves reads "Never backed up" and a game without reads "No saves yet", not "Can't check right now". A save folder that could not be read is not "No saves yet" either: it reads as "Never backed up" and Back up stays possible (`GameStateTests.A_save_folder_that_cannot_be_read_is_never_worded_as_no_saves_and_Back_up_stays_possible`).

### BHV-UI-119 — The detail pane shows one computed note, and unreadable paths win
- **Test:** `GameStateTests.The_note_about_unreadable_paths_wins_over_unusually_large_and_names_five_then_counts_the_rest` (App tests)
- **Why it matters:** APP-03, G9, G13, BHV-UI-058. Paths that could not be read replace "unusually large", at most five are named ("a, b, c, d, e, and 2 more"), names outside ASCII stay intact and a single path has its own sentence. The note the player typed is cut from v2.0 (G13).

### BHV-UI-120 — The list is grouped in the order of section 1 and ordered inside the groups
- **Test:** `RowListViewModelTests.Groups_come_in_the_order_of_section_1_with_their_counts_and_a_group_without_games_is_absent` (App tests; `Inside_Needs_you_the_order_is_blocked_incomplete_changed_never_and_then_A_to_Z`, `A_row_that_has_not_been_checked_stays_in_its_last_known_group_and_its_buttons_are_off_with_a_reason` and `A_change_of_the_backup_root_recomputes_every_checked_row` sit beside it)
- **Why it matters:** APP-02, APP-03. "Needs you", "Can't check right now", "Backed up", "No save data yet", with the row count of each and no header for a group without a visible game; inside "Needs you" blocked, incomplete, changed (with not fully checked) and never come first, every other group sorts A to Z. A game that has not been checked yet stays in its last known group, so the list does not jump while the sweep fills it. The view adds only the headers over a ready `Group` value and sorts and filters nothing.

### BHV-UI-121 — Search filters across the groups at once and clearing it restores everything
- **Test:** `RowListViewModelTests.Search_matches_a_part_of_the_name_without_regard_to_case_across_groups_at_once_and_clearing_restores_everything` (App tests; the no-match and the hidden-selection cases sit beside it)
- **Why it matters:** APP-02, BHV-UI-014. A part of the name in any case is enough, there is no delay, and a group fold state is not touched by a search. No match gives no rows, no headers and the no-match state, an empty catalog gives the first-run state instead. A selected game the search hides leaves nothing selected, and clearing the search does not choose another game.

### BHV-UI-122 — The selection is the game id and survives a search, a reload and a change of group
- **Test:** `RowListViewModelTests.The_selection_is_the_game_id_and_survives_a_search_that_still_matches_a_reload_and_a_move_to_another_group` (App tests; `A_selected_game_that_changes_group_stays_selected_and_one_bring_into_view_request_is_raised` and the first-selection cases sit beside it)
- **Why it matters:** APP-12, UI-SPEC section 12.1. A row object is never the identity, so a reload keeps the selection. A selected game that moves to another group is still selected and one request to bring it into view is raised. The first selection is the game of the last session, else the first game in "Needs you", else the first game.

### BHV-UI-123 — A removed game hands the selection to the next game of its group, else the previous one
- **Test:** `RowListViewModelTests.A_removed_game_hands_the_selection_to_the_next_game_of_its_group_else_the_previous_one` (App tests; `A_reload_with_one_game_removed_one_renamed_and_one_added_keeps_the_rows_of_the_unchanged_games` sits beside it)
- **Why it matters:** APP-12. A reload with one game gone, one renamed and one new changes only those rows: the others keep their instances, state and selection. The only game of a group leaves nothing selected rather than a game of another group. When the first load had no games, the next load with games selects one (`RowListViewModelTests.The_first_load_with_games_selects_one_also_after_an_empty_load`).

### BHV-UI-124 — Tick state belongs to the game id and hidden ticked games stay part of the selection
- **Test:** `RowListViewModelTests.Tick_state_is_kept_per_game_id_hidden_ticked_games_stay_ticked_and_count_and_a_plain_click_ends_it` (App tests; `Ending_the_multi_selection_with_Escape_unticks_every_game_and_keeps_the_focused_one` sits beside it)
- **Why it matters:** APP-12, BHV-UI-010, BHV-UI-013. Two or more selected games are ticked; a search that hides a ticked game does not untick it and the game still counts for "Back up selected". A plain click or Esc ends the multi-select. That holds for ticked games a search hides too; a Ctrl or Shift gesture adds to them (`A_plain_click_unticks_the_games_a_search_hides_and_a_Ctrl_click_adds_to_them`). Select all and a Shift range leave the games of a folded group out, because the player does not see them (`MainWindowBindingTests.Select_all_leaves_the_games_of_a_folded_group_out`).

### BHV-UI-125 — The list changes in place, in an order that does not depend on the order of the results
- **Test:** `RowListViewModelTests.After_the_first_fill_no_search_reload_or_status_change_raises_a_Reset_and_one_status_change_is_one_move_at_most` (App tests; `The_order_never_depends_on_the_order_the_sweep_results_arrive_in_and_ties_go_by_id`, `Two_rows_next_to_each_other_that_swap_after_a_status_change_keep_their_own_state_and_the_selection` and `The_monogram_is_two_letters_and_the_hue_is_a_hash_of_the_name_that_is_the_same_on_every_run` sit beside it)
- **Why it matters:** APP-02, APP-12. One status change among 250 games is one move or none and no reset, so a view keeps scroll position, selection and recycled containers. Equal urgency sorts A to Z by the culture's rule and equal names by id, whatever order the sweep delivers its results in. The tile colour is a hash of the name that is the same on every run, not `string.GetHashCode`.

### BHV-UI-127 — Back up and Restore of a row follow its state, and are off until its first check is done
- **Test:** `RowListViewModelTests.Back_up_and_Restore_follow_the_state_of_section_12_2_for_a_checked_game` (App tests; `A_blocked_game_and_one_that_cannot_be_checked_have_neither_button_and_a_missing_folder_still_allows_Back_up` and `A_row_shows_waiting_a_percent_restoring_or_no_changes_over_its_state_and_goes_back_when_the_activity_ends` sit beside it)
- **Why it matters:** APP-03, T-07-18. A row that shows "Checking…" has neither button and a tooltip that says why. No save data, a blocked game and a game that cannot be checked cannot be backed up; a game without an archive cannot be restored; a backup folder that is missing on a connected drive still allows Back up, because the first backup creates it (PA-14). Waiting, a percent, Restoring and No changes replace the state text while they last.

### BHV-UI-126 — A sweep fills the rows one by one and goes on with the unchecked games after a backup pre-empted it
- **Test:** `StatusSweepTests.A_sweep_over_five_games_fills_the_rows_one_by_one_while_the_others_show_Checking` (App tests; `A_backup_started_during_the_sweep_pre_empts_it_and_the_sweep_goes_on_with_the_unchecked_games_only` counts the checks per game, `A_sweep_skips_the_games_it_has_a_result_for_until_the_results_are_invalidated`, `An_offline_backup_root_is_probed_once_and_every_checked_game_reads_Unknown`, `A_failed_backup_keeps_its_words_when_the_check_after_it_arrives` and the real-engine case `On_the_real_engine_the_sweep_gives_each_game_its_state_from_the_files_and_a_backup_gives_its_row_the_new_one` sit beside it)
- **Why it matters:** APP-03, APP-12, PA-12, PA-13. The status of every game is one queued sweep: each result reaches its row through the queue bridge while the other rows still say "Checking…". A backup that starts during the sweep pre-empts it; the queue runs the sweep again and the body skips the games it already has a result for, so each game is checked once by the sweep and once more by the backup that owes its own row a new state. The backup root is probed once at the start of each run and posted ahead of the first result, and the probe and the checks run inside the operation, never on the UI thread. A status check that follows a failed backup does not wipe the failure's words. A check that throws marks its own game "Can't check" and the others are still checked (`A_check_that_throws_marks_its_game_and_the_sweep_goes_on_with_the_others`). The load probes the root once more before it lists archives and lists none while the root is out of reach (`While_the_backup_drive_is_offline_the_load_does_not_list_the_archives_of_any_game`).

### BHV-UI-128 — The detail pane of one game shows its facts, its backups newest first and the sentence that says why there are none
- **Test:** `DetailViewModelTests.The_detail_of_one_game_shows_its_name_status_folder_facts_and_its_backups_newest_first` (App tests; `While_the_save_data_is_being_read_the_facts_say_Checking_and_not_a_stale_or_zero_value`, the four no-backups cases (`A_game_with_save_data_and_no_backup...`, `A_game_blocked_by_an_overlap...`, `A_game_without_save_data...`, `While_the_backup_drive_is_disconnected...`), `An_unreadable_archive_folder_shows_no_sentence...`, `Unreadable_paths_are_named_five_at_most_and_then_counted` and `With_no_selection_the_pane_says_to_select_a_game...` sit beside it)
- **Why it matters:** APP-03, UI-SPEC section 6. The pane is plain values: name, status line, save folder, size, file count, last change, the computed note, and the backups with age, date and size. Until the row has a report the facts read "Checking…", never a stale or zero value. An empty box says one of four sentences (save data and no backup, blocked by an overlap, no save data yet, backup drive disconnected), and an archive folder that could not be read says nothing rather than claim that there are no backups. At most five unreadable paths are named, then "and n more".

### BHV-UI-129 — Several selected games show each game's state and size and what would be backed up
- **Test:** `DetailViewModelTests.Several_games_show_the_multi_view_with_each_games_state_and_size_and_the_total_to_back_up` (App tests; `With_one_game_that_has_no_backup_the_caption_names_it` sits beside it)
- **Why it matters:** APP-12, UI-SPEC section 6. The title counts the games, each game shows its short state and its size, and the caption gives the size of the games that can be backed up and says how many have no backup yet (naming the game when it is one).

### BHV-UI-130 — Archives are listed off the UI thread and a list for a game that is no longer shown is dropped
- **Test:** `DetailViewModelTests.A_list_of_archives_that_arrives_after_the_selection_moved_on_is_dropped` (App tests; `A_backup_brings_its_archive_into_the_pane_without_a_refresh` sits beside it)
- **Why it matters:** T-07-17, T-07-19. A slow share cannot freeze the window, and a late list never shows the backups of another game. A new status of the shown game lists its archives again, so a backup appears in the pane without a refresh.

### BHV-UI-131 — The verdict band picks its row from the queue and the rows, and says what to do about it
- **Test:** `VerdictBandViewModelTests.Some_need_a_backup_says_how_many_names_the_games_without_save_data_and_offers_the_primary_button` (App tests; one case per row of the table in UI-SPEC section 4 sits beside it: `A_game_is_blocked...`, `All_backed_up...`, `Drive_missing...`, `One_game_running...`, `Restoring...`, and the first checks and the hidden band)
- **Why it matters:** APP-05, T-07-18. A running backup or restore is the band's row while it runs; otherwise it is the first checks, the backup folder's drive, or the verdict of the rows. Each row gives its title, caption, icon, colour role and buttons, and the primary button appears only where there is something to back up. The bulk rows of the table come with the bulk run and are not here yet. The two-line limit and the tooltip of a long title belong to the view.

### BHV-UI-132 — Games that cannot be told apart by name are counted, and unknown or blocked games never join the backed-up number
- **Test:** `VerdictBandViewModelTests.A_game_that_cannot_be_checked_is_counted_in_words_and_never_in_the_backed_up_number` (App tests; `Several_blocked_games_are_counted_not_named...` and `When_no_game_has_save_data...` sit beside it)
- **Why it matters:** APP-05, T-07-18. One blocked game or one game without save data is named; several are counted. A game that cannot be checked or is blocked is counted in words ("1 can't be checked", "1 needs attention") and the "n of m backed up" figure counts only games that are backed up, so a green number can never hide a game nobody could look at.

### BHV-UI-133 — Progress is a percent, bytes, a speed and a time left, or an indeterminate bar while the files are read
- **Test:** `ProgressMeterTests.Reports_at_zero_and_half_a_second_give_no_rate_and_one_second_gives_one` (App tests; the pause, backwards count, zero total, first report at 100 %, phase change and window cases sit beside it, and `VerdictBandViewModelTests.While_the_files_are_read...` and `Other_phases_show_the_percent...` word them)
- **Why it matters:** APP-05, PA-09. The engine reports no speed, so the meter derives it from the reports and the injected clock: bytes moved over the last ten seconds, once two reports at least a second apart exist. A pause makes it fall; it is never negative or infinite; a total of zero has no percent and no division; a new phase starts over because hashing and packing each count the whole set. While the files are walked or hashed the bar is indeterminate and the line shows the bytes and the speed.

### BHV-UI-134 — A progress report of another operation, or after its operation ended, changes nothing
- **Test:** `VerdictBandViewModelTests.A_report_of_another_operation_or_after_the_end_changes_nothing` (App tests; `QueueBridgeTests.Progress_moves_the_band_and_the_row_of_the_running_backup...` runs it through the shell)
- **Why it matters:** APP-12, T-07-17. Reports reach the UI thread through one post each and are judged there against the operation that runs now, so a report that is late or foreign cannot move a bar or write a percent on a row.

### BHV-UI-135 — The status bar names the backup folder with its free space, or says why there is none
- **Test:** `StatusBarViewModelTests.The_folder_is_shown_with_its_free_space_and_the_full_path_as_the_tooltip` (App tests; not chosen yet, drive not connected, the games list, and the long path cut at the front sit beside it)
- **Why it matters:** APP-05, UI-SPEC section 7. The bar reads what the root probe found inside the queued sweep and probes nothing itself, so a dead share cannot freeze the window. A path too long for the bar is cut at its front, because the end tells two folders apart, and the full path is the tooltip.

### BHV-UI-136 — Relative times move on once a minute without a new check
- **Test:** `QueueBridgeTests.A_minute_on_the_clock_rewords_the_relative_times_of_the_list_and_the_pane_without_a_sweep` (App tests)
- **Why it matters:** APP-12. "3 minutes ago" is wrong after a quiet hour. A timer on the injected clock posts one refresh a minute to the UI thread, which rewords the list and the pane from the times they already hold; it checks no game and reads no disk.

### BHV-UI-137 — A disconnected drive and a missing folder are different bands
- **Test:** `VerdictBandViewModelTests.A_folder_missing_on_a_connected_drive_uses_the_draft_text_with_its_path` (App tests; `An_offline_drive_names_a_share_by_its_root...` and `Drive_missing_names_the_drive...` sit beside it)
- **Why it matters:** PA-14. An offline drive names the drive and asks to connect it or choose another folder; a folder that is missing on a connected drive says that a backup creates it, because the backup is still possible when there is save data. Then the band offers "Back up n games" in place of Check again, which could only find the same again (`StatusSweepTests.While_the_backup_folder_is_missing_the_band_backs_up_every_game_with_saves_in_one_run`); the startup reminder stays away.

### BHV-UI-138 — Refresh during a sweep checks every game of the new list again
- **Test:** `StatusSweepTests.Refresh_during_the_sweep_checks_every_game_of_the_new_list_again` (App tests; `A_check_that_was_running_at_the_refresh_does_not_report_its_old_result` sits beside it)
- **Why it matters:** APP-03, PA-12. The queue answers a second sweep with Busy, so the running one takes over the new list: games checked before are checked again, a game new to the list gets its state instead of staying on "Checking…", a removed game is not checked, and the result of the check that ran during the refresh is dropped.

### BHV-UI-139 — When the backup folder appears or goes, every game is checked again
- **Test:** `StatusSweepTests.The_first_backup_creates_the_backup_folder_and_every_other_game_is_checked_again` (App tests)
- **Why it matters:** PA-14. The first backup creates a missing backup folder. What the sweep found without the folder says nothing once it is there, so the other rows go back to "Checking…" and a new sweep follows the backup; else every other game would read "Can't check" with Back up off until a manual Refresh.

### BHV-UI-140 — The window shows its zones in every state without a binding error
- **Test:** `MainWindowBindingTests.Every_state_of_the_window_binds_without_an_error_in_both_themes` (App tests; one case per state, no games, normal, several selected, blocked, drive offline and running, in the light and the dark theme; `The_binding_trace_catches_a_wrong_binding_in_a_sample_view` proves the trace can fail, and `The_window_has_the_minimum_size_and_the_start_size_of_the_spec` holds the size)
- **Why it matters:** APP-03, RESEARCH pitfall 7. WPF reports a wrong binding path only in its trace and shows an empty field, so every state of the real window is opened off screen and the trace must stay empty. The zones are the title bar, the band, the list beside the detail pane and the status bar; with no games the first-run centre replaces band and columns.

### BHV-UI-141 — The list is grouped, virtualised and folds by group
- **Test:** `MainWindowBindingTests.The_list_groups_on_Group_only_and_with_250_games_realises_fewer_containers_than_rows` (App tests; `A_folded_group_hides_its_rows...`, `A_300_character_query_does_not_resize_the_search_box_or_push_the_list` and `RowListViewModelTests.The_rows_of_a_folded_group_say_so_and_stay_in_the_collection` sit beside it)
- **Why it matters:** APP-03, UI-SPEC section 5. The view groups on Group and adds no sort, because the view model owns the order; with 250 games only the rows in view get containers; a folded group hides its rows while the view model keeps them and the fold; a long query changes neither the search box nor the list column.

### BHV-UI-142 — Find games is visible and on under the list, and a dropped folder is accepted
- **Test:** `MainWindowBindingTests.The_Find_games_entry_point_is_visible_and_on_without_a_tooltip_and_a_dropped_folder_is_accepted` (App tests)
- **Why it matters:** APP-13. Find games is where the spec puts it, on and without a tooltip; what it does is [BHV-UI-279](#bhv-ui-279--the-scan-shows-its-counts-against-the-whole-table-and-never-queues-up-on-the-ui-thread) and [BHV-UI-280](#bhv-ui-280--every-hit-is-offered-ticked-and-add-writes-the-ticked-ones-in-one-write). The window takes a dropped save folder ([BHV-UI-271](#bhv-ui-271--the-window-answers-a-drag-over-any-part-of-it-and-a-drop-opens-add-a-game)). Add game is built at all three of its places ([BHV-UI-257](#bhv-ui-257--add-a-game-opens-from-the-footer-the-first-run-and-a-search-with-no-match-and-each-is-off-when-it-cannot-be-used)).

### BHV-UI-143 — The first run shows the centre message and no band
- **Test:** `MainWindowBindingTests.The_first_run_shows_the_centre_message_without_a_band_and_offers_Find_games_first` (App tests)
- **Why it matters:** UI-SPEC section 11. A catalog without games shows the icon, the title, one sentence, two buttons and a hint instead of an empty list. "Find games on this PC" is the Primary button and starts the scan ([BHV-UI-280](#bhv-ui-280--every-hit-is-offered-ticked-and-add-writes-the-ticked-ones-in-one-write)); "Add a game manually…" works ([BHV-UI-257](#bhv-ui-257--add-a-game-opens-from-the-footer-the-first-run-and-a-search-with-no-match-and-each-is-off-when-it-cannot-be-used)).

### BHV-UI-144 — A menu acts on the game it was opened for; a shortcut acts on the selection
- **Test:** `MenuAndShortcutTests.A_right_click_on_an_unselected_row_selects_it_and_its_menu_backs_that_game_up` (App tests; `A_menu_acts_on_the_game_it_was_opened_for_and_Ctrl_B_on_the_selection` sits beside it)
- **Why it matters:** APP-03, APP-12, UI-SPEC section 8. A right-click on a game that is not selected selects it first. A menu left open on game A while the selection moves to B backs up A, and Ctrl+B backs up B. The tests open the real `ContextMenu` and invoke its item through the automation peer, because a ContextMenu is a separate visual tree where a binding up to the window finds nothing without an error that shows. A menu whose row left the list gets a placeholder of WPF as its parameter; the command is disabled then instead of throwing (`CommandGateTests.The_placeholder_WPF_gives_a_menu_whose_row_is_gone_disables_the_command_and_throws_nothing`). The selection a shortcut acts on is the focused game in view, never a tick and never a game the search hides (D-04, [BHV-UI-299](#bhv-ui-299--a-shortcut-never-acts-on-a-game-the-search-hides)).

### BHV-UI-145 — Ctrl+B and Ctrl+R work from the list, the detail pane and the search box; the menu key opens the menu of the focused game
- **Test:** `MenuAndShortcutTests.Ctrl_B_works_with_the_focus_in_the_list_the_detail_pane_and_the_search_box` (App tests; `Ctrl_R_works_with_the_focus_in_the_list_the_detail_pane_and_the_search_box`, `Shift_F10_and_the_Menu_key_open_the_menu_of_the_selected_game` and `Tab_visits_the_search_box_the_list_the_detail_pane_and_then_the_status_bar` sit beside it)
- **Why it matters:** APP-03, UI-SPEC sections 8 and 12.8. The shortcut is a window input binding, so it does not depend on which control has the focus; the key table of the thread carries the Ctrl state, because WPF reads the modifiers from the system. The menu key arrives as a window message, as it does from the keyboard. Ctrl+R asks the restore question of the focused game from the same three places; it never restores without that answer. A plain list of notices, backups or buttons only holds its items and is no Tab stop: as one it took a Tab press and showed no focus (found in the acceptance of Phase 7, 2026-12-28).

### BHV-UI-146 — While an operation runs, every menu item that starts something is disabled, also in a menu that is already open
- **Test:** `MenuAndShortcutTests.While_a_backup_runs_every_item_that_starts_something_is_disabled_also_in_an_open_menu` (App tests)
- **Why it matters:** APP-12. The items are bound to the commands of the one command gate, so the next state of the queue disables them through `CanExecuteChanged` without the menu being opened again. Opening a folder starts no operation and stays enabled. The run in the test is a backup; the bulk run does not exist yet.

### BHV-UI-147 — Open save folder, Open games list and Refresh report what happened and never fail in silence
- **Test:** `MenuAndShortcutTests.Open_save_folder_passes_the_resolved_folder_and_a_missing_one_says_so` (App tests; `Open_games_list_says_what_happened_in_four_different_ways`, `Refresh_reads_the_list_again_and_keeps_the_selection` and `The_platform_opens_a_folder_and_a_json_file_and_only_shows_any_other_file` sit beside it)
- **Why it matters:** APP-03, T-07-20, BHV-UI-006, BHV-UI-028. The folder the engine resolved is the only argument to Explorer. A missing folder, a missing games list, a games list without an editor and a failed start each give their own sentence in the status bar. Only a folder and a `.json` file are ever handed to the shell to open; any other file is shown selected in Explorer and never started. Only a failure uses the red text of the status bar; a list opened in Explorer for want of an editor is a snackbar message.

### BHV-UI-148 — Every dialog goes through one host: on the UI thread, in order, and a real click gives its button
- **Test:** `DialogHostTests.A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button` (App tests; `Enter_gives_the_default_button_and_Esc_the_dismissing_one`, `Esc_dismisses_the_dialog_also_when_the_focus_is_outside_its_content`, `Two_requests_at_once_are_shown_one_after_the_other_in_order_and_a_failing_show_does_not_block_the_next`, `A_cancelled_token_closes_the_open_dialog_and_gives_the_dismissing_result`, `A_button_that_does_not_close_does_its_work_and_leaves_the_dialog_open` and `A_list_of_forty_entries_shows_about_six_rows_and_scrolls...` sit beside it)
- **Why it matters:** APP-12, UI-SPEC section 9. A flow asks from any thread and gets the id of the button that ended the dialog. The tests click through the automation peer of the real button and send Enter and Esc as key events. A click on a free spot of the dialog takes the focus out of the content; Esc works from there too, because the window listens while a dialog is open. Two requests at once are shown one after the other in the order they came, and a request that fails to show fails its own caller only. A cancelled token closes the open dialog and gives the dismissing result. A button that does not close does its work and leaves the dialog open (opening a folder). A long list scrolls in a box of about six rows and a long title takes two lines with the full text as its tooltip.

### BHV-UI-149 — The snackbar stays six seconds, stops while it is pointed at or focused, and a new message starts it again
- **Test:** `SnackbarViewModelTests.A_message_closes_after_six_seconds_and_not_before` (App tests; the hover, focus, replace, action and stale-timer cases sit beside it)
- **Why it matters:** APP-12, UI-SPEC section 12.6. The time runs on the injected clock, not on the library's own timeout, which cannot pause: a hover at the fifth second and a leave at the twentieth close the bar one second later. A new message replaces the old one with a full six seconds, and the end of the old timer cannot close the new message. The bar closes with its button or Esc.

### BHV-UI-235 — While a dialog is open, nothing starts behind it
- **Test:** `MenuAndShortcutTests.While_a_dialog_is_open_no_shortcut_and_no_menu_command_starts_anything_over_an_idle_queue` (App tests; `CommandGateTests.An_open_dialog_refuses_every_start_over_an_idle_queue_and_a_running_sweep_and_leaves_cancel_alone` and `A_change_of_the_open_flag_raises_every_command_and_the_same_value_raises_nothing` hold the rule)
- **Why it matters:** O-01 (owner rule, 2026-12-17). The dialog host sets one flag on the command gate before it shows and clears it in every case before the answer is returned. Only the start rule reads it, so Ctrl+B and every menu item that starts something are refused over an idle queue as well, and a flow that starts a backup right after the answer gets it started. Cancel is not affected.

### BHV-UI-240 — Every row stands under the header of its group, also after its state changed
- **Test:** `MainWindowBindingTests.Every_row_stands_under_the_header_of_its_group_after_the_checks_and_after_a_backup` (App tests; `Rows_that_change_their_group_in_any_order_keep_the_order_of_the_view_model` sits beside it)
- **Why it matters:** APP-03. A check changes the group of a row that often keeps its place in the collection, and a view without live grouping leaves it under the old header, so a changed game would read as backed up. The test compares the groups the list shows with the view model, through several rounds of changed states, and the selection stays.

### BHV-UI-241 — The selected row wears the tint and the bar of the tokens
- **Test:** `MainWindowBindingTests.The_selected_row_wears_the_tint_and_the_bar_of_the_tokens` (App tests)
- **Why it matters:** UI-SPEC sections 2 and 5. The library style sets its row template in a trigger that wins over a derived style, so the selection would show the library's grey.

### BHV-UI-242 — The row of a running backup shows a 40 px bar with its percent
- **Test:** `MainWindowBindingTests.The_row_of_a_running_backup_shows_a_bar_with_its_percent` (App tests)
- **Why it matters:** UI-SPEC section 3. The bar stands in place of the state icon and goes when the backup ends.

### BHV-UI-243 — The multi view stacks the tiles of the first three games and colours each state
- **Test:** `MainWindowBindingTests.The_multi_view_shows_the_tiles_of_the_games_and_their_state_in_its_colour` (App tests)
- **Why it matters:** UI-SPEC section 6. The title counts the games, so more than three tiles would add nothing.

### BHV-UI-244 — The title bar names the app and its version
- **Test:** `MainWindowBindingTests.The_title_bar_names_the_app_and_its_version` (App tests)
- **Why it matters:** UI-SPEC section 13. The version comes from the assembly, the third number only when it is not zero; the taskbar title stays the bare name.

### BHV-UI-150 — A backup ends in the text the spec gives its result: a snackbar, or a dialog that names the cause and the fix
- **Test:** `BackupActionsTests.Every_result_case_has_a_presentation_of_the_kind_the_spec_gives_it` (App tests; the texts of each case, the failure dialog and its fix, the missing-folder case and the progress of the running game sit beside it)
- **Why it matters:** APP-03, UI-SPEC section 9. One function chooses the text by `Match` over the six cases of `EnsureBackupResult`, so a new case cannot be added without a text. Created, Reused, Partial and Nothing-to-protect are snackbars (size and Show in folder, Already backed up with Back up anyway, the number of unreadable files, the reason there was nothing to back up); a failure is a dialog with the error icon, the cause in plain words, the unreadable files as a list and one fix button where a fix exists (Choose backup folder... for an unavailable folder, Check again for an unknown layout); a cancel says nothing. A folder that looked missing on a connected drive keeps Back up enabled, and when the engine then cannot use it the player gets the normal failure text with the path.

### BHV-UI-151 — Back up anyway writes a new archive although nothing changed
- **Test:** `BackupActionsTests.Back_up_anyway_on_unchanged_saves_writes_a_second_archive_on_the_real_engine` (App tests; `Back_up_anyway_from_the_snackbar_asks_the_engine_for_a_new_archive_without_reuse` and `MenuAndShortcutTests.The_row_menu_and_the_more_menu_both_offer_Back_up_anyway` sit beside it)
- **Why it matters:** BAK-07, UI-SPEC sections 6 and 8. The snackbar follow-up, the row menu and the more menu all ask for the preset without reuse, and on the real engine a second archive stands beside the first.

### BHV-UI-152 — Cancelling one backup leaves no new file and the row as it was
- **Test:** `BackupActionsTests.A_cancel_inside_each_engine_phase_leaves_no_new_file_and_the_row_as_it_was` (App tests; the held-backup case and the band button sit beside it)
- **Why it matters:** APP-04, T-07-27. The real engine is stopped inside walking, hashing, packing, verifying and just before the archive is published; the archive folder is listed before and after, staging files included, and the row, the snackbar, the dialogs and the status text are as before. After the click the cancel command reads disabled until the queue reports the end.

### BHV-UI-153 — The row of a backed-up game gets its new status from the backup itself
- **Test:** `BackupActionsTests.After_a_backup_the_row_says_just_now_from_the_backup_s_own_check_with_no_sweep` (App tests)
- **Why it matters:** APP-03, R-04. The same operation reports the game's check as a second completion, with the id it gave `SetCurrentGame`, so the row says just now without a sweep.

### BHV-UI-154 — The first backup asks where backups should go, stores the answer with forward slashes and then backs up
- **Test:** `BackupFolderChooserTests.The_first_backup_asks_for_a_folder_stores_it_with_forward_slashes_and_then_backs_up_and_checks_the_other_rows_again` (App tests; the dialog texts, the drive line, Browse, Cancel, the failure fix that opens the same dialog, the refused save while another operation runs and the window test of the dialog in `DialogHostTests` sit beside it)
- **Why it matters:** APP-05, UI-SPEC section 9 and artboard 42. With no backup folder in the games list, Back up opens "Where should backups go?" with the folder, its drive kind and free space. Use this folder writes the folder through the one catalog writer (an operation of kind CatalogWrite), then the backup runs, then the other rows are checked again against the new folder. Cancel changes no file and says "Backup cancelled — no backup folder chosen." A folder on the same drive as the saves is accepted without a remark: only a drive line is shown, and nothing compares volumes (SPEC, Backup destination).

### BHV-UI-155 — A backup folder that overlaps a save folder cannot be used, and the text names both
- **Test:** `BackupFolderChooserTests.On_the_real_engine_a_folder_holding_a_save_folder_or_lying_in_one_is_an_overlap_and_a_sibling_is_not` (App tests; the status line over the live check, the stale answer that is dropped, the check off the typing thread, the writer's own refusal in `CatalogChangesTests` sit beside it)
- **Why it matters:** CAT-03, T-07-26. The live check compares the typed folder with every save folder on resolved paths while the player types, off the UI thread, and an answer for older text is dropped. An overlap shows in the error colour, names the folder and the game, and turns Use this folder off; an unknown layout does not refuse, because the writer does not (CAT-04).

### BHV-UI-156 — A games list changed outside is never overwritten, and the dialog names the refused act
- **Test:** `CatalogChangesTests.A_file_changed_outside_is_not_overwritten_names_the_refused_act_and_shows_the_reloaded_list` (App tests; the table of the "Please ... again" sentences over every kind of change and the flow through the first-backup dialog sit beside it)
- **Test:** `CatalogChangesTests.A_list_that_was_opened_while_the_change_looked_at_the_disk_does_not_get_the_games_of_the_list_before`
- **Why it matters:** APP-05, T-07-24, UI-SPEC section 9. The bytes of the file after the refusal are the bytes the other editor left; the dialog says what was refused ("Please add Ember Hollow again."), the window shows the reloaded list, and no backup runs. The same refusal answers a change whose list was replaced by a late Refresh or Reopen while the change looked at the disk: the games of one list are never written into another.

### BHV-UI-157 — Damaged entries and a failed write refuse the change and leave the file untouched
- **Test:** `CatalogChangesTests.Damaged_entries_refuse_the_change_list_their_lines_and_leave_the_file_alone` (App tests; a read-only file and the first-backup flow with damaged entries sit beside it)
- **Why it matters:** APP-05, T-07-24, D-06. The dialog lists the damaged lines as "line 14, line 22", offers Open games list first, and the file is byte for byte as before, without a safety copy. A read-only file or a failed write gets the failure text with the path.

### BHV-UI-158 — A bulk run ends in five counts that add up to its games, and every error code lands in exactly one of them
- **Test:** `BulkSummaryTests.Every_error_code_of_a_failure_adds_exactly_one_count_and_only_the_layout_codes_and_a_missing_backup_folder_block` (App tests; the other cases, the line "This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled", the overall bytes and `BulkBackupTests.Unchanged_games_show_No_changes_on_their_row_and_count_as_already_up_to_date` sit beside it)
- **Why it matters:** APP-06, T-07-25, PA-05. One pure function counts the results: a new archive and a partial one are backed up (a partial one adds "· 1 incomplete" on top, never a sixth count), a reused archive and nothing to protect are already up to date, a layout code or an unavailable backup folder is blocked, any other failure is failed, a cancel is cancelled. The test walks every value of `ErrorCode`, so a code added later cannot go uncounted. The overall bytes of the run are the known save sizes; a game of unknown size counts when its first report names it.

### BHV-UI-159 — While a bulk run goes on every command that starts something is disabled, and was told so
- **Test:** `BulkBackupTests.Mid_run_every_command_that_starts_something_is_disabled_and_was_told_so_while_search_and_selection_keep_working` (App tests; a game that turns out blocked in the middle of a run sits beside it)
- **Why it matters:** APP-01, UI-SPEC section 12.2. The test walks `CommandGate.StartCommands`, so a command added later is covered without a line of its own: each reads disabled, with and without a row as parameter, and each raised `CanExecuteChanged` when the run began. Cancel stays available; search, scrolling and selection keep working. A game that the engine finds blocked in the middle of the run (a layout overlap that appeared after the list was read) is counted blocked, the run goes on, and no dialog opens per game.

### BHV-UI-160 — One failed game and one blocked game do not stop a run, and the failed one is named with its reason
- **Test:** `BulkBackupTests.A_full_run_on_the_real_engine_backs_up_three_games_fails_one_and_blocks_one` (App tests; `The_second_game_fails_and_the_fourth_is_blocked_the_other_three_are_backed_up_and_the_failed_one_is_named_with_its_reason_until_its_next_backup` sits beside it)
- **Why it matters:** APP-06, UI-SPEC section 12.4, T-07-26. On the real engine over a temp folder: five games ticked, one whose only save file another program holds, one whose saves lie inside the backup folder. Three archives exist, the band names the failed game after the counts, no dialog opened, and the failed game keeps its state and shows its reason in the detail pane until its next backup.

### BHV-UI-161 — A cancel keeps the games that finished and counts the rest as cancelled
- **Test:** `BulkBackupTests.A_cancel_during_game_two_of_four_keeps_game_one_with_its_archive_and_state_and_counts_the_other_three_as_cancelled` (App tests; a cancel inside the first game sits beside it)
- **Why it matters:** APP-04, T-07-27. After a cancel the loop stops and the games it never reached are reported as cancelled, so the five counts still add up to the games of the run. The finished game keeps its archive and its new state; the running game and the waiting ones keep the state they had; nothing is said per game.

### BHV-UI-162 — A run takes its games in list order, the band says which one runs, and the several-games view takes the same games
- **Test:** `BulkBackupTests.Back_up_games_takes_the_games_that_need_it_in_list_order_and_hidden_games_too` (App tests; Back up selected whatever the state, the band's "2 of 4" with the overall bytes, the waiting rows and the percent of the running row, the singular texts and the window's several-games view sit beside it)
- **Why it matters:** APP-06, BAK-14. "Back up n games" takes the games that need a backup, hidden by a search or not, in the order the list shows them; "Back up selected" takes the ticked games whatever their state, hidden ones included. While it runs, the band reads "Backing up 2 of 4 · name" with the bar over the overall bytes, the rows to come read Waiting and the running row shows its percent. The size under the several-games view counts the games the button takes.

### BHV-UI-163 — The run result stays until it is dismissed or the next action starts, and Show in folder opens the backup folder
- **Test:** `BulkBackupTests.The_run_result_stays_until_it_is_dismissed_and_the_next_action_clears_it_and_Show_in_folder_opens_the_backup_folder` (App tests; the window's band with its two buttons sits beside it)
- **Why it matters:** UI-SPEC sections 4 and 12.4. The band keeps the counts and the failed names after the run, with Show in folder and a close button; a search or a later check does not clear it, the close button does, and so does the start of the next operation.

### BHV-UI-245 — The reason of a failed game can be read in its detail pane
- **Test:** `MainWindowBindingTests.The_reason_of_a_failed_game_can_be_read_in_its_detail_pane` (App tests)
- **Why it matters:** APP-12, UI-SPEC section 6. A bulk run shows no dialog for a failed game, so the info bar is the only place that says why. A style that is not based on the library's gives an info bar without a template: it takes room and shows nothing, which only a test on the window sees.

### BHV-UI-246 — The library's buttons and bars wear the accent of the tokens unchanged
- **Test:** `MainWindowBindingTests.The_controls_of_the_library_wear_the_accent_of_the_tokens_unchanged` (App tests)
- **Why it matters:** UI-SPEC section 2. The library derives its own shades from one accent colour and would fill the main button and the progress bars with white in the dark theme.

### BHV-UI-170 — The restore question leads with what is lost, names the backup and the folder, and Enter presses Cancel
- **Test:** `RestoreActionsTests.The_question_leads_with_what_is_lost_then_names_the_backup_and_the_folder_and_the_safety_copy_and_defaults_to_Cancel` (App tests; the cases without newer saves, without any saves, with a linked save folder and with an incomplete backup, Ctrl+R on the real engine and the newest-backup rule sit beside it; `RestoreWindowTests.Ctrl_R_shows_the_question_with_Cancel_as_the_button_Enter_presses_and_Enter_restores_nothing` presses Enter and Esc in a real window)
- **Why it matters:** APP-03, UI-SPEC section 9, OD13. One function over the engine's prompt words the question, so its order is fixed: the warning "Restoring undoes everything you played since {date} ({elapsed})" first when the saves are newer than the backup, then the backup's date, age and size, the folder that is replaced (the folder the swap acts on, when the save folder is a link), the sentence that the current saves are backed up first, or that there are none, then a line for a backup that is incomplete, and last a line for a backup whose list of files does not match its files ([BHV-UI-330](#bhv-ui-330--the-restore-question-says-when-the-list-of-files-in-a-backup-does-not-match-its-files)). The buttons are Restore backup (primary, never the default) and Cancel (the default and the dismiss button), so Enter and Esc on a question nobody read change nothing. Ctrl+R and the menu take the newest backup that is neither partial nor a v1 `-pre-restore` copy ([BHV-UI-011](ui-main-window.md#bhv-ui-011--restore-the-ticked-games-from-their-newest-backups)); the Restore button of one backup in the detail pane takes exactly that backup. While the question is open every other command is disabled, and Ctrl+R works again once it has closed.

### BHV-UI-171 — A declined question writes nothing and says nothing
- **Test:** `RestoreActionsTests.A_declined_question_writes_nothing_and_says_nothing_and_checks_nothing` (App tests; `Accepted_declined_and_cancelled_restores_each_run_once_on_the_real_engine_over_test_files` runs the declined, the accepted and the cancelled end once each on the real engine)
- **Why it matters:** APP-04, OD13. The engine asks before it makes any copy, so Cancel leaves the save folder, the backup folder, the row, the detail pane and the status line as they were: no snackbar, no dialog, no new status check.

### BHV-UI-172 — After a restore the window says which backup the saves equal, and claims a safety copy only when one exists
- **Test:** `RestoreActionsTests.After_a_restore_with_a_safety_copy_the_snackbar_says_so_and_the_row_and_the_detail_say_which_backup_the_saves_equal` (App tests; `A_restore_that_had_no_saves_to_protect_does_not_claim_the_current_saves_were_backed_up` and `The_backup_a_restore_took_of_the_current_saves_is_marked_in_the_list_for_this_session` sit beside it)
- **Why it matters:** APP-03, UI-SPEC sections 6 and 9, D-04, D-06, table F. The snackbar reads "Restored {game} from {date}. Your saves from before the restore are kept as the newest backup." with Show in folder only when the outcome carries a safety copy; with none it reads "Restored {game} from {date}." and says nothing about a backup. The game is checked at once with the restored backup's time, so the row reads Backed up and the detail pane "Backed up · restored the {date} backup just now" without a sweep; the safety copy is marked "your saves from before the restore" in the backup list until the process ends.

### BHV-UI-173 — A folder a restore left behind is a warning in the detail pane with a button that opens it
- **Test:** `RestoreActionsTests.A_folder_a_restore_left_behind_is_a_warning_in_the_detail_pane_with_the_folder_to_open` (App tests; `Leftover_folders_found_before_the_restore_get_their_own_warning_each` sits beside it; `RestoreWindowTests.A_leftover_folder_shows_as_a_visible_warning_bar_with_its_text_and_an_Open_folder_button_that_opens_it` reads the realised bar and its button in the window)
- **Why it matters:** APP-03, table F (RST-10, RST-12). The folder may hold saves that are in no backup, so the restore says "{game} was restored. A folder from this restore is still at {path}. It may hold saves that are in no backup, so check it before you delete it." as a warning bar with Open folder, and a folder of an earlier restore gets its own bar. The test reads the bar the window shows, text and button: a style without the library's template would show neither.

### BHV-UI-174 — Every way a restore can stop is said in a dialog with its own title and its reason
- **Test:** `RestoreActionsTests.Every_way_a_restore_can_stop_is_said_in_a_dialog_with_its_own_title_and_the_reason` (App tests, one row per case; `A_restore_cancelled_with_nothing_left_open_says_nothing` sits beside it)
- **Why it matters:** APP-03, table F. A safety copy that failed, was partial or was cancelled stops the restore with "{game} wasn't restored" and says nothing was changed; a failed restore says "{game} couldn't be restored" with the error's own sentence; a restore that failed or was cancelled with its journal left open adds that SavegameBunker will ask what to do at the next start. A cancel with nothing open, and a declined question, say nothing.

### BHV-UI-175 — A restore can be cancelled until the final step, and the final step says why it cannot
- **Test:** `RestoreActionsTests.A_cancel_while_the_question_is_open_or_before_the_swap_changes_nothing_and_the_final_step_cannot_be_cancelled` (App tests; `The_band_names_the_game_while_it_is_restored_and_the_cancel_button_has_no_reason_before_the_final_step` sits beside it; `RestoreWindowTests.In_the_final_step_the_Cancel_button_of_the_band_is_disabled_and_its_tooltip_says_why` reads the realised button)
- **Why it matters:** APP-04, RST-13, UI-SPEC section 4. The band reads "Restoring {game}" and "putting back the backup from {date}" while it runs; Cancel works while the question is open and while the backup is extracted, and the game keeps its state. Once the swap has begun the queue is in its final step: Cancel is disabled and its tooltip says "This step takes a few seconds and can't be stopped.", because a cancel there could leave the folder half-written.

### BHV-UI-236 — An open interrupted restore disables Restore of that game and never Back up
- **Test:** `RestoreActionsTests.An_open_interrupted_restore_disables_Restore_of_that_game_and_never_Back_up` (App tests: a failed and a cancelled restore, each with the recovery journal left open and not, Back up and Restore of the same row side by side; `The_tooltip_of_a_locked_Restore_says_what_to_do` sits beside it)
- **Why it matters:** APP-03, PA-26, owner decision 2026-12-17. A restore whose journal stayed open must be settled by the next start, so until then Restore of that game reads disabled with "A restore of this game didn't finish. SavegameBunker will ask what to do at the next start; until then it can't be restored." in the row, the detail pane and the menus. Back up stays open: it changes no saves, and a player who keeps playing must be able to protect them. The lock survives a status check and a refresh, and a restore that ended without an open journal locks nothing.

### BHV-UI-176 — A restore of several games asks before each game, one at a time, in list order, with the place and the next game named
- **Test:** `BulkRestoreTests.The_questions_come_one_game_at_a_time_in_list_order_with_the_place_and_the_next_game_named_and_nothing_else_can_start_meanwhile` (App tests; `The_band_says_which_game_of_the_run_is_restored_and_clears_when_the_run_ends` sits beside it; `RestoreWindowTests.The_several_games_view_offers_Restore_newest_backups_and_its_button_starts_the_run_with_the_first_game` presses the button of the several-games view and Enter in a real window)
- **Why it matters:** APP-06, UI-SPEC sections 6 and 9. The run is one operation over a list that is fixed when it starts, in the order the list shows. Each question reads "Restore {game}? {n} of {total}", names the next game last, and offers Restore backup, Skip this game and Cancel all, with Cancel all as the default and the dismiss button. While a question is open every command that starts something is disabled and Cancel stays available. The band reads "Restoring {n} of {total} · {game}" and goes back to the verdict when the run ends.

### BHV-UI-177 — Skip leaves one game and goes on, Cancel all stops the run, and a failed game does not stop it
- **Test:** `BulkRestoreTests.Skip_leaves_one_game_and_goes_on_and_Cancel_all_ends_the_run_and_the_line_names_the_skipped_game_only` (App tests; `A_cancel_in_the_first_question_ends_the_run_without_a_word_and_a_failed_game_does_not_stop_the_run` and `One_bulk_run_of_three_games_with_a_skip_runs_on_the_real_engine_over_test_files` sit beside it)
- **Why it matters:** APP-04, APP-06. A skipped game keeps its saves and is named in the closing line; Cancel all stops where it was pressed, so the games it never reached count as not restored; a cancel before the first game says nothing; a game that failed is named with its reason in its detail pane, with no dialog per game, and the run goes on. The same operation leaves the final step after each game (`OperationContext.LeaveFinishing`), so the next question can be answered and cancelled again. The real-engine test runs three games with a skip: the first and the last are restored and keep a safety copy, the skipped one is untouched.

### BHV-UI-178 — A game with no restorable backup or with an open interrupted restore is left out and named
- **Test:** `BulkRestoreTests.A_game_without_a_restorable_backup_or_with_an_open_interrupted_restore_is_left_out_and_named` (App tests; `More_than_one_game_left_out_for_one_reason_is_counted_and_a_run_with_no_game_left_starts_nothing` sits beside it)
- **Why it matters:** APP-06, UI-SPEC sections 9 and 16 (R-01), owner 2026-12-10. The newest backup a run takes is the one Ctrl+R takes: neither partial nor a v1 `-pre-restore` copy ([BHV-UI-011](ui-main-window.md#bhv-ui-011--restore-the-ticked-games-from-their-newest-backups)). A game without one, and a game with an open interrupted restore ([BHV-UI-236](#bhv-ui-236--an-open-interrupted-restore-disables-restore-of-that-game-and-never-back-up)), are not asked about; the closing line names a single such game ("{game} has an unfinished restore.") and counts several ("2 games have no backup to restore."). When no game is left, no operation starts and the line says why.

### BHV-UI-179 — The closing line follows the core's rules, and two runs in a row do not mix
- **Test:** `BulkRestoreTests.The_closing_line_follows_the_rules_of_the_core_and_never_claims_all_for_a_run_with_a_skip_or_a_failure` (App tests; `Two_runs_in_a_row_do_not_mix_their_counts_places_or_skips` sits beside it)
- **Why it matters:** APP-06, T-07-25. One function words `BulkRunRules.RestoreOutcome`: "Restored all 3 games." only when every game was restored, otherwise "Restored 2 of 3 games." with the skipped games or, when one failed, the failed games (a failure wins over a skip). Every callback of a game carries the id of its operation and is dropped when another operation is current, so a late report of one run cannot change the band, a row or the line of the next.

### BHV-UI-180 — Closing the window asks what the queue's kind and phase call for, and every pair has exactly one answer
- **Test:** `CloseFlowTests.Every_kind_and_phase_has_exactly_one_answer_and_it_is_the_one_of_the_spec` (App tests, one row per kind and phase; `The_question_of_each_kind_has_the_title_and_body_of_the_spec_and_Keep_waiting_as_its_default` and `Keep_waiting_leaves_the_window_open_and_the_work_running_and_the_question_comes_again` sit beside it; `MainWindowCloseTests.With_nothing_running_closing_the_window_closes_it_and_asks_nothing` and `While_a_restore_runs_closing_asks_and_Keep_waiting_leaves_the_window_open_and_the_restore_running` close a real window)
- **Why it matters:** APP-06, UI-SPEC section 9, PA-23. One pure function decides: nothing running, a background check or a scan closes the window at once; work that can be stopped (a backup, a restore before its final step, a run of several games, a copy to a new backup folder) asks "Stop the backup and close?", "Stop the restore and close?" or "Stop copying and close?" with Cancel and close and Keep waiting, and Keep waiting is the default, so Enter and Esc leave the window open. A run of several games counts its place and names how many games are kept. A cancel that was asked for already is waited for without a second question. Asking again after Keep waiting asks again.

### BHV-UI-181 — In the final step of a restore, and while a recovery works, the window cannot be closed
- **Test:** `CloseFlowTests.The_final_step_and_the_recovery_refuse_with_one_button_and_never_offer_a_cancel` (App tests; `In_the_final_step_the_notice_is_shown_and_the_window_stays` sits beside it; `MainWindowCloseTests.In_the_final_step_the_window_cannot_be_closed_and_closes_once_the_step_has_ended` closes a real window)
- **Why it matters:** APP-06, PA-23, RST-13. The notice reads "SavegameBunker can't close yet" and says that the saves are being put in place or that an interrupted restore is being finished; its one button is Keep waiting. Nothing offers a cancel, because a stop there could leave the folder half-written. The window closes by itself only after the step has ended, and the window's own closing event refuses while the queue is in the final step, whatever asked.

### BHV-UI-182 — Cancel and close cancels once, waits for the end, and a second close asks nothing
- **Test:** `CloseFlowTests.Cancel_and_close_cancels_once_waits_for_the_end_and_then_the_window_may_close` (App tests; `While_the_wait_after_Cancel_and_close_goes_on_a_second_close_asks_nothing` sits beside it; `MainWindowCloseTests.Cancel_and_close_stops_the_restore_before_its_final_step_and_closes_the_window_once` closes a real window; `Cancel_and_close_does_not_wait_for_the_background_check_that_starts_again_after_the_work` sits beside it)
- **Why it matters:** APP-06. Cancel and close asks the queue to cancel the running operation once and keeps the window open until the operation has ended; while it waits, another click on the close button changes nothing and shows no second question. If the final step of a restore began while the question was open, the answer still counts: the window waits for the end of that step, without a limit, and then closes (`Cancel_and_close_given_when_the_final_step_has_just_begun_waits_for_its_end_and_then_closes`). A restore cancelled this way keeps the saves as they were and writes no status. A background check that the work interrupted starts again when the work ends; the window does not wait for it.

### BHV-UI-183 — A background check or scan, an open question and a catalog write each close in their own way
- **Test:** `CloseFlowTests.A_background_check_or_a_scan_does_not_hold_the_window_back` (App tests; `A_question_that_is_open_is_cancelled_and_nothing_is_written_and_the_window_closes_without_a_question_of_its_own`, `A_catalog_write_is_waited_for_with_no_question_and_no_cancel`, `While_the_start_up_recovery_works_the_window_cannot_be_closed` and `When_the_work_ends_while_the_question_is_open_either_answer_is_valid` sit beside it)
- **Why it matters:** APP-06, PA-23. A status sweep and a scan only read, so they never hold the window. A restore or recovery question that is open is cancelled, which writes nothing, and the window closes after the operation has ended with no question of its own; for a recovery question that is the same as Not now. A write of the games list is short and atomic, so the window waits for it with no question and no cancel. If the work ends while the question is open, either answer is valid.

### BHV-UI-184 — The wait after Cancel and close ends after ten seconds, and never in the final step
- **Test:** `CloseFlowTests.The_wait_ends_after_ten_seconds_for_work_that_does_not_stop` (App tests, over a fake clock; `The_bound_never_applies_in_the_final_step_and_the_window_stays_until_that_step_has_ended` sits beside it)
- **Why it matters:** APP-06, UI-SPEC section 9. Work that ignores its cancel must not hold the window forever, so the wait is bounded by the injected clock. When the bound has passed the phase is read again: in the final step the wait goes on without limit, because ending the process there could leave the folder half-written. The test advances the clock far past the bound inside the final step and the window still has not closed until the step ends.

### BHV-UI-247 — A backup folder that does not answer does not hold the window when a restore is asked for
- **Test:** `RestoreActionsTests.A_backup_folder_that_does_not_answer_holds_neither_the_window_nor_a_later_start` (App tests)
- **Why it matters:** T-07-19, APP-01. Ctrl+R, the row menu and the restore of several games read the list of backups first, and a dead network share can take many seconds. The read runs on the thread pool; the restore starts after it, and only when the games list is still the same and nothing else runs or asks.

### BHV-UI-248 — A game that cannot be restored now is left out, and the window never claims it has no backup
- **Test:** `BulkRestoreTests.A_game_that_cannot_be_restored_now_is_left_out_and_never_said_to_have_no_backup` (App tests; `RestoreActionsTests.Ctrl_R_on_a_game_with_only_incomplete_backups_or_an_unreadable_folder_says_why_nothing_starts` sits beside it)
- **Why it matters:** APP-12, BHV-BACKUP-033. A blocked game, a disconnected drive and a backup folder that cannot be read are no proof that there is no backup, so the line says "can't be restored right now". A game whose own Restore is off is not restored by a run of several games either, and Ctrl+R says why nothing starts instead of doing nothing.

### BHV-UI-249 — The accent button of a dialog is the one Enter presses
- **Test:** `DialogHostTests.The_button_Enter_presses_is_the_one_accent_button_of_a_dialog` (App tests)
- **Why it matters:** UI-SPEC section 9, T-07-30. In the questions that replace or stop something the default is Cancel or Keep waiting. An accent on "Restore backup" would point at the button that Enter does not press.

### BHV-UI-250 — A long snackbar shows its whole text and keeps its buttons
- **Test:** `RestoreWindowTests.The_longest_snackbar_shows_its_whole_text_and_keeps_both_buttons_inside_the_bar` (App tests)
- **Why it matters:** UI-SPEC sections 9 and 12.6. The sentence after a restore is wider than the bar. The text wraps, so "Show in folder" and the dismiss button stay reachable. The bar has a tint of its own and a border in the accent colour, so it stands out from the detail pane in both themes (owner, acceptance of Phase 7, 2026-12-28).

### BHV-UI-251 — The first-run icon is shown at 256 and shrinks before anything is cut
- **Test:** `MainWindowBindingTests.The_first_run_icon_is_256_wide_and_gives_way_when_the_window_is_at_its_minimum_height` (App tests)
- **Why it matters:** UI-SPEC sections 2 and 11 (owner, 2026-12-17). The icon is drawn 1:1 at 100 % scaling. At the minimum height of the window there is no room for that size, so the icon gives way and the text and buttons stay whole.

### BHV-UI-252 — With no games the status bar still names the backup folder
- **Test:** `BackupFolderChooserTests.With_no_games_the_status_bar_still_names_the_backup_folder_of_the_list`, `BackupFolderChooserTests.With_no_games_a_changed_backup_folder_shows_in_the_status_bar` (App tests)
- **Why it matters:** found by the owner in the real app, 2026-12-18. The check probed the backup folder only before its first game, so an empty list never told the status bar which folder it holds, and a changed folder did not show. The check now probes it once when there is no game.

### BHV-UI-253 — The test host lends the app's resources and never runs its start
- **Test:** `StaHostTests.The_host_has_the_resources_of_the_app_but_never_ran_its_start` (App tests)
- **Why it matters:** found 2026-12-18. WPF raises Startup from the Application constructor once the dispatcher runs, so the test host ran the real start: it wrote the machine's own log, settings file and open-games-list marker, and with the player's copy open the single-instance guard shut the host down, which failed every later window test of the run (37 and 85 failures). `App.ResourcesOnly` skips the start; only the host sets it.

### BHV-UI-185 — The window is shown first, and the start runs its steps in one order
- **Test:** `StartupFlowTests.The_start_runs_load_then_the_list_report_then_the_sweep_and_a_held_step_holds_the_later_ones` (App tests)
- **Why it matters:** APP-11, UI-SPEC section 12.5. The window is up and says "Checking your games…" before the games list is read, and the list is read off the UI thread. The report waits for the list, the check waits for the report to be answered, so nothing runs behind a question. The scan for left-behind folders starts with the check and runs beside it (BHV-UI-230). A step that throws reaches the window as its status text (WR-07) and never stops the steps after it.

### BHV-UI-186 — Damaged entries are listed with their reasons, and the other games carry on
- **Test:** `StartupFlowTests.Two_damaged_entries_of_eight_are_listed_with_their_reasons_and_Continue_with_six_games_is_the_default` (App tests)
- **Why it matters:** APP-11, UI-SPEC section 9. An entry that cannot be used is named with its line and its reason, the file stays as it is, and "Continue with N games" is the default. An unresolvable backup folder is no damaged entry and asks nothing.

### BHV-UI-187 — A games list that cannot be loaded says why, offers Open only for a malformed one, and shows Refresh
- **Test:** `StartupFlowTests.A_games_list_that_cannot_be_loaded_says_why_offers_Open_only_for_a_malformed_one_and_the_window_shows_Refresh` (App tests)
- **Why it matters:** APP-11, UI-SPEC section 9 (G10). The window keeps its centre for the reason and a Refresh button instead of the first-run screen. A malformed file is never overwritten: its bytes are the same after the start, and no copy or temp file appears beside it.

### BHV-UI-188 — Recovery draws exactly the choices of the Phase 5 table, as cards, and the dialog never decides for the player
- **Test:** `RecoveryFlowTests.Each_row_of_the_table_runs_its_silent_action_without_a_dialog_or_draws_exactly_the_choices_of_its_decision` (App tests; `RecoveryEngineTests` run rows R3, R8 and R10 on the real engine; `RecoveryDialogTests` show the dialog in a real window, Tab to every card and Enter gives Not now)
- **Why it matters:** RST-07, RST-08, APP-03, D2. A silent action runs without a dialog; every other state asks, and only the choices the table allows are drawn: Finish restore and Put old saves back as command cards, Keep the folders as a link. No card is the default and none has the focus, Not now is the accent button, so Enter alone changes nothing. Every `RecoveryChoice` has a place in the dialog or its test fails.

### BHV-UI-189 — "Your saves from before the restore are safe" appears only when the safety archive was proven
- **Test:** `RecoveryFlowTests.The_sentence_that_the_old_saves_are_safe_is_shown_only_when_the_decision_says_so_and_nothing_else_differs`
- **Why it matters:** RST-08. The sentence follows `PreviousSavesAreSafe` alone: two assessments that differ only in that value give the sentence and no sentence, and the same cards.

### BHV-UI-190 — Only a pressed choice runs, with the assessment just shown, and a changed folder is read again
- **Test:** `RecoveryFlowTests.Only_the_pressed_choice_runs_and_it_runs_with_the_assessment_that_was_just_shown` (and `RecoveryFlowTests.A_folder_that_changed_while_the_question_was_open_is_read_again_and_asked_again_in_the_same_operation`, `RecoveryFlowTests.After_three_changes_in_a_row_it_stops_asking_leaves_the_entry_and_says_so`, `RecoveryFlowTests.A_failed_action_gets_its_own_dialog_with_the_cause_then_the_next_journal_then_the_start_goes_on`)
- **Why it matters:** RST-08, the riskiest plan for player data. The engine gets the choice the player pressed and the very assessment that was shown, so a disk that moved under the question returns StateChanged with nothing written. It is asked again in the same operation, at most three times in a row, then the entry is left for the next start. A failed action says why in its own dialog and the next journal is still asked.

### BHV-UI-191 — Not now, Cancel and closing the window change nothing, and Keep the folders only removes the journal
- **Test:** `RecoveryFlowTests.Not_now_changes_nothing_and_the_next_journal_is_still_asked` (and `RecoveryFlowTests.Cancel_in_the_band_while_a_question_is_open_is_Not_now_and_nothing_more_is_asked_or_run`, `RecoveryFlowTests.Closing_the_window_while_a_question_is_open_is_Not_now_and_the_window_may_close`, `RecoveryFlowTests.Keep_the_folders_runs_only_that_choice_and_the_game_can_be_restored_again`, `RecoveryEngineTests.Not_now_leaves_the_disk_alone_and_a_backup_of_the_game_still_leaves_its_Restore_off`)
- **Why it matters:** RST-08, PA-23, PA-26. Nothing was decided, so the next start asks again. A cancelled question ends as Not now and nothing more is asked or run; closing the window while a question is open is the same and the window closes.

### BHV-UI-192 — An unreadable journal and a journals folder that cannot be listed are said in plain words and change nothing
- **Test:** `RecoveryFlowTests.An_unreadable_journal_says_so_names_no_game_and_opens_the_journals_folder` (and `RecoveryFlowTests.A_journals_folder_that_cannot_be_listed_gets_one_notice_with_its_path_and_the_start_goes_on`, `RecoveryEngineTests.An_unreadable_journal_is_reported_with_the_draft_text_and_left_untouched_and_Open_folder_opens_the_journals_folder`)
- **Why it matters:** RST-07, D-07. A journal that cannot be read names no game: the queue has no current game while it is asked, Open folder opens the journals folder and no row is disabled. A folder that cannot be listed gets one notice that names it, with no question per entry, and the start goes on.

### BHV-UI-193 — Folders that earlier restores left behind are warnings in the pane of their game, with no dialog
- **Test:** `RecoveryFlowTests.Leftover_folders_of_three_games_show_as_warnings_in_their_panes_with_no_dialog`
- **Why it matters:** RST-10, table F. The scan runs after recovery, so a folder that recovery kept or cleaned is judged by the disk as it is then. It starts together with the check of the games and runs beside it, not before it (BHV-UI-230). A recovery step that throws is reported and the check of the games still runs.

### BHV-UI-196 — All questions of a start are one operation of the queue, and the band says what it waits for
- **Test:** `RecoveryFlowTests.All_questions_of_a_start_are_one_operation_the_older_first_and_every_start_command_is_off_meanwhile` (and `RecoveryFlowTests.While_a_question_is_open_the_window_cannot_start_anything_and_the_band_says_what_it_waits_for`)
- **Why it matters:** R-01, APP-03. One operation of kind Recovery runs from the first journal to the last answer, the older restore first and a journal without a plan last, with no idle state between two questions, so no start command is enabled between them. The band shows "Looking after an interrupted restore" with the bytes read, or "Waiting for your answer".

### BHV-UI-197 — Restore of a game stays disabled while an interrupted restore of it is open, and Back up stays enabled
- **Test:** `RecoveryFlowTests.While_an_interrupted_restore_is_open_Restore_is_off_with_the_reason_and_Back_up_stays_on_and_Finish_restore_lifts_it` (and `RecoveryFlowTests.Two_journals_of_one_game_the_first_left_with_Not_now_and_the_second_completed_keep_Restore_off`, `RecoveryFlowTests.A_game_that_is_not_in_the_list_is_named_changes_no_row_and_is_locked_once_a_later_list_holds_it`, `RecoveryFlowTests.A_journal_that_names_no_game_locks_no_row`)
- **Why it matters:** R-01, RST-08. Not now, a failed action and three changes in a row each leave Restore of that game off, in the row menu, the pane, Ctrl+R and the bulk restore, with the reason as its tooltip. Finish restore, Put old saves back and Keep the folders lift it. A game is locked unless every journal naming it was completed, and a journal that names no game locks no row.

### BHV-UI-194 — The startup reminder asks once, last, and only about games that are still open
- **Test:** `StartupFlowTests.Three_games_that_need_a_backup_get_one_reminder_with_names_sizes_and_free_space_and_Back_up_runs_the_bulk_run` (and `StartupFlowTests.Not_now_backs_nothing_up_and_the_start_ends`, `StartupFlowTests.One_game_that_needs_a_backup_is_named_in_the_singular`, `StartupFlowTests.No_reminder_when_nothing_needs_a_backup_there_are_no_games_or_the_drive_is_offline`, `StartupFlowTests.A_dialog_of_this_start_means_no_reminder`, `StartupFlowTests.A_backup_the_player_started_before_the_check_settled_comes_first_and_the_reminder_names_only_the_games_still_open`, `StartupFlowTests.A_refresh_after_the_reminder_does_not_ask_again_in_this_launch`, `StartupFlowTests.The_whole_start_runs_load_then_recovery_then_the_check_with_the_leftover_scan_beside_it_then_the_reminder`, `StartupFlowTests.Forty_games_that_need_a_backup_are_all_in_the_reminder_which_shows_about_six_rows_and_scrolls`)
- **Why it matters:** APP-11, UI-SPEC 12.5. The reminder is the last step of the start: it waits until every game has a result, is skipped when a recovery question or the games-list report was shown, when the backup folder cannot be reached, when no game needs a backup and when there are no games. Back up runs what the band's button runs, after the dialog is closed, so the gate and the first-backup folder question apply; Not now does nothing. Nothing is stored, so the next launch asks again, and a Refresh does not. The band and the reminder share the title "{n} games need a backup" (owner, 2026-12-28).

### BHV-UI-195 — When the backup folder cannot be reached the band offers Check again and Choose backup folder
- **Test:** `StartupFlowTests.While_the_drive_is_offline_the_band_and_the_status_bar_say_so_and_Check_again_probes_and_checks_again_and_clears_it` (and `StartupFlowTests.Choose_backup_folder_in_the_band_opens_the_folder_dialog_of_the_first_backup`, `StartupFlowTests.The_band_buttons_of_a_missing_drive_are_enabled_and_run_the_commands_of_the_shell`)
- **Why it matters:** APP-11, UI-SPEC 4. An offline drive is said in the band and the status bar. Check again reads the list, probes the folder again and checks every game again, and the message goes when the drive is back. Choose backup folder opens the folder dialog of the first backup (07-11 adds the copy offer to the same command). Both buttons are enabled in the real window.

### BHV-UI-200 — A game whose save folder and backup folder overlap shows one notice with the fix beside it
- **Test:** `OverlapNoticeTests.A_save_folder_that_holds_the_backup_folder_says_so_names_both_paths_and_offers_Change_save_folder_with_a_link` (and `OverlapNoticeTests.A_save_folder_inside_the_backup_folder_says_it_is_inside`, `OverlapNoticeTests.A_game_that_is_not_blocked_has_no_notice_whatever_its_verdict`, `OverlapNoticeTests.A_save_folder_that_only_shares_a_name_prefix_with_the_backup_folder_is_not_an_overlap_but_equal_inside_and_containing_are`, `OverlapNoticeTests.Without_a_backup_folder_no_game_is_called_overlapping`, `BlockedNoticeWindowTests.The_notice_of_a_blocked_game_shows_its_sentence_the_button_and_the_link_and_the_button_opens_the_dialog_inside_the_smallest_window`, `BlockedNoticeWindowTests.The_game_menu_and_the_pane_menu_offer_Change_save_folder_for_every_game`)
- **Why it matters:** APP-07, UI-SPEC 6 (G2). The pane says which folder contains which, names both paths, and offers Change save folder and the link Choose another backup folder. The comparison is on resolved paths, so a folder that only shares a name prefix is not an overlap and an equal one is. Change save folder is also in the row menu and the pane menu of every game.

### BHV-UI-201 — A save folder path that does not work, or an overlap check that could not finish, says so with its own button
- **Test:** `OverlapNoticeTests.A_save_folder_path_that_does_not_work_offers_the_same_fix_without_the_link` (and `OverlapNoticeTests.A_folder_that_could_not_be_checked_offers_Check_again`)
- **Why it matters:** APP-07, UI-SPEC 6 (G7, G8). A path that does not expand on this PC reads "Can't find this game's save folder" with Change save folder, and a check that could not finish is worded by its error with Check again, which reads the list and checks the games again. Neither is ever shown as a game with nothing to back up.

### BHV-UI-202 — One game shows one blocked notice, whatever order the results arrived in
- **Test:** `OverlapNoticeTests.One_game_shows_one_notice_path_error_before_overlap_before_cant_check` (and `OverlapNoticeTests.In_the_pane_the_blocked_notice_comes_first_and_a_leftover_warning_stands_beside_it`)
- **Why it matters:** APP-07, T-07-15. The notice comes from the one state of the game, which decides the path error first, the overlap second and the check that could not finish third, so the layout result and the status result cannot tell two stories. In the pane the blocked notice is first and a leftover warning may stand beside it.

### BHV-UI-203 — Change save folder shows what a folder holds and refuses one that cannot be used
- **Test:** `ChangeSaveFolderFlowTests.A_folder_with_files_says_how_many_and_how_big_and_one_file_is_said_in_the_singular` (and `ChangeSaveFolderFlowTests.A_folder_that_is_not_there_cannot_be_read_or_is_no_path_is_refused_with_its_own_line_and_the_check_asks_for_the_typed_game`, `ChangeSaveFolderFlowTests.A_folder_that_overlaps_the_backup_folder_is_refused_with_the_words_of_the_error_and_the_backup_folder_it_names`, `ChangeSaveFolderFlowTests.A_check_that_could_not_finish_never_offers_the_folder`, `ChangeSaveFolderFlowTests.The_dialog_names_the_game_shows_the_current_folder_and_its_problem_and_has_Use_this_folder_and_Cancel`, `ChangeSaveFolderFlowTests.Use_this_folder_with_a_folder_that_is_not_checked_yet_or_refused_stores_nothing`, `ChangeSaveFolderFlowTests.The_real_engine_counts_the_files_of_a_folder_and_tells_missing_from_found_and_overlap_from_neither`)
- **Why it matters:** APP-07, UI-SPEC 9, T-07-39. The dialog shows the present folder and its problem, and the live line of the new folder reads "Folder found" with the file count and size, or the reason it cannot be used. A folder that is not there, cannot be read, overlaps the backup folder or could not be checked leaves Use this folder off, and the check runs on resolved paths off the UI thread. A folder that does not exist yet is refused here (a decision of this plan, listed for the owner).

### BHV-UI-204 — Use this folder changes only that game's save folder and the game is backed up again
- **Test:** `ChangeSaveFolderFlowTests.A_game_blocked_by_an_overlap_is_fixed_by_a_new_save_folder_and_then_backs_up_with_the_other_games_untouched` (and `ChangeSaveFolderFlowTests.Cancel_writes_nothing_and_a_folder_that_overlaps_the_backup_folder_cannot_be_used`, `ChangeSaveFolderFlowTests.Change_save_folder_is_off_while_an_operation_runs_and_on_when_the_queue_is_idle`)
- **Why it matters:** APP-07, APP-05, T-07-39. The one writer stores the new folder in portable form and nothing else of the games list changes: the game keeps its id and name, so its archives stay with it. Cancel writes nothing, the byte content of the games list is unchanged, and the command is off while an operation runs.

### BHV-UI-205 — Change backup folder is one command from the Settings menu, the band, the overlap notice and the fix of a failed backup
- **Test:** `RootChangeFlowTests.With_no_folder_chosen_yet_the_new_folder_is_stored_without_a_comparison_or_an_offer` (and `RootChangeFlowTests.Cancelling_the_folder_dialog_changes_nothing_and_says_nothing`, `RootChangeFlowTests.The_folder_that_is_already_in_use_is_said_and_nothing_is_compared_or_written`, `RootChangeFlowTests.A_new_folder_that_overlaps_the_old_one_is_refused_with_the_reason_and_nothing_is_written`, `RootChangeFlowTests.A_damaged_games_list_is_refused_by_the_writer_before_anything_is_compared_or_copied`, `RootChangeFlowTests.The_Settings_menu_the_band_and_the_failure_fix_all_run_the_one_command_of_the_shell`, `BlockedNoticeWindowTests.The_Settings_menu_offers_Change_backup_folder_and_the_link_of_the_overlap_notice_opens_the_folder_dialog`)
- **Why it matters:** APP-08, UI-SPEC 8. The Settings menu item, the band button, the link of the overlap notice and the fix of a failed backup are one command. A list with no folder stores the first one as before; a list that has one gets the full change. Cancel writes nothing and says nothing, the folder that is already in use is said and never compared, and a damaged list is refused by the one writer before any comparison or copy.

### BHV-UI-206 — A new backup folder that lacks backups is offered a copy, and Cancel changes nothing
- **Test:** `RootChangeFlowTests.A_new_folder_that_lacks_backups_is_offered_a_copy_with_both_folders_and_the_counts_and_Cancel_changes_nothing` (and `RootChangeFlowTests.One_backup_of_one_game_is_said_in_the_singular_and_a_game_that_cannot_be_read_is_named`, `RootChangeFlowTests.A_game_whose_old_folder_cannot_be_read_is_named_before_the_switch_also_when_nothing_else_is_missing`, `RootChangeFlowTests.Start_empty_switches_to_the_new_folder_without_a_copy_and_says_where_the_earlier_backups_are`, `BlockedNoticeWindowTests.The_copy_offer_with_a_long_path_fits_the_smallest_window_in_both_themes_and_binds_without_an_error`)
- **Why it matters:** APP-08, UI-SPEC 9 (G11, G17). The offer shows the new folder with its free space and the current folder with its backups, games and size, with Copy backups as the default, Start empty and Cancel. A game whose old folder could not be listed is named and not counted as empty; the offer comes for it alone too, when the new folder lacks nothing else. Start empty switches and says where the earlier backups stay. The offer fits the window at its smallest size in both themes with a long path.

### BHV-UI-207 — The comparison is one queued operation, and an old folder that is offline, gone or already covered switches with no offer
- **Test:** `RootChangeFlowTests.The_comparison_is_one_queued_Relocation_operation_that_switches_every_other_command_off` (and `RootChangeFlowTests.An_old_folder_that_is_offline_or_gone_switches_at_once_with_no_offer_and_the_words_for_it`, `RootChangeFlowTests.A_new_folder_that_holds_everything_already_switches_with_no_offer`, `RootChangeFlowTests.A_switch_that_finds_the_queue_busy_is_said_and_writes_nothing`)
- **Why it matters:** APP-08, UI-SPEC 16. Reading two folders is a Relocation operation of the queue, so every other command is off meanwhile and a busy queue refuses the change with a line. An old folder that is not connected switches with the words that say so, one that is gone or already held by the new folder switches with the short line, and no offer is shown. The switch waits until the comparison has left the queue, and a switch that finds another operation running writes nothing and says so.

### BHV-UI-208 — Start empty never touches the old folder, and switching back finds the old backups
- **Test:** `RootChangeFlowTests.On_the_real_engine_Start_empty_leaves_every_byte_of_the_old_folder_and_switching_back_finds_the_old_backups`
- **Why it matters:** APP-08, T-07-40, T-07-41. On the real engine and real folders, every file of the old folder has the same bytes before and after the change, the games list names the new folder, and choosing the old folder again lists the earlier backups of each game and checks the games as current. The relative path of a backup folder is resolved the way the games list resolves it before it is probed.

### BHV-UI-209 — The copy is one queued operation with a dialog that shows the progress and cancels, and the list switches only after the dialog is gone
- **Test:** `CopyBackupsTests.The_copy_is_one_Relocation_operation_over_every_game_shows_its_progress_and_switches_after_its_dialog_is_gone` (and `CopyBackupsTests.The_switch_after_a_copy_does_not_wait_for_the_check_of_the_games_that_the_copy_interrupted`, `CopyBackupsTests.Cancel_in_the_copy_dialog_cancels_the_operation_changes_no_list_and_says_what_stays`, `OperationQueueTests.A_cancel_while_the_sweep_still_stops_reaches_the_operation_that_waits_for_it`, `CopyBackupsTests.A_copy_that_cannot_start_names_the_reason_and_changes_nothing`, `CopyDialogWindowTests.The_copy_dialog_shows_the_line_and_a_determinate_bar_and_fits_the_smallest_window_in_both_themes`)
- **Why it matters:** APP-08, T-07-42, UI-SPEC 9 (G12). Copy backups starts one Relocation operation over every game of the list, so every other command is off meanwhile and only Cancel is on. The dialog says "Copying backups to the new folder", shows the backups and bytes done, the rate and the time left with a determinate bar, and says that nothing is removed from the old folder. Cancel stops the operation, closes the dialog, changes nothing in the list and says so in the snackbar, also when the copy still waits for a background check to stop. A clean report switches the list after the dialog is gone, without waiting for the check of the games that the copy interrupted, and says how many backups were copied and that the originals are still in the old folder. The dialog fits the smallest window in both themes.

### BHV-UI-210 — A copy that left backups behind lists each with its reason, and Keep current folder is the default
- **Test:** `CopyBackupsTests.A_copy_that_left_backups_behind_lists_each_with_its_reason_and_Keep_current_folder_is_the_default` (and `CopyBackupsTests.A_switch_the_writer_refuses_after_a_clean_copy_is_explained_and_says_nothing_of_a_success`, `CopyDialogWindowTests.The_problems_dialog_scrolls_a_long_list_and_fits_the_smallest_window_in_both_themes`)
- **Why it matters:** APP-08, UI-SPEC 9 (G12). "Some backups weren't copied" gives the counts, one line per backup with the reason the engine named, and says the originals are still in the old folder. Keep current folder is the default and the way out; Use new folder switches the list on purpose. A switch the one writer refuses (the list changed outside) is explained by the writer and says nothing of a success. The long list scrolls and the dialog fits the smallest window in both themes.

### BHV-UI-211 — Closing the window during the copy names both folders, and the copy dialog steps aside for the question
- **Test:** `CopyBackupsTests.Closing_during_the_copy_asks_with_both_folders_the_copy_dialog_steps_aside_and_comes_back_and_Cancel_and_close_ends_the_copy`
- **Why it matters:** APP-07, T-07-43. The close question of a running copy says that the backups are being copied to the new folder and that nothing is removed from the old one. The dialog host shows one dialog at a time, so the copy dialog steps aside while the question is open, and comes back when the player keeps waiting; otherwise the question would wait behind a dialog that waits for the copy and the window could not be closed. Cancel and close ends the copy and leaves the list as it was.

### BHV-UI-212 — On real folders the copy never deletes or rewrites an archive, leaves a same-named archive alone, and a cancelled copy can be run again
- **Test:** `CopyBackupsTests.On_the_real_engine_the_copy_publishes_every_archive_byte_for_byte_leaves_the_old_folder_as_it_was_and_then_switches` (and `CopyBackupsTests.On_the_real_engine_a_same_named_archive_with_other_bytes_is_reported_and_left_alone_and_the_folder_is_kept`, `CopyBackupsTests.On_the_real_engine_a_copy_cancelled_between_two_archives_keeps_what_it_copied_and_a_second_copy_finishes_without_losing_or_rewriting_one`)
- **Why it matters:** APP-08, T-07-42, T-07-44. Every file of the old folder has the same bytes before and after, every copied archive has the same bytes as its original and no temporary file is left behind. A same-named archive with other bytes in the new folder is reported with its reason and not touched, and the list keeps the old folder. A copy cancelled between two archives keeps what it copied; running the same copy again finishes it without rewriting an archive that is already there, and then switches.

### BHV-UI-220 — The window opens where and as large as it was closed, and a place that is gone gives the default
- **Test:** `WindowPlacerTests.A_place_on_the_screen_is_kept_as_it_is` (and `WindowPlacerTests.A_maximized_window_keeps_its_normal_bounds_and_its_state`, `WindowPlacerTests.No_saved_place_gives_the_default_size_centred`, `WindowPlacerTests.A_place_that_is_on_no_screen_gives_the_default_size_centred`, `WindowPlacerTests.A_place_on_a_second_screen_left_of_the_first_is_kept_while_that_screen_is_there_and_dropped_when_it_is_gone`, `WindowPlacerTests.A_place_whose_title_bar_is_above_the_screen_gives_the_default_although_its_lower_part_shows`, `WindowPlacerTests.A_place_in_a_corner_that_no_screen_shows_gives_the_default`, `WindowPlacerTests.The_screens_are_scaled_from_pixels_to_the_units_of_the_window`, `WindowPlacerTests.A_window_larger_than_the_screen_gives_the_default_size_centred`, `WindowPlacerTests.A_size_below_the_minimum_becomes_the_minimum_at_the_same_corner`, `WindowPlacerTests.A_maximized_window_whose_normal_place_is_gone_still_opens_maximized_at_the_default_size`, `WindowPlacerTests.The_default_size_never_exceeds_a_small_screen_and_is_never_below_the_minimum`, `WindowPlacerTests.The_window_is_created_at_the_saved_place_before_it_is_shown`, `WindowPlacerTests.A_saved_maximized_state_is_applied_before_the_window_is_shown`, `WindowPlacerTests.A_window_without_settings_keeps_its_own_size_and_place`, `WindowPlacerTests.Closing_the_window_hands_its_restored_place_and_the_selected_game_to_the_settings`, `SettingsKeeperTests.A_window_closed_at_a_place_comes_back_at_that_place_in_that_size_and_state`)
- **Why it matters:** APP-09, T-07-46. The place is decided before the window is shown, by one pure function of the saved place and the screens (`WindowPlacer`, `MainWindow` its only caller). A place whose title bar, the top 40 units, shows less than 100 by 20 units on every single screen, or a size larger than the screens, gives the default size centred on the primary screen; a size below the minimum becomes the minimum. A maximized window keeps its normal bounds for later and stays maximized. The bounds written at close are the restored bounds, so a maximized window comes back to the size it had. The window is placed from the file read at the start (500 ms bound) and the file is written at exit within the one 2 second bound, so a slow disk holds nothing open.

### BHV-UI-221 — The game selected at close is selected again, and a game that is gone gives the first game of the list
- **Test:** `SettingsKeeperTests.The_game_selected_at_close_is_selected_again_at_the_next_start` (and `SettingsKeeperTests.A_last_game_that_is_gone_gives_the_rule_of_the_start_selection_the_first_game_of_the_list`, `SettingsKeeperTests.Closing_records_the_selected_game_and_the_window_and_a_save_writes_them`)
- **Why it matters:** APP-09, UI-SPEC 12.1. The last selected game is window state: it is part of `windowState` in the file, read at the start, applied to the list the moment the games are shown, and written at close only when a list was shown, so a close during the start does not forget it. When it is no longer listed, the first game of the list is selected, which at that moment is the first game of "Needs you" because every game is still being checked. The selection stays through a Refresh; only the start applies the rule.

### BHV-UI-222 — A settings file that does not parse is reported once and left as it is, and a damaged entry never stops the start
- **Test:** `SettingsKeeperTests.A_file_that_does_not_parse_is_reported_once_with_Open_folder_and_a_close_leaves_its_bytes_alone` (and `SettingsKeeperTests.A_readable_file_shows_no_snackbar_at_the_start`, `SettingsKeeperTests.Two_invalid_entries_are_named_once_each_in_the_log_and_the_other_entries_are_used`, `SettingsKeeperTests.The_log_level_of_the_file_is_the_level_of_the_log`, `SettingsKeeperTests.An_unknown_entry_is_still_in_the_file_after_a_start_and_a_close`, `SettingsKeeperTests.Nothing_is_written_when_nothing_the_keeper_owns_changed`, `SettingsKeeperTests.The_file_holds_only_the_window_with_the_last_game_the_last_list_and_the_log_level`)
- **Why it matters:** APP-09, G11, T-07-45. An entry that is invalid is used at its default and named in the log, one line each; its value is never written to the log. A file that does not parse shows one snackbar after the startup dialogs, with Open folder, and nothing is written at close, so a file the player is editing is never replaced. Nothing is written when nothing the app owns changed, an unknown entry keeps its place, and the splitter width, the search text, the theme and the collapsed groups are never in the file.

### BHV-UI-223 — A settings file or a log that cannot be written never keeps the window open
- **Test:** `SettingsKeeperTests.A_settings_file_that_is_locked_at_close_gives_false_and_the_save_ends` (and `SettingsKeeperTests.A_load_that_runs_out_of_time_gives_the_defaults_and_the_start_goes_on`, `SettingsKeeperTests.A_load_that_ran_out_of_time_does_not_write_its_defaults_over_the_file_at_close`, `SettingsKeeperTests.What_a_run_noted_after_a_load_that_ran_out_of_time_is_still_saved`)
- **Why it matters:** APP-09, APP-10, T-07-49. A save that the disk refuses is a log line and a `false`, never an exception and never a dialog. A read that takes longer than 500 ms at the start gives the defaults, and the read goes on in the background without holding the window. The save at close then reads the file again and changes only what the run noted, so those defaults never replace the player's entries. At exit the marker, the settings and the log flush share one 2 second bound.

### BHV-UI-224 — Reopen last games list is an entry of the Settings menu, never a load by itself
- **Test:** `ReopenTests.A_recorded_list_is_never_read_at_the_start` (the fake engine records every path it was asked to open)
- **Test:** `ReopenTests.The_menu_offers_the_last_list_by_name_and_choosing_it_loads_it_checks_its_games_and_updates_the_marker`
- **Test:** `ReopenTests.After_Reopen_the_list_the_player_came_from_becomes_the_offer`
- **Test:** `ReopenTests.With_no_recorded_list_the_entry_is_disabled_and_says_why`
- **Test:** `ReopenTests.Reopen_is_disabled_while_a_Refresh_still_reads_the_open_list` (a late read would put the list before into the session, under the name of the new one)
- **Test:** `ReopenTests.The_result_of_a_bulk_backup_ends_with_the_list_it_belongs_to`
- **Test:** `ReopenTests.A_game_with_the_same_id_in_the_reopened_list_starts_without_the_facts_of_the_list_before`
- **Test:** `ReopenTests.A_reopened_list_whose_read_throws_shows_that_it_was_not_loaded_and_Refresh_reads_it_again`
- **Test:** `ReopenTests.When_the_recorded_list_is_the_open_one_the_entry_is_disabled_and_says_so`
- **Test:** `ReopenTests.When_the_file_of_the_recorded_list_is_gone_the_entry_is_disabled_and_names_the_file`
- **Test:** `ReopenTests.Reopen_is_disabled_while_something_runs`
- **Test:** `ReopenTests.Reopen_runs_neither_the_recovery_nor_the_reminder`
- **Test:** `ReopenTests.Reopen_of_a_malformed_list_shows_the_report_of_the_start_and_Refresh_works_on_that_file`
- **Why it matters:** APP-09, OD2, T-07-45. The list the last run had open is offered by its file name and its path as a tooltip; the start never reads it, so a settings file cannot choose which list loads. The entry is off, with the reason as its tooltip, when there is no offer, when the offer is the list that is open, when its file is gone (checked off the UI thread) and while an operation or a load runs. Choosing it goes through the steps of the start without recovery, the settings snackbar and the reminder, shows the report of damaged entries, updates the marker a second copy reads and the status bar, selects the first game rather than the last game of the other list, and turns the list that was open into the offer.

### BHV-UI-225 — Open log folder opens the folder even before the first entry, and the Settings menu holds every entry of the spec
- **Test:** `AboutTests.Open_log_folder_creates_the_folder_before_the_first_entry_and_opens_it`
- **Test:** `AboutTests.A_log_folder_that_cannot_be_opened_is_said_in_the_status_text`
- **Test:** `AboutTests.The_Settings_menu_holds_every_entry_of_the_spec_and_every_entry_is_on`
- **Why it matters:** APP-10, UI-SPEC section 7. The log creates its folder only with its first entry, and at the Error level that may be never, so the folder is made before Explorer is asked to open it ([BHV-LOG-010](settings-and-log.md#bhv-log-010--the-log-folder-can-be-created-before-the-first-entry)). A folder that cannot be opened is said in the red status text. The menu lists the caption "Backups go to {folder}", Change backup folder, Refresh, Open games list in editor, Reopen last games list, Open log folder, the theme entries and About. Every entry is a real one; the line "Theme" above the three theme entries is a caption and no entry ([BHV-UI-294](#bhv-ui-294--the-settings-menu-offers-follow-windows-light-and-dark-and-checks-the-one-in-place)).

### BHV-UI-226 — About shows the product, the version the title bar shows, the build date and the log folder link
- **Test:** `AboutTests.The_line_under_the_name_holds_the_version_the_build_date_and_the_copyright`
- **Test:** `AboutTests.A_part_that_is_unknown_is_left_out_with_its_separator`
- **Test:** `AboutTests.The_version_is_the_assembly_version_that_the_title_bar_shows`
- **Test:** `AboutTests.About_is_a_dialog_with_one_default_Close_button_and_its_log_link_opens_the_log_folder`
- **Test:** `AboutTests.About_shows_the_icon_at_88_the_texts_and_the_link_and_fits_the_smallest_window_in_both_themes`
- **Why it matters:** UI-SPEC section 9, APP-10. One dialog with the app icon at 88 DIP (drawn with high quality scaling) and the name "SavegameBunker" as its title, in place of the title row of the other dialogs, the line "Version {version} · Built {date} · © 2026 ArgusLoom", one sentence, a thin line, the links "User guide" (accent), "Open log folder" and "Copy version" (both quieter, [BHV-UI-320](#bhv-ui-320--copy-version-copies-what-a-problem-report-needs)), which leave the dialog open, and one default Close button. The version is spelled by the helper the title bar uses, and a build date is shown only when the release build stamped one; a part that is unknown is left out with its separator. The link to the user guide stands left of the log folder link ([BHV-UI-297](#bhv-ui-297--the-user-guide-link-in-about-says-inside-about-what-it-opened)). The shield, the sentence and the first link start on one left edge (owner, 2026-12-28). The dialog fits the smallest window in both themes.

### BHV-UI-227 — The unexpected-error dialog is worded for the player and its details are in the log
- **Test:** `CrashReportTests.The_report_holds_the_activity_the_innermost_message_and_the_reassurance_and_nothing_a_developer_wrote`
- **Test:** `CrashReportTests.A_failure_without_a_message_says_so_and_a_missing_failure_is_refused`
- **Test:** `CrashReportTests.The_dialog_offers_Open_log_folder_that_leaves_it_open_and_a_default_Close`
- **Test:** `AboutTests.The_unexpected_error_dialog_fits_the_smallest_window_in_both_themes_with_its_buttons_in_view`
- **Why it matters:** APP-10, UI-SPEC section 9. The dialog "Something went wrong" says what was going on ("carrying out that action" or "finishing something in the background"), the innermost message of the failure (or that there is none), and that SavegameBunker is still running; a muted sentence points at the log. No stack frame, no type name and no outer message reach it. Open log folder opens the log folder and leaves the dialog open; Close is the default and dismisses.

### BHV-UI-228 — Every unexpected failure becomes this dialog, in the order it came, once while the same report is open, and never closes the app
- **Test:** `CrashReportTests.A_fault_of_an_operation_shows_the_dialog_keeps_the_status_text_and_writes_the_exception_to_the_log`
- **Test:** `CrashReportTests.Two_faults_show_two_dialogs_in_the_order_they_came_and_Open_log_folder_opens_the_log_folder_without_closing_the_dialog`
- **Test:** `CrashReportTests.The_same_fault_again_while_its_report_is_open_shows_no_second_dialog_and_after_it_was_closed_a_new_one`
- **Test:** `CrashReportTests.A_step_of_the_start_that_throws_ends_the_checking_state_and_shows_the_dialog`
- **Test:** `CrashReportTests.A_failure_while_the_dialog_is_shown_is_swallowed_after_it_was_logged`
- **Why it matters:** APP-10, BHV-UI-057. A faulted operation of the queue, a step of the start that threw and an action of the window all go through one report: the whole exception to the log at the Error level first, then the dialog, and the red status text stays as before. A failure while the dialog is shown is swallowed, since it was logged already. The message loop and an unobserved faulted task reach the same report through two hooks that exist once the window does; before that the start has its own error box.

### BHV-UI-230 — With 100 games the window is usable while the check runs and while the scan for left-behind folders waits
- **Test:** `StartupTimeTests.With_100_games_and_a_check_that_is_held_open_the_window_is_shown_filled_and_usable`
- **Test:** `StartupTimeTests.With_100_games_and_save_folders_that_do_not_answer_the_check_runs_beside_the_scan_for_left_behind_folders`
- **Test:** `StartupTimeTests.The_report_dialog_still_comes_before_the_check_and_the_scan_and_no_reminder_asks_behind_it`
- **Why it matters:** APP-11, 07-13 (decided with the owner 2026-12-18). The scan resolves every save folder, and a save folder that does not answer waits out the 3 second path limit, once per volume; a scan that ran before the check held the first result back by that much for every such volume. The scan now starts with the check and runs beside it, and the reminder, which comes last, waits for it. With 100 games, a check held at the second game and a scan held open, the list shows 100 games, the first game has its result, a search filters, a game can be selected and a checked game can be backed up. The order of the dialogs is unchanged: recovery, report, reminder, and a start that showed a dialog asks no reminder. The tests wait on states and write the measured times to the output only: the 1-second target is read on the reference machine at acceptance (07-14).

### BHV-UI-231 — The log has one line per start with the time from the first line of the start to the first rendered frame
- **Test:** `StartupTimeTests.The_window_logs_one_usable_line_per_start_with_the_time_from_a_clock_timestamp`
- **Why it matters:** APP-11. `window usable after N ms` at Info, written once, when the window's first frame is rendered; the figure is taken with `TimeProvider.GetTimestamp` at the first line of `OnStartup`, so the owner can read the 1-second figure on the reference machine from the log of a start. A second call for the same start writes nothing.

### BHV-UI-232 — The ticks of a multi-selection live in the view model by game id and survive search, clear, check results and reload
- **Test:** `MultiSelectStateTests.Ticks_survive_a_search_a_clear_the_results_of_a_check_and_a_reload`
- **Test:** `MultiSelectStateTests.The_ticks_the_window_shows_are_the_ticks_of_the_view_model_after_a_search_and_a_clear`
- **Why it matters:** APP-12, the UI pitfall "read-only grid bindings". A tick is a property of the row that only the view model writes, so a container the list recycles or drops cannot lose it. A search that hides ticked games, the clear, the results of a check that regroup the rows and a reload of the games list leave the ticks of the games that stay; a game that left the list takes its tick with it and a new one has none. The window shows exactly the ticks the view model holds.

### BHV-UI-233 — An exception in any flow leaves no command disabled afterwards
- **Test:** `UiPitfallTests.An_exception_in_any_flow_leaves_no_command_disabled_afterwards`
- **Why it matters:** APP-12, the UI pitfall "busy gating". A backup, a bulk backup, a restore and a refresh each throw inside the engine: the failure is reported in the one dialog, the queue is idle, no row is busy, no dialog stays open and every command answers as it did before the flow.

### BHV-UI-234 — Strings read from several threads give one text, and every counted sentence has a singular and a plural
- **Test:** `UiPitfallTests.Every_string_read_from_eight_threads_at_once_gives_the_text_one_read_gives`
- **Test:** `UiPitfallTests.Every_counted_sentence_has_a_singular_and_a_plural_that_differ`
- **Why it matters:** APP-12, the UI pitfall "silent resource failures". Every string of the app read from eight threads at once is the text a single read gives. Each `_One` sentence has a plural (`_Many`, or the unmarked key for `Band_Cap_Counts`) that differs from it, and each `_Many` has a singular, so "1 games" and "1 minutes ago" cannot ship.

### BHV-UI-254 — A game added in the dialog is in the games list, in the window and selected, and its folder is checked as the writer checks it
- **Test:** `ShellTracerTests.A_game_added_in_the_dialog_is_written_to_the_games_list_and_selected_in_the_list`
- **Test:** `ShellTracerTests.A_folder_inside_the_backup_folder_is_refused_for_a_new_game_by_the_real_engine`
- **Test:** `AddGameFlowTests.Cancel_and_an_Add_game_that_is_off_leave_the_bytes_of_the_games_list_as_they_were` (and `AddGameFlowTests.A_games_list_changed_outside_while_the_dialog_is_open_is_not_overwritten_and_asks_to_add_the_game_again`, `AddGameFlowTests.A_name_the_list_gained_while_the_dialog_was_open_is_not_added_and_says_so`)
- **Why it matters:** APP-13, the tracer of Phase 8. Add game in the list footer opens the dialog "Add a game": a name and a save folder with the live check of Change save folder. The check asks the engine with the new game as one more game beside the list, so a folder inside or around the backup folder is refused before the player can press Add game (CAT-03), and the writer checks it again. The game is written through the one writer path with the id derived from its name and the folder's portable form, the list shows and selects it, a search that would hide it is cleared, and the snackbar says "Added {name}.". Cancel, and an Add game that is off, leave the bytes of the games list unchanged. A list changed outside while the dialog was open is not overwritten: the refusal ends with "Please add {name} again." and no row is added.

### BHV-UI-255 — A name that gives no free id is refused in words before Add game can be pressed
- **Test:** `AddGameFlowTests.A_name_says_why_it_cannot_be_used_and_only_a_name_with_a_free_id_turns_Add_game_on` (and `AddGameFlowTests.The_message_goes_as_soon_as_the_name_gives_a_free_id`, `AddGameFlowTests.The_same_game_added_a_second_time_is_refused_and_no_second_entry_is_written`, `AddGameFlowTests.The_dialog_shows_why_a_name_is_taken_and_Enter_and_Esc_then_write_nothing`)
- **Why it matters:** APP-13, CONT-01, T-08-02. The id names the game's folder under the backup folder, so two games must never share one. A blank name says nothing. A name that gives no usable id (no letter or digit a-z, 0-9, or a reserved device name such as CON) reads "SavegameBunker couldn't turn that name into a save-folder name — add a letter or number to it.". A name whose id is in the list, ignoring case, reads "A game with a very similar name is already in your list. Try a slightly different name.". Both show in the error colour under the name and keep Add game off, so the same game cannot be added twice; Enter does not press an Add game that is off and Esc closes without a write.

### BHV-UI-256 — The save folder of a new game is checked live, and only a usable folder turns Add game on
- **Test:** `AddGameFlowTests.A_folder_with_files_says_how_many_and_how_big_and_Add_game_stores_it` (and `AddGameFlowTests.A_folder_that_overlaps_the_backup_folder_names_it_and_keeps_Add_game_off`, `AddGameFlowTests.A_folder_that_is_not_there_or_could_not_be_checked_keeps_Add_game_off`, `AddGameFlowTests.The_answer_for_an_earlier_folder_never_shows_for_a_later_one`, `AddGameFlowTests.A_folder_on_the_backup_volume_a_removable_drive_or_a_share_gets_no_remark`, `AddGameFlowTests.Browse_puts_the_picked_folder_into_the_field_where_it_is_checked`, `AddGameFlowTests.Closing_the_dialog_stops_the_check_that_still_walks_the_folder`)
- **Why it matters:** APP-13, CAT-03, D-03. The line under the field reads "Folder found" with the file count and size, or why the folder cannot be used: it contains the backup folder or lies inside it (the sentence names the backup folder), it is not there, or it could not be checked. A missing folder is refused as in Change save folder, except the folder of a suggestion (BHV-UI-261). Only the newest edit's answer shows. Where the folder is, on the volume of the backup folder, a removable drive or a share, is the player's choice and gets no remark. The line reads "Checking…" until the answer is there. The check walks the whole folder, so closing the dialog stops it. Browse… writes the picked folder into the field.

### BHV-UI-257 — Add a game opens from the footer, the first run and a search with no match, and each is off when it cannot be used
- **Test:** `MainWindowBindingTests.Each_Add_a_game_entry_point_opens_the_dialog_and_the_others_are_off_while_it_is_open` (and `MainWindowBindingTests.The_Add_a_game_entry_points_are_off_while_a_backup_runs_and_when_the_games_list_could_not_be_loaded`)
- **Why it matters:** APP-13, UI-SPEC sections 11 and 12.2. "Add game" under the list, "Add a game manually…" on the first run and "Add game…" under a search with no match are one command: the dialog opens without a tooltip in the way, and the added game is listed and selected, also from an empty list and from a search that would hide it. All three are off while something runs, while a dialog is open and while the games list is not loaded.

### BHV-UI-258 — At 125 and 150 percent a dialog keeps its title and its buttons in view and its middle scrolls
- **Test:** `ScalingTests.About_keeps_its_box_and_buttons_inside_the_window` (and `ScalingTests.The_unexpected_error_dialog_keeps_its_box_and_buttons_inside_the_window`, `ScalingTests.Add_a_game_with_a_long_name_keeps_its_box_and_buttons_inside_the_window`, `ScalingTests.Remove_from_list_with_a_long_name_and_long_paths_wraps_them_and_stays_inside_the_window`, `ScalingTests.A_probe_of_900_units_beside_the_About_dialog_fits_at_100_percent_and_not_at_150`, `ScalingTests.An_edge_on_the_window_edge_is_inside_and_half_a_unit_past_it_is_cut_off`, `ScalingTests.A_menu_takes_the_scale_although_it_is_a_popup_of_its_own`, `ScalingTests.The_scanning_dialog_of_Find_games_stays_inside_the_window`, `ScalingTests.Nothing_found_by_Find_games_stays_inside_the_window`, `ScalingTests.About_with_the_line_of_the_guide_link_keeps_its_box_and_buttons_inside_the_window`, `ScalingTests.The_results_of_Find_games_scroll_in_their_list_and_keep_the_count_and_the_buttons_in_view`, `ScalingTests.Every_other_dialog_of_the_app_stays_inside_the_window`, `ScalingTests.The_delete_question_with_a_long_name_and_long_path_stays_inside_the_window`)
- **Why it matters:** APP-14, BHV-UI-031. Checked at 1.0, 1.25 and 1.5, in both themes, in the smallest window (1000 x 500): the title and every button stay inside the window and are not cut by a scroll area; what does not fit between them scrolls, the same way for every dialog, so a button in that part, such as Browse…, is reached by scrolling. A dialog that scrolls opens at the top. **Technique:** a `LayoutTransform` with a `ScaleTransform` on the window's content, and on the root of a popup, which does not take the window's transform. The window then has room for 1/factor of its content, so the check can fail: a 900-unit probe fits at 1.0 and not at 1.5. Setting the window's DPI (`VisualTreeHelper.SetRootDpi`) was rejected, because it changes the reported DPI and no layout at all. Real Windows text scaling is not reproduced by this and stays the owner's check (UIA-051). The dialogs of Find games are covered: scanning, nothing found, and the results. The results are the one dialog that does not scroll as a whole: the count, Select all, Select none, the two rows and the buttons stay in view, and only the list scrolls, with at least one whole game in view at 150 percent. Names and folders in it are cut with an ellipsis and carry the whole text as tooltip. **Every dialog is covered**, each built by the code that builds it in the app, with a name of 85 characters and paths without a place to break them: About (also with the line of the guide link), the unexpected-error dialog, Add a game, Remove from list, the card of a dragged folder ([BHV-UI-270](#bhv-ui-270--a-dragged-folder-tints-the-window-with-a-dashed-accent-border-and-a-card-that-names-it)), the four dialogs of Find games (scanning, results, nothing found, added elsewhere meanwhile), the delete question, the two delete refusals and the failed delete; the restore question for one game and for several, a restore that stopped, failed or was cancelled with its journal kept, a failed backup; the four dialogs shown on closing while work runs; the startup reminder; the two reports of the games list and the refusals of its writer; choosing the backup folder, changing a save folder, the copy offer, the copy, the backups not copied and the refused change of the backup folder; and the recovery question, its failure, its giving up and the list that cannot be read. No text of a dialog ends outside the dialog or in the room kept for the scroll bar; the line under a folder field wraps before it.

### BHV-UI-259 — Typing a name in Add a game lists up to eight known games, ranked, under the field
- **Test:** `AddGameFlowTests.Typing_a_name_lists_what_is_on_this_PC_first_then_what_starts_with_it_then_the_rest` (and `AddGameFlowTests.The_list_says_how_many_more_there_are_names_an_alias_and_says_when_nothing_matches`, `AddGameFlowTests.A_game_of_the_list_is_also_known_by_its_save_folder`, `AddGameFlowTests.This_PC_is_asked_once_per_dialog_off_the_UI_thread_and_the_list_ranks_without_it_until_then`, `AddGameFlowTests.The_list_opens_under_the_name_and_shows_its_rows_and_lines_in_the_theme`)
- **Why it matters:** APP-13, UI-SPEC section 10. The order is that of [BHV-SCAN-107](known-games-scan.md): games found on this PC, then names that start with the text, then the rest. A row shows the name, "also known as {alias}" when an alias matched, and the save folder, cut at its front, with "folder found" or "no folder yet"; the whole folder is its tooltip. A game the list holds, by id or by save folder, has a grey name and "In your list"; the row is not faded, so its texts stay readable (`AddGameFlowTests.A_game_already_in_the_list_has_a_grey_name_and_is_not_faded`). More matches than rows add "{n} of {m} matches · keep typing to narrow it down"; no match shows one row that says the game can still be added; a blank name shows nothing. "Found on this PC" means only that the table's folder exists: it is looked at once per dialog, off the UI thread, and no registry or installation record is read. Until the answer the list is ranked without it and shows no folder.

### BHV-UI-260 — Taking a suggestion fills the name, the folder and the table's id, and never replaces the player's folder
- **Test:** `AddGameFlowTests.Taking_a_suggestion_fills_name_folder_and_the_id_of_the_table_and_Add_game_stores_them` (and `AddGameFlowTests.An_edited_name_derives_the_id_again`, `AddGameFlowTests.A_game_in_the_list_cannot_be_taken`, `AddGameFlowTests.A_typed_folder_stays_and_a_suggested_one_is_replaced_by_the_next_suggestion`, `AddGameFlowTests.A_picked_suggestion_replaces_a_typed_folder_only_when_that_folder_was_refused`, `AddGameFlowTests.An_exact_name_or_alias_typed_by_hand_counts_as_taken_and_leaves_the_typed_text`, `AddGameFlowTests.A_suggestion_taken_before_this_PC_answered_gets_its_folder_afterwards`, `AddGameFlowTests.Typing_past_the_name_of_a_known_game_does_not_leave_its_folder`, `AddGameFlowTests.An_exact_name_of_a_game_listed_under_another_id_fills_no_folder_also_when_this_PC_answers_later`, `AddGameFlowTests.A_label_in_brackets_after_the_name_of_a_known_game_keeps_its_folder_and_any_other_word_does_not`)
- **Why it matters:** APP-13, [BHV-UI-038](ui-dialogs.md). The folder goes into an empty field or over the folder of the suggestion before it, never over a typed or browsed one, unless the check refused that one (it is not there, is no folder path or overlaps the backup folder) and the player picks a suggestion; a folder that could not be checked stays, because it may be right. The game is stored under the table's id, so the scan and this dialog never file one game twice, until the name is edited; then the id is derived from the name again. An id the list holds is refused with the words of BHV-UI-255. A name or alias typed by hand that is exactly one known game fills folder and id the same way; unlike v1, the typed text is not rewritten under the caret. Typing on takes that folder out again, because "The Witcher" is on the way to "The Witcher Fan Remake"; the folder of a suggestion the player took stays. A folder that a game of the list already uses is never filled in, also not by the PCGamingWiki button, which then opens the search. A label in brackets, as in "Hades (Steam)", is not another game and keeps the folder.

### BHV-UI-261 — The folder of a suggestion may not exist yet; a typed one stays refused
- **Test:** `AddGameFlowTests.A_suggested_folder_that_does_not_exist_yet_is_accepted_with_a_note_and_a_typed_one_is_refused` (and `AddGameFlowTests.A_check_of_the_suggested_folder_that_answers_after_the_text_was_edited_does_not_let_the_new_text_pass`, `AddGameFlowTests.A_suggestion_is_written_with_the_id_and_the_folder_of_the_table_whether_or_not_the_folder_exists`)
- **Why it matters:** APP-13, D-03. A game that was never started has no save folder, and the table knows where it will be. Add game is then on, with "This folder doesn't exist yet. That's fine if the game hasn't saved yet.". The exception holds only for the very text that was checked: edited by hand, the folder is refused again, also when the answer for the suggested one arrives later. An overlap or a check that could not finish is refused as for any folder.

### BHV-UI-262 — The suggestion list takes the arrow keys, Enter and Esc, and closes when it could be left behind
- **Test:** `AddGameFlowTests.Down_and_Up_move_the_highlight_Enter_takes_it_and_Esc_closes_the_list_and_not_the_dialog` (and `AddGameFlowTests.A_click_takes_a_row_and_the_list_closes_when_the_focus_leaves_the_name_or_the_dialog_scrolls`)
- **Why it matters:** UI-SPEC sections 10 and 14. The focus stays in the name field. Down and Up move the highlight and stop at the ends, Enter or a click takes the row, and a greyed row is left as it is. While the list is open, Esc and Enter end the list and never the dialog. A popup stays where it opened and on top, so it closes when the focus leaves the name, when something else in the window is clicked, when the window moves, is resized or loses activation, and when the dialog scrolls. The tests cover keys, click, focus and scrolling. **Control:** a text box with a popup list, not `ui:AutoSuggestBox`, which throws a `NullReferenceException` in WPF-UI 4.3.0 on Down then Enter inside the dialog.

### BHV-UI-263 — A dialog is round at all four corners
- **Test:** `DialogHostTests.A_dialog_is_rounded_at_all_four_corners`
- **Why it matters:** UI-SPEC section 2 (radius 8 for dialogs). WPF-UI paints a surface behind the content that is square at the bottom, because its own footer would follow there. The dialogs of this window draw their buttons themselves and hide that footer, so the light theme showed two square corners. The dialog host rounds that surface when the dialog is loaded.

### BHV-UI-264 — A dialog with content of its own keeps its width
- **Test:** `AddGameFlowTests.The_dialog_keeps_its_width_while_the_player_types`
- **Why it matters:** APP-13. The dialog took its width from its content, so Add a game grew under the player's hands as a folder was typed and its status line came, and the suggestion list was narrower than it had to be. A dialog with a content view model now has the full dialog width (560) from the start; a dialog of plain text still fits its text. The content asks for 509 units inside that box, which also fits at a display scale of 150 percent, where the border of the dialog takes more room than at 100.

### BHV-UI-265 — The PCGamingWiki link of Add a game always opens the search and leaves the form as it is
- **Test:** `WikiButtonTests.Any_other_name_opens_the_search_for_the_trimmed_name_once_and_says_nothing` (and `WikiButtonTests.The_lookup_is_off_while_the_name_is_blank`, `WikiButtonTests.A_known_name_opens_the_search_at_each_press_and_leaves_the_form_as_it_is`, `WikiButtonTests.A_link_that_is_off_has_no_box_behind_it`)
- **Why it matters:** APP-13, [BHV-UI-043](ui-dialogs.md). "Look up the save location on PCGamingWiki" is off while the name is blank, greyed with no box behind it, and its tooltip reads "Find game on PCGamingWiki". Every name opens the PCGamingWiki search for the trimmed name, percent-encoded, and nothing in the form changes. Changed from v1 by owner decision of 2026-12-27: there an exact name of a known game filled the form over a typed folder and opened no browser, so the link did not do what it says and did nothing at a second press. The known folder still comes from the suggestion, or from typing the exact name while the folder field is empty.

### BHV-UI-266 — Only a PCGamingWiki address is handed to the browser, and a lookup that did not open says so in the dialog
- **Test:** `WikiButtonTests.The_platform_refuses_an_address_outside_PCGamingWiki` (and `WikiButtonTests.A_lookup_that_did_not_open_says_so_in_the_dialog_and_not_in_the_snackbar`)
- **Why it matters:** APP-13, T-08-06. `ShellPlatform.OpenHttps` starts nothing that does not begin with `https://www.pcgamingwiki.com/`, so another host, plain http or a file address cannot be run through it. A refused address and a browser that did not start are said in red under the link; the line goes when the name is edited. The real start of the browser is checked by hand, because no test opens one.

### BHV-UI-267 — Change save folder has the PCGamingWiki link for its game
- **Test:** `ChangeSaveFolderFlowTests.The_link_opens_the_PCGamingWiki_search_for_the_game_of_the_dialog_and_changes_nothing` (and `WikiButtonTests.The_link_of_Change_save_folder_is_in_the_dialog_and_says_a_failure_there`)
- **Why it matters:** APP-13, UI-SPEC section 9, artboard 30. A player whose game is blocked has to find where it really saves. The link opens the search for the game's name, leaves the dialog open and changes nothing.

### BHV-UI-268 — Only one existing folder is a save folder that can be dropped
- **Test:** `DropFolderTests.One_existing_folder_is_accepted_with_its_path` (and `DropFolderTests.Anything_but_one_existing_folder_is_refused`)
- **Why it matters:** APP-13, T-08-10, [BHV-UI-029](ui-main-window.md). The drag payload comes from another program. Exactly one path that is an existing folder is accepted; no payload, several items, a blank path, a file, a shortcut, a missing folder and a path that is no path are refused.

### BHV-UI-269 — A dragged folder is accepted only after it was checked off the window thread, and only while Add game could start
- **Test:** `DropTargetTests.A_folder_is_accepted_only_after_the_check_answered` (and `DropTargetTests.The_folder_check_does_not_run_on_the_window_thread`, `DropTargetTests.A_refused_payload_shows_nothing_and_adds_nothing`, `DropTargetTests.While_Add_game_is_off_a_folder_shows_nothing_and_a_drop_adds_nothing`, `DropTargetTests.Leave_ends_the_drag_and_an_answer_that_comes_after_it_shows_nothing`, `DropTargetTests.An_answer_that_is_waiting_when_the_pointer_leaves_shows_nothing`, `DropTargetTests.A_move_from_one_part_of_the_window_to_another_keeps_the_overlay_and_checks_once`, `DropTargetTests.The_answer_for_an_earlier_drag_does_not_count_for_a_newer_one`, `DropTargetTests.A_drop_hides_the_overlay_at_once_and_adds_the_folder_after_the_second_check`, `DropTargetTests.An_answer_that_comes_after_the_drop_shows_nothing`, `DropTargetTests.The_paths_of_a_payload_are_its_file_drop_and_a_payload_that_fails_has_none`)
- **Why it matters:** APP-13, O-01, T-08-11. A dragged folder can be on a network share, so the check runs on the thread pool and nothing is accepted until it answers. While something runs, a dialog is open or the list is not loaded, the folder is not accepted; this is read again on every move of the pointer. An answer for a drag that left the window, was dropped or gave way to a newer drag shows nothing. WPF says Leave and Enter each time the pointer crosses from one part of the window to another, so a Leave takes effect one turn of the UI thread later and an Enter with the same files before that takes it back: the overlay does not flicker. A drop checks again and then opens Add a game, unless that was switched off meanwhile.

### BHV-UI-270 — A dragged folder tints the window with a dashed accent border and a card that names it
- **Test:** `DropTargetTests.The_window_is_tinted_with_a_dashed_accent_border_and_a_card_that_names_the_folder` (and `ScalingTests.The_card_of_a_dragged_folder_with_a_long_path_stays_inside_the_window`)
- **Why it matters:** APP-13, UI-SPEC section 5, artboard 18. While the drag would be taken, the whole window, title bar included, is tinted, has a dashed border in the accent colour and shows a card with "Drop to add this save folder as a game" and the folder, cut at its front. The overlay takes no hit test, so it never becomes the drop target itself. Both themes; the card stays inside the smallest window at 125 and 150 percent.

### BHV-UI-271 — The window answers a drag over any part of it, and a drop opens Add a game
- **Test:** `DropTargetTests.The_window_answers_a_drag_over_any_part_of_it_the_search_box_too_and_a_drop_opens_Add_a_game`
- **Why it matters:** APP-13, [BHV-UI-029](ui-main-window.md), T-08-10. The window answers on the way down to the control under the pointer, so a text box, which takes drags itself, cannot swallow one. An accepted folder gets the copy cursor. Several items, a file, a shortcut, a missing folder, a payload that is no file drop and one that fails to hand over its data get the no-drop cursor, show nothing and open nothing, as text dragged over the window did in v1. The test raises the drag events itself; a real drag from Explorer is checked by hand (UIA-039).

### BHV-UI-272 — A dropped folder opens Add a game with the folder and no name
- **Test:** `DropTargetTests.A_dropped_folder_opens_Add_a_game_with_the_folder_and_no_name_and_a_drop_on_an_open_dialog_opens_nothing`
- **Why it matters:** APP-13, [BHV-UI-037](ui-dialogs.md), O-01. The dropped folder is in the folder field and the name is left for the player. While a dialog is open a drag shows nothing and a drop opens nothing and changes nothing in the dialog.

### BHV-UI-273 — Remove from list asks first and Cancel is the default
- **Test:** `RemoveGameFlowTests.The_question_names_the_game_and_both_folders_and_Cancel_is_the_default` (and `RemoveGameFlowTests.Without_a_backup_folder_the_question_names_the_save_folder_only`, `RemoveGameFlowTests.Enter_and_Cancel_write_nothing`)
- **Why it matters:** APP-13, UI-SPEC section 9, T-08-13, [BHV-UI-008](ui-main-window.md#bhv-ui-008--remove-a-game-from-the-list). The dialog is titled "Remove {game} from the list?", says that nothing is deleted and where the saves and the backups stay (the save folder alone when no backup folder can be worked out), and offers Remove from list and Cancel. Enter and Esc are Cancel and write nothing. A long path wraps inside the dialog ([BHV-UI-258](#bhv-ui-258--at-125-and-150-percent-a-dialog-keeps-its-title-and-its-buttons-in-view-and-its-middle-scrolls)).

### BHV-UI-274 — After a removal the next game of the same group is selected, else the previous one
- **Test:** `RemoveGameFlowTests.Removing_the_selected_game_writes_the_list_and_selects_the_next_of_its_group_else_the_previous` (and `RemoveGameFlowTests.A_next_game_that_left_the_group_while_the_question_was_open_is_not_the_one_selected`, `MenuAndShortcutTests.A_right_click_removal_leaves_the_next_game_selected_in_the_list`)
- **Why it matters:** APP-13, UI-SPEC section 12.1. The game is taken off the games list, and the message "Removed {game} from the list. Saves and backups were not deleted." follows. The next selection is read when the new list is shown, not when the question was asked, so a game that moved to another group meanwhile is not picked. A game alone in its group leaves nothing selected. A right-click selects the game under the pointer first (UI-SPEC section 8), so the removed game is the selected one.

### BHV-UI-275 — Removing a game that the detail pane does not follow keeps the selection, and one tick alone ends the multi-select
- **Test:** `RemoveGameFlowTests.Removing_a_game_that_is_not_selected_leaves_the_selection_where_it_is` (and `RemoveGameFlowTests.Removing_a_ticked_game_keeps_the_other_ticks_and_says_that_the_selection_changed`, `RemoveGameFlowTests.A_removal_that_leaves_one_tick_ends_the_multi_select`, `MenuAndShortcutTests.A_right_click_on_a_ticked_game_that_is_not_the_focused_one_removes_it_and_keeps_the_focus`)
- **Why it matters:** APP-13, [BHV-UI-013](ui-main-window.md). A right-click on a ticked game keeps the multi-select, so the game removed from it need not be the focused one. The other ticks stay and the several-games view counts them anew. When a removal leaves a single tick, it ends and the selection is the focused game.

### BHV-UI-276 — Removing the last game shows the first-run window
- **Test:** `RemoveGameFlowTests.Removing_the_last_game_leads_to_the_first_run_state` (and `MenuAndShortcutTests.Removing_the_last_game_shows_the_first_run_window`)
- **Why it matters:** APP-13, UI-SPEC section 11. A games list without a game is the first-run state: the centre message with Add game, no list and no band.

### BHV-UI-277 — Removing a game changes the games list and no save file and no backup
- **Test:** `ShellTracerTests.Removing_a_game_changes_the_games_list_and_not_one_byte_of_its_saves_and_backups`
- **Why it matters:** APP-13, T-08-12, [BHV-UI-008](ui-main-window.md#bhv-ui-008--remove-a-game-from-the-list). Run from the window over the real engine: every file of the save folder and of the game's backup folder has the same SHA-256 before and after, and none is added or gone.

### BHV-UI-278 — Remove from list is off while something runs or a dialog is open, and does not overwrite a list changed outside
- **Test:** `MenuAndShortcutTests.Remove_from_list_is_on_without_a_tooltip_and_off_while_something_runs_or_a_dialog_is_open` (and `RemoveGameFlowTests.Remove_from_list_is_off_without_a_row_while_something_runs_and_while_a_dialog_is_open`, `RemoveGameFlowTests.A_list_that_was_changed_outside_is_not_overwritten_and_the_dialog_asks_to_remove_again`)
- **Why it matters:** UI-SPEC section 12.2, O-01, CAT-05. The item of the row menu and of the More actions menu is enabled without a tooltip when nothing runs. When the games list was changed outside, the writer refuses, nothing is written and the dialog ends with "Please remove {game} from the list again."

### BHV-UI-279 — The scan shows its counts against the whole table and never queues up on the UI thread
- **Test:** `FindGamesFlowTests.The_progress_counts_against_the_whole_table_and_only_the_newest_report_waits_for_the_UI_thread` (and `FindGamesFlowTests.The_scan_reports_to_the_dialog_and_a_report_after_its_end_changes_nothing`, `FindGamesViewTests.The_scanning_dialog_shows_the_counts_and_the_game_and_Cancel_closes_it`, with the Cancel button and with Esc)
- **Why it matters:** APP-13, UI-SPEC section 9, [BHV-SCAN-109](known-games-scan.md#bhv-scan-109--the-scan-reports-how-far-it-is-in-order-and-nothing-after-a-cancel). The dialog "Looking for games on this PC" shows "‹n› of ‹m› known games checked · ‹k› found so far", the game that is looked at and Cancel. ‹m› is the size of the bundled table; the entries the scan does not walk count as checked. No figure is shown before the first report. The scan reports inside its lock, so at most one post to the UI thread is under way and it takes the newest report; a report after the scan ended changes nothing. The verdict band has no state for a scan (UI-SPEC section 4): it keeps its verdict.

### BHV-UI-280 — Every hit is offered ticked, and Add writes the ticked ones in one write
- **Test:** `ShellTracerTests.Find_games_lists_the_known_game_on_this_PC_and_Add_1_game_writes_it_to_the_games_list` (from the footer and from the first run, over the real engine)
- **Why it matters:** APP-13, UI-SPEC sections 9 and 11, [BHV-UI-044](ui-dialogs.md). "Find games on this PC" lists every hit with its name, when it was last played, its size and its folder. The add button is the default, says "Add 1 game" or "Add ‹n› games", and writes the games with the table's id and a portable folder template.
- **Test:** `FindGamesFlowTests.The_results_list_every_hit_ticked_and_Add_writes_the_ticked_ones_once` (and `FindGamesViewTests.The_results_dialog_shows_each_hit_and_the_button_follows_the_ticks`, `FindGamesFlowTests.With_every_tick_off_an_add_answer_writes_nothing`, `FindGamesViewTests.Enter_with_the_focus_on_a_ticked_row_adds_the_ticked_games`)
- **Why it matters:** The button counts the ticks and is off at zero, where Enter writes nothing. Enter presses it also with the focus on a row, whose tick the space key changes. One write of the games list takes all picks. A search that would hide a new game is cleared.

### BHV-UI-281 — Cancel, a failure and a busy queue write nothing, and closing the window is never held up
- **Test:** `FindGamesFlowTests.Cancel_stops_the_scan_and_writes_nothing` (and `FindGamesFlowTests.Cancel_reaches_a_scan_that_still_waits_for_the_background_check_to_stop`, `FindGamesFlowTests.Cancel_pressed_as_the_scan_ends_shows_no_results_and_writes_nothing`, `FindGamesFlowTests.A_scan_that_fails_closes_its_dialog_and_is_reported_as_an_unexpected_error`, `FindGamesFlowTests.A_busy_queue_starts_no_scan_and_says_so`, `FindGamesViewTests.The_window_closes_while_the_scan_runs_and_while_the_results_are_shown`, `FindGamesFlowTests.A_games_list_changed_outside_before_Add_is_not_written_and_asks_to_add_the_games_again`)
- **Why it matters:** APP-13, APP-06, T-08-16. Cancel reaches the scan and no results follow, also when the scan ends in the same moment; the message "Scan cancelled." follows. A scan that throws closes its dialog and is reported once, as any unexpected error. A scan that cannot start says why. The window closes at once during the scan and over the results. A games list changed outside before Add is not written, and the dialog asks to add the games again ([BHV-UI-156](ui-shell.md#bhv-ui-156--a-games-list-changed-outside-is-never-overwritten-and-the-dialog-names-the-refused-act)).

### BHV-UI-282 — A hit the list already holds is not written, and a scan with no hit offers no list
- **Test:** `FindGamesFlowTests.A_hit_whose_id_or_folder_the_list_holds_already_is_not_written` (and `FindGamesFlowTests.A_scan_without_a_hit_shows_no_results_and_says_how_many_games_were_checked`, `FindGamesViewTests.Nothing_found_offers_Add_a_game_manually_and_Close`)
- **Why it matters:** APP-13, UI-SPEC section 9, T-08-18. Inside the write, a pick whose id (any case) or resolved folder the current games list holds is left out; how the player is told is [BHV-UI-286](#bhv-ui-286--a-pick-taken-meanwhile-is-named-and-a-refused-write-adds-none). A scan with no new hit shows "No new games found" with how many known games were checked (the size of the bundled table, also when the scan had nothing to walk) and that no save data for a game that could be added was found. "Add a game manually…" closes it and opens Add a game through the command of its button, so it follows the same gate; "Close" is the default, and Enter and Esc end without a change.

### BHV-UI-283 — Find games starts only when it may, and a second scan offers no added game again
- **Test:** `MainWindowBindingTests.Both_Find_games_entry_points_are_off_while_a_backup_runs_while_a_dialog_is_open_and_without_a_games_list` (App tests; `FindGamesFlowTests.A_second_scan_is_given_the_list_as_it_is_now_and_offers_no_added_game_again` sits beside it)
- **Why it matters:** APP-13, APP-01, T-08-37, [BHV-UI-044](ui-dialogs.md), [BHV-UI-046](ui-dialogs.md). "Find games on this PC" under the list and in the first-run centre is off while an operation runs, while a dialog is open and when the games list could not be loaded. Each scan is given the games list as it is then, so a game added by the last one is not offered again. That the scan leaves out what the list holds is [BHV-SCAN-017](known-games-scan.md).

### BHV-UI-284 — The results list the last played game first, counted, and every tick can be set or cleared at once
- **Test:** `FindGamesFlowTests.The_results_list_the_last_played_game_first_games_without_a_time_last_and_equal_times_by_name` (and `FindGamesFlowTests.The_heading_counts_the_games_and_Select_all_and_none_set_every_tick_and_the_add_button`, `FindGamesViewTests.The_results_dialog_shows_the_count_Select_all_and_none_and_the_end_of_a_long_folder`)
- **Why it matters:** APP-13, UI-SPEC section 10. The games are listed by when they were last played, the latest first; a game whose folder tells no time comes last; equal times are ordered by name without regard to case. This is the window's order: the scan itself delivers by name ([BHV-SCAN-003](known-games-scan.md)). The heading reads "‹n› games with save data found", "Select all" ticks every game and "Select none" clears them, and the add button follows. A row shows the game's tile, its name, and when it was played, its size and its folder; a long folder is cut at its front, so its end stays visible, and the whole folder is the tooltip.

### BHV-UI-285 — The results name the games left out for a shared folder and only count those already in the list
- **Test:** `FindGamesFlowTests.Games_of_the_list_are_counted_without_a_name_and_shared_folders_are_named` (and `FindGamesViewTests.The_results_dialog_has_two_closed_rows_for_what_was_left_out`)
- **Why it matters:** APP-13, D-06, [BHV-UI-045](ui-dialogs.md). Under the list are two rows on one line, closed at first and each absent without anything to tell. "Already in your list ‹n›" gives the count; opened, it says "Not added again." and no name. "Left out ‹n›" names each game by its name in the bundled table, with "Shares its save folder with another game". What an open row tells takes the place of the list, one row at a time, and closing it brings the list back with its ticks: the dialog does not move, and there is no scrolling list inside a scrolling dialog. The bundled table has no shared folder, so the second row appears only if a later table brings one back.

### BHV-UI-286 — A pick taken meanwhile is named, and a refused write adds none
- **Test:** `FindGamesFlowTests.A_pick_taken_meanwhile_is_not_written_again_and_is_named` (and `FindGamesFlowTests.A_pick_that_overlaps_the_backup_folder_is_left_out_and_named_and_the_others_are_added`, `FindGamesFlowTests.With_every_pick_overlapping_the_backup_folder_nothing_is_written_and_the_report_says_so`, `FindGamesFlowTests.Nothing_else_starts_while_the_folders_of_the_picks_are_checked`, `FindGamesFlowTests.A_refused_write_adds_none_of_the_picks_and_the_dialog_says_why`, `CatalogChangesTests.A_change_that_finds_nothing_to_do_writes_nothing_and_shows_the_list_the_session_holds`)
- **Why it matters:** APP-13, T-08-18, T-08-19, [BHV-UI-046](ui-dialogs.md). When a ticked game's id or folder is in the list by the time of the write, a dialog titled "Added ‹n› games" or "Nothing was added" lists those games under "Already in your list:". It is the only report of the act: no message about the added games appears beside it. With every pick taken, the file is not written. A pick whose save folder and the backup folder overlap is left out, because the writer would refuse all of them; the folders are checked inside the write operation, so no backup can start in between and cost the player the picks; the same dialog then says "Not added:" and gives each game with its reason. A write the writer refuses adds no game at all; its dialog says why and ends "Please add the ‹n› games again." ("Please add the game again." for one). The check compares paths only and walks no save folder, so the write stays short and a closing window does not wait for it.

### BHV-UI-287 — A delete takes only a listed backup of the game, and closing the window waits for it
- **Test:** `DeleteBackupFlowTests.A_path_the_listing_of_the_game_does_not_hold_is_not_found_and_nothing_is_deleted` (and `DeleteBackupFlowTests.A_listed_archive_is_deleted_also_in_another_case_and_its_sibling_stays`, `DeleteBackupFlowTests.A_game_the_catalog_does_not_hold_keeps_its_archives`, `DeleteBackupFlowTests.With_no_backup_folder_chosen_nothing_is_deleted`, `DeleteBackupFlowTests.An_archive_folder_that_cannot_be_listed_is_unreadable_and_nothing_is_deleted`, `DeleteBackupFlowTests.A_delete_cancelled_before_it_starts_keeps_the_archive`; the close rule is `CloseFlowTests.Every_kind_and_phase_has_exactly_one_answer_and_it_is_the_one_of_the_spec`; all App tests)
- **Why it matters:** APP-13, D-05, T-08-22, T-08-25. Deleting a backup is its own kind of queue operation (`Delete`), so nothing else writes to the backup folder at the same time. Closing the window while one runs asks nothing: the window closes when the delete has ended. The engine call takes a game and a path and deletes only a path the listing of that game holds at that moment. Another spelling in upper or lower case is the same file, and the path of the listing is the one deleted. Every other spelling is refused as not found: a path with "..", a relative path, forward slashes where the listing has backslashes, another game's archive, a file beside or below the game's folder. A game the games list does not hold is not found either. An archive folder that cannot be listed is unreadable, never not found, and a backup folder that cannot be worked out keeps its own error. In each case nothing is deleted. The refusal while a restore of the game is unfinished (D-02) is not part of this call; it belongs to the delete flow of the restore picker.

### BHV-UI-288 — Delete asks first, names the backup, and Cancel is the default
- **Test:** `DeleteBackupFlowTests.The_question_names_the_date_the_size_the_game_and_the_folder_and_Cancel_is_the_default` (and `DeleteBackupFlowTests.Enter_and_Esc_delete_nothing`, `DeleteBackupFlowTests.The_delete_button_is_off_while_something_runs_and_while_a_dialog_is_open`, `DeleteBackupFlowTests.The_delete_button_is_off_while_the_backup_folder_cannot_be_reached`, `DeleteBackupFlowTests.The_question_says_what_is_left_for_the_last_backup_and_for_a_game_without_saves`)
- **Why it matters:** APP-13, UI-SPEC sections 9 and 12.2, T-08-24. Delete on a backup of the Backups card asks "Delete the backup from ‹date›?". The question names the size, the game and the folder of the backup, says that it can't be undone, and says in a second, muted sentence that the other backups and the current saves are not affected. "Delete backup" is red; "Cancel" is the default, so Enter and Esc delete nothing. Delete is off while something runs, while a dialog is open and while the backup folder cannot be reached (drive not connected, folder missing or none chosen). For the only backup of the game the muted sentence gives way to a line that says so, and without saves on this PC that nothing is left to restore; the current saves are named only when there are some.

### BHV-UI-289 — A confirmed delete removes that one backup as its own operation and says so
- **Test:** `DeleteBackupFlowTests.Confirming_deletes_that_one_archive_as_a_Delete_operation_lists_the_rest_and_checks_the_game_again` (and `DeleteBackupFlowTests.Another_selection_while_the_question_is_open_changes_nothing_about_what_is_deleted`, `DeleteBackupFlowTests.A_delete_that_fails_says_why_in_a_dialog_and_the_card_is_read_again`, `DeleteBackupFlowTests.A_cancel_before_the_delete_leaves_the_archive_and_says_nothing`, `DeleteBackupFlowTests.A_cancel_that_comes_after_the_delete_still_says_it_was_deleted`, `DeleteBackupFlowTests.A_cancel_of_the_check_after_the_delete_has_the_game_checked_again`, `DeleteBackupFlowTests.A_queue_that_got_busy_while_the_question_was_open_is_said_and_nothing_is_deleted`)
- **Why it matters:** APP-13, D-05, [BHV-UI-049](ui-dialogs.md#bhv-ui-049--delete-one-backup-from-the-restore-picker). The game and the backup are taken when the button is pressed, so another selection behind the open question changes nothing. The delete is a `Delete` operation of the queue: it then checks the game again, the Backups card is read again and a snackbar says "Deleted the backup from ‹date›.". A failed delete shows the cause in a dialog titled "The backup of ‹game› wasn't deleted" with Close as its one button, and the card is read again; without access to the file it says to check that the player may delete files in the backup folder. A cancel before the delete leaves the file and says nothing. A cancel after it stops only the check, and the background check looks at the game again, so the row does not go on naming a backup that is gone. A queue that is busy when the question is answered says so in the snackbar. The status band has no state for a delete: UI-SPEC section 4 names none, so the verdict stays.

### BHV-UI-290 — Nothing is deleted while a restore of the game is, or may be, unfinished
- **Test:** `DeleteBackupFlowTests.While_a_restore_is_or_may_be_unfinished_the_delete_is_refused_and_says_why` (and `DeleteBackupFlowTests.A_journal_that_appears_after_the_question_stops_the_operation_before_the_delete`, `DeleteBackupFlowTests.A_journal_that_cannot_touch_this_game_does_not_stop_the_delete`)
- **Why it matters:** APP-13, D-02, T-08-21, [BHV-UI-049](ui-dialogs.md#bhv-ui-049--delete-one-backup-from-the-restore-picker). The safety copy of an interrupted restore is an ordinary backup of the game, so no backup of that game is deleted while the restore is open. The window's lock or a journal that names the game gives "A restore of ‹game› is unfinished". A journals folder that cannot be listed, a journal that cannot be read, a journal the reader refuses and a failed scan give "Backups of ‹game› can't be deleted right now", for every game, because nobody can say which game such a journal belongs to. Each refusal has Close as its one button and asks no question, and each names the next step, to close SavegameBunker and start it again, because it takes up an unfinished restore and shows a record it cannot read only when it starts (`DeleteBackupFlowTests.Both_refusals_name_the_next_step`). The journals are read before the question and again inside the operation, so one that appears in between still stops the delete. A journal of another game does not, and neither does a journal that was never published: it is written before the first change of a restore.

### BHV-UI-291 — Every backup of the card has its own delete button
- **Test:** `RestoreWindowTests.A_click_on_delete_and_on_Delete_backup_removes_that_file_from_the_disk` (and `RestoreWindowTests.Every_backup_has_a_delete_button_named_for_its_date`, `RestoreWindowTests.The_delete_button_is_off_while_a_backup_runs`, `RestoreWindowTests.The_delete_button_is_off_while_the_backup_folder_cannot_be_reached`, `ScalingTests.A_backup_row_with_a_note_keeps_its_text_and_both_buttons_inside_the_card`)
- **Why it matters:** APP-13, UI-SPEC sections 6, 12.7 and 12.8. Each row of the Backups card has, right of Restore…, an icon button whose tooltip and automation name read "Delete the backup from ‹date›". It stays enabled while a restore of the game is unfinished, so that pressing it can say why nothing is deleted ([BHV-UI-290](ui-shell.md#bhv-ui-290--nothing-is-deleted-while-a-restore-of-the-game-is-or-may-be-unfinished)). Off, it is at 40 percent opacity and its tooltip says why ([BHV-UI-307](ui-shell.md#bhv-ui-307--a-delete-add-game-or-find-games-button-that-is-off-says-why)). In a narrow window and at 150 percent the texts of a row take more lines; they are not cut and do not run under the buttons.

### BHV-UI-292 — The delete question wears the red of the theme
- **Test:** `RestoreWindowTests.The_delete_question_wears_the_red_of_the_theme_and_the_trash_icon`
- **Why it matters:** UI-SPEC sections 2 and 9, artboards 24 and 45. "Delete backup" is filled with the `bad` colour of the theme, wears the trash icon and has its text in the matching `onBad` colour, also under the pointer and while it is pressed. The warning sign beside the title is in the same red. The library's own red for such a button is a different one and does not follow the tokens.

### BHV-UI-293 — The more button says whose actions it opens
- **Test:** `RestoreWindowTests.The_more_button_says_in_its_tooltip_whose_actions_it_opens`
- **Why it matters:** UI-SPEC section 12.8. The tooltip of the ⋯ button reads "More actions for ‹game›", like its automation name. A string format on a tooltip binding has no effect in WPF, because a tooltip is not a string, so the tooltip takes the automation name.

### BHV-UI-294 — The Settings menu offers Follow Windows, Light and Dark and checks the one in place
- **Test:** `ThemeSwitchTests.A_new_run_follows_Windows_and_each_command_sets_its_choice_and_its_check`
- **Test:** `ThemeSwitchTests.The_theme_stays_usable_while_a_backup_runs_and_is_off_while_a_dialog_is_open`
- **Test:** `ThemeSwitchTests.A_click_on_an_entry_checks_it_alone_and_a_click_on_the_checked_one_leaves_it_checked`
- **Why it matters:** APP-13, UI-SPEC sections 7 and 12.2. Every run starts at Follow Windows, and exactly one entry is checked. A click on the checked entry leaves it checked. The entries start nothing, so they stay usable while an operation runs; while a dialog is open they are off like the other menu commands (O-01).

### BHV-UI-295 — A chosen theme is applied at once, and Follow Windows takes the Windows setting back
- **Test:** `ThemeSwitchTests.The_other_theme_repaints_the_window_at_once_and_stays_when_Windows_reports_a_change`
- **Test:** `ThemeSwitchTests.Follow_Windows_applies_the_Windows_theme_at_once_and_follows_it_again`
- **Test:** `ThemeSwitchTests.After_several_switches_one_report_of_Windows_is_answered_once_and_a_chosen_theme_not_at_all`
- **Test:** `ThemeSwitchTests.A_choice_that_is_in_place_already_repaints_nothing`
- **Test:** `ThemeSwitchTests.After_a_switch_the_window_and_its_menus_look_as_if_they_were_opened_in_that_theme`
- **Why it matters:** APP-13, UI-SPEC section 7. Light and Dark repaint the window, its tokens and the accent and stop the watcher of the window, so a change of the Windows setting leaves the chosen theme in place. Follow Windows applies the setting at once and starts one watcher, however often the player has switched. Choosing the theme that is already shown repaints nothing. After a switch the window, the Settings menu and a row's menu that were made before it have no text, icon or box left in the colours of the other theme. A real change of the Windows setting is an owner check: the tests send the message of a theme change to their own window only.

### BHV-UI-296 — The theme choice is not saved
- **Test:** `ThemeSwitchTests.The_chosen_theme_is_not_written_and_the_next_window_follows_Windows`
- **Why it matters:** D-01. The choice lives for the run. The settings file has no entry for it after a switch and a close, and the next start follows Windows.

### BHV-UI-297 — The user guide link in About says inside About what it opened
- **Test:** `AboutTests.The_guide_link_opens_the_guide_and_says_which_copy_it_was`
- **Test:** `AboutTests.A_second_press_replaces_the_line_and_a_guide_that_did_not_open_says_why`
- **Test:** `AboutTests.The_link_asks_the_platform_and_About_stays_open_with_nothing_said_outside_it`
- **Test:** `AboutTests.About_shows_the_guide_link_beside_the_log_link_and_its_line_under_them_in_both_themes`
- **Test:** `ScalingTests.At_150_percent_the_line_of_the_guide_link_is_scrolled_into_view_when_it_appears`
- **Why it matters:** APP-13, [BHV-UI-052](ui-dialogs.md#bhv-ui-052--the-user-guide-link-in-about). "User guide" leaves About open and puts one line under the links: "Opened the user guide.", "Opened the online user guide." or, in the error colour, "Couldn't open the user guide: {reason}". The window behind the dialog is out of reach, so nothing is said there, neither in the status bar nor in the snackbar. A further press replaces the line, the dialog keeps its width and, for a line that fits on one row, its height, and the line is a polite live region that is announced on every press. Where the dialog is too low to show the line, as in the smallest window at 150 percent, it is scrolled into view. That a screen reader speaks it is an owner check.

### BHV-UI-298 — The guide link starts the help index beside the app or an address of the guide site, nothing else
- **Test:** `AboutTests.The_offline_guide_beside_the_app_is_the_file_that_is_started`
- **Test:** `AboutTests.Without_an_offline_copy_the_guide_on_the_web_is_started_in_the_language_of_Windows`
- **Test:** `AboutTests.An_address_outside_the_guide_site_is_not_started`
- **Test:** `AboutTests.The_address_of_the_guide_is_started`
- **Why it matters:** APP-13, T-08-26. The offline guide is `help/{de|en}/index.html` in the app folder, in the language Windows runs in, with English as the fallback; its path is never built from catalog text. Without it the same guide at `https://argusloom.github.io/SavegameBunker/{de|en}/` is opened. Scheme, host, port and path of the parsed address are compared, not the start of the text, so a look-alike host, a sibling path or a `..` is refused. The tests start nothing; a real start of the browser or of the help file is an owner check. A local build has no `help` folder, so it opens the guide on the web; the release download carries the folder.

### BHV-UI-299 — A shortcut never acts on a game the search hides
- **Test:** `MenuAndShortcutTests.After_a_search_hides_the_focused_game_no_shortcut_starts_anything_also_after_the_search_is_cleared`
- **Test:** `MenuAndShortcutTests.A_hidden_focused_game_leaves_the_shortcuts_without_a_target_although_another_ticked_game_is_in_view`
- **Test:** `MenuAndShortcutTests.A_game_that_a_new_list_renames_out_of_the_search_is_not_selected_again_when_the_search_is_cleared`
- **Why it matters:** APP-14, D-04, UI-SPEC section 12.1, T-08-29. Once the focused game is out of the list, nothing is focused: Ctrl+B and Ctrl+R start nothing and ask nothing. Another ticked game still in view does not take its place. Clearing the search does not select the hidden game again. This holds whether the search hid it or a list that was read again renamed it out of the search.

### BHV-UI-300 — A search for the full name keeps the game; without a focused game the shortcuts start nothing
- **Test:** `MenuAndShortcutTests.A_search_for_the_full_name_keeps_the_game_and_without_a_target_no_shortcut_starts_anything`
- **Why it matters:** APP-14, D-04. The search matches by containment and ignores letter case, so a text equal to the whole name keeps the game focused and both shortcuts act on it. With a search that matches nothing, or with no game selected, both shortcuts start nothing.

### BHV-UI-301 — The menus and the suggestion popup stay on the screen with every entry whole at 125 and 150 percent
- **Test:** `ScalingTests.The_menus_and_the_suggestion_popup_stay_on_the_screen_uncut`
- **Why it matters:** APP-14, P-21, [BHV-UI-031](ui-main-window.md#bhv-ui-031--the-window-stays-usable-at-125-and-150-percent). A popup is a window of its own. The game menu, the Settings menu and the list under the name of Add a game are opened for real over a window that stands on the screen, the menus scaled by themselves and the list with its name field, at 1.0, 1.25 and 1.5 in both themes: the popup lies on the screen, every entry and every one of the eight rows lies inside it, and no menu entry is shortened. The list may overlap the edge of the dialog (UI-SPEC section 14). The line "Backups go to {folder}" on top of the Settings menu is cut with an ellipsis and carries the whole folder as tooltip, so a long folder does not widen the menu. The menus have no scroll area: at 150 percent the Settings menu needs about 600 units of screen height. The library's slide is over before a menu is looked at. A popup may lie over the taskbar, as the list of a combo box does, and never leaves the screen.

### BHV-UI-302 — A menu that is higher than its room scrolls
- **Test:** `ScalingTests.A_menu_that_is_higher_than_its_room_scrolls_and_one_that_fits_does_not`
- **Why it matters:** APP-14. WPF gives a popup three quarters of the height of the screen. On a small screen or at a large scale that is less than the Settings menu needs, and the menu template of the library has no scroll area, so the last entries (the themes and About) were cut off and could not be clicked. The game menu and the Settings menu now scroll; a menu that fits shows no scroll bar.

### BHV-UI-303 — Every band button has a style of its own, and the fallback is off without words
- **Test:** `VerdictBandViewModelTests.Every_band_action_has_a_style_of_its_own_and_the_fallback_is_off_without_words`
- **Why it matters:** APP-13, PA-01 retired. Each thing a band button can do has its own trigger in the view, which turns the button on and binds its command. The style below the triggers is off and says nothing; no value of the enumeration reaches it, so no part of the window announces a surface that is not there.

### BHV-UI-304 — A game that changes its group right after a key or a click in the list stays selected
- **Test:** `MenuAndShortcutTests.A_game_that_changes_its_group_right_after_a_key_in_the_list_stays_selected` (App tests; `Typing_the_start_of_a_name_in_the_list_selects_that_game` sits beside it)
- **Why it matters:** UI-SPEC section 12.1. The list takes a row out and puts it back when its group changes. When that came in the same moment as a key or a click in the list, for example with Ctrl+B and a small backup, it was taken for the user ending the selection: the detail pane went empty and the shortcuts had no game. Only a change that the list makes while it handles a key, typed text or the mouse is the user's; the move to another group always comes after that.

### BHV-UI-305 — The highlighted suggestion has the accent bar of a selected game
- **Test:** `AddGameFlowTests.The_highlighted_suggestion_has_the_accent_bar_of_a_selected_game`
- **Why it matters:** UI-SPEC sections 8 and 10. The selection tint alone is hard to see against the list, so the highlighted row of the suggestion list also has the 3 px accent bar of the selected game row.

### BHV-UI-306 — The rows that open in Find games show where the keyboard is
- **Test:** `FindGamesViewTests.The_results_dialog_has_two_closed_rows_for_what_was_left_out`
- **Why it matters:** UI-SPEC section 8. "Already in your list" and "Left out" replace the library's template, so they set the focus style of the app themselves.

### BHV-UI-307 — A delete, Add game or Find games button that is off says why
- **Test:** `RestoreWindowTests.A_delete_Add_game_or_Find_games_button_that_is_off_while_a_backup_runs_says_why` (and `RestoreWindowTests.The_delete_button_is_off_while_the_backup_folder_cannot_be_reached`)
- **Why it matters:** UI-SPEC section 12.8. While another operation runs, each of the three says in its tooltip that SavegameBunker is busy; the delete button of a drive that is not connected says to connect it. A button that is on keeps its own tooltip, or none.

### BHV-UI-308 — A refused name and a failed lookup or guide carry the error icon
- **Test:** `AddGameFlowTests.The_dialog_shows_why_a_name_is_taken_and_Enter_and_Esc_then_write_nothing` (and `WikiButtonTests.A_lookup_that_did_not_open_says_so_in_the_dialog_and_not_in_the_snackbar`, `AboutTests.About_shows_the_guide_link_beside_the_log_link_and_its_line_under_them_in_both_themes`)
- **Why it matters:** UI-SPEC section 9: a refusal or a failure has a warning or error icon, not colour alone. A guide that opened is no failure and has none.

### BHV-UI-309 — The theme entries stand under a caption and show one check mark
- **Test:** `ThemeSwitchTests.The_theme_entries_stand_under_a_caption_and_show_one_check_mark_and_no_empty_box`
- **Why it matters:** UI-SPEC section 7. "Theme" is written like the caption on top of the Settings menu. One choice of three excludes the others, so the chosen entry has a check mark and no entry shows an empty box. The entries stay checkable, so UI Automation reads which one is on.

### BHV-UI-310 — The delete question's second sentence follows the first closely
- **Test:** `RestoreWindowTests.The_second_sentence_of_the_delete_question_follows_the_first_after_8`
- **Why it matters:** UI-SPEC section 9. "Your other backups and your current saves are not affected." belongs to the sentence above it and follows it after 8 px.

### BHV-UI-311 — The status bar names the backup folder as soon as the games list was read
- **Test:** `StartupFlowTests.The_status_bar_names_the_backup_folder_while_the_recovery_question_is_open`
- **Why it matters:** UI-SPEC section 7. The check of the games brings the folder and its free space, but an interrupted restore is looked after first. The status bar takes the folder from the read of the list, so it never says that none is chosen while the list names one; the free space follows with the check.

### BHV-UI-312 — The Settings and the more-actions button open their menu at the same place for both mouse buttons
- **Test:** `MenuAndShortcutTests.A_menu_button_opens_its_menu_at_the_same_place_for_both_mouse_buttons`
- **Why it matters:** UI-SPEC sections 7 and 8. The framework opens the menu of a right click at the pointer unless the button names a place, so one button had two places for one menu. Settings opens it above itself and the ⋯ button below itself, whichever mouse button is used. A right click on a game in the list still opens its menu at the pointer.

### BHV-UI-313 — A save folder another game uses, the top of a drive, or a whole Windows folder is warned about and stays usable
- **Test:** `AddGameFlowTests.A_folder_another_game_uses_is_warned_about_and_can_still_be_added` (and `ChangeSaveFolderFlowTests.The_top_of_a_drive_and_a_shared_folder_are_usable_with_a_warning`, `ChangeSaveFolderFlowTests.The_engine_names_another_game_whose_save_folder_is_the_same_inside_or_around_and_never_the_game_itself`, `ChangeSaveFolderFlowTests.A_whole_folder_of_Windows_is_usable_with_a_warning_and_a_folder_in_it_without_one`)
- **Why it matters:** APP-13, APP-07, owner decision 2026-12-24. A restore replaces the whole save folder, so two games over one folder can replace each other's saves. The layout rules allow that on purpose, so Add a game and Change save folder only warn: under "Folder found" a line in the warning colour names one other game whose folder is the same, inside or around. The folders are compared as expanded paths; one reached through a link is not recognised. The top of a drive or share gets a warning too, because a restore has no place beside it to prepare. Add game and Use this folder stay on. Documents, Saved Games, the AppData folders, the user profile and every folder that holds one of them get a warning as well: a restore replaces the whole folder, with everything in it that is not the game's.

### BHV-UI-314 — A long history of backups is shown a page at a time
- **Test:** `DetailViewModelTests.A_long_list_of_backups_is_shown_a_page_at_a_time_and_keeps_its_length_when_it_is_read_again`
- **Why it matters:** The app never removes old backups, and every row of the Backups card is drawn with two buttons: 1000 backups held up the window for about four seconds at each selection (measured 2026-12-24). The pane shows the 50 newest and a button "Show older backups (‹n› more)" that adds 50. A list that is read again keeps what was opened; the next game starts with one page.

### BHV-UI-315 — A folder field takes a pasted path and says why a path cannot be used
- **Test:** `ChangeSaveFolderFlowTests.A_path_pasted_in_quotes_loses_them` (and `ChangeSaveFolderFlowTests.A_file_and_an_unknown_variable_and_a_drive_with_no_separator_are_refused_with_the_reason`)
- **Why it matters:** Explorer's "Copy as path" puts the path in quotes; the field drops them. A path to a file is called a file and not an unreadable folder. A path with a `%name%` that is no known variable names that part, also when it is a real folder picked with Browse: such a folder cannot be stored, because the catalog would read it as a variable (BHV-PATHS-008). `C:saves` is refused (BHV-PATHS-031).

### BHV-UI-316 — Add a game says when backups already wait under the name
- **Test:** `AddGameFlowTests.Backups_that_wait_under_the_id_of_the_name_are_announced_and_do_not_stop_the_player`
- **Why it matters:** Removing a game keeps its backups, and the id names their folder, so a new game with the same id shows them as its own. For the same game that is wanted; for another one a restore would write foreign saves. The dialog cannot tell the two apart, so it says how many backups wait and leaves Add game on (owner decision 2026-12-24: a hint only).

### BHV-UI-317 — A screen reader is told names, not type names
- **Test:** `BlockedNoticeWindowTests.A_screen_reader_hears_the_name_and_the_state_of_a_game_and_the_label_of_a_band_button_and_no_type_name` (App tests)
- **Why it matters:** A list names its item by the item's text, so each row of the games list was announced as `SavegameBunker.App.ViewModels.RowViewModel`. A row now says the name and the state; buttons, notices, backups, suggestions, hits and recovery cards say their label. Full screen reader support is still deferred.

### BHV-UI-318 — A backup dated in the future says why it is last
- **Test:** `DetailViewModelTests.A_backup_dated_in_the_future_says_why_it_is_last` (App tests)
- **Why it matters:** The list says "newest first" and puts such a backup last (BHV-BACKUP-356). Without a word that looks like a mistake.

### BHV-UI-319 — Browse opens the folder picker whatever way the start folder is spelled
- **Test:** `ShellPlatformTests.The_folder_picker_starts_at_a_full_path_with_backslashes` (App tests)
- **Why it matters:** The games list allows forward slashes, so a player types them, but the Windows picker throws on a start folder that is not a full path with backslashes. Browse… then did nothing (owner acceptance of Phase 8, 2026-12-27). The start folder is put into that form; a device path (`\\?\`) has none, so the picker starts where it would without a folder.

### BHV-UI-320 — Copy version copies what a problem report needs
- **Test:** `AboutTests.Copy_version_copies_product_build_and_Windows_and_says_whether_it_worked` (App tests)
- **Why it matters:** Owner decision, acceptance of Phase 7, 2026-12-28. The link in About copies "SavegameBunker {version} · Built {date} · {Windows version}", with no path and no name of a person or a game, and the line under the links says "Version copied.". When another program holds the clipboard the line says so with the error icon, and nothing else happens. The line has its room from the start, so About does not change its height when it comes (`AboutTests.About_shows_the_guide_link_beside_the_log_link_and_its_line_under_them_in_both_themes`); only a long failure reason takes more.

### BHV-UI-321 — Every dialog has the same gap of 24 on all four sides
- **Test:** `DialogHostTests.A_dialog_has_the_same_gap_of_24_on_every_side_and_a_border_of_one` (App tests)
- **Why it matters:** Owner decision, acceptance of Phase 7, 2026-12-28. The library keeps room for a title and a scroll bar this window draws itself, so its gaps were 24 left, 36 right, 42 above and 30 below. The dialog host evens them out, draws the one-unit border in the stronger border colour and dims the window behind by half instead of 30 percent. The surface behind the content still reaches the border, so there is no second frame.

### BHV-UI-322 — A click on Cancel is not lost while the progress moves
- **Test:** `VerdictBandViewModelTests.A_progress_report_leaves_the_cancel_button_alone` (App tests)
- **Why it matters:** Owner acceptance of Phase 7, 2026-12-28: Cancel did nothing during a backup of 1 GB. Every progress report gave the band a new list of buttons, so the view built a new Cancel button several times a second, and a click that began on one button and ended on the next was no click. The list now changes only when a button does.

### BHV-UI-323 — The keyboard works in the dialog after the folder picker closes
- **Test:** `BackupFolderChooserTests.Browse_stays_on_while_the_picker_is_open` (App tests)
- **Why it matters:** Found in the acceptance of Phase 7, 2026-12-28. Browse… went off while the Windows picker was open, and a button that goes off loses the keyboard focus. When the picker closed, the window had no focus, so Esc and Enter did nothing until a click. The button stays on; the picker is modal, so it cannot be pressed twice.

### BHV-UI-324 — A restore that did not end well checks its game again
- **Test:** `RestoreActionsTests.A_restore_that_did_not_end_well_checks_its_game_again` (App tests, every way a restore can stop)
- **Why it matters:** Found in the review of 2026-12-28. The safety copy may be written before a restore stops, fails or is cancelled. The row then still said "Changed" and the copy was missing in the backups until a Refresh. The check runs once the queue is idle; a declined question changes nothing and checks nothing.

### BHV-UI-325 — The reason a restore was stopped stays in the detail pane
- **Test:** `BulkRestoreTests.The_reason_a_game_of_a_run_was_stopped_stays_in_its_detail_pane` (App tests)
- **Why it matters:** Found in the review of 2026-12-28. A run of several games ends with one line that names the failed games and disappears. For a game whose safety copy could not be made, or whose restore was cancelled and left open, no reason was shown anywhere. It is now an error notice of that game, as a failed restore is, until its next restore or backup ends well.

### BHV-UI-326 — Back up selected is on again after a run that found nothing changed
- **Test:** `BulkBackupTests.Back_up_selected_is_on_again_after_a_run_that_found_nothing_changed` (App tests)
- **Why it matters:** Found in the review of 2026-12-28. The commands looked at the rows before the rows had left the run, so the button stayed off until the selection changed. The rows change first, and the caption with the size counts again.

### BHV-UI-327 — The buttons of the detail pane stay while games are checked and time goes by
- **Test:** `DetailViewModelTests.The_result_of_another_game_and_a_new_age_leave_the_buttons_of_the_pane_alone` (App tests)
- **Why it matters:** Found in the review of 2026-12-28; the same defect as BHV-UI-322 in another place. Every result of any game and every minute gave the pane new lists, so the view built new buttons: a click that had begun was lost, and so was the keyboard focus on Restore. Notices change only when their content does, and the age of a backup moves on in place.

### BHV-UI-328 — A screen reader or voice control can select a game
- **Test:** `MenuAndShortcutTests.A_screen_reader_or_voice_control_can_select_a_game` (App tests)
- **Why it matters:** Found in the review of 2026-12-28. The list put back every selection that came without a mouse or key input. It now puts back only a change that merely takes rows out of the selection, which is what a row that moves to another group causes. Taking one game out of several through UI Automation is therefore still undone.

### BHV-UI-329 — Browse starts on the backup drive only for the backup folder
- **Test:** `BackupFolderChooserTests.Browse_for_the_backup_folder_starts_on_the_suggested_drive` (and `AddGameFlowTests.Browse_puts_the_picked_folder_into_the_field_where_it_is_checked`)
- **Why it matters:** Found in the review of 2026-12-28. With an empty field, Browse for a save folder also opened on the external or second drive. Windows now chooses the start there, as in v1.

### BHV-UI-330 — The restore question says when the list of files in a backup does not match its files
- **Test:** `RestoreActionsTests.A_backup_whose_list_of_files_does_not_match_says_so_after_the_other_lines_and_only_then` (App tests; `In_a_restore_of_several_games_the_question_of_that_game_says_so_before_it_names_the_next_one` covers the restore of several games)
- **Why it matters:** D-04. A backup can carry a list of files that no longer matches what it holds, and the restore then ignores that list. The user has to know that before saying yes: "The list of files in this backup does not match its files. This happens, for example, when version 1 of the app backs up saves that it restored from a version 2 backup. The list is ignored: the app can check each file for damage, but not whether files are missing or were replaced." The line stands after the other lines of the question, for one game and for several (before the name of the next game). It states what is seen and names version 1 only as an example, because nothing proves who made a backup. It shows only when the engine marks the backup so.

### BHV-UI-331 — A backup too large to restore says so under its result
- **Test:** `BackupActionsTests.A_backup_too_large_to_restore_says_so_after_its_result_and_offers_its_folder` (App tests; created, already backed up and partial)
- **Why it matters:** Owner decision 2026-12-29. The snackbar keeps the sentence of the result, so a partial backup says both, and adds a second line: "This backup is too large for the app to restore (limit: {files} files, {folders} empty folders, {bytes}). You can unzip it by hand." The follow-up is "Show in folder", which leads to the file to unzip; on "Already backed up" it takes the place of "Back up anyway", which stays in the menus. Like every snackbar it goes after six seconds, and no row state records it.

### BHV-UI-332 — A run names the backups too large to restore under its counts
- **Test:** `BulkBackupTests.A_run_names_the_backups_too_large_to_restore_and_the_smallest_window_shows_the_warning_whole` (App tests; 1000 x 500, both themes, the run and then one game)
- **Why it matters:** The counts of the run stay as they are (a partial one reads "1 incomplete"), and a line under them wraps: "Too large for the app to restore (limit: ...). You can unzip these backups by hand: {names}". The names stand last, so a long list cuts only itself and the tooltip has all of them. The line goes with the result of the run.
