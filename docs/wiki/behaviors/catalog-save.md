---
type: behavior
description: "How a catalog is written back: game order, the atomic write, the changed-on-disk guard and what a failed save leaves behind"
last_verified: 2026-12-10
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/GameCatalog.cs#L134-L238@v1.0.2
  - tests/SavegameBunker.Tests/GameCatalogTests.cs#L251-L563@v1.0.2
  - SPEC.md#data-model-gamesjson
  - .planning/phases/03-catalog/03-CONTEXT.md
  - .planning/phases/03-catalog/03-01-SUMMARY.md
---

# Catalog save

Entries for writing the catalog back: the order games are saved in, the write that never leaves a half-written
file, the refusal to overwrite a file that someone else changed, and what a failed save leaves on disk. The tests
hold the behaviour; this page maps each ID to its test and does not restate the Given/When/Then. Reading a
catalog is on [Catalog load](catalog-load.md), and the promise that a hand-edited file is never lost is the
invariant [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md).

The driver saves a `CatalogData` with an optional `LoadStamp` taken at load time and reports a
`CatalogSaveOutcome`: `Created` on success, otherwise `Failed` with `ChangedOnDisk` or `WriteFailed` and the
engine's own report. The stamp is opaque on purpose: v1 compares the file's last-write time and v2 compares
bytes, so a contract never reads it. On v2 the stamp is the catalog session that did the load, and a save on it
is refused when the file no longer holds the bytes that session read (D-01). A null stamp is a caller with nothing
loaded: `V2Driver` opens one session per path at the first null-stamp save and keeps it, and when that save is
refused because the file changed, it repeats the save once on the reloaded session (D-02), which is what a user
does by hand. Core itself has no save that skips the byte check. v1 reported a refusal as prose only, and `V1Driver.Catalog.cs` classified it
with a rule that cited its `GameCatalog.cs` line and threw on text it did not know. The v1 driver also checked
that v1 never reordered the list it was handed, so BHV-CATALOG-018 is not satisfied merely because the driver made
a copy.

One v1 test waited 20 ms so that its second write got a distinct timestamp. The contract sets the other writer's
file time explicitly instead (BHV-CATALOG-022), because a sleep that depends on the volume's timestamp
granularity has no place in a contract; an engine that compares bytes sees the change either way.

### BHV-CATALOG-014 — Games are written ordered by display name, ignoring case
- **Test:** `CatalogContract.SaveAsync_writes_games_ordered_by_display_name_case_insensitively` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_writes_games_ordered_by_display_name_case_insensitively@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): ordering happens at the one write boundary, so a load never rewrites a file the user did not ask to change.

### BHV-CATALOG-015 — A lowercase name sorts among uppercase ones by letter
- **Test:** `CatalogContract.SaveAsync_orders_a_lowercase_name_among_uppercase_ones_by_letter` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_orders_a_lowercase_name_among_uppercase_ones_by_letter@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a case-sensitive order would put every capitalised game before every lowercase one and read as random.

### BHV-CATALOG-016 — Equal display names keep the order they were passed in
- **Test:** `CatalogContract.SaveAsync_keeps_equal_display_names_in_the_order_they_were_passed_in` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_keeps_equal_display_names_in_the_order_they_were_passed_in@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an unstable sort would swap equal names on every save and churn the file.

### BHV-CATALOG-017 — Names that differ only in case keep their relative order
- **Test:** `CatalogContract.SaveAsync_keeps_case_only_display_name_ties_in_their_relative_order` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_keeps_case_only_display_name_ties_in_their_relative_order@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): "Doom" and "doom" are equal for ordering, so they must not trade places between saves.

### BHV-CATALOG-018 — A save does not reorder the caller's games list
- **Test:** `CatalogContract.SaveAsync_does_not_reorder_the_caller_s_games_list` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_does_not_reorder_the_caller_s_games_list@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the app saves its own live list, and an in-place reorder would break the index it rolls back to when a save fails.

### BHV-CATALOG-019 — An empty catalog and a single game round-trip without error
- **Test:** `CatalogContract.SaveAsync_round_trips_an_empty_catalog_and_a_single_game_without_error` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_round_trips_an_empty_catalog_and_a_single_game_without_error@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the smallest catalogs are the first ones every user has.

