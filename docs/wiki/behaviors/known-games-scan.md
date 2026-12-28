---
type: behavior
description: "What the Find Games scan offers from the known-games table, and what it leaves out as shared, already known, unsafe or empty, on v1 and on the v2 walker, and in which order v2 suggests known games while a name is typed"
last_verified: 2026-12-23
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/KnownGamesScanner.cs@v1.0.2
  - tests/SavegameBunker.Tests/KnownGamesScannerTests.cs@v1.0.2
  - SPEC.md#1-catalog
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
  - .planning/phases/04-backup-and-status/04-09-SUMMARY.md
---

# Known-games scan

Entries for the scan that probes the known-games table against this machine and offers the games whose save
folder holds at least one file. The tests hold the behaviour; this page maps each ID to its test and does not
restate the Given/When/Then. Every test builds its own table with templates that point into the test's own temp
folder, so no real table or real save folder is read.

The driver reports a scan as `ScanOutcome(Hits, SkippedSharedIds, SkippedAlreadyKnown)`. v1's scanner reports no
free-text outcome, so the mapping needs no message table. Results compare as sets of game ids. Two orders are
user-visible and stay pinned: the window lists hits by display name (BHV-SCAN-003) and its details disclosure lists
the games skipped as shared by display name (BHV-SCAN-012). Those two tests give each game an id that sorts opposite
to its display name, because the driver reports ids and not display names; an engine that sorted by id or kept the
table's order would fail them. A hit's save folder is the one v1 resolved (BHV-SCAN-001), with its file count and
total size.

The order of the rules matters: a game that is both shared and already known is reported only as shared
(BHV-SCAN-021), and a shared game is reported even when its id is unsafe or its folder is missing (BHV-SCAN-014).

### BHV-SCAN-001 — A folder with one file is one hit with its path, count and size
- **Test:** `ScanContract.A_directory_holding_one_file_produces_exactly_one_hit_matching_the_fixture_tree` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_directory_holding_one_file_produces_exactly_one_hit_matching_the_fixture_tree@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the scan lists the games whose folder holds at least one file, and the hit carries what the user is shown before ticking it.

### BHV-SCAN-002 — A hit keeps the table entry's stored id
- **Test:** `ScanContract.A_hits_game_carries_the_table_entrys_stored_id_unchanged` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_hits_game_carries_the_table_entrys_stored_id_unchanged@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the stored id is taken verbatim and never re-derived, because it names the folder that holds the backups.

### BHV-SCAN-003 — Hits are listed by display name, not in table order
- **Test:** `ScanContract.Hits_are_sorted_by_display_name_regardless_of_the_tables_own_order` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.Hits_are_sorted_by_display_name_regardless_of_the_tables_own_order@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the window's list must not depend on the order the probes finish in.

### BHV-SCAN-004 — A folder with no file anywhere in its tree is not a hit
- **Test:** `ScanContract.An_existing_directory_holding_no_file_anywhere_in_its_tree_yields_zero_hits` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.An_existing_directory_holding_no_file_anywhere_in_its_tree_yields_zero_hits@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): only a folder that holds at least one file is offered.

### BHV-SCAN-005 — A folder holding only an empty subfolder is not a hit
- **Test:** `ScanContract.A_directory_holding_zero_files_but_one_empty_subdirectory_still_yields_zero_hits` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_directory_holding_zero_files_but_one_empty_subdirectory_still_yields_zero_hits@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): a folder tree with no file has nothing to back up.

### BHV-SCAN-006 — A folder that does not exist is not a hit
- **Test:** `ScanContract.A_template_pointing_at_a_directory_that_does_not_exist_yields_zero_hits` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_template_pointing_at_a_directory_that_does_not_exist_yields_zero_hits@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): a table entry for a game this machine does not have is the normal case, not an error.

### BHV-SCAN-007 — A template that does not resolve is dropped and the scan goes on
- **Test:** `ScanContract.A_template_with_an_unknown_variable_yields_zero_hits_and_does_not_abort_the_other_entries` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_template_with_an_unknown_variable_yields_zero_hits_and_does_not_abort_the_other_entries@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): one bad table entry must not hide the games after it.

