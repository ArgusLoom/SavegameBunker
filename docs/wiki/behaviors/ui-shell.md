---
type: behavior
description: "What the v2 main window does through the operation queue: a backup from the window, the view-model boundary, when a command may start or cancel, one writer of row state, and a faulted body"
last_verified: 2026-12-17
status: stable
applies_to: v2
sources:
  - .planning/phases/07-app-shell/07-01-PLAN.md
  - .planning/phases/06-design/06-UI-SPEC.md
  - 52fbd5a
  - .planning/phases/07-app-shell/07-05-PLAN.md
---

# UI shell (v2 window)

Entries for the v2 main window of Phase 7 (APP-01 to APP-03). The rule behind all of them is "the queue is the
state": whether a command may run and what a row says come from the operation queue through one observer, and
a view model never touches a window type. The v1 window is in [ui-main-window.md](ui-main-window.md). The tests
hold the behaviour; this page maps each ID to its test and does not restate the assertions. IDs 100 to 109 belong
to plan 07-01 and 110 to 119 to plan 07-05; later plans of the phase take the next free ranges.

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
- **Why it matters:** APP-03, G5. KB, MB, GB and TB with one decimal below 10 ("9.9 MB") and none from 10 up ("10 MB", "640 MB"); a value that rounds up to 1024 of a unit moves to the next unit ("1.0 MB"); the decimal separator and the thousands separator ("1,234" or "1.234") are the culture's.

### BHV-UI-113 — The window follows the Windows light or dark setting with the indigo tokens
- **Test:** `ThemeTokensTests.Switching_the_app_theme_changes_the_window_background_the_accent_and_the_severity_brushes` (App tests, through `StaHost`; `Attaching_follows_the_windows_setting_at_start` covers the start)
- **Why it matters:** APP-03. `ThemeTokens.Attach` applies the Windows theme at start, and every change WPF-UI reports swaps the merged token dictionary and gives the controls the indigo accent of the new theme, so the window background, the accent and the two severity brushes of `App.xaml` all resolve to the new column of the UI-SPEC section 2 table. There is no theme choice in a menu; that is Phase 8 (PA-01). The Windows accent colour is not taken over.

### BHV-UI-114 — Both themes define the same keys, and every text and background pair reads at 4.5 to 1
- **Test:** `ThemeTokensTests.Both_themes_define_the_same_keys_and_every_colour_has_its_brush` (App tests; the contrast theory runs for Light and Dark)
- **Why it matters:** APP-03, T-07-16. A key that exists in one theme only renders as the default in the other and warns nowhere, so the key sets are compared. Text, secondary text, accent, the status colours on their tints and on the window surfaces, and white on the eight monogram hues are all measured against 4.5 to 1.

### BHV-UI-115 — One state per game, from one function, with its group, urgency and words
- **Test:** `GameStateTests.Every_verdict_with_every_root_presence_and_save_state_has_exactly_one_state` (App tests; `Only_Current_counts_as_backed_up_and_each_state_has_its_group_and_urgency`, `Every_state_has_its_list_text_detail_text_and_icon_of_section_3_and_12_7` and `A_game_that_could_not_be_fully_read_is_in_Needs_you_and_is_not_counted_as_backed_up` sit beside it)
- **Why it matters:** APP-03, T-07-15. `GameState.From` is total over every verdict, root presence and save folder state, so the list, the detail pane, the band and the counts cannot disagree, and a value Core adds later fails the theory. Current is the only state that counts as backed up; Unknown and Attention are counted in words. A game that was not fully read reads "Not fully checked", sits in "Needs you" with the changed games and is not counted (G6). A game that cannot be checked sits in "Can't check right now", not in "Needs you". Nothing says "verified" or "protected" (OD16).

### BHV-UI-116 — A path error and a layout verdict come before the root and the verdict
- **Test:** `GameStateTests.A_path_error_is_Attention_with_every_verdict_every_layout_and_every_root` (App tests; the overlap, unchecked-layout and offline-root theories sit beside it)
- **Why it matters:** APP-03, G7, G8, T-07-15. The order is path error, overlap, layout unknown, root offline or missing, root not chosen, then the verdict. A save folder whose path does not work on this PC reads "Needs attention", never "No saves yet", and wins over a layout that could not be checked; an overlap names its relation and both paths; an offline or missing backup folder keeps the last backup time seen in this session.

### BHV-UI-117 — A partial backup names the number of files it missed when the archive says it
- **Test:** `GameStateTests.A_partial_backup_names_the_number_of_files_it_missed_only_when_the_archive_says_it` (App tests)
- **Why it matters:** APP-03, G16. "Last backup was incomplete · 3 files couldn't be read", the singular for one file, and no number for a v1 archive or an archive whose manifest could not be read, because a number the archive does not hold would be invented.

### BHV-UI-118 — Before a backup folder is chosen a game with save data reads Never backed up
- **Test:** `GameStateTests.Before_a_backup_folder_is_chosen_a_game_with_save_data_reads_Never_backed_up` (App tests)
- **Why it matters:** APP-03, PA-16. With no backup folder configured nothing can be compared; a game with saves reads "Never backed up" and a game without reads "No saves yet", not "Can't check right now".

### BHV-UI-119 — The detail pane shows one computed note, and unreadable paths win
- **Test:** `GameStateTests.The_note_about_unreadable_paths_wins_over_unusually_large_and_names_five_then_counts_the_rest` (App tests)
- **Why it matters:** APP-03, G9, G13, BHV-UI-058. Paths that could not be read replace "unusually large", at most five are named ("a, b, c, d, e, and 2 more"), names outside ASCII stay intact and a single path has its own sentence. The note the player typed is cut from v2.0 (G13).
