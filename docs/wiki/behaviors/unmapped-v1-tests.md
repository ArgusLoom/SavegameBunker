---
type: index
description: "Every v1.0.2 test that was not ported, with the reason and where its knowledge now lives"
last_verified: 2026-12-09
status: stable
applies_to: v1
---

# Unmapped v1 tests

Every test method (`[Fact]` or `[Theory]`) at tag `v1.0.2` is either named in a **Ported from** line of a
behaviour entry or listed on this page, so that nothing is lost silently. The wiki lint checks this in both
directions: a key that is named in a **Ported from** line and listed here is a double claim, and a section
marked `Status: ingested` must account for every method of its class.

There is one section per test class. A section starts as `Status: pending` and becomes `Status: ingested` once the
plan that owns the class has ported or listed every method. A pending section is a warning until the
exit gate, an error after it.

Rows have the columns `Test`, `Count`, `Reason` and `Knowledge now in`:

- `Test` is `` `Class.Method` ``, or `` `Class.*` `` for a whole class that gets one reason. A `Class.*` row carries the
  class's method count in `Count` (the lint compares it with the `v1.0.2` inventory) and is the only row of
  its section; the class then has no **Ported from** key.
- `Reason` starts with one of `impl-detail:` (the test pins an implementation detail, say which),
  `leaf-copy` (a helper that Phase 2 copies unchanged), `vm-structure` (view-model wiring that the
  rebuild replaces) or `duplicate:` (another test already holds the behaviour, name it).
- `Knowledge now in` holds a relative link to the page or a behaviour ID. A `leaf-copy` row may instead say
  `Phase 2 leaf copy (ARCH-07)`.

The list of keys comes from `scripts/inventory-v1-tests.ps1`; the counts below are its output at `v1.0.2`.

## AboutDialogViewModelTests

Status: ingested
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `AboutDialogViewModelTests.*` | 3 | duplicate: BHV-UI-052 (the user guide link reports success and failure inside About and passes the UI language) | BHV-UI-052 |

## AddGameDialogViewModelTests