### BHV-SCAN-008 — An entry with an empty id is never offered
- **Test:** `ScanContract.A_table_entry_with_an_empty_id_is_skipped_even_though_its_directory_holds_files` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_entry_with_an_empty_id_is_skipped_even_though_its_directory_holds_files@v1.0.2`
- **Why it matters:** [Game ids](game-ids.md): the id names a folder under the backup root, and the scan is the gate between a malformed table and that folder.

### BHV-SCAN-009 — An entry with a path-traversal id is never offered
- **Test:** `ScanContract.A_table_entry_with_a_traversal_id_is_skipped_even_though_its_directory_holds_files` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_entry_with_a_traversal_id_is_skipped_even_though_its_directory_holds_files@v1.0.2`
- **Why it matters:** [Game ids](game-ids.md): an id such as `../escape` would place backups outside the backup root.

### BHV-SCAN-010 — An entry with an uppercase or spaced id is never offered
- **Test:** `ScanContract.A_table_entry_with_an_uppercase_and_spaced_id_is_skipped_for_the_same_reason` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_entry_with_an_uppercase_and_spaced_id_is_skipped_for_the_same_reason@v1.0.2`
- **Why it matters:** [Game ids](game-ids.md): only ids made of `a-z0-9-` are safe folder names.

### BHV-SCAN-011 — Shared templates are skipped and reported, only the lone entry is offered
- **Test:** `ScanContract.A_table_with_two_independent_collision_groups_and_one_lone_entry_hits_only_the_lone_entry` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_with_two_independent_collision_groups_and_one_lone_entry_hits_only_the_lone_entry@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): offering one folder once per game would create entries that back up the same folder into identical archives.

### BHV-SCAN-012 — Skipped-as-shared games are listed by display name
- **Test:** `ScanContract.SkippedShared_comes_back_sorted_by_display_name_regardless_of_the_tables_own_order` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.SkippedShared_comes_back_sorted_by_display_name_regardless_of_the_tables_own_order@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the skipped games can be shown on demand, and that list must not shuffle with the table.

### BHV-SCAN-013 — Templates that differ only by letter case are the same template
- **Test:** `ScanContract.Two_entries_whose_templates_differ_only_by_letter_case_are_both_treated_as_shared` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.Two_entries_whose_templates_differ_only_by_letter_case_are_both_treated_as_shared@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the sharing check groups templates without regard to letter case, so a case difference does not make a second folder.

### BHV-SCAN-014 — A shared entry is reported even when its folder does not exist
- **Test:** `ScanContract.A_shared_template_entry_whose_directory_does_not_exist_is_still_reported_as_skipped` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_shared_template_entry_whose_directory_does_not_exist_is_still_reported_as_skipped@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the sharing check needs no folder on disk, so it gives the same answer on every machine.

### BHV-SCAN-015 — A game whose resolved folder is already in the catalog is not offered again
- **Test:** `ScanContract.A_table_entry_whose_resolved_path_matches_a_catalog_entrys_resolved_path_is_already_known` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_entry_whose_resolved_path_matches_a_catalog_entrys_resolved_path_is_already_known@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): entries already in the catalog are skipped, so the scan never adds a second entry for a folder the user has.

### BHV-SCAN-016 — A trailing separator does not hide an already-known folder
- **Test:** `ScanContract.A_trailing_separator_on_either_side_does_not_prevent_the_already_known_match` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_trailing_separator_on_either_side_does_not_prevent_the_already_known_match@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): a folder picked in the dialog and a folder written in the table name the same place.

### BHV-SCAN-017 — A game whose id is already in the catalog is not offered again, in any letter case
- **Test:** `ScanContract.A_table_entry_whose_id_matches_a_catalog_entrys_id_case_insensitively_is_already_known` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_table_entry_whose_id_matches_a_catalog_entrys_id_case_insensitively_is_already_known@v1.0.2`
- **Why it matters:** [Game ids](game-ids.md): the scanner compares ids without regard to letter case, so an id that differs only by case is the same game.

### BHV-SCAN-018 — A game matching by id and by folder is counted once
- **Test:** `ScanContract.An_entry_matching_by_both_path_and_id_counts_once_not_twice` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.An_entry_matching_by_both_path_and_id_counts_once_not_twice@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the skipped-as-known figure counts games, so one game is never counted for both of its matches.

