---
type: behavior
description: "How the v2 app keeps its machine-level preferences in settings.json (every entry optional, an invalid entry falling back alone, an unparsable file never written, unknown entries surviving a save, an atomic write) and how its rotated file log writes (levels, whole lines from many threads, 1 MB rotation, five files, never an error into the caller)"
last_verified: 2026-12-17
status: stable
applies_to: v2
sources:
  - .planning/phases/07-app-shell/07-04-PLAN.md
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/07-app-shell/07-04-SUMMARY.md
---

# Settings and log

Entries for `SettingsStore` (APP-09, OD2, OD23, BHV-SETTINGS-001 to 009) and `FileLog` (APP-10, BHV-LOG-001 to 007). Both are Core logic over `IFileOperations` with nothing wired yet: the App builds them in plan 07-12 from the unwrapped file operations and the same `AppLocations` the engine gets. The tests hold the behaviour and this page maps each ID to its test and does not restate the assertions.

`settings.json` sits in the local data folder and holds three things the user could not otherwise get back after a restart: `windowState` (`left`, `top`, `width`, `height`, `maximized`, `lastGame`), `lastCatalog` and `logLevel`. It never holds the backup folder, which stays in the catalog (OD2), and a setting never chooses which catalog loads: `lastCatalog` is only a "Reopen" offer. The file is read strictly (no comments, no trailing commas) and written without comments, so a hand-written file that the app cannot read is reported and left alone and not repaired (OD23). A file that cannot be read at all, for example because an editor holds it, counts as unparsable too: what cannot be read must not be written over. A UTF-8 byte order mark is accepted, because some editors write one.

Valid values: `left` and `top` between -100000 and 100000, `width` and `height` between 1 and 100000, `maximized` a boolean, `lastGame` and `lastCatalog` non-blank text, `logLevel` one of `error`, `warning`, `info`, `debug` (any letter case on reading, lower case on writing). A window needs all four of its numbers; with one missing or invalid there is no window placement and the window opens where it always does.

### BHV-SETTINGS-001 — A missing file, an empty object and unknown entries give the defaults
- **Test:** `SettingsStoreTests.A_missing_file_an_empty_object_and_unknown_entries_give_the_defaults` (Core tests, five cases: no file, `{}`, only unknown entries, an empty `windowState`, a file with a byte order mark)
- **Test:** `SettingsStoreTests.A_complete_file_loads_every_entry` (Core tests)
- **Why it matters:** APP-09. Every entry is optional, so a first start, a hand-trimmed file and a file from a later version all load without a message.

### BHV-SETTINGS-002 — An invalid entry falls back to its default alone and is named
- **Test:** `SettingsStoreTests.An_invalid_entry_falls_back_alone_and_is_named` (Core tests, seventeen cases: a wrong type, a zero or negative size, a number that is not finite or out of range, a blank text, an unknown level name, a `windowState` that is not an object)
- **Test:** `SettingsStoreTests.Two_invalid_entries_are_both_named_and_the_rest_is_kept` (Core tests)
- **Why it matters:** APP-09, T-07-10. One wrong value never costs the user the rest of the file. The load names the entry, never the value, so the App can log it at warning level without echoing a path.

### BHV-SETTINGS-003 — A file that does not parse is reported and never written
- **Test:** `SettingsStoreTests.A_file_that_does_not_parse_is_reported_and_stays_byte_identical` (Core tests, eleven cases: truncated JSON, zero bytes, an array, `null`, a number, a line comment, a block comment, a trailing comma or a repeated entry at the top and inside `windowState`)
- **Why it matters:** APP-09, T-07-11, review R-03. The file may be open in the user's editor. `LoadAsync` reports it as unparsable and `SaveAsync` returns false with the bytes and the folder untouched, so the App can say so once and carry on with the defaults. A repeated entry counts as "does not parse" because the reader would throw at the first look at it, and the app did not start any more.

