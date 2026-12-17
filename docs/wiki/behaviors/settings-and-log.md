---
type: behavior
description: "How the v2 app keeps its machine-level preferences in settings.json: every entry optional, an invalid entry falling back alone, an unparsable file never written, unknown entries surviving a save, and an atomic write"
last_verified: 2026-12-17
status: stable
applies_to: v2
sources:
  - .planning/phases/07-app-shell/07-04-PLAN.md
  - .planning/MILESTONE-CONTEXT.md
  - 64b7e6b
---

# Settings and log

Entries for `SettingsStore` (APP-09, OD2, OD23) and, from the second task of plan 07-04, the file log (APP-10). Both are Core logic over `IFileOperations` with nothing wired yet: the App builds them in plan 07-12 from the unwrapped file operations and the same `AppLocations` the engine gets. The tests hold the behaviour and this page maps each ID to its test and does not restate the assertions.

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
- **Test:** `SettingsStoreTests.A_file_that_does_not_parse_is_reported_and_stays_byte_identical` (Core tests, nine cases: truncated JSON, zero bytes, an array, `null`, a number, a line comment, a block comment, a trailing comma at the top and inside `windowState`)
- **Why it matters:** APP-09, T-07-11, review R-03. The file may be open in the user's editor. `LoadAsync` reports it as unparsable and `SaveAsync` returns false with the bytes and the folder untouched, so the App can say so once and carry on with the defaults.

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