Status: ingested
Methods at v1.0.2: 37

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `AddGameDialogViewModelTests.A_later_display_name_edit_re_derives_the_id_after_a_verbatim_pick` | 1 | duplicate: BHV-UI-038 (a later Name edit derives the id again) | BHV-UI-038 |
| `AddGameDialogViewModelTests.A_name_that_slugifies_to_nothing_shows_the_unusable_name_message_and_disables_add` | 1 | duplicate: BHV-UI-039 (an unusable name shows the add-a-letter message and disables Add) | BHV-UI-039, BHV-IDS-004 |
| `AddGameDialogViewModelTests.A_name_whose_derived_id_collides_shows_the_similar_name_message_and_disables_add` | 1 | duplicate: BHV-UI-039 (a colliding id shows the similar-name message and disables Add) | BHV-UI-039 |
| `AddGameDialogViewModelTests.A_picked_suggestions_id_colliding_with_an_existing_one_case_insensitively_disables_add` | 1 | duplicate: BHV-UI-038 (a stored id already in the list, ignoring case, keeps Add disabled with the similar-name message) | BHV-UI-038, BHV-UI-039 |
| `AddGameDialogViewModelTests.A_picked_suggestions_id_containing_invalid_characters_disables_add` | 1 | duplicate: BHV-UI-038 (an unsafe stored id keeps Add disabled with the unusable-name message) | BHV-UI-038, BHV-UI-039, BHV-IDS-004 |
| `AddGameDialogViewModelTests.A_stale_resolve_does_not_overwrite_a_newer_result` | 1 | duplicate: BHV-UI-040 (only the newest edit's result is shown) | BHV-UI-040 |
| `AddGameDialogViewModelTests.A_suggestion_with_a_blank_stored_id_falls_back_to_deriving_one_from_its_display_name` | 1 | duplicate: BHV-UI-038 (a blank stored id gets one derived from the display name) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Blank_display_name_leaves_the_message_empty_rather_than_showing_an_error` | 1 | duplicate: BHV-UI-039 (nothing is said while the name is empty) | BHV-UI-039 |
| `AddGameDialogViewModelTests.Browse_puts_the_picked_folder_in_as_a_template` | 1 | duplicate: BHV-UI-041 (a picked folder is written as a path template) | BHV-UI-041 |
| `AddGameDialogViewModelTests.BuildResult_after_picking_a_suggestion_carries_the_tables_stored_id` | 1 | duplicate: BHV-UI-038 (the game that is built carries the table's stored id) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Collision_check_ignores_case_matching_the_loaders_duplicate_id_check` | 1 | duplicate: BHV-UI-039 (the collision check ignores letter case like the catalog loader) | BHV-UI-039, BHV-CATALOG-009 |
| `AddGameDialogViewModelTests.Editing_display_name_after_a_shared_pick_clears_the_message` | 1 | duplicate: BHV-UI-042 (the note disappears when the Name is edited) | BHV-UI-042 |
| `AddGameDialogViewModelTests.Editing_save_folder_after_a_shared_pick_clears_the_message` | 1 | duplicate: BHV-UI-042 (the note disappears when the Save Folder is edited) | BHV-UI-042 |
| `AddGameDialogViewModelTests.Fresh_view_model_has_add_disabled` | 1 | duplicate: BHV-UI-037 (Add is disabled until a usable name and a save folder exist) | BHV-UI-037, BHV-UI-039 |
| `AddGameDialogViewModelTests.Fresh_view_model_has_an_empty_shared_template_message` | 1 | duplicate: BHV-UI-042 (a fresh dialog shows no shared-folder note) | BHV-UI-042 |
| `AddGameDialogViewModelTests.Non_colliding_name_clears_the_message_and_enables_add_once_every_field_is_filled` | 1 | duplicate: BHV-UI-039 (a usable name clears the message and enables Add once every field is filled) | BHV-UI-039 |
| `AddGameDialogViewModelTests.Picking_a_suggestion_uses_its_stored_id_verbatim_not_a_freshly_derived_one` | 1 | duplicate: BHV-UI-038 (a taken suggestion keeps the table's stored id) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Picking_a_suggestion_whose_template_is_not_shared_leaves_the_message_empty` | 1 | duplicate: BHV-UI-042 (an unshared template gives no note) | BHV-UI-042, BHV-SCAN-011 |
| `AddGameDialogViewModelTests.Picking_a_suggestion_whose_template_is_shared_sets_a_message_naming_the_other_count` | 1 | duplicate: BHV-UI-042 (the note names how many other known games share the template, and Add stays enabled) | BHV-UI-042, BHV-SCAN-011 |
| `AddGameDialogViewModelTests.Picking_the_same_shared_suggestion_twice_in_a_row_leaves_the_message_set` | 1 | duplicate: BHV-UI-042 (taking the same shared suggestion again leaves the note set) | BHV-UI-042 |
| `AddGameDialogViewModelTests.Prefilling_save_folder_leaves_the_display_name_empty` | 1 | duplicate: BHV-UI-037 (a dropped folder fills the save-folder field and leaves the name empty) | BHV-UI-037, BHV-UI-029 |
| `AddGameDialogViewModelTests.Resolve_shows_checking_while_in_flight` | 1 | duplicate: BHV-UI-040 (the field's status reads Checking... while the check runs) | BHV-UI-040 |
| `AddGameDialogViewModelTests.Resolving_a_missing_folder_reports_it_does_not_exist_yet_and_add_stays_available` | 1 | duplicate: BHV-UI-040 (a missing folder reads Folder does not exist yet and Add stays available) | BHV-UI-040 |
| `AddGameDialogViewModelTests.Resolving_a_template_the_resolver_rejects_reports_its_error_and_add_stays_available` | 1 | duplicate: BHV-UI-040 (an unresolvable template shows its problem and Add stays available) | BHV-UI-040 |
| `AddGameDialogViewModelTests.Resolving_an_existing_folder_reports_file_count_and_size` | 1 | duplicate: BHV-UI-040 (an existing folder reads its file count and size) | BHV-UI-040 |
| `AddGameDialogViewModelTests.Setting_display_name_derives_the_id` | 1 | duplicate: BHV-UI-039 (the id is derived from the name) | BHV-UI-039, BHV-IDS-001 |
| `AddGameDialogViewModelTests.SharedTemplateSentence_pluralises_for_more_than_one_other_entry` | 1 | duplicate: BHV-UI-042 (the plural note for several other entries) | BHV-UI-042 |
| `AddGameDialogViewModelTests.SharedTemplateSentence_uses_the_singular_for_exactly_one_other_entry` | 1 | duplicate: BHV-UI-042 (the singular note for exactly one other entry) | BHV-UI-042 |
| `AddGameDialogViewModelTests.Typing_a_second_exact_name_still_replaces_a_folder_an_earlier_suggestion_filled` | 1 | duplicate: BHV-UI-038 (a folder filled by an earlier suggestion is replaced by the next exact match) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Typing_a_substring_does_not_fill_the_save_folder` | 1 | duplicate: BHV-UI-038 (a substring is not an exact match and fills nothing) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Typing_an_exact_alias_fills_the_official_name_and_save_folder` | 1 | duplicate: BHV-UI-038 (an exact alias fills name, save folder and stored id) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Typing_an_exact_name_leaves_a_save_folder_the_user_supplied_alone` | 1 | duplicate: BHV-UI-038 (typing never replaces a folder the user typed or browsed to) | BHV-UI-038 |
| `AddGameDialogViewModelTests.Wiki_button_applies_an_exact_hit_instead_of_opening_the_browser` | 1 | duplicate: BHV-UI-043 (an exact match fills the form and opens no browser) | BHV-UI-043 |
| `AddGameDialogViewModelTests.Wiki_button_still_applies_an_exact_hit_over_a_user_supplied_folder` | 1 | duplicate: BHV-UI-043 (the button replaces a user-supplied folder with an exact match) | BHV-UI-043 |
| `AddGameDialogViewModelTests.Wiki_search_escapes_spaces_in_the_typed_name` | 1 | duplicate: BHV-UI-043 (the search address escapes spaces in the name) | BHV-UI-043 |
| `AddGameDialogViewModelTests.Wiki_search_is_disabled_when_the_name_is_blank` | 1 | duplicate: BHV-UI-043 (the PCGamingWiki button is disabled while the name is blank) | BHV-UI-043 |
| `AddGameDialogViewModelTests.Wiki_search_opens_the_escaped_pcgw_search_url_for_the_typed_name` | 1 | duplicate: BHV-UI-043 (the browser opens the PCGamingWiki search for the typed name) | BHV-UI-043 |

## AddGameFlowTests

Status: ingested
Methods at v1.0.2: 1

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `AddGameFlowTests.*` | 1 | duplicate: BHV-CATALOG-019 (a game built by the Add Game dialog survives save and reload with template and backup folder) | BHV-CATALOG-019, BHV-UI-037 |

## BackupComparerTests

Status: ingested
Methods at v1.0.2: 18

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## BackupServiceTests

Status: ingested
Methods at v1.0.2: 79

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `BackupServiceTests.DescribeVerificationFailure_returns_null_when_the_archive_matches_its_source` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_entry_count_difference_after_a_file_is_added` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_byte_counts_after_a_source_file_grows` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_reports_an_unreadable_archive_without_throwing` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.Backup_one_name_below_the_rename_retry_limit_still_succeeds_as_the_last_suffix` | 1 | impl-detail: v1 collision suffix limit (`MaxRenameRetries = 100`); the contract holds that a collision never loses an archive (BHV-BACKUP-022), not the number of tries | [Archive naming](../concepts/archive-naming.md) |
| `BackupServiceTests.Backup_at_the_rename_retry_limit_reports_the_limit_not_a_generic_disk_error` | 1 | impl-detail: v1 collision suffix limit (`MaxRenameRetries = 100`) and the wording of its failure; knowledge in concepts/archive-naming.md | [Archive naming](../concepts/archive-naming.md) |

## BulkBackupCoordinatorTests

Status: ingested
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `BulkBackupCoordinatorTests.BackupAsync_collects_a_failed_game_and_continues_with_the_rest` | 1 | duplicate: BHV-STATUS-037 (a failed game is collected and the run goes on) | BHV-STATUS-037, BHV-UI-009 |
| `BulkBackupCoordinatorTests.BackupAsync_collects_the_message_of_a_game_whose_backup_succeeded_with_a_warning` | 1 | duplicate: BHV-UI-009 (a warning of a successful game is kept for the closing message (commit 30d8634)) | BHV-UI-009, BHV-BACKUP-009 |
| `BulkBackupCoordinatorTests.BackupAsync_releases_every_target_and_calls_onFinished_once_after_the_loop` | 1 | duplicate: BHV-UI-002 (every target row is released and the closing callback runs once) | BHV-UI-002, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `BulkBackupCoordinatorTests.BackupAsync_reports_each_game_before_writing_its_archive` | 1 | duplicate: BHV-UI-020 (the progress names each game before its archive is written) | BHV-UI-020 |
| `BulkBackupCoordinatorTests.BackupAsync_resets_targets_to_checking_and_reports_the_start_before_claiming_any_row` | 1 | vm-structure: claim order: targets reset and the start reported before any row is claimed | BHV-UI-020, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `BulkBackupCoordinatorTests.BackupAsync_routes_every_loop_row_write_through_onUi` | 1 | vm-structure: every row write of the loop goes through the UI-thread callback | [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md) |
| `BulkBackupCoordinatorTests.BackupAsync_still_releases_and_calls_onFinished_when_the_loop_throws` | 1 | vm-structure: an escaping exception still releases every row and clears byte progress (commit be8169b) | [Busy gating](../pitfalls/ui-busy-gating.md) |
| `BulkBackupCoordinatorTests.BackupAsync_with_no_targets_returns_null_and_touches_nothing` | 1 | vm-structure: no targets: nothing starts or finishes | BHV-UI-009 |
| `BulkBackupCoordinatorTests.RestoreAsync_counts_a_game_without_an_ordinary_backup_as_failed_and_continues` | 1 | duplicate: BHV-UI-011 (a game without an ordinary backup fails and the run goes on) | BHV-UI-011, BHV-STATUS-039 |
| `BulkBackupCoordinatorTests.RestoreAsync_reports_each_item_in_order_and_releases_every_target` | 1 | duplicate: BHV-UI-011 (games are restored in order, each reported, every target released) | BHV-UI-011, BHV-UI-020 |
| `BulkBackupCoordinatorTests.RestoreAsync_still_clears_step_display_and_calls_onFinished_when_the_loop_throws` | 1 | vm-structure: an escaping exception still clears step display and releases every row (commit be8169b) | [Busy gating](../pitfalls/ui-busy-gating.md) |
| `BulkBackupCoordinatorTests.RestoreAsync_with_no_targets_returns_null_and_touches_nothing` | 1 | vm-structure: no targets: nothing starts or finishes | BHV-UI-011 |

## BulkRunRulesTests

Status: ingested
Methods at v1.0.2: 10

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## CatalogSessionTests

Status: ingested
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `CatalogSessionTests.A_successful_write_updates_this_sessions_own_stamp_so_its_next_write_does_not_self_refuse` | 1 | duplicate: BHV-UI-060 (the window's own write does not make its next write look foreign) | BHV-UI-060, BHV-CATALOG-023 |
| `CatalogSessionTests.Add_games_is_refused_after_a_fatal_reload_instead_of_overwriting_the_file_with_stale_data` | 1 | duplicate: BHV-UI-060 (after a failed re-read an add is refused and the file stays byte for byte) | BHV-UI-060, BHV-CATALOG-005 |
| `CatalogSessionTests.Add_games_is_refused_when_another_process_wrote_the_file_since_this_session_loaded_it` | 1 | duplicate: BHV-UI-060 (a file changed on disk since the load refuses the write) | BHV-UI-060, BHV-CATALOG-022 |
| `CatalogSessionTests.Adding_an_id_already_in_the_catalog_is_refused_and_writes_nothing` | 1 | duplicate: BHV-UI-060 (a taken id is refused by name and nothing is written) | BHV-UI-060 |
| `CatalogSessionTests.Change_backup_root_is_refused_after_a_fatal_reload` | 1 | duplicate: BHV-UI-060 (after a failed re-read a backup-folder change is refused) | BHV-UI-060 |
| `CatalogSessionTests.Change_save_folder_is_refused_after_a_fatal_reload` | 1 | duplicate: BHV-UI-060 (after a failed re-read a save-folder change is refused) | BHV-UI-060 |
| `CatalogSessionTests.Overlapping_writes_from_one_session_both_succeed` | 1 | duplicate: BHV-UI-060 (two edits started together both succeed in turn) | BHV-UI-060, BHV-CATALOG-029 |
| `CatalogSessionTests.Reload_of_a_malformed_file_keeps_the_previously_loaded_catalog` | 1 | duplicate: BHV-UI-060 (a failed re-read keeps the games loaded earlier) | BHV-UI-060, BHV-UI-026 |

## ChangeSaveFolderDialogViewModelTests

Status: ingested
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ChangeSaveFolderDialogViewModelTests.A_blank_path_disables_confirm` | 1 | duplicate: BHV-UI-047 (a blank field disables Update folder) | BHV-UI-047 |
| `ChangeSaveFolderDialogViewModelTests.A_folder_that_does_not_exist_yet_reports_it_but_never_blocks_confirm` | 1 | duplicate: BHV-UI-040 (a folder that does not exist yet is reported and never blocks) | BHV-UI-040, BHV-UI-047 |
| `ChangeSaveFolderDialogViewModelTests.An_existing_folder_reports_file_count_and_size` | 1 | duplicate: BHV-UI-040 (an existing folder reads its file count and size) | BHV-UI-040 |
| `ChangeSaveFolderDialogViewModelTests.Browse_puts_the_picked_folder_in_as_a_template` | 1 | duplicate: BHV-UI-041 (a picked folder is written as a path template) | BHV-UI-041 |
| `ChangeSaveFolderDialogViewModelTests.Confirm_is_enabled_as_soon_as_the_dialog_opens_pre_filled` | 1 | duplicate: BHV-UI-047 (Update folder is enabled while the field is not blank) | BHV-UI-047 |
| `ChangeSaveFolderDialogViewModelTests.Resolve_shows_checking_while_in_flight` | 1 | duplicate: BHV-UI-040 (the status reads Checking... while the check runs) | BHV-UI-040 |
| `ChangeSaveFolderDialogViewModelTests.The_dialog_opens_pre_filled_with_the_rows_current_template` | 1 | duplicate: BHV-UI-047 (the field holds the row's current template) | BHV-UI-047 |
| `ChangeSaveFolderDialogViewModelTests.The_title_names_the_game` | 1 | duplicate: BHV-UI-047 (the title reads Change Save Folder with the game's name) | BHV-UI-047 |

## CrashReportTests

Status: ingested
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `CrashReportTests.A_failure_with_an_empty_message_still_produces_a_readable_report` | 1 | duplicate: BHV-UI-057 (an empty message falls back to "No further detail was given.") | BHV-UI-057 |
| `CrashReportTests.A_null_failure_is_rejected_rather_than_reported` | 1 | impl-detail: argument guard of the pure report builder; no user-visible outcome | BHV-UI-057 |
| `CrashReportTests.A_wrapped_failure_reports_the_innermost_message_not_the_generic_wrapper` | 1 | duplicate: BHV-UI-057 (the innermost message, not the wrapper's) | BHV-UI-057 |
| `CrashReportTests.The_report_carries_the_failures_own_message` | 1 | duplicate: BHV-UI-057 (the failure's own message is shown) | BHV-UI-057 |
| `CrashReportTests.The_report_names_what_was_happening` | 1 | duplicate: BHV-UI-057 (the report names what the app was doing) | BHV-UI-057 |
| `CrashReportTests.The_report_never_dumps_a_stack_frame` | 1 | duplicate: BHV-UI-061 (no stack frame in the report) | BHV-UI-061 |
| `CrashReportTests.The_report_says_the_application_is_still_running` | 1 | duplicate: BHV-UI-057 (the report says SavegameBunker is still running) | BHV-UI-057 |
| `CrashReportTests.The_report_uses_no_implementation_vocabulary` | 1 | duplicate: BHV-UI-061 (no exception type name, "null" or "dispatcher" in the report) | BHV-UI-061 |

## DirectoryWalkTests

Status: ingested
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `DirectoryWalkTests.A_fault_that_is_not_a_filesystem_fault_still_propagates` | 1 | impl-detail: the guard swallows only filesystem faults and lets a programming error through; no driver-visible outcome | BHV-STATUS-024 |
| `DirectoryWalkTests.A_healthy_listing_passes_through_without_reporting_a_fault` | 1 | impl-detail: DirectoryWalk.GuardListing passes a healthy listing through; the observable effect is a fully readable folder with no skipped path | BHV-STATUS-029 |
| `DirectoryWalkTests.A_listing_that_fails_midway_yields_what_it_had_and_reports_the_fault_once` | 1 | impl-detail: DirectoryWalk.GuardListing, the MoveNext guard that ends one failing listing and reports it once; the observable effect is a skipped path next to the readable totals | BHV-STATUS-024 |

## DriveHintsTests

Status: ingested
Methods at v1.0.2: 11

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `DriveHintsTests.*` | 11 | leaf-copy | Phase 2 leaf copy (ARCH-07); [Destination is the user's choice](../invariants/destination-is-the-users-choice.md) |

## DropFolderTests

Status: ingested
Methods at v1.0.2: 6

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `DropFolderTests.A_file_is_rejected` | 1 | duplicate: BHV-UI-029 (a dropped file is refused) | BHV-UI-029 |
| `DropFolderTests.A_missing_path_is_rejected` | 1 | duplicate: BHV-UI-029 (a dropped path that does not exist is refused) | BHV-UI-029 |
| `DropFolderTests.A_null_array_is_rejected` | 1 | duplicate: BHV-UI-029 (a payload with no file list is refused) | BHV-UI-029 |
| `DropFolderTests.An_empty_array_is_rejected` | 1 | duplicate: BHV-UI-029 (an empty payload is refused) | BHV-UI-029 |
| `DropFolderTests.One_existing_directory_is_accepted` | 1 | duplicate: BHV-UI-029 (exactly one existing folder is accepted by a drop) | BHV-UI-029 |
| `DropFolderTests.Two_directories_are_rejected` | 1 | duplicate: BHV-UI-029 (several dropped items get the no-drop cursor) | BHV-UI-029 |

## ElapsedFormatTests

Status: ingested
Methods at v1.0.2: 15

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ElapsedFormatTests.*` | 15 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-050 |

## GameCatalogTests

Status: ingested
Methods at v1.0.2: 31

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `GameCatalogTests.Shipped_games_json_is_the_same_empty_seed_template_a_fresh_run_would_write` | 1 | impl-detail: compares the build-output file `src/SavegameBunker/games.json` byte for byte with v1's seed template constant; no driver-visible outcome, and the Acceptance project holds no reference to the app source | [Catalog load](catalog-load.md) |

## GameRowViewModelTests

Status: ingested
Methods at v1.0.2: 23

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `GameRowViewModelTests.A_row_at_exactly_fifty_megabytes_reports_a_large_backup` | 1 | duplicate: BHV-UI-019 (50 MB and above shows the determinate byte bar) | BHV-UI-019 |
| `GameRowViewModelTests.A_row_at_the_idle_zero_total_does_not_report_a_large_backup` | 1 | duplicate: BHV-UI-019 (an idle row with total 0 shows no byte bar) | BHV-UI-019 |
| `GameRowViewModelTests.A_row_one_byte_below_fifty_megabytes_does_not_report_a_large_backup` | 1 | duplicate: BHV-UI-019 (below 50 MB shows the spinning ring) | BHV-UI-019 |
| `GameRowViewModelTests.ApplyStatus_found_not_oversized_leaves_the_sentence_blank_with_no_colour` | 1 | duplicate: BHV-UI-016 (a found, normal-size folder shows no note) | BHV-UI-016, BHV-UI-058 |
| `GameRowViewModelTests.ApplyStatus_found_oversized_with_skipped_paths_shows_the_skipped_sentence` | 1 | duplicate: BHV-UI-058 (the unreadable-paths note replaces the oversized note) | BHV-UI-058 |
| `GameRowViewModelTests.ApplyStatus_found_with_skipped_paths_names_them_with_warning_colour` | 1 | duplicate: BHV-UI-058 (the unreadable-paths note as a warning) | BHV-UI-058, BHV-UI-016 |
| `GameRowViewModelTests.ApplyStatus_no_saves_with_skipped_paths_names_them_instead_of_no_saves_yet` | 1 | duplicate: BHV-UI-058 (the unreadable-paths note replaces No saves yet and Files shows 0) | BHV-UI-058 |
| `GameRowViewModelTests.ApplyStatus_oversized_found_reports_the_unusually_large_sentence_with_warning_colour` | 1 | duplicate: BHV-UI-016 (the unusually-large note as a warning) | BHV-UI-016 |
| `GameRowViewModelTests.ApplyStatus_path_error_reports_the_cant_find_sentence_with_error_colour` | 1 | duplicate: BHV-UI-016 (an unresolvable template gives Can't find this game's save folder. in the error colour) | BHV-UI-016 |
| `GameRowViewModelTests.ApplyStatus_skipped_paths_sentence_keeps_non_ascii_names_intact` | 1 | duplicate: BHV-UI-058 (names outside ASCII stay intact) | BHV-UI-058 |
| `GameRowViewModelTests.ApplyStatus_skipped_paths_sentence_names_five_and_counts_the_rest` | 1 | duplicate: BHV-UI-058 (five names, then and {n} more) | BHV-UI-058, BHV-STATUS-028 |
| `GameRowViewModelTests.Applying_a_second_comparison_replaces_the_first_cleanly` | 1 | vm-structure: a later verdict replaces the earlier one with no leftover | BHV-UI-017 |
| `GameRowViewModelTests.Backup_folder_not_available_shows_the_unavailable_text_with_no_newest_backup_and_error_colour` | 1 | duplicate: BHV-UI-017 (Backup folder unavailable in the error colour) | BHV-UI-017, BHV-STATUS-001 |
| `GameRowViewModelTests.Checking_shows_the_checking_text_and_no_newest_backup_with_no_colour` | 1 | duplicate: BHV-UI-017 (Checking... with no newest backup and no colour) | BHV-UI-017 |
| `GameRowViewModelTests.Each_new_property_raises_PropertyChanged_when_its_value_changes` | 1 | vm-structure: verdict properties raise their change notifications | BHV-UI-017 |
| `GameRowViewModelTests.IsSelected_defaults_to_false_and_round_trips_through_both_values` | 1 | vm-structure: tick property default and round trip | BHV-UI-013, [Read-only grid bindings](../pitfalls/ui-readonly-grid-bindings.md) |
| `GameRowViewModelTests.IsSelected_raises_PropertyChanged_when_it_changes` | 1 | vm-structure: tick property raises its change notification | BHV-UI-013, [Read-only grid bindings](../pitfalls/ui-readonly-grid-bindings.md) |
| `GameRowViewModelTests.Never_backed_up_shows_the_never_backed_up_text_with_no_newest_backup_as_a_warning` | 1 | duplicate: BHV-UI-017 (Never backed up as a warning with no time) | BHV-UI-017, BHV-STATUS-007 |
| `GameRowViewModelTests.No_save_data_with_a_backup_shows_the_restore_available_text_and_the_backup_timestamp` | 1 | duplicate: BHV-UI-017 (No save data right now, you can still restore, with the backup time) | BHV-UI-017, BHV-STATUS-009 |
| `GameRowViewModelTests.No_save_data_with_no_backup_shows_the_nothing_backed_up_text` | 1 | duplicate: BHV-UI-017 (No save data yet) | BHV-UI-017, BHV-STATUS-008 |
| `GameRowViewModelTests.Saves_changed_since_backup_shows_the_elapsed_phrase_and_warning_colour` | 1 | duplicate: BHV-UI-017 (the saves-changed verdict names the unbacked play time as a warning) | BHV-UI-017, BHV-STATUS-006 |
| `GameRowViewModelTests.Setting_BackupBytesTotal_raises_PropertyChanged_for_IsLargeBackup` | 1 | vm-structure: large-backup flag raises its change notification with the byte total | BHV-UI-019 |
| `GameRowViewModelTests.Up_to_date_shows_the_up_to_date_text_and_the_archive_timestamp_with_no_colour` | 1 | duplicate: BHV-UI-017 (Up to date with the archive time and no colour) | BHV-UI-017 |

## HelpPathTests

Status: ingested
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `HelpPathTests.*` | 8 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-052 |

## IdSlugTests

Status: ingested
Methods at v1.0.2: 7

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## KnownGamesCatalogTests

Status: ingested
Methods at v1.0.2: 20

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `KnownGamesCatalogTests.*` | 20 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-038, BHV-SCAN-001 |

## KnownGamesScannerTests

Status: ingested
Methods at v1.0.2: 22

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelBulkTests

Status: ingested
Methods at v1.0.2: 30

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelBulkTests.A_single_row_backup_rescans_only_that_row` | 1 | duplicate: BHV-UI-001 (a row backup checks that row's verdict again and leaves the others) | BHV-UI-001 |
| `MainViewModelBulkTests.About_command_opens_the_about_dialog` | 1 | duplicate: BHV-UI-051 (About opens the About window) | BHV-UI-051 |
| `MainViewModelBulkTests.An_older_sweep_still_settles_the_rows_a_newer_single_row_scan_did_not_touch` | 1 | impl-detail: per-row scan token: a newer scan of one row does not strand the others on Checking... | BHV-UI-026, [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md) |
| `MainViewModelBulkTests.Back_up_selected_writes_an_archive_for_exactly_the_checked_games` | 1 | duplicate: BHV-UI-010 (exactly the ticked games are backed up) | BHV-UI-010, BHV-STATUS-034 |
| `MainViewModelBulkTests.BackupSelected_backs_up_a_checked_row_even_when_it_is_already_up_to_date` | 1 | duplicate: BHV-UI-010 (a ticked game is backed up whatever its verdict) | BHV-UI-010, BHV-STATUS-034 |
| `MainViewModelBulkTests.BackupSelected_backs_up_a_row_hidden_by_the_active_search_filter` | 1 | duplicate: BHV-UI-010 (a ticked game that the search hides is backed up) | BHV-UI-010, BHV-UI-014 |
| `MainViewModelBulkTests.BackupSelected_cannot_execute_with_zero_rows_checked` | 1 | duplicate: BHV-UI-010 (the button exists only while a tick exists) | BHV-UI-010, BHV-UI-012 |
| `MainViewModelBulkTests.BackupSelected_clears_its_progress_state_before_reporting_its_outcome` | 1 | duplicate: BHV-UI-020 (the progress panel is gone before the outcome message appears) | BHV-UI-020 |
| `MainViewModelBulkTests.BackupSelected_command_raises_CanExecuteChanged_when_a_rows_IsSelected_flips` | 1 | vm-structure: the command re-queries when a row's tick flips | [Busy gating](../pitfalls/ui-busy-gating.md), BHV-UI-010 |
| `MainViewModelBulkTests.BackupSelected_excludes_an_already_busy_checked_row_from_its_target_list` | 1 | duplicate: BHV-STATUS-034 (a ticked game that is busy is left out) | BHV-STATUS-034, BHV-UI-002 |
| `MainViewModelBulkTests.BackupSelected_leaves_the_selection_exactly_as_it_was_before_the_run` | 1 | duplicate: BHV-UI-010 (the ticks are kept after the run) | BHV-UI-010 |
| `MainViewModelBulkTests.BackupSelected_processes_checked_games_in_Games_order_sequentially` | 1 | duplicate: BHV-UI-009 (games run one after another in list order) | BHV-UI-009, BHV-UI-010 |
| `MainViewModelBulkTests.BackupSelected_writes_exactly_one_archive_for_a_row_also_in_the_changed_set` | 1 | duplicate: BHV-UI-010 (a game that is ticked and changed gets one archive) | BHV-UI-010, BHV-STATUS-034 |
| `MainViewModelBulkTests.Bulk_backup_failure_dialog_names_why_each_game_failed` | 1 | duplicate: BHV-UI-009 (the failure dialog gives the reason per game) | BHV-UI-009, BHV-STATUS-037 |
| `MainViewModelBulkTests.Bulk_backup_success_dialog_carries_each_games_incompleteness_warning` | 1 | duplicate: BHV-UI-009 (the warning of a game that succeeded with an incomplete archive is part of the closing message) | BHV-UI-009, BHV-BACKUP-009 |
| `MainViewModelBulkTests.Bulk_button_labels_count_every_ticked_game_including_ones_the_search_hides` | 1 | duplicate: BHV-UI-010 (the button labels carry the count of every ticked game, including hidden ones) | BHV-UI-010, BHV-UI-011 |
| `MainViewModelBulkTests.Confirmations_name_their_action_on_the_confirming_button` | 1 | duplicate: BHV-UI-055 (the confirming button is named for the act) | BHV-UI-055 |
| `MainViewModelBulkTests.Restore_selected_cannot_execute_with_zero_rows_checked` | 1 | duplicate: BHV-UI-011 (the button exists only while a tick exists) | BHV-UI-011, BHV-UI-012 |
| `MainViewModelBulkTests.Restore_selected_continues_after_a_declined_confirm` | 1 | duplicate: BHV-UI-011 (a declined game is skipped and the run goes on) | BHV-UI-011, BHV-STATUS-040 |
| `MainViewModelBulkTests.Restore_selected_excludes_a_checked_row_that_is_already_busy` | 1 | duplicate: BHV-STATUS-034 (a ticked game that is busy is left out) | BHV-STATUS-034, BHV-UI-002 |
| `MainViewModelBulkTests.Restore_selected_fails_a_game_that_has_only_safety_archives` | 1 | duplicate: BHV-UI-011 (a game with only a safety copy fails with No restorable backup) | BHV-UI-011 |
| `MainViewModelBulkTests.Restore_selected_failure_dialog_names_why_each_game_failed` | 1 | duplicate: BHV-UI-011 (the failure dialog gives the reason per game) | BHV-UI-011, BHV-STATUS-037 |
| `MainViewModelBulkTests.Restore_selected_leaves_the_selection_untouched` | 1 | duplicate: BHV-UI-011 (the ticks are kept after the run) | BHV-UI-011 |
| `MainViewModelBulkTests.Restore_selected_restores_a_row_hidden_by_the_active_search_filter` | 1 | duplicate: BHV-UI-011 (a ticked game that the search hides is restored and stays ticked) | BHV-UI-011, BHV-UI-014 |
| `MainViewModelBulkTests.Restore_selected_restores_exactly_the_checked_games_from_newest_ordinary_archive` | 1 | duplicate: BHV-UI-011 (each ticked game is restored from its newest ordinary backup without a picker, asking before each) | BHV-UI-011 |
| `MainViewModelBulkTests.Restore_selected_runs_for_an_up_to_date_checked_row` | 1 | duplicate: BHV-UI-011 (a ticked game is restored whatever its verdict) | BHV-UI-011 |
| `MainViewModelBulkTests.Restore_selected_skips_pre_restore_archives_when_picking_newest` | 1 | duplicate: BHV-UI-011 (a safety copy is never the newest backup picked) | BHV-UI-011, BHV-BACKUP-101 |
| `MainViewModelBulkTests.Restore_selected_with_a_declined_game_does_not_claim_all_were_restored` | 1 | duplicate: BHV-STATUS-040 (a declined game is named and never reported as all restored) | BHV-STATUS-040, BHV-UI-011 |
| `MainViewModelBulkTests.Restore_selected_without_a_backup_folder_reports_an_error_and_never_prompts_for_one` | 1 | duplicate: BHV-UI-011 (an unset backup folder is an error and never a folder prompt) | BHV-UI-011 |
| `MainViewModelBulkTests.The_first_backup_into_a_missing_backup_folder_rescans_every_row` | 1 | duplicate: BHV-UI-003 (the first backup into a new folder checks every row again) | BHV-UI-003 |

## MainViewModelBusyTests

Status: ingested
Methods at v1.0.2: 25

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelBusyTests.A_non_matching_search_against_a_non_empty_catalog_shows_the_zero_match_empty_state` | 1 | duplicate: BHV-UI-015 (games with no match show the No matches found state) | BHV-UI-015 |
| `MainViewModelBusyTests.A_row_hidden_by_the_active_filter_is_still_counted_by_the_existing_safety_gates` | 1 | duplicate: BHV-UI-014 (hidden games still count for busy, checking and bulk-target gates) | BHV-UI-014, BHV-UI-012 |
| `MainViewModelBusyTests.A_row_is_left_idle_after_its_backup_finishes` | 1 | duplicate: BHV-UI-019 (no busy state, step or byte progress stays visible after a backup ends) | BHV-UI-019 |
| `MainViewModelBusyTests.A_second_backup_click_on_the_same_row_before_the_first_settles_is_ignored` | 1 | duplicate: BHV-UI-002 (a second click on a busy row is ignored and writes one archive) | BHV-UI-002, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `MainViewModelBusyTests.A_selection_made_before_filtering_survives_being_hidden_and_reappears_once_the_filter_clears` | 1 | duplicate: BHV-UI-013 (a game ticked before filtering stays ticked while hidden and after the filter clears) | BHV-UI-013, BHV-UI-014 |
| `MainViewModelBusyTests.A_single_game_backup_marks_only_its_own_row_busy` | 1 | duplicate: BHV-UI-002 (only the backed-up row goes busy; other rows stay available) | BHV-UI-002, BHV-UI-019 |
| `MainViewModelBusyTests.A_substring_search_narrows_the_view_to_the_matching_row_case_insensitively` | 1 | duplicate: BHV-UI-014 (a substring narrows the list ignoring case) | BHV-UI-014 |
| `MainViewModelBusyTests.An_empty_catalog_always_shows_the_zero_games_empty_state_regardless_of_search_text` | 1 | duplicate: BHV-UI-015 (no games shows the No games yet state whatever the search text) | BHV-UI-015 |
| `MainViewModelBusyTests.An_empty_catalog_leaves_SelectedCount_at_zero_and_HasAnySelected_false_with_no_exception` | 1 | vm-structure: tick count is zero and any-ticked false for an empty list | BHV-UI-013 |
| `MainViewModelBusyTests.An_empty_search_leaves_every_row_visible_after_refresh` | 1 | duplicate: BHV-UI-014 (an empty search shows every game) | BHV-UI-014 |
| `MainViewModelBusyTests.Bulk_backup_clears_its_progress_state_before_reporting_its_outcome` | 1 | duplicate: BHV-UI-020 (the progress panel is gone before the outcome; row byte reports arrive late on the thread pool) | BHV-UI-020, [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md) |
| `MainViewModelBusyTests.Bulk_backup_marks_every_target_row_busy_for_the_whole_run` | 1 | duplicate: BHV-UI-002 (every target row is busy for the whole run and released after it) | BHV-UI-002, BHV-UI-020, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `MainViewModelBusyTests.Checking_one_row_updates_SelectedCount_and_HasAnySelected_without_affecting_the_other_row` | 1 | vm-structure: tick count and any-ticked flag follow a row's tick | BHV-UI-013, BHV-UI-010 |
| `MainViewModelBusyTests.Clearing_the_search_restores_every_row` | 1 | duplicate: BHV-UI-014 (clearing the search shows every game again) | BHV-UI-014 |
| `MainViewModelBusyTests.HasNoVisibleGames_reads_correctly_within_the_same_notification_that_adds_the_first_row` | 1 | vm-structure: empty-state flag is correct inside the notification that adds the first row | BHV-UI-015 |
| `MainViewModelBusyTests.HeaderCheckState_changes_are_observable_the_moment_any_rows_IsSelected_changes` | 1 | vm-structure: the header state raises its change notification when any row's tick changes | BHV-UI-013, [Read-only grid bindings](../pitfalls/ui-readonly-grid-bindings.md) |
| `MainViewModelBusyTests.HeaderCheckState_is_false_never_null_for_an_empty_catalog` | 1 | duplicate: BHV-UI-013 (the header box is empty when no game is visible) | BHV-UI-013 |
| `MainViewModelBusyTests.HeaderCheckState_reads_the_three_states_over_the_current_catalog` | 1 | duplicate: BHV-UI-013 (the header box is ticked, empty or mixed by the visible games) | BHV-UI-013 |
| `MainViewModelBusyTests.Header_select_all_and_clear_all_act_only_on_the_currently_visible_row_when_filtered` | 1 | duplicate: BHV-UI-013 (the header box never touches a game the search hides) | BHV-UI-013 |
| `MainViewModelBusyTests.Re_running_the_same_filter_twice_produces_the_identical_visible_set_both_times` | 1 | vm-structure: filtering is idempotent: the same text gives the same visible set | BHV-UI-014 |
| `MainViewModelBusyTests.Refresh_and_change_backup_folder_are_gated_while_a_bulk_run_is_in_flight` | 1 | duplicate: BHV-UI-012 (Refresh and Backup folder are disabled during a bulk run) | BHV-UI-012 |
| `MainViewModelBusyTests.Selection_survives_a_refresh_that_rebuilds_every_row` | 1 | duplicate: BHV-UI-013 (a Refresh keeps the ticks of the games that remain) | BHV-UI-013, BHV-UI-026, [Read-only grid bindings](../pitfalls/ui-readonly-grid-bindings.md) |
| `MainViewModelBusyTests.Selection_survives_change_save_folder_replacing_the_row` | 1 | duplicate: BHV-UI-013 (changing a game's save folder keeps its tick) | BHV-UI-013, BHV-UI-007 |
| `MainViewModelBusyTests.Toggling_the_header_selects_or_clears_every_row_depending_on_its_current_state` | 1 | duplicate: BHV-UI-013 (the header box ticks every visible game or clears them all) | BHV-UI-013 |
| `MainViewModelBusyTests.Two_overlapping_row_backups_keep_the_window_gated_until_the_last_one_finishes` | 1 | duplicate: BHV-UI-002 (two rows may back up together and the window stays gated until the last one ends) | BHV-UI-002, BHV-UI-012, [Busy gating](../pitfalls/ui-busy-gating.md) |

## MainViewModelGuardPinTests

Status: ingested
Methods at v1.0.2: 6

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelGuardPinTests.A_refresh_of_an_empty_catalog_settles_with_no_row_checking_and_the_load_message` | 1 | duplicate: BHV-UI-025 (an empty list leaves no row checking and reads No games yet.) | BHV-UI-025, BHV-UI-026 |
| `MainViewModelGuardPinTests.Bulk_backup_resets_targets_to_checking_and_raises_the_counters_before_claiming_any_row` | 1 | vm-structure: claim order: targets reset to Checking... and counters raised before any row is claimed | BHV-UI-020, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `MainViewModelGuardPinTests.Bulk_commands_on_an_empty_catalog_do_nothing_and_never_prompt` | 1 | duplicate: BHV-UI-009 (an empty list starts nothing and prompts for nothing) | BHV-UI-009, BHV-UI-010 |
| `MainViewModelGuardPinTests.Bulk_restore_confirms_each_game_in_Games_order` | 1 | duplicate: BHV-UI-011 (one question per game in list order) | BHV-UI-011 |
| `MainViewModelGuardPinTests.Bulk_restore_resets_targets_and_switches_to_the_restore_sentence_before_claiming_any_row` | 1 | duplicate: BHV-UI-020 (the panel switches to the restore sentence before any row is claimed) | BHV-UI-020, BHV-UI-011 |
| `MainViewModelGuardPinTests.Mid_bulk_backup_every_target_is_checking_and_busy_and_nothing_else_can_start` | 1 | duplicate: BHV-UI-002 (mid-run every target is checking and busy and nothing else can start) | BHV-UI-002, BHV-UI-012, [Busy gating](../pitfalls/ui-busy-gating.md) |

## MainViewModelRestoreTests

Status: ingested
Methods at v1.0.2: 46

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelRestoreTests.A_completed_backup_leaves_every_row_back_at_the_checking_text` | 1 | duplicate: BHV-UI-001 (a finished backup puts the row back to Checking... before it settles) | BHV-UI-001 |
| `MainViewModelRestoreTests.A_configured_but_missing_backup_folder_settles_every_row_on_the_unavailable_verdict` | 1 | duplicate: BHV-UI-017 (a missing backup folder settles every row on Backup folder unavailable) | BHV-UI-017, BHV-STATUS-001 |
| `MainViewModelRestoreTests.A_configured_existing_backup_with_an_archive_settles_on_a_definite_verdict_with_a_populated_newest_backup_text` | 1 | duplicate: BHV-UI-017 (the verdict Up to date with the newest backup's time) | BHV-UI-017 |
| `MainViewModelRestoreTests.A_failed_remove_write_leaves_the_row_and_the_catalog_file` | 1 | duplicate: BHV-UI-008 (a failed write keeps the row and the file) | BHV-UI-008, BHV-UI-060 |
| `MainViewModelRestoreTests.A_failed_save_folder_write_rolls_the_row_back_to_its_previous_template` | 1 | duplicate: BHV-UI-007 (a failed write leaves the row and the file as they were) | BHV-UI-007, BHV-UI-060 |
| `MainViewModelRestoreTests.A_failing_game_does_not_stop_the_run_and_the_summary_names_it` | 1 | duplicate: BHV-STATUS-037 (a failed game does not stop the run and the closing message names it) | BHV-STATUS-037, BHV-UI-009 |
| `MainViewModelRestoreTests.A_run_of_exactly_one_qualifying_game_reports_the_single_game_sentence` | 1 | duplicate: BHV-STATUS-035 (a run of one game says Backed up {0}.) | BHV-STATUS-035, BHV-UI-009 |
| `MainViewModelRestoreTests.A_run_of_more_than_one_qualifying_game_reports_the_all_n_sentence` | 1 | duplicate: BHV-STATUS-036 (a run of several games says Backed up all {0} games.) | BHV-STATUS-036, BHV-UI-009 |
| `MainViewModelRestoreTests.A_second_restore_click_on_the_same_row_before_the_first_settles_is_ignored` | 1 | duplicate: BHV-UI-002 (a second click on a busy row is ignored: one confirmation, one safety archive) | BHV-UI-002 |
| `MainViewModelRestoreTests.An_empty_catalog_completes_construction_and_a_refresh_without_throwing` | 1 | duplicate: BHV-UI-025 (an empty list reads No games yet. and Refresh works on it) | BHV-UI-025, BHV-UI-015 |
| `MainViewModelRestoreTests.An_existing_backup_folder_with_no_archives_for_the_game_settles_on_never_backed_up` | 1 | duplicate: BHV-UI-017 (no archive for the game gives Never backed up with no time) | BHV-UI-017, BHV-STATUS-007 |
| `MainViewModelRestoreTests.An_unset_backup_folder_settles_every_row_on_the_unavailable_verdict` | 1 | duplicate: BHV-UI-017 (an unset backup folder settles every row on Backup folder unavailable) | BHV-UI-017, BHV-STATUS-001 |
| `MainViewModelRestoreTests.Bulk_backup_cannot_execute_while_a_row_is_busy_in_restore_preflight` | 1 | duplicate: BHV-UI-012 (Back up all changed is disabled while a row is busy in a restore) | BHV-UI-012, BHV-UI-002 |
| `MainViewModelRestoreTests.Bulk_backup_cannot_execute_while_a_single_row_backup_is_running` | 1 | duplicate: BHV-UI-012 (Back up all changed is disabled while a row backup runs) | BHV-UI-012, BHV-UI-002 |
| `MainViewModelRestoreTests.Bulk_backup_cannot_execute_while_any_row_is_still_checking` | 1 | duplicate: BHV-UI-009 (Back up all changed is disabled while a verdict is Checking...) | BHV-UI-009, BHV-UI-012 |
| `MainViewModelRestoreTests.Bulk_backup_excludes_a_row_already_busy_from_its_own_target_list` | 1 | duplicate: BHV-STATUS-033 (a busy row is left out of the bulk target list) | BHV-STATUS-033, BHV-UI-002 |
| `MainViewModelRestoreTests.Bulk_backup_selects_exactly_the_changed_and_never_backed_up_rows` | 1 | duplicate: BHV-UI-009 (only changed and never-backed-up games are backed up) | BHV-UI-009, BHV-STATUS-032 |
| `MainViewModelRestoreTests.Cancelling_the_change_save_folder_dialog_writes_nothing_and_reports_nothing` | 1 | duplicate: BHV-UI-007 (cancelling writes nothing and says nothing) | BHV-UI-007 |
| `MainViewModelRestoreTests.Cancelling_the_picker_writes_nothing_takes_no_safety_backup_and_reports_cancellation` | 1 | duplicate: BHV-UI-004 (cancelling the picker writes nothing, asks nothing and reads Restore cancelled.) | BHV-UI-004 |
| `MainViewModelRestoreTests.Changing_the_backup_root_re_sweeps_every_row` | 1 | duplicate: BHV-UI-027 (every row's verdict is recomputed against the new folder) | BHV-UI-027 |
| `MainViewModelRestoreTests.Confirming_a_new_save_folder_writes_it_through_CatalogSession_and_leaves_id_and_name_untouched` | 1 | duplicate: BHV-UI-007 (only the template changes; id and name stay) | BHV-UI-007, BHV-UI-047 |
| `MainViewModelRestoreTests.Confirming_remove_drops_only_that_entry_and_keeps_the_other_game_persisted` | 1 | duplicate: BHV-UI-008 (only that game is removed and the other stays persisted) | BHV-UI-008 |
| `MainViewModelRestoreTests.Confirming_remove_drops_the_row_and_catalog_entry_and_leaves_saves_and_backups_on_disk` | 1 | duplicate: BHV-UI-008 (the row and entry go, saves and backups stay on disk) | BHV-UI-008 |
| `MainViewModelRestoreTests.Declining_confirmation_leaves_the_save_directory_unchanged_and_removes_the_safety_archive` | 1 | duplicate: BHV-UI-050 (declining ends the restore with the save folder unchanged; v1 also removed its safety archive, replaced by OD13 and OD15) | BHV-UI-050, BHV-RESTORE-006 |
| `MainViewModelRestoreTests.Declining_remove_writes_nothing_and_leaves_the_row` | 1 | duplicate: BHV-UI-008 (declining writes nothing and keeps the row) | BHV-UI-008 |
| `MainViewModelRestoreTests.IsRestoreRunning_gates_Refresh_and_ChangeBackupRoot_and_resets_after_completion` | 1 | duplicate: BHV-UI-012 (Refresh and Backup folder are disabled during a restore and enabled again after it) | BHV-UI-012 |
| `MainViewModelRestoreTests.No_backups_for_the_game_reports_a_distinct_error_and_never_opens_the_picker` | 1 | duplicate: BHV-UI-005 (No backups found for {0}. is a named error and no picker opens) | BHV-UI-005 |
| `MainViewModelRestoreTests.No_current_saves_paragraph_and_newer_saves_warning_never_co_occur` | 1 | duplicate: BHV-UI-050 (the no-saves line and the newer-saves warning never appear together) | BHV-UI-050 |
| `MainViewModelRestoreTests.Nothing_to_back_up_case_uses_the_extension_sentence_and_still_completes` | 1 | duplicate: BHV-UI-050 (the no current saves line replaces the safety line and the restore still completes) | BHV-UI-050, BHV-RESTORE-010 |
| `MainViewModelRestoreTests.Opening_the_save_folder_for_a_row_with_an_unresolvable_template_reports_the_game_cells_own_sentence` | 1 | duplicate: BHV-UI-006 (an unresolvable template gives Can't find this game's save folder.) | BHV-UI-006 |
| `MainViewModelRestoreTests.Plain_confirmation_names_game_timestamp_save_dir_and_safety_backup_with_no_warning` | 1 | duplicate: BHV-UI-050 (plain wording names game, time, save folder and the safety line, with no warning and no n of m) | BHV-UI-050 |
| `MainViewModelRestoreTests.Refresh_and_change_backup_root_cannot_execute_while_a_row_is_busy_in_restore_preflight` | 1 | duplicate: BHV-UI-012 (Refresh and Backup folder are disabled while a row is busy) | BHV-UI-012 |
| `MainViewModelRestoreTests.Removing_a_selected_game_clears_it_from_the_selection` | 1 | duplicate: BHV-UI-008 (a removed game's tick goes with it) | BHV-UI-008, BHV-UI-013 |
| `MainViewModelRestoreTests.Restoring_an_older_archive_reports_SavesChangedSinceBackup_not_UpToDate_and_a_fresh_backup_clears_it` | 1 | duplicate: BHV-UI-004 (after restoring an older archive the row reads changed since the backup, and a fresh backup clears it) | BHV-UI-004, BHV-STATUS-015 |
| `MainViewModelRestoreTests.Restoring_resets_every_rows_verdict_to_checking_before_it_settles_again` | 1 | duplicate: BHV-UI-004 (the verdict returns to Checking... after a restore) | BHV-UI-004 |
| `MainViewModelRestoreTests.Restoring_with_a_backup_on_disk_and_confirmation_accepted_completes_the_restore` | 1 | duplicate: BHV-UI-004 (restore from the row ends with Restored {0} from the backup you picked, without the archive path; v1 also left a safety archive) | BHV-UI-004, BHV-RESTORE-001, BHV-RESTORE-003 |
| `MainViewModelRestoreTests.Setting_row_IsBusy_raises_CanExecuteChanged_on_the_row_Backup_and_Restore_commands` | 1 | vm-structure: a row's Back up and Restore commands re-query when its busy flag flips | [Busy gating](../pitfalls/ui-busy-gating.md), BHV-UI-002 |
| `MainViewModelRestoreTests.Setting_row_IsBusy_raises_CanExecuteChanged_on_the_toolbar_commands` | 1 | vm-structure: toolbar commands re-query their enabled state when a row's busy flag flips | [Busy gating](../pitfalls/ui-busy-gating.md), BHV-UI-012 |
| `MainViewModelRestoreTests.StartStatusScan_runs_again_after_a_successful_restore` | 1 | duplicate: BHV-UI-004 (after a restore the row's verdict is checked again) | BHV-UI-004 |
| `MainViewModelRestoreTests.Status_sweep_reports_folder_not_available_for_an_unlistable_game_folder_not_never_backed_up` | 1 | duplicate: BHV-UI-017 (an unreadable archive folder gives the verdict Backup folder unavailable, never Never backed up) | BHV-UI-017, BHV-STATUS-001, BHV-BACKUP-033 |
| `MainViewModelRestoreTests.The_restore_picker_is_given_a_delete_action_that_removes_exactly_that_archive` | 1 | duplicate: BHV-UI-049 (the picker's delete removes exactly that archive file) | BHV-UI-049 |
| `MainViewModelRestoreTests.Unlistable_backup_folder_reports_unavailable_not_no_backups` | 1 | duplicate: BHV-UI-005 (an unreadable archive folder reads isn't available right now, never No backups found) | BHV-UI-005, BHV-BACKUP-033 |
| `MainViewModelRestoreTests.Unreachable_backup_root_reports_a_distinct_error_naming_it_and_never_opens_the_picker` | 1 | duplicate: BHV-UI-005 (an unreachable backup folder is a named error and no picker opens) | BHV-UI-005, BHV-BACKUP-017 |
| `MainViewModelRestoreTests.Unset_backup_root_reports_a_distinct_error_and_never_opens_the_picker_or_folder_dialog` | 1 | duplicate: BHV-UI-004 (an unset backup folder is a named error: no picker and no folder prompt) | BHV-UI-004, BHV-UI-005 |
| `MainViewModelRestoreTests.Warning_case_confirmation_includes_the_elapsed_warning_paragraph` | 1 | duplicate: BHV-UI-050 (the newer-saves warning paragraph) | BHV-UI-050 |
| `MainViewModelRestoreTests.With_no_qualifying_row_the_bulk_action_is_hidden_not_just_disabled` | 1 | duplicate: BHV-UI-009 (the button is absent, not just disabled, while no game qualifies) | BHV-UI-009, BHV-UI-012 |

## MainViewModelRowListTests

Status: ingested
Methods at v1.0.2: 10

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelRowListTests.A_checked_row_stays_checked_after_an_add_repositions_it` | 1 | duplicate: BHV-UI-013 (a ticked row keeps its tick when an add moves it) | BHV-UI-013 |
| `MainViewModelRowListTests.A_scan_that_adds_several_games_places_each_at_its_own_sorted_position` | 1 | duplicate: BHV-UI-046 (each scanned game lands at its own name-order position) | BHV-UI-046 |
| `MainViewModelRowListTests.Adding_a_game_whose_name_sorts_first_puts_its_row_at_index_zero` | 1 | duplicate: BHV-UI-037 (a new row appears in name order) | BHV-UI-037 |
| `MainViewModelRowListTests.Adding_a_game_whose_name_sorts_last_puts_its_row_at_the_end` | 1 | duplicate: BHV-UI-037 (a new row appears in name order) | BHV-UI-037 |
| `MainViewModelRowListTests.Adding_a_game_whose_name_ties_only_by_letter_case_puts_the_new_row_after_it` | 1 | duplicate: BHV-UI-037 (a name equal but for case puts the new row after) | BHV-UI-037, BHV-CATALOG-017 |
| `MainViewModelRowListTests.Adding_a_game_whose_name_ties_puts_the_new_row_after_the_existing_one` | 1 | duplicate: BHV-UI-037 (an equal name puts the new row after the existing one) | BHV-UI-037, BHV-CATALOG-016 |
| `MainViewModelRowListTests.Change_save_folder_repairs_the_row_it_was_opened_from_when_on_screen_order_differs_from_the_catalog` | 1 | duplicate: BHV-UI-007 (the row whose menu was used is the one updated, even when screen order differs from file order) | BHV-UI-007 |
| `MainViewModelRowListTests.Dropping_a_folder_opens_add_game_with_that_path_and_does_not_guess_a_name` | 1 | duplicate: BHV-UI-029 (a dropped folder opens Add game with that path and no guessed name) | BHV-UI-029, BHV-UI-037 |
| `MainViewModelRowListTests.Refresh_over_an_unsorted_file_still_shows_the_rows_in_file_order` | 1 | duplicate: BHV-UI-026 (rows follow the file's own order after a Refresh) | BHV-UI-026, BHV-CATALOG-020 |
| `MainViewModelRowListTests.Toolbar_add_game_still_opens_the_dialog_without_a_prefilled_folder` | 1 | duplicate: BHV-UI-037 (the toolbar Add game opens with no prefilled folder) | BHV-UI-037 |

## MainViewModelStartupHealthTests

Status: ingested
Methods at v1.0.2: 4

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelStartupHealthTests.*` | 4 | duplicate: BHV-UI-025 (unreachable backup folder reported at startup; quiet when unset, seeded or fatal) | BHV-UI-025 |

## MainViewModelStatusLineTests

Status: ingested
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelStatusLineTests.A_rows_restore_step_text_is_empty_until_a_restore_reports_one` | 1 | duplicate: BHV-UI-019 (a row shows no restore step until a restore reports one) | BHV-UI-019 |
| `MainViewModelStatusLineTests.A_stale_recompute_cannot_overwrite_a_newer_ones_result` | 1 | impl-detail: generation counter so an older space-hint computation cannot overwrite a newer one | BHV-UI-021, [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md) |
| `MainViewModelStatusLineTests.An_unreadable_backup_root_leaves_the_free_space_segment_absent_and_nothing_errors` | 1 | duplicate: BHV-UI-021 (an unreadable folder shows no free figure and no error) | BHV-UI-021, BHV-BACKUP-117 |
| `MainViewModelStatusLineTests.Both_bulk_commands_still_run_when_the_needed_total_exceeds_the_free_figure` | 1 | duplicate: BHV-UI-021 (the hint never blocks or refuses a backup) | BHV-UI-021 |
| `MainViewModelStatusLineTests.Recomputing_the_advisory_never_opens_the_folder_picker` | 1 | duplicate: BHV-UI-021 (the hint never prompts for a folder) | BHV-UI-021 |
| `MainViewModelStatusLineTests.Recomputing_twice_around_a_completed_backup_never_carries_a_figure_between_runs` | 1 | duplicate: BHV-UI-021 (no figure is carried between runs) | BHV-UI-021 |
| `MainViewModelStatusLineTests.With_a_readable_root_the_three_segments_name_the_free_figure_and_each_actions_own_total` | 1 | duplicate: BHV-UI-021 (needed totals and free space segments) | BHV-UI-021, BHV-BACKUP-115 |
| `MainViewModelStatusLineTests.With_all_three_advisory_segments_absent_the_line_is_exactly_the_status_message` | 1 | duplicate: BHV-UI-021 (with no segment the line is exactly the message) | BHV-UI-021 |
| `MainViewModelStatusLineTests.With_no_backup_root_the_free_space_segment_is_absent_and_nothing_errors` | 1 | duplicate: BHV-UI-021 (an unset folder shows no free figure and no error) | BHV-UI-021, BHV-BACKUP-119 |
| `MainViewModelStatusLineTests.With_nothing_selected_and_nothing_changed_the_two_action_segments_are_absent` | 1 | duplicate: BHV-UI-021 (the needed segments are absent without ticks or changed games) | BHV-UI-021 |
| `MainViewModelStatusLineTests.With_only_the_free_space_segment_present_the_line_contains_no_slash` | 1 | duplicate: BHV-UI-021 (a lone free-space segment has no slash) | BHV-UI-021 |
| `MainViewModelStatusLineTests.With_status_message_and_all_three_segments_present_the_line_reads_needed_then_free` | 1 | duplicate: BHV-UI-021 (message, then needed segments, then free space, joined by slashes) | BHV-UI-021 |

## MainViewModelTests

Status: ingested
Methods at v1.0.2: 34

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `MainViewModelTests.A_backup_folder_with_non_ascii_characters_round_trips_through_the_catalog` | 1 | duplicate: BHV-UI-059 (a picked folder with non-ASCII characters round-trips with forward slashes) | BHV-UI-059 |
| `MainViewModelTests.A_cancelled_first_backup_folder_prompt_reports_a_visible_message` | 1 | duplicate: BHV-UI-003 (cancelling shows Backup cancelled and no dialog) | BHV-UI-003 |
| `MainViewModelTests.A_cancelled_first_backup_folder_prompt_writes_nothing` | 1 | duplicate: BHV-UI-003 (cancelling the first-backup folder pick writes no archive, no file and no error) | BHV-UI-003 |
| `MainViewModelTests.A_chosen_backup_folder_is_honoured_exactly_as_picked_whatever_detection_returned` | 1 | duplicate: BHV-UI-059 (the folder is stored as picked whatever detection suggested) | BHV-UI-059 |
| `MainViewModelTests.A_colliding_id_is_refused_by_name_while_the_rest_of_the_selection_is_still_added` | 1 | duplicate: BHV-UI-046 (a pick whose id is taken is refused by name while the rest is added) | BHV-UI-046 |
| `MainViewModelTests.A_failed_write_rolls_back_every_accepted_entry` | 1 | duplicate: BHV-UI-046 (a failed write leaves no half-added rows) | BHV-UI-046 |
| `MainViewModelTests.A_selection_where_every_id_collides_writes_nothing` | 1 | duplicate: BHV-UI-046 (when every pick is refused nothing is written) | BHV-UI-046 |
| `MainViewModelTests.A_whitespace_backup_root_opens_the_picker_like_an_absent_one` | 1 | duplicate: BHV-UI-003 (a whitespace-only backup folder counts as unset and opens the picker) | BHV-UI-003 |
| `MainViewModelTests.Add_game_and_open_catalog_file_stay_enabled_while_a_backup_runs` | 1 | duplicate: BHV-UI-012 (Add game and Open the games list stay available during a backup) | BHV-UI-012 |
| `MainViewModelTests.An_empty_selection_writes_nothing_and_reports_nothing_added` | 1 | duplicate: BHV-UI-046 (confirming with nothing ticked reads Nothing selected and writes nothing) | BHV-UI-046 |
| `MainViewModelTests.Back_up_selected_blocks_every_other_operation_while_its_folder_picker_is_open` | 1 | duplicate: BHV-UI-012 (every other operation is blocked while the first-backup folder picker is open) | BHV-UI-012, BHV-UI-002 |
| `MainViewModelTests.Back_up_selected_with_an_unset_backup_root_opens_the_picker_and_cancelling_writes_nothing` | 1 | duplicate: BHV-UI-003 (Back up (N) with no backup folder opens the picker; cancelling writes nothing) | BHV-UI-003, BHV-UI-010 |
| `MainViewModelTests.BackupCommand_is_unaffected_by_IsScanRunning` | 1 | duplicate: BHV-UI-012 (a running scan does not block a row's Back up) | BHV-UI-012 |
| `MainViewModelTests.BackupRootDisplay_falls_back_to_the_full_path_for_a_UNC_share_root` | 1 | duplicate: BHV-UI-022 (a share root shows the whole trimmed path) | BHV-UI-022 |
| `MainViewModelTests.BackupRootDisplay_falls_back_to_the_full_path_for_a_drive_root` | 1 | duplicate: BHV-UI-022 (a drive root shows the whole trimmed path) | BHV-UI-022 |
| `MainViewModelTests.BackupRootDisplay_reports_unset_when_no_backup_root_is_configured` | 1 | duplicate: BHV-UI-022 (an unset backup folder reads Backup folder: not set) | BHV-UI-022 |
| `MainViewModelTests.BackupRootDisplay_shows_only_the_last_folder_segment_of_an_ordinary_path` | 1 | duplicate: BHV-UI-022 (the strip shows the last folder name) | BHV-UI-022 |
| `MainViewModelTests.Catalog_edits_do_nothing_while_a_bulk_run_is_preparing` | 1 | duplicate: BHV-UI-012 (edits and Add game and Scan wait while a bulk run prepares its folder) | BHV-UI-012, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `MainViewModelTests.Catalog_edits_wait_while_a_row_backup_chooses_its_first_backup_folder` | 1 | duplicate: BHV-UI-012 (Add game and Scan wait while a row backup chooses its first folder) | BHV-UI-012 |
| `MainViewModelTests.Choosing_the_first_backup_folder_rechecks_the_other_rows` | 1 | duplicate: BHV-UI-003 (the other rows' verdicts are checked again against the new folder) | BHV-UI-003 |
| `MainViewModelTests.Confirming_the_same_selection_twice_adds_nothing_the_second_time` | 1 | duplicate: BHV-UI-046 (a second confirmation of the same picks adds nothing) | BHV-UI-046, BHV-UI-060 |
| `MainViewModelTests.Every_command_is_enabled_again_once_the_backup_finishes` | 1 | duplicate: BHV-UI-012 (every command is enabled again when the backup ends, with the Backed up message) | BHV-UI-012, BHV-UI-001 |
| `MainViewModelTests.FindGamesCommand_is_disabled_while_a_scan_runs_and_enabled_again_once_it_completes` | 1 | duplicate: BHV-UI-012 (Scan is disabled while a scan runs and enabled again after it) | BHV-UI-012, BHV-UI-046 |
| `MainViewModelTests.FindGamesCommand_is_enabled_again_after_a_cancelled_dialog` | 1 | duplicate: BHV-UI-046 (Scan works again after a cancelled Find games window) | BHV-UI-046, BHV-UI-012 |
| `MainViewModelTests.FindGamesCommand_is_enabled_again_after_a_failed_write` | 1 | duplicate: BHV-UI-046 (Scan works again after a failed write) | BHV-UI-046, BHV-UI-012 |
| `MainViewModelTests.Id_collision_check_is_case_insensitive` | 1 | duplicate: BHV-UI-046 (the id comparison ignores letter case) | BHV-UI-046, BHV-UI-060 |
| `MainViewModelTests.IsBackupRunning_does_not_gate_FindGamesCommand` | 1 | duplicate: BHV-UI-012 (a running backup does not block Scan) | BHV-UI-012 |
| `MainViewModelTests.IsScanRunning_is_false_on_construction` | 1 | vm-structure: scan-running flag starts false | BHV-UI-012 |
| `MainViewModelTests.NotifyCloseBlockedWhileBusy_shows_an_info_message_explaining_the_refusal` | 1 | duplicate: BHV-UI-023 (closing while an operation runs shows the refusal message) | BHV-UI-023 |
| `MainViewModelTests.Refresh_and_change_backup_folder_are_disabled_while_a_backup_runs` | 1 | duplicate: BHV-UI-012 (Refresh and Backup folder are disabled during a backup) | BHV-UI-012 |
| `MainViewModelTests.Refresh_and_change_backup_folder_stay_enabled_while_a_scan_runs` | 1 | duplicate: BHV-UI-012 (a running scan does not block Refresh or Backup folder) | BHV-UI-012 |
| `MainViewModelTests.The_first_backup_folder_prompt_opens_on_the_detected_start_folder` | 1 | duplicate: BHV-UI-003 (the picker starts on the detected external volume; the start folder is a suggestion only) | BHV-UI-003, [Destination is the user's choice](../invariants/destination-is-the-users-choice.md) |
| `MainViewModelTests.The_matched_existing_entry_is_left_unchanged` | 1 | duplicate: BHV-UI-046 (the entry already in the list stays as it was) | BHV-UI-046 |
| `MainViewModelTests.Two_selected_games_neither_colliding_are_both_added` | 1 | duplicate: BHV-UI-046 (two ticked scan results are both added and the status counts them) | BHV-UI-046 |

## PathCompareTests

Status: ingested
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## PathResolverTests

Status: ingested
Methods at v1.0.2: 26

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RelativeTimeConverterTests

Status: ingested
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `RelativeTimeConverterTests.*` | 9 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-018 |

## ResourceKeyTests

Status: ingested
Methods at v1.0.2: 2

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ResourceKeyTests.*` | 2 | leaf-copy | Phase 2 leaf copy (ARCH-07); [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |

## RestorePickerDeleteTests

Status: ingested
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `RestorePickerDeleteTests.A_declined_confirmation_deletes_nothing` | 1 | duplicate: BHV-UI-049 (Cancel keeps the archive) | BHV-UI-049 |
| `RestorePickerDeleteTests.A_failed_delete_frees_restore_and_delete_again` | 1 | duplicate: BHV-UI-049 (after a failed delete Restore and the delete buttons work again) | BHV-UI-049, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `RestorePickerDeleteTests.A_failed_delete_leaves_the_row_and_reports_an_error` | 1 | duplicate: BHV-UI-049 (a failed delete keeps the row and shows an error dialog) | BHV-UI-049 |
| `RestorePickerDeleteTests.A_locked_archive_fails_to_delete_without_crashing` | 1 | impl-detail: BackupService.DeleteArchive on an archive held open by another program returns a failure, no engine contract holds it (gap reported to plan 01-20) | BHV-UI-049 |
| `RestorePickerDeleteTests.A_pending_delete_disables_restore_and_further_deletes_until_it_settles` | 1 | duplicate: BHV-UI-049 (while a delete is pending every delete button and Restore are disabled) | BHV-UI-049, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `RestorePickerDeleteTests.An_archive_removed_since_it_was_listed_fails_instead_of_reporting_a_success` | 1 | impl-detail: BackupService.DeleteArchive on an archive that is already gone returns Archive not found, no engine contract holds it (gap reported to plan 01-20) | BHV-UI-049 |
| `RestorePickerDeleteTests.Confirming_a_delete_removes_exactly_that_one_file_and_updates_the_list` | 1 | duplicate: BHV-UI-049 (Delete removes exactly that file and row and updates the header count) | BHV-UI-049 |
| `RestorePickerDeleteTests.Deleting_the_selected_row_clears_the_selection` | 1 | duplicate: BHV-UI-049 (deleting the selected row clears the selection and disables Restore) | BHV-UI-049 |
| `RestorePickerDeleteTests.The_delete_flow_asks_for_confirmation_before_touching_the_disk` | 1 | duplicate: BHV-UI-049 (the confirmation comes before anything is touched on disk) | BHV-UI-049, BHV-UI-055 |

## RestorePickerViewModelTests

Status: ingested
Methods at v1.0.2: 13

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `RestorePickerViewModelTests.A_collision_suffixed_pre_restore_archive_still_reports_it_is_a_safety_backup` | 1 | impl-detail: v1 safety-backup tag survives a collision number; v2 has no archive kind (OD15) | BHV-UI-048, BHV-BACKUP-101 |
| `RestorePickerViewModelTests.A_hand_renamed_archive_ending_in_pre_restore_and_digits_is_not_a_safety_backup` | 1 | impl-detail: v1 safety-backup tag is not fooled by a hand-renamed archive; v2 has no archive kind (OD15) | BHV-UI-048, BHV-BACKUP-101 |
| `RestorePickerViewModelTests.A_pre_restore_suffixed_archives_file_name_reports_it_is_a_safety_backup` | 1 | impl-detail: v1 name-based safety-backup tag (the -pre-restore suffix); v2 has no archive kind (OD15) | BHV-UI-048, BHV-BACKUP-101 |
| `RestorePickerViewModelTests.An_ordinary_archives_file_name_reports_it_is_not_a_safety_backup` | 1 | impl-detail: v1 name-based safety-backup tag (the -pre-restore suffix); v2 has no archive kind (OD15) | BHV-UI-048, BHV-BACKUP-101 |
| `RestorePickerViewModelTests.An_ordinary_collision_suffixed_archive_still_reports_it_is_not_a_safety_backup` | 1 | impl-detail: v1 safety-backup tag leaves an ordinary collision-suffixed archive untagged; v2 has no archive kind (OD15) | BHV-UI-048, BHV-BACKUP-101 |
| `RestorePickerViewModelTests.CanRestore_is_false_before_any_row_is_selected_and_true_after_one_is` | 1 | duplicate: BHV-UI-048 (Restore is enabled only while a row is selected) | BHV-UI-048 |
| `RestorePickerViewModelTests.One_archive_produces_a_singular_header` | 1 | duplicate: BHV-UI-048 (the header reads 1 backup available) | BHV-UI-048 |
| `RestorePickerViewModelTests.Row_exposes_the_raw_timestamp_and_delegates_size_to_SizeFormat` | 1 | vm-structure: a row exposes the raw time and the shared size format | BHV-UI-048, BHV-BACKUP-028 |
| `RestorePickerViewModelTests.Rows_appear_in_the_order_supplied_with_no_re_sorting` | 1 | duplicate: BHV-UI-048 (rows keep the order the listing gave, newest first) | BHV-UI-048, BHV-BACKUP-024 |
| `RestorePickerViewModelTests.Title_names_the_game` | 1 | duplicate: BHV-UI-048 (the title names the game) | BHV-UI-048 |
| `RestorePickerViewModelTests.Toggling_IsDeletePending_notifies_DeleteArchiveCommand_on_both_transitions` | 1 | vm-structure: the delete command re-queries on both transitions of the pending flag, so other rows' buttons do not render enabled while a delete runs | [Busy gating](../pitfalls/ui-busy-gating.md), BHV-UI-049 |
| `RestorePickerViewModelTests.Two_archives_with_an_identical_TakenAt_produce_two_distinct_rows` | 1 | vm-structure: two archives with the same time stay two distinct rows | BHV-UI-048 |
| `RestorePickerViewModelTests.Two_or_more_archives_produce_a_plural_header_naming_the_count` | 1 | duplicate: BHV-UI-048 (the header reads {0} backups available, newest first) | BHV-UI-048 |

## RestoreServiceTests

Status: ingested
Methods at v1.0.2: 37

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RowActionsCoordinatorTests

Status: ingested
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `RowActionsCoordinatorTests.BackupAsync_ignores_a_null_or_already_busy_row` | 1 | duplicate: BHV-UI-002 (a busy row ignores a second Back up) | BHV-UI-002 |
| `RowActionsCoordinatorTests.BackupAsync_marks_the_row_busy_before_resolving_the_backup_folder` | 1 | duplicate: BHV-UI-001 (the row turns busy at once, before the folder is resolved) | BHV-UI-001, [Busy gating](../pitfalls/ui-busy-gating.md) |
| `RowActionsCoordinatorTests.BackupAsync_reports_a_failed_write_without_rescanning` | 1 | duplicate: BHV-UI-001 (a failed write is reported and the row is not checked again) | BHV-UI-001 |
| `RowActionsCoordinatorTests.BackupAsync_reports_then_rescans_after_a_successful_write_and_balances_the_in_flight_count` | 1 | duplicate: BHV-UI-001 (report, then check the row again, and clear its progress) | BHV-UI-001 |
| `RowActionsCoordinatorTests.BackupAsync_with_a_cancelled_folder_choice_releases_the_row_and_never_starts_a_backup` | 1 | duplicate: BHV-UI-003 (cancelling the folder choice releases the row and starts no backup) | BHV-UI-003 |
| `RowActionsCoordinatorTests.OpenSaveFolderAsync_reports_not_a_folder_for_a_missing_directory` | 1 | duplicate: BHV-UI-006 (a missing folder gives the can't-find error) | BHV-UI-006 |
| `RowActionsCoordinatorTests.OpenSaveFolderAsync_reports_the_path_error_sentence_for_an_unresolvable_template` | 1 | duplicate: BHV-UI-006 (an unresolvable template gives the can't-find error) | BHV-UI-006 |
| `RowActionsCoordinatorTests.RestoreAsync_refuses_without_a_configured_backup_folder_and_releases_the_row` | 1 | duplicate: BHV-UI-005 (an unset backup folder is a named error and the row is released) | BHV-UI-005 |
| `RowActionsCoordinatorTests.RestoreAsync_rescans_the_row_when_the_picker_is_cancelled` | 1 | duplicate: BHV-UI-004 (cancelling the picker checks the row again (commit ebc795c)) | BHV-UI-004 |

## SaveStatusScannerTests

Status: ingested
Methods at v1.0.2: 14

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `SaveStatusScannerTests.FormatSkippedList_names_five_and_counts_the_rest` | 1 | impl-detail: DirectoryWalk's wording of a skipped-path list in v1 messages ("a, b, c, d, e, and 2 more"); the contract carries skipped paths as a list, not as prose | BHV-STATUS-028 |

## ScanHitRowViewModelTests

Status: ingested
Methods at v1.0.2: 2

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ScanHitRowViewModelTests.*` | 2 | duplicate: BHV-UI-044 (1 file and {0} files wording of a hit) | BHV-UI-044 |

## ScanWindowViewModelTests

Status: ingested
Methods at v1.0.2: 14

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ScanWindowViewModelTests.A_scan_with_three_hits_starts_with_every_row_checked` | 1 | duplicate: BHV-UI-044 (every hit starts ticked and the button counts them) | BHV-UI-044 |
| `ScanWindowViewModelTests.A_scan_with_zero_hits_reports_the_empty_state_and_disables_add` | 1 | duplicate: BHV-UI-044 (the empty state sentence and Add (0) disabled) | BHV-UI-044 |
| `ScanWindowViewModelTests.Fourteen_skipped_shared_entries_use_the_plural_wording` | 1 | duplicate: BHV-UI-045 (the plural titles skipped: shared folder line) | BHV-UI-045 |
| `ScanWindowViewModelTests.One_skipped_shared_entry_uses_the_singular_wording` | 1 | duplicate: BHV-UI-045 (the singular title skipped line) | BHV-UI-045 |
| `ScanWindowViewModelTests.Select_all_command_after_select_none_rechecks_every_row` | 1 | duplicate: BHV-UI-044 (All ticks every hit) | BHV-UI-044 |
| `ScanWindowViewModelTests.Select_all_command_on_an_already_fully_checked_list_changes_nothing` | 1 | duplicate: BHV-UI-044 (All on a fully ticked list changes nothing) | BHV-UI-044 |
| `ScanWindowViewModelTests.Select_none_command_unchecks_every_row` | 1 | duplicate: BHV-UI-044 (None clears every hit) | BHV-UI-044 |
| `ScanWindowViewModelTests.Shared_titles_carries_the_display_names_in_scan_result_order` | 1 | duplicate: BHV-UI-045 (skipped titles are listed by display name) | BHV-UI-045, BHV-SCAN-012 |
| `ScanWindowViewModelTests.Show_details_starts_false` | 1 | duplicate: BHV-UI-045 (the details list starts closed) | BHV-UI-045 |
| `ScanWindowViewModelTests.Six_already_known_skips_report_the_count` | 1 | duplicate: BHV-UI-045 (the already in your games list line) | BHV-UI-045, BHV-SCAN-015 |
| `ScanWindowViewModelTests.Toggle_details_command_flips_show_details_and_raises_a_change_notification` | 1 | duplicate: BHV-UI-045 (Details opens and closes the list of skipped titles) | BHV-UI-045 |
| `ScanWindowViewModelTests.Unchecking_every_row_by_hand_disables_add` | 1 | duplicate: BHV-UI-044 (Add (n) is disabled at zero ticks) | BHV-UI-044 |
| `ScanWindowViewModelTests.Zero_already_known_skips_render_an_empty_line` | 1 | duplicate: BHV-UI-045 (no line while the count is zero) | BHV-UI-045 |
| `ScanWindowViewModelTests.Zero_skipped_shared_entries_render_an_empty_line` | 1 | duplicate: BHV-UI-045 (no line while the count is zero) | BHV-UI-045 |

## ServiceContractTests

Status: ingested
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ServiceContractTests.The_public_service_surface_is_exactly_the_cases_plus_the_documented_exemptions` | 1 | impl-detail: v1 public service surface (reflection) | BHV-ROBUST-001 |

## ShellOpenTests

Status: ingested
Methods at v1.0.2: 5

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `ShellOpenTests.A_blank_path_is_missing` | 1 | duplicate: BHV-UI-028 (a blank or null path counts as missing) | BHV-UI-028 |
| `ShellOpenTests.A_directory_is_safe_to_open` | 1 | duplicate: BHV-UI-028 (a folder may be opened) | BHV-UI-028 |
| `ShellOpenTests.A_json_file_is_safe_to_open` | 1 | duplicate: BHV-UI-028 (a .json file may be opened) | BHV-UI-028 |
| `ShellOpenTests.A_missing_path_is_missing_not_unsafe` | 1 | duplicate: BHV-UI-028 (a missing path reads "That path doesn't exist.", not the refusal) | BHV-UI-028 |
| `ShellOpenTests.Anything_that_is_not_json_is_refused` | 1 | duplicate: BHV-UI-028 (an allow-list of exactly .json; executables, scripts, shortcuts and .txt are refused) | BHV-UI-028 |

## SizeFormatTests

Status: ingested
Methods at v1.0.2: 1

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `SizeFormatTests.*` | 1 | leaf-copy | Phase 2 leaf copy (ARCH-07) |

## StartupUnsecuredPromptTests

Status: ingested
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `StartupUnsecuredPromptTests.A_throwing_Confirm_reports_the_failure_and_keeps_the_app_alive` | 1 | duplicate: BHV-UI-024 (a failure of the question is reported and the app stays up) | BHV-UI-024, BHV-UI-057 |
| `StartupUnsecuredPromptTests.Accepting_the_prompt_runs_the_bulk_backup_for_the_unsecured_games` | 1 | duplicate: BHV-UI-024 (Yes runs exactly what Back up all changed runs) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.An_empty_catalogs_first_sweep_consumes_the_armed_prompt_so_a_later_refresh_never_shows_it` | 1 | duplicate: BHV-UI-024 (an empty list consumes the question so a later Refresh never asks) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.An_unset_backup_root_never_reaches_the_prompt` | 1 | duplicate: BHV-UI-024 (an unset backup folder gives Backup folder unavailable, which does not qualify) | BHV-UI-024, BHV-UI-017 |
| `StartupUnsecuredPromptTests.Arming_after_the_first_full_sweep_settled_prompts_without_another_sweep` | 1 | duplicate: BHV-UI-024 (arming after the first sweep asks without another sweep) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.Arming_while_rows_are_checking_again_waits_for_them_to_settle` | 1 | duplicate: BHV-UI-024 (the question waits until rows settle) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.Declining_the_prompt_starts_no_backup` | 1 | duplicate: BHV-UI-056 (the wording and buttons; No does nothing) | BHV-UI-056, BHV-UI-024 |
| `StartupUnsecuredPromptTests.No_unsecured_games_means_no_dialog` | 1 | duplicate: BHV-UI-024 (no question when no game needs a backup) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.Prompt_is_evaluated_at_most_once_per_session` | 1 | duplicate: BHV-UI-024 (the question is asked at most once per session) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.Removing_the_last_checking_row_decides_a_deferred_prompt` | 1 | duplicate: BHV-UI-024 (removing the last checking row decides the deferred question) | BHV-UI-024, BHV-UI-008 |
| `StartupUnsecuredPromptTests.Unarmed_prompt_shows_no_dialog_even_with_unsecured_rows` | 1 | duplicate: BHV-UI-024 (the reminder waits until startup arms it) | BHV-UI-024 |
| `StartupUnsecuredPromptTests.Yes_does_not_start_the_backup_when_the_bulk_command_is_disabled` | 1 | duplicate: BHV-UI-024 (Yes is subject to the same gate as Back up all changed) | BHV-UI-024, BHV-UI-012 |

## StatusSweepCoordinatorTests

Status: ingested
Methods at v1.0.2: 7

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `StatusSweepCoordinatorTests.ComputeAdvisoryAsync_names_the_selected_total` | 1 | duplicate: BHV-UI-021 (the selected games need {0} segment) | BHV-UI-021 |
| `StatusSweepCoordinatorTests.ComputeAdvisoryAsync_returns_no_segments_without_a_root_or_any_games` | 1 | duplicate: BHV-UI-021 (no free-space segments without a folder or games) | BHV-UI-021 |
| `StatusSweepCoordinatorTests.Reset_bumps_each_rows_token_and_sets_both_axes_to_checking` | 1 | impl-detail: per-row scan token reset: both axes go to Checking... | BHV-UI-026, [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md) |
| `StatusSweepCoordinatorTests.Reset_of_no_rows_returns_an_empty_snapshot_and_touches_nothing` | 1 | vm-structure: no rows: empty snapshot, nothing touched | BHV-UI-026 |
| `StatusSweepCoordinatorTests.WalkAsync_leaves_a_row_alone_when_a_newer_scan_bumped_its_token` | 1 | impl-detail: a newer scan of a row wins over an older sweep's pending result | [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md), BHV-UI-026 |
| `StatusSweepCoordinatorTests.WalkAsync_reports_became_reachable_only_on_the_false_to_true_flip` | 1 | impl-detail: reachability memo: a narrowed scan widens to a full sweep once, when the backup folder becomes reachable | BHV-UI-003 |
| `StatusSweepCoordinatorTests.WalkAsync_settles_every_row_and_routes_each_write_through_onUi` | 1 | vm-structure: every row settles and each write goes through the UI-thread callback | [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md), BHV-UI-026 |

## StringsTests

Status: ingested
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `StringsTests.A_counted_sentence_has_both_a_singular_and_a_plural` | 1 | duplicate: BHV-UI-018 (singular and plural wording pairs: "1 minute ago", "Loaded 1 game.", "1 backup available" are quoted in BHV-UI-018, BHV-UI-025 and BHV-UI-048) | BHV-UI-018 |
| `StringsTests.A_known_key_returns_its_authored_sentence` | 1 | impl-detail: v1 string-table seam (Strings.Get over Themes/Strings.en.xaml); v2 chooses its own text mechanism; the authored sentences are quoted in the BHV-UI blocks | BHV-UI-033 |
| `StringsTests.An_unknown_key_throws_loudly_with_the_key_name_in_the_message` | 1 | impl-detail: v1 string-table seam fails loudly on an unknown key instead of showing a blank | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.Concurrent_first_access_from_many_threads_resolves_every_key` | 1 | impl-detail: v1 string dictionary is materialised up front because a lazily loaded resource dictionary is not safe to read from worker threads | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.Every_toolbar_access_label_is_its_clean_label_plus_one_underscore` | 1 | duplicate: BHV-UI-036 (Alt access keys, deferred 2026-12-07) | BHV-UI-036 |
| `StringsTests.Format_fills_a_composed_strings_placeholders` | 1 | impl-detail: v1 string-table seam, placeholder filling ("2 hours ago") | BHV-UI-018 |
| `StringsTests.Preload_is_idempotent_and_safe_to_call_more_than_once` | 1 | impl-detail: v1 Strings.Preload idempotence | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.The_eight_toolbar_mnemonics_are_all_different_letters` | 1 | duplicate: BHV-UI-036 (Alt access keys, deferred 2026-12-07; no two buttons share a letter) | BHV-UI-036 |
| `StringsTests.The_singular_load_message_does_not_say_games` | 1 | duplicate: BHV-UI-025 ("Loaded 1 game.") | BHV-UI-025 |

## WikiUrlTests

Status: ingested
Methods at v1.0.2: 4

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `WikiUrlTests.*` | 4 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-043 |