### BHV-SETTINGS-004 — Entries the app does not know survive a save with their values and their order
- **Test:** `SettingsStoreTests.Unknown_entries_survive_a_save_with_their_values_and_their_order` (Core tests, at the top level and inside `windowState`)
- **Test:** `SettingsStoreTests.A_value_that_is_null_removes_its_entry_and_keeps_the_unknown_ones` (Core tests)
- **Test:** `SettingsStoreTests.A_save_of_nothing_into_a_file_without_unknown_entries_drops_the_window_entry` (Core tests)
- **Why it matters:** APP-09. A save re-reads the file and sets only its own entries, so an entry a later version wrote is not lost when an older one saves. A null window, game or catalog removes its entry, and `windowState` goes only when nothing else is in it.

### BHV-SETTINGS-005 — Saving the same data twice gives byte-identical files
- **Test:** `SettingsStoreTests.Saving_and_loading_gives_equal_data_and_saving_twice_gives_equal_bytes` (Core tests)
- **Why it matters:** APP-09. A save that changes nothing changes no byte, so a settings file under version control or a backup tool is not touched for nothing. The file is written with two-space indentation, line feeds and a final line feed.

### BHV-SETTINGS-006 — Two saves started together end with the later one, complete
- **Test:** `SettingsStoreTests.Twenty_saves_started_together_end_with_the_last_one_complete_and_no_temp_file_behind` (Core tests)
- **Why it matters:** APP-09. Saves run one after the other in the order they started, so the user's last window state wins and no hidden temp file is left in the folder.

### BHV-SETTINGS-007 — Values at the limits are valid and values beside them are not
- **Test:** `SettingsStoreTests.A_size_at_the_limit_is_valid_and_one_beside_it_is_not` (Core tests, a width or height of 1 and of 100000 against 0, 0.5 and 100000.5)
- **Test:** `SettingsStoreTests.A_negative_position_is_valid_and_one_out_of_range_is_not` (Core tests, a window left of the main monitor against one out of range)
- **Test:** `SettingsStoreTests.A_window_that_is_not_finite_is_not_saved_as_a_number_the_next_load_would_reject` (Core tests)
- **Why it matters:** APP-09. A monitor left of the main one gives a negative position, so a negative number is valid. A save never writes a window the next load would reject, which would otherwise show a warning at every start.

### BHV-SETTINGS-008 — The first save creates the data folder and the file holds no comment and no backup folder
- **Test:** `SettingsStoreTests.The_first_save_creates_the_data_folder_and_writes_no_comment_and_no_backup_folder` (Core tests)
- **Why it matters:** APP-09, OD2, OD23. The file is documented as comment-free and the backup folder stays in the catalog.

### BHV-SETTINGS-009 — An error or a crash at any counted call leaves the old file or the new one, always parsable
- **Test:** `SettingsStoreTests.An_error_or_a_crash_at_every_counted_call_of_a_save_leaves_the_old_or_the_new_file_always_parsable` (Core tests, with and without an old file; the fault harness runs an I/O error and a crash after each of the three counted calls)
- **Why it matters:** APP-09, CONT-08. A save is a hidden temp file and a rename, so a power cut or a full disk cannot leave half a file. After an I/O error the hidden file is deleted again.

## The file log

`FileLog` writes `savegamebunker.log` in the `logs` folder next to `settings.json`. A line is a UTC timestamp, the level and the message, for example `2026-12-17T10:00:00.000Z warning ...`. `Write` returns at once and chains the append onto one task, so the order of calls is the order in the file; `FlushAsync` waits for what is queued. The file passes 1 MB, is renamed to `savegamebunker-<yyyyMMddTHHmmssfff>.log` and a new one starts; five files are kept with the active one, and only files of that name pattern are ever deleted. The App passes the unwrapped file operations, so a crash test never counts a log append. A message carries paths, game ids, counts and error codes only (T-07-13).

### BHV-LOG-001 — A line is a UTC timestamp, a level and a message, and one entry is one line
- **Test:** `FileLogTests.A_line_is_a_utc_timestamp_a_level_and_a_message_and_line_breaks_become_spaces` (Core tests; line breaks, tabs, a bell and U+2028 become spaces)
- **Why it matters:** APP-10, T-07-12. A game name with a line break cannot forge a second entry in a file people share.

### BHV-LOG-002 — The log writes the chosen level and the levels above it, and a change applies to the next entry
- **Test:** `FileLogTests.A_level_lets_through_itself_and_the_levels_above_and_a_change_applies_to_the_next_entry` (Core tests)
- **Test:** `FileLogTests.An_entry_below_the_level_creates_no_folder_and_no_file` (Core tests)
- **Why it matters:** APP-10. The default is info; the level comes from `logLevel` in the settings, and an entry the level drops costs no disk access.