### BHV-CATALOG-020 — A load returns an unsorted file in file order and does not write
- **Test:** `CatalogContract.LoadAsync_returns_an_unsorted_file_in_file_order_and_does_not_write` (acceptance suite)
- **Ported from:** `GameCatalogTests.LoadAsync_returns_an_unsorted_file_in_file_order_and_does_not_write@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a load that reordered would mean writing a file the user did not ask to change.

### BHV-CATALOG-021 — A successful save leaves no temporary file behind
- **Test:** `CatalogContract.SaveAsync_leaves_no_temp_file_behind_on_success` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_leaves_no_temp_file_behind_on_success@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the catalog is written through a staging file beside it, and a leftover would litter the folder the user hand-edits.

### BHV-CATALOG-022 — A save refuses when the file changed on disk since it was loaded
- **Test:** `CatalogContract.SaveAsync_with_a_stamp_refuses_when_the_file_changed_on_disk_since_it_was_loaded` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_with_a_stamp_refuses_when_the_file_changed_on_disk_since_it_was_loaded@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a second copy of the app can change the catalog between this one's load and save, and overwriting it would silently lose that edit. The other writer's bytes must still be on disk afterwards. On v2 the refusal is `CatalogChangedExternally`, and the session reloads the file without re-applying the change (D-01, D-02).

### BHV-CATALOG-023 — A save with a stamp succeeds when nothing changed the file
- **Test:** `CatalogContract.SaveAsync_with_a_stamp_succeeds_when_nothing_changed_the_file_since_it_was_loaded` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_with_a_stamp_succeeds_when_nothing_changed_the_file_since_it_was_loaded@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the guard must not turn every ordinary save into a refusal. On v2 the stamp's session still holds the bytes it read, so the byte comparison passes.

### BHV-CATALOG-024 — A save without a stamp never checks and always overwrites
- **Test:** `CatalogContract.SaveAsync_with_a_null_stamp_never_checks_and_always_overwrites` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_with_a_null_stamp_never_checks_and_always_overwrites@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): a caller with nothing loaded to compare against has opted out of the guard, and the write must not be refused for that. On v2 the driver opens a session at this save, so the session's baseline is the file as the other writer left it and the save goes through; the product rule itself is not weakened.

### BHV-CATALOG-025 — A save into a missing folder fails and names the path
- **Test:** `CatalogContract.SaveAsync_to_a_missing_directory_fails_and_names_the_path` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_to_a_missing_directory_fails_and_names_the_path@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#error-handling): a failed write is reported with the path, never swallowed.

### BHV-CATALOG-026 — Saving over a hand-edited catalog drops its comments but keeps every entry
- **Test:** `CatalogContract.Saving_over_a_hand_edited_catalog_drops_comments_but_keeps_every_entry` (acceptance suite)
- **Ported from:** `GameCatalogTests.Saving_over_a_hand_edited_catalog_drops_comments_but_keeps_every_entry@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): comments do not survive a write from the app, and the seeded template says so where the user will read it.

### BHV-CATALOG-027 — A save writes the file even when it was deleted externally
- **Test:** `CatalogContract.SaveAsync_writes_the_file_even_when_the_destination_was_deleted_externally` (acceptance suite)
- **Ported from:** `GameCatalogTests.SaveAsync_writes_the_file_even_when_the_destination_was_deleted_externally@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a catalog deleted since it was loaded is not a reason to lose the games the user just added. On v2 the null-stamp session opens after the delete, which seeds the file again (CAT-01), and the save then writes over the seeded template.

### BHV-CATALOG-028 — A failed save leaves the existing catalog byte for byte unchanged
- **Test:** `CatalogContract.Failed_save_leaves_the_existing_catalog_byte_for_byte_unchanged` (acceptance suite)
- **Ported from:** `GameCatalogTests.Failed_save_leaves_the_existing_catalog_byte_for_byte_unchanged@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): the catalog is the app's whole configuration, so a write that fails halfway must not damage the file it was replacing. The test makes the write fail by holding the file open with no sharing, and the failure is `WriteFailed`.