### BHV-SCAN-019 — A catalog entry that does not resolve suppresses nothing
- **Test:** `ScanContract.A_catalog_entry_whose_own_template_does_not_resolve_does_not_suppress_unrelated_hits` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.A_catalog_entry_whose_own_template_does_not_resolve_does_not_suppress_unrelated_hits@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): a hand-edited catalog entry with a bad template must not hide other games from the scan.

### BHV-SCAN-020 — An empty catalog suppresses nothing
- **Test:** `ScanContract.An_empty_catalog_suppresses_nothing` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.An_empty_catalog_suppresses_nothing@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): with no catalog entry nothing is excluded, so every game with saves is offered.

### BHV-SCAN-021 — A game that is both shared and already known is reported only as shared
- **Test:** `ScanContract.An_entry_that_is_both_shared_and_already_known_is_reported_only_as_shared` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.An_entry_that_is_both_shared_and_already_known_is_reported_only_as_shared@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the shared exclusion runs first, so a game has one skip reason and is counted only as shared.

### BHV-SCAN-022 — Scanning twice over unchanged input gives the same result
- **Test:** `ScanContract.Running_scan_twice_over_unchanged_inputs_returns_an_equal_result` (acceptance suite)
- **Ported from:** `KnownGamesScannerTests.Running_scan_twice_over_unchanged_inputs_returns_an_equal_result@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the scan only reads, so running it again must not change what it offers.

## v2 scanner

`KnownGamesScanner` in `SavegameBunker.Core.Scan` (reached as `EngineServices.Scanner`, BAK-13) is v1's scanner with the v2 walker as the folder reader. It keeps v1's order of rules, so BHV-SCAN-001 to 022 pass unchanged on the V2 driver, and the contract does not need to know which engine it runs on. What differs:

- A hit is decided from `SaveFolders.WalkAsync`, a metadata-only walk that opens no file, and not from `SaveStatusScanner`. The folder is a hit when the walk read at least one file; its file count and total size are the walk's, over the whole tree.
- The id gate is `GameId.IsValid`, which also refuses `com0` and `lpt0` (the one rule every id in v2 is held to; see [Game ids](game-ids.md)).
- The probes run through `Parallel.ForEachAsync` with a bound of four, like v1's status sweep, and the hits are sorted by display name afterwards, so the order never depends on which walk finished first.
- Paths are compared with `WindowsPathComparer` after a trailing separator is trimmed (a drive root keeps its separator), so the already-known rule folds case and Unicode form the way restore does.

**Recorded owner assumption (A7, to be confirmed by the owner).** A folder whose files are all unreadable, or that holds only unreadable subfolders, is not offered by the scan. The user can still add the game by hand, and its first backup then reports what it could not read. The opposite rule (offer it, because something is there) is one condition in `ScanAsync`. A folder with at least one readable file next to an unreadable part is a hit for what was read.

### BHV-SCAN-101 — A folder whose files are all unreadable is not a hit
- **Test:** `KnownGamesScannerTests.A_folder_whose_files_are_all_unreadable_is_not_a_hit` (Core tests; Windows only, a deny-read ACL, skipped elsewhere with a `platform:` reason)
- **Why it matters:** A7. The root cannot be listed, so the walk read no file and the scan offers nothing.

### BHV-SCAN-102 — A folder holding only an unreadable subfolder is not a hit
- **Test:** `KnownGamesScannerTests.A_folder_holding_only_an_unreadable_subfolder_is_not_a_hit` (Core tests; Windows only)
- **Why it matters:** A7. Nothing readable is in the tree, so there is nothing to offer, even though something is there.

### BHV-SCAN-103 — A readable file next to an unreadable subfolder is still a hit, for what was read
- **Test:** `KnownGamesScannerTests.A_folder_with_a_readable_file_next_to_an_unreadable_subfolder_is_still_a_hit_for_what_was_read` (Core tests; Windows only)
- **Why it matters:** A7, the other side. The hit counts only the file the walk read; the backup that follows names the part it could not read.

### BHV-SCAN-104 — A hit counts every file of the whole tree and their bytes
- **Test:** `KnownGamesScannerTests.A_hit_counts_every_file_of_the_whole_tree_and_their_bytes` (Core tests)
- **Why it matters:** The acceptance contract uses one file; this row pins that the count and size come from the whole tree, nested folders included.

### BHV-SCAN-105 — The scan opens no file and changes nothing
- **Test:** `KnownGamesScannerTests.The_scan_opens_no_file_and_changes_nothing` (Core tests)
- **Why it matters:** T-04-31. A fault-injecting file seam sees no shared read and no counted call, so a scan never touches a file a game holds and never downloads a cloud placeholder.

### BHV-SCAN-109 — The scan reports how far it is, in order, and nothing after a cancel
- **Test:** `KnownGamesScannerTests.Progress_counts_the_folders_it_walks_and_the_games_it_found`, `KnownGamesScannerTests.Reports_never_go_backwards_while_folders_are_walked_at_the_same_time`, `KnownGamesScannerTests.A_cancelled_scan_stops_and_reports_nothing_more`, `KnownGamesScannerTests.A_scan_without_a_progress_sink_gives_the_same_result` (Core tests)
- **Why it matters:** APP-13, 06-UI-SPEC section 10: the scanning dialog says how many games it has checked, how many it found and which one it is on. A report goes out when the walk of a folder starts and when it ends. The total is the number of folders to walk; a shared or already known entry is not counted, and with nothing to walk no report goes out. Walks run at the same time, and a figure never goes down.

### BHV-SCAN-110 — A hit was last played when its newest file was written
- **Test:** `KnownGamesScannerTests.A_hit_was_last_played_when_its_newest_file_was_written` (Core tests)
- **Why it matters:** APP-13, 06-UI-SPEC section 10: the results list the most recently played game first. The time comes from the metadata the walk already reads, so no save file is opened.

## Known-games suggestions

`KnownGamesRanking` in `SavegameBunker.Core.KnownGames` is the order of the Add a game type-ahead in v2 (APP-13, 06-UI-SPEC section 10). It is a new function beside `KnownGamesCatalog.Find`, which keeps v1's order.

### BHV-SCAN-106 — A leading article, punctuation, symbols and letter case are ignored; accents are not
- **Test:** `KnownGamesRankingTests.A_leading_article_punctuation_and_case_are_ignored`, `KnownGamesRankingTests.Normalise_folds_a_text_to_what_is_compared`, `KnownGamesRankingTests.A_hyphen_may_be_typed_as_it_is_as_a_space_or_left_out`, `KnownGamesRankingTests.Half_of_a_surrogate_pair_in_the_text_is_ignored`, `KnownGamesRankingTests.Accents_are_compared_without_regard_to_case_or_Unicode_form_and_are_not_folded`, `KnownGamesRankingTests.A_match_through_an_alias_reports_the_alias_as_the_table_writes_it_and_the_name_wins`, `KnownGamesRankingTests.Of_several_matching_aliases_the_one_that_starts_with_the_text_is_reported` (Core tests)
- **Why it matters:** APP-13. A player types "witcher" for "The Witcher 3: Wild Hunt". A game found through an alias says which one, so the row can show "also known as". Punctuation is compared both as nothing and as a space, so "half life", "halflife" and "half-life" all match "Half-Life" (changed 2026-12-24; before, "half life" did not). "pokemon" does not match "Pokémon": folding accents would merge names that differ on purpose.

### BHV-SCAN-107 — Found on this PC first, then names that start with the text, then the rest
- **Test:** `KnownGamesRankingTests.Games_found_on_this_PC_come_first_then_names_that_start_with_the_text_then_the_rest`, `KnownGamesRankingTests.Equal_rank_is_ordered_by_name_ignoring_case_and_then_by_id` (Core tests)
- **Why it matters:** APP-13. Inside a rank the order is display name without regard to case, then id, so the same text always gives the same list and the popup does not reshuffle as the probe of this PC answers.

### BHV-SCAN-108 — At most the requested number is shown, the total counts every match, and a blank text gives nothing
- **Test:** `KnownGamesRankingTests.No_more_than_the_requested_number_is_shown_and_the_total_counts_every_match`, `KnownGamesRankingTests.A_text_with_nothing_to_compare_gives_nothing` (Core tests)
- **Why it matters:** 06-UI-SPEC section 10: the popup says "n of m matches". A text of only spaces or punctuation would otherwise match the whole table.