### BHV-LOG-003 — Lines written from many threads are whole and keep each thread's order, also across a rotation
- **Test:** `FileLogTests.Eight_threads_write_whole_lines_each_in_its_own_order_across_a_rotation` (Core tests; eight threads with 200 entries of 1500 characters, so the run passes 1 MB)
- **Why it matters:** APP-10. The queue threads and the UI thread all log. The test reads every file back in order and checks the count, the shape of each line and the order per thread.

### BHV-LOG-004 — Passing 1 MB rotates, and five files are kept with the active one, the newest
- **Test:** `FileLogTests.Passing_one_megabyte_rotates_and_seven_rotations_leave_the_active_file_and_the_four_newest` (Core tests)
- **Why it matters:** APP-10, PA-08, T-07-14. A log that grows without end fills the user's disk. After seven rotations the entries of the first three are gone and the rest are in order and complete.

### BHV-LOG-005 — Two rotations inside one second get two names
- **Test:** `FileLogTests.Two_rotations_inside_one_second_get_two_names_and_lose_nothing` (Core tests; the same millisecond gives the plain name and then `-1`)
- **Why it matters:** APP-10. `PublishNewAsync` fails on an existing name; a counter after the highest one of that stamp keeps the order of the names the order of the rotations.

### BHV-LOG-006 — A log that cannot be written never throws, and the next entry after the cause is gone is written
- **Test:** `FileLogTests.A_folder_that_cannot_be_created_never_throws_and_the_next_entry_after_the_cause_is_gone_is_written` (Core tests)
- **Test:** `FileLogTests.A_log_file_that_cannot_be_opened_never_throws_and_the_next_entry_after_the_cause_is_gone_is_written` (Core tests; a folder in the place of the file stops the open on every platform, as a lock does on Windows)
- **Test:** `FileLogTests.A_full_disk_loses_that_entry_only` (Core tests)
- **Why it matters:** APP-10. A log must never stop the work it describes. The entry is lost, `FlushAsync` still completes, and the log forgets what it knew of the folder and the file size, so it recovers by itself.

### BHV-LOG-007 — A file the log did not write is never deleted
- **Test:** `FileLogTests.A_file_the_log_did_not_write_is_never_deleted` (Core tests; names that look alike but do not match the pattern, through seven rotations)
- **Why it matters:** APP-10. The folder is the one About opens, so the user may put notes or an old log in it. Only the exact rotation pattern is pruned.

### BHV-LOG-010 — The log folder can be created before the first entry
- **Test:** `FileLogTests.The_log_folder_is_created_without_an_entry_so_it_can_be_opened_before_the_first_one` (Core tests)
- **Why it matters:** APP-10. The folder is created with the first entry that passes the level, so at the Error level it may not exist when About or the Settings menu opens it. `EnsureFolderAsync` makes it without writing a line, never throws, and leaves the next entry to try again when the folder could not be made.

### BHV-LOG-008 — The log holds ids, paths, counts and codes, never content or a sentence of the app
- **Test:** `CrashReportTests.The_start_names_the_version_and_the_games_list_and_counts_what_it_loaded` (App tests)
- **Test:** `CrashReportTests.One_backup_and_one_failure_on_the_real_engine_leave_lines_with_ids_paths_and_codes_and_no_content_and_no_sentence` (App tests; reads the log file back)
- **Why it matters:** APP-10. A run leaves a line for the start (version and games list), the load (counts), the recovery step, each operation (kind, number, how long) and each game (id, the type of the outcome and, for a failure, its error code, its arguments and the code beneath). A file's content, a user's name beyond what a path holds and any sentence of Strings.resx never reach it; the details of an unexpected exception are the one place a message of the failure is written, at the Error level.

### BHV-LOG-009 — The level decides what is kept
- **Test:** `CrashReportTests.The_level_decides_what_is_kept_Debug_adds_the_phases_and_Error_keeps_the_failure_only` (App tests)
- **Why it matters:** APP-10. At Debug the phases of an operation and the check of every game appear too; at Error only the failure is left. The check of every game is Debug as a whole, so a quiet run is not a log of sweeps.