### BHV-CATALOG-029 — Concurrent saves all succeed and leave one readable catalog
- **Test:** `CatalogContract.Concurrent_saves_all_succeed_and_leave_one_readable_catalog` (acceptance suite)
- **Ported from:** `GameCatalogTests.Concurrent_saves_all_succeed_and_leave_one_readable_catalog@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): "Add game" and "Change backup folder" can both reach a save once their dialogs close, and nothing upstream serialises them; the survivor must be one complete catalog, not a blend. On v2 all eight null-stamp saves share one session, whose instance gate serialises them, and each save's byte check matches because the previous write updated the baseline.

### BHV-CATALOG-039 — D-01: an edit between load and save is refused and the external bytes survive
- **Test:** `CatalogWriterTests.An_edit_between_load_and_save_is_refused_and_the_external_bytes_survive` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-01: a write goes ahead only when the file is byte-identical to what the session loaded. The test edits the file after the load, saves, and checks the refusal kind, the external bytes and that no temp or safety copy was left.

### BHV-CATALOG-040 — D-02: after a refusal the session shows the external content
- **Test:** `CatalogWriterTests.After_a_refusal_the_session_shows_the_external_content_and_lacks_the_refused_game` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-02: the refused change is not re-applied. The session's current data is the file as the other writer left it, so the user repeats the act on what is really there.

### BHV-CATALOG-041 — D-03: the first write keeps the original bytes as games.json.bak
- **Test:** `CatalogWriterTests.The_first_write_creates_a_bak_with_the_original_bytes` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-03. The original carries a hand-written comment, so a `.bak` that was re-serialised instead of copied would differ.

### BHV-CATALOG-042 — D-03: a second write in the same session leaves the .bak alone
- **Test:** `CatalogWriterTests.A_second_write_in_the_same_session_leaves_the_bak_unchanged` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-03: the `.bak` is the file as it was before this session changed it, so a later write must not replace it with a state the session itself produced. Amended in v2.0 by BHV-CATALOG-065: this holds as long as the session has not adopted a hand edit.

### BHV-CATALOG-043 — D-03: a new session's first write replaces an older .bak
- **Test:** `CatalogWriterTests.A_new_sessions_first_write_replaces_an_older_bak` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-03: each session keeps its own pre-write copy. The test checks the `.bak` holds the bytes the second session started from, not the original of the first.

### BHV-CATALOG-044 — D-03 and D-04: a seeded catalog needs no .bak, its first write keeps the seed
- **Test:** `CatalogWriterTests.A_seeded_catalog_has_no_bak_until_its_first_write_which_keeps_the_seed` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-04: seeding an absent catalog creates no safety copy, because there was nothing to keep. The first write after seeding still makes one, holding the seed bytes.

### BHV-CATALOG-045 — D-06: damaged entries block the save with their lines
- **Test:** `CatalogWriterTests.Damaged_entries_block_the_save_with_their_lines_but_an_unresolvable_backup_root_does_not` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-06: a rewrite would drop the entries that failed to load, which is a lost hand edit. The refusal carries the 1-based lines. An unresolvable `backupRoot` alone does not block, because the template is written back unchanged.

### BHV-CATALOG-046 — D-06: a clean reload lifts the damaged-entry block
- **Test:** `CatalogWriterTests.A_clean_reload_lifts_the_damaged_entry_block_and_the_save_then_succeeds` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-06: the block is not permanent. After the user fixes the file, a reload that comes back clean lets the next save through.

### BHV-CATALOG-058 — D-01 is checked before D-06: a fix on disk gives the changed refusal, not a stale damaged one
- **Test:** `CatalogWriterTests.A_fix_on_disk_without_a_reload_gives_the_changed_refusal_first_and_the_next_save_succeeds` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-01 and D-06: a user who fixed the damaged entries in the editor and then changed something in the app without Refresh gets the reload, not a refusal that names entries which are already fixed. The test fails if D-06 is checked first.

### BHV-CATALOG-047 — D-07: a malformed catalog's session refuses every save
- **Test:** `CatalogWriterTests.A_malformed_catalogs_session_refuses_every_save_and_the_file_keeps_its_bytes` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a malformed file is reported and never written. The session has no baseline, so no save can arise, and the file keeps its bytes with no `.bak`.

### BHV-CATALOG-048 — CAT-05: an externally deleted catalog refuses the save and is seeded again
- **Test:** `CatalogWriterTests.An_externally_deleted_catalog_refuses_the_save_and_the_session_is_seeded_again` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md): a file deleted since the load differs from the loaded bytes, so the save is refused as changed. The reload seeds the file again (CAT-01), and the user repeats the act.

### BHV-CATALOG-049 — CAT-05: a symlinked catalog is written at its target
- **Test:** `CatalogWriterTests.A_symlinked_catalog_is_written_at_its_target_and_the_link_stays_a_link` (Core tests)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the catalog path resolves once, so a link stays a link and the write and the `.bak` land beside the target. Skipped with `platform: symlink` where a link cannot be created.

### BHV-CATALOG-050 — CAT-05: a read-only catalog is refused
- **Test:** `CatalogWriterTests.A_read_only_catalog_gives_a_write_failure_and_keeps_its_bytes_with_no_bak` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a read-only catalog gives `CatalogWriteFailed` on every host, keeps its bytes and makes no `.bak`, because the refusal comes before the safety copy.

### BHV-CATALOG-051 — CAT-05: a catalog held open is refused and leaves no temp
- **Test:** `CatalogWriterTests.A_catalog_held_open_gives_a_write_failure_keeps_its_bytes_and_leaves_no_temp` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): an editor holding the file with `FileShare.Read` makes the replace fail. The save tries again for a moment (BHV-CATALOG-069), then the failure is `CatalogWriteFailed`, the catalog keeps its bytes and the hidden temp is deleted. Skipped with `platform: file-lock` off Windows.

### BHV-CATALOG-052 — D-04: a failed safety copy refuses the write and leaves the catalog alone
- **Test:** `CatalogFaultTests.A_failure_at_any_safety_copy_call_refuses_the_save_and_keeps_the_catalog_identical` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-04: a fault at each call of the safety copy gives `CatalogSafetyCopyFailed` with the catalog byte-identical. A fault at a catalog call gives `CatalogWriteFailed`, again with the old bytes. The test also asserts the safety copy's calls all come before the catalog's.

### BHV-CATALOG-053 — D-05: a crash at any call leaves the complete old or new catalog, safety copy first
- **Test:** `CatalogFaultTests.A_crash_after_any_call_leaves_the_complete_old_or_new_catalog_and_the_safety_copy_first` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-05: a process killed after any counted call leaves the catalog as the complete old or complete new file, and the `.bak` absent or complete. A new catalog without its complete `.bak` fails the test, so a safety copy written in place or after the catalog is caught.

### BHV-CATALOG-060 — D-01 holds across the overlap check: a hand edit saved while it runs is refused and survives
- **Test:** `CatalogWriterTests.A_hand_edit_saved_while_the_overlap_check_is_running_is_refused_and_survives` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-01 and the phase goal "never lose a hand edit": the overlap check resolves paths behind a time limit and can wait seconds on a slow volume, so one byte comparison before it is not enough. The test blocks the canonicalizer during the check, edits the catalog meanwhile, releases it and asserts `CatalogChangedExternally`, the external bytes on disk, no `.bak` and no temp. The safety copy is cut from the bytes of the second comparison, never from the in-memory baseline.

### BHV-CATALOG-061 — A game the next load would drop is refused before any write
- **Test:** `CatalogWriterTests.A_game_the_next_load_would_drop_is_refused_before_anything_is_written` (Core tests)
- **Why it matters:** [Phase 3 context](../../../.planning/phases/03-catalog/03-CONTEXT.md) D-06: `CatalogData` is a public record, so a caller can hand the writer an id that is not a folder name, a duplicate id or a blank field. The next load would drop that entry and D-06 would then refuse every later save until a hand repair, and the save-time overlap check skips an invalid id. The writer applies the loader's rules and refuses with `CatalogInvalidEntry` and the entry's position, with the file, the `.bak` and the session untouched.

### BHV-CATALOG-062 — A cancel after the catalog is replaced still completes the save
- **Test:** `CatalogFaultTests.A_cancel_after_the_catalog_is_replaced_still_saves_and_the_next_save_is_not_refused` (Core tests)
- **Why it matters:** The token cancels a save before its first write only. Once the catalog is replaced, the session's baseline has to follow the new bytes, so the bookkeeping that moves it ignores the token. A cancelled step would throw out of a save that already changed the file and make the next save report the app's own write as an external edit (`CatalogChangedExternally`). The test cancels right after the catalog's replace through the fault seam.

### BHV-CATALOG-063 — A cancel before the catalog is replaced leaves the old catalog and no temp
- **Test:** `CatalogFaultTests.A_cancel_before_the_catalog_is_replaced_leaves_the_old_catalog_and_no_temp_file` (Core tests)
- **Why it matters:** A cancelled save throws and changes nothing (D-05). The hidden `.<name>.<guid>.tmp` beside the catalog or its safety copy is deleted on the way out, so the folder the user hand-edits is not littered. The test cancels after each counted call before the catalog's replace.

### BHV-CATALOG-064 — A cancelled reload keeps the previous baseline
- **Test:** `CatalogWriterTests.A_cancelled_reload_keeps_the_previous_baseline_so_the_next_save_is_not_refused` (Core tests)
- **Why it matters:** A reload clears the baseline before it reads. If the user cancels it, the session returns to the state it had, so the next save is judged against the bytes it last loaded or wrote (D-01) instead of being refused as unreadable until a reload succeeds.

### BHV-CATALOG-065 — D-03 amended: a hand edit adopted by a reload gets its own safety copy
- **Test:** `CatalogWriterTests.A_hand_edit_adopted_by_a_reload_gets_its_own_safety_copy_on_the_next_write` (Core tests)
- **Why it matters:** The phase goal is that a hand edit is never lost. D-03 as first written kept one `.bak` per session, so an edit made mid-session, adopted by the D-02 reload and then rewritten without its comments, was in no safety copy. The owner amended D-03 (SPEC.md, [DECISIONS.md](../../DECISIONS.md)): the safety copy is made once per adopted on-disk version. The test saves once, hand-edits the file, repeats the refused save after the reload, and checks the `.bak` holds the hand edit.

### BHV-CATALOG-066 — A reload that finds the bytes the session wrote keeps the .bak
- **Test:** `CatalogWriterTests.A_reload_that_finds_the_bytes_it_wrote_leaves_the_bak_holding_the_pre_session_file` (Core tests)
- **Why it matters:** BHV-CATALOG-065 resets the safety copy only when a load adopts bytes that differ from what the session last loaded or wrote. A plain Refresh over the session's own output must not make the next write replace the `.bak` with that output, which would lose the pre-session file.

### BHV-CATALOG-068 — Fields the app does not know survive a save
- **Test:** `CatalogWriterTests.Fields_the_app_does_not_know_survive_a_save` (Core tests)
- **Why it matters:** The file may hold a note of the user or a field of a newer version. A rewrite used to drop both without a word; only the `.bak` still had them. They are written back at the end of the object they were in. Comments are still lost, as the template says.

### BHV-CATALOG-069 — A short lock does not refuse a save, and a failed replace never costs the only copy
- **Test:** `PhysicalFileOperationsTests.ReplaceFile_on_a_held_target_waits_one_retry_delay_then_replaces` (Core tests, skipped with `platform: file-lock` off Windows)
- **Test:** `PhysicalFileOperationsTests.A_replace_that_has_removed_the_target_is_finished_by_a_move_also_in_a_later_try` (Core tests)
- **Test:** `CatalogFaultTests.A_replace_that_cost_the_games_list_leaves_the_new_list_in_its_hidden_file` (Core tests)
- **Why it matters:** Found in the review of 2026-12-28. A sync client or a virus scanner often opens a file right after it was written. The replace is now tried up to five times, 200 ms apart, as a move and a delete are. Windows documents one failure of a replace (1176) that has removed the old file already: the new file is then moved into place. When that fails too, the hidden file next to the games list stays, because it is the only copy of the new list; `games.json.bak` holds the list as it was before the first change of the session.
