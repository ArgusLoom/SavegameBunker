---
type: behavior
description: "Hostile input never makes the engine throw or touch anything outside the save and backup folders: bad strings, damaged catalogs, unusable folders, missing archives and the crafted hostile archives all end in a reported outcome"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - tests/SavegameBunker.Tests/ServiceContractTests.cs#L8-L30@v1.0.2
  - tests/SavegameBunker.Tests/ServiceContractTests.cs#L77-L112@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L141-L150@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L685-L690@v1.0.2
  - 030053d fix(verify): tolerate duplicate zip entry names in verification
  - SPEC.md#error-handling
---

# Robustness

Entries for the error contract in its widest form: every operation of every slice, given input that a hand-edited
`games.json`, a confused user or a damaged disk can produce, returns an outcome and does not throw. The v1 test that held
this (`ServiceContractTests`) enumerated the public service methods by reflection and called each with hostile arguments;
the contract tests do the same through the driver, per slice, and add a second guard: a snapshot of everything below the
test's root except the save folder and the backup folder, which must be identical afterwards. See
[No silent failure](../invariants/no-silent-failure.md) for why a failure must be an outcome and
[Untrusted archive limits](../invariants/untrusted-archive-limits.md) for why an archive is untrusted input.

What counts as hostile is what a real caller can hand the engine: a template or id from a catalog file (blank, unresolved
variable, relative, invalid file-name characters, wildcard characters, very long), a catalog file that is not a catalog, a
folder where a file belongs and the reverse, a missing or locked archive, and the crafted archives of the
[fixture corpus](../concepts/fixture-corpus.md). Values no caller can produce are not hostile input. Every path points into the
test's own temporary root or is deliberately unusable (`%NOT_A_REAL_VARIABLE%`, a relative path, `C:/...` names that cannot exist).

Not held here, with the reason:

- **A game id that is not in the catalog.** v1's services take a game object, never an id, so v1 has no behaviour to port, and
  the neutral outcome types have no code for "not in the catalog". The v1 driver reports it as a mistake in the test set-up and
  throws. v2 reports it as an outcome: `EnsureBackup` fails with `GameNotInCatalog` (BHV-BACKUP-335) and the status check
  reads "no save data" with a path error (BHV-STATUS-141).
- **The archive-name suffix of a backup.** v1's `Backup(game, root, "|<>")` case checks a parameter that only the safety backup
  of a restore uses; no driver operation passes it, so no user input reaches it.
- **The reflected public surface.** `The_public_service_surface_is_exactly_the_cases_plus_the_documented_exemptions` pins the
  shape of v1's API, which v2 does not copy (listed as `impl-detail` in the unmapped tests).

### BHV-ROBUST-001 — Hostile strings never make a path operation throw
- **Test:** `RobustnessContract.Path_operations_return_instead_of_throwing_on_hostile_strings` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a template that cannot resolve is a failure with a reason (`Empty`, `UnresolvedVariable`, `NotAbsolute`, `Unusable`), never an exception and never a half-built path. A resolution is either ok with a path or failed with a kind. No string made of blank, unresolved, relative, wildcard, NUL or 400-character input is a safe game id.

### BHV-ROBUST-002 — A drive root and an existing folder convert to a template
- **Test:** `RobustnessContract.A_drive_root_and_an_existing_folder_convert_to_a_template_instead_of_throwing` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the folder picker and drag-and-drop hand over exactly these two shapes, and the drive root is the one that once broke path comparison.

### BHV-ROBUST-003 — A file that is not a catalog is reported and left alone
- **Test:** `RobustnessContract.A_file_that_is_not_a_catalog_is_reported_and_left_byte_for_byte_alone` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [Absent versus malformed catalog](../invariants/absent-versus-malformed-catalog.md): a truncated brace, an empty or blank file, a JSON array, `null`, a null games list, a games list holding a number and control characters are all `Malformed` with a message, the entries are empty, the bytes are identical afterwards and no file appears beside it. A catalog the user may have hand-edited is never overwritten.

### BHV-ROBUST-004 — The malformed fixture catalog is reported and left alone
- **Test:** `RobustnessContract.The_malformed_fixture_catalog_is_reported_and_left_byte_for_byte_alone` (acceptance suite)
- **Why it matters:** [Absent versus malformed catalog](../invariants/absent-versus-malformed-catalog.md): the one malformed catalog of the corpus, loaded as a copy in the test's root, ends `Malformed` with its bytes untouched and nothing else written. The same fixture holds the catalog behaviour entries; this entry adds the "nothing else changed" guard.

### BHV-ROBUST-005 — A folder where the catalog file belongs is reported, and a save into it fails
- **Test:** `RobustnessContract.A_folder_where_the_catalog_file_belongs_is_reported_and_a_save_into_it_fails` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): loading reports a fatal catalog with a message, and saving, with no load stamp and with a stale one, fails instead of throwing. The folder is still there and nothing below the root changed.

### BHV-ROBUST-006 — A game with a hostile id is dropped and the rest of the catalog loads
- **Test:** `RobustnessContract.A_game_with_a_hostile_id_is_dropped_with_a_problem_and_the_rest_still_loads` (acceptance suite)
- **Why it matters:** [Hand-edited JSON](../pitfalls/hand-edited-json.md): the id becomes a folder name, so an empty or blank id is `MissingId` and `..`, `con`, `a/b` and `a\b` are `UnsafeId`. Exactly one problem is reported, the other game still loads and the file is not rewritten.

### BHV-ROBUST-007 — Hostile command-line arguments and backup folders resolve to an outcome
- **Test:** `RobustnessContract.Hostile_command_line_arguments_and_backup_folders_resolve_to_an_outcome` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): no argument, an empty argument and a blank argument each resolve to a catalog path (the default one), and a backup folder that is unresolved, empty, blank or full of invalid characters is either a path or a failure kind, never both and never neither.

### BHV-ROBUST-008 — A backup of a save template that cannot be used fails and writes nothing
- **Test:** `RobustnessContract.A_backup_of_a_save_template_that_cannot_be_used_fails_and_writes_nothing` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): an unknown variable, a relative path, invalid characters and a wildcard each end in a `Failed` backup with a code and no archive. The size of the save data is zero, the archive list is empty and nothing below the root changed.

### BHV-ROBUST-009 — A backup folder that is a file fails the backup
- **Test:** `RobustnessContract.A_backup_folder_that_is_a_file_fails_the_backup_and_is_not_reachable` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the folder the user chose is honoured, and when it cannot be used the answer is `BackupRootUnavailable`, the folder reads as not reachable, no archive is listed and the file is untouched. v1 lists such a folder as readable and empty; the test does not hold that.

### BHV-ROBUST-010 — A catalog without a usable backup folder reads as unreachable
- **Test:** `RobustnessContract.A_catalog_without_a_usable_backup_folder_reports_it_unreachable_and_free_space_never_throws` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a catalog with no backup folder and a catalog whose folder is gone are both unreachable. Free space of an empty, blank, relative or missing folder is answered (null when unknown) without throwing, and asking never creates the folder.

### BHV-ROBUST-011 — A failed backup leaves the same driver working
- **Test:** `RobustnessContract.A_failed_backup_leaves_the_same_driver_working` (acceptance suite)
- **Ported from:** `ServiceContractTests.A_failed_backup_call_leaves_the_same_service_instance_working@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a failure keeps no state that spoils the next call. One driver instance fails a backup of an unresolvable save folder, then backs up a real one and lists exactly that archive.

### BHV-ROBUST-012 — Deleting an archive removes exactly that file; a missing one fails
- **Test:** `RobustnessContract.Deleting_an_archive_removes_exactly_that_file_and_a_missing_one_fails_instead_of_throwing` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the restore picker deletes archives through this operation. Of two archives one is deleted (`Deleted`), the other stays; deleting the same path again and deleting an empty path are `Failed`, not exceptions. The engine gap reported by the view-model triage (plan 01-16) is held here, with no Ported from line for the picker tests that reach it.

### BHV-ROBUST-013 — Deleting an archive another program holds open fails and keeps the file
- **Test:** `RobustnessContract.Deleting_an_archive_another_program_holds_open_fails_and_keeps_the_file` (acceptance suite)
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the archive open in another program is the expected failure of a delete. It ends `Failed`, the file is still there, and the picker shows a message instead of crashing. Skipped with a `platform:` reason where a file cannot be locked.

### BHV-ROBUST-014 — The status of a save template that cannot be used is reported
- **Test:** `RobustnessContract.The_status_of_a_save_template_that_cannot_be_used_is_reported_not_thrown` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the status sweep runs once per game on every refresh, so one bad template must be a row with a status, not a crash. The result is never `Found`, counts no files, carries a defined comparison and changes nothing.

### BHV-ROBUST-015 — Comparing a path error or an empty folder with no backups returns a verdict
- **Test:** `RobustnessContract.Comparing_a_path_error_or_an_empty_folder_with_no_backups_returns_a_verdict` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the comparison is a total function; the two inputs v1 tested (a path error, and an empty folder with an unreachable backup folder) each give one of the defined verdicts. The exact verdicts are held by the status entries.

### BHV-ROBUST-016 — A known game whose template cannot be used is not a scan hit
- **Test:** `RobustnessContract.A_known_game_whose_template_cannot_be_used_is_not_a_hit_and_does_not_throw` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the table of known games is shipped data, but its templates resolve on every machine differently. An unresolvable one is skipped, an empty table and an empty shared-template query are answered.

### BHV-ROBUST-017 — A restore into a save template that cannot be used fails and changes nothing
- **Test:** `RobustnessContract.A_restore_into_a_save_template_that_cannot_be_used_fails_and_changes_nothing` (acceptance suite)
- **Why it matters:** [Save folder never half-written](../invariants/save-folder-never-half-written.md): the path check comes before any question and any write. The result is `Failed` with `PathUnresolvable`, no question is asked and nothing below the root changed, the archive included.

### BHV-ROBUST-018 — A restore of an archive that does not exist never replaces the saves
- **Test:** `RobustnessContract.A_restore_of_an_archive_that_does_not_exist_never_replaces_the_saves` (acceptance suite)
- **Ported from:** `ServiceContractTests.Every_public_service_method_returns_instead_of_throwing_on_hostile_input@v1.0.2`
- **Why it matters:** [Save folder never half-written](../invariants/save-folder-never-half-written.md): v1's case used a missing archive and a confirmation that answered no, so the pass could never swap a real folder. The test holds both places a missing archive can be: outside the game's backup folder (refused) and inside it (the question is answered no, so the result is `Declined`). Either way the saves are as they were and no staging folder is left.

### BHV-ROBUST-019 — The hostile-names archive creates no device, drive-relative, parent-relative or stream entry
- **Test:** `RobustnessContract.Restoring_the_hostile_names_archive_creates_no_device_drive_relative_parent_relative_or_stream_entry` (acceptance suite)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md) and [Zip entry names](../pitfalls/zip-entry-names.md): the archive holds `CON`, `a.`, `a `, `C:x`, `..\x` and `a:b`. The test copies it into the game's archive folder and restores it through the driver, the only place it is ever extracted. Afterwards no file or folder below the root carries one of those names outside the backups, no staging folder is left, a failed restore left the saves identical and the drive-relative target does not exist or is unchanged. v1 fails the restore: `a.` and `a ` both become `a` on NTFS, so extraction stops with "already exists" (`ArchiveUnreadable`) and v1 removes its staging folder.

### BHV-ROBUST-020 — A crafted archive that cannot be extracted as it stands returns an outcome and keeps the saves
- **Test:** `RobustnessContract.Restoring_a_crafted_archive_that_cannot_be_extracted_as_it_stands_returns_an_outcome_and_keeps_the_saves` (acceptance suite)
- **Why it matters:** [Zip entry names](../pitfalls/zip-entry-names.md): two entries with one name, two names that differ only in case (`case-pair.zip`) and an archive with no entries each end in an outcome. v1 fails all three and the saves are identical: the first two with "already exists" during extraction (`ArchiveUnreadable`), the third with `SwapFailed` because nothing was extracted to put in place, after v1 put the old folder back. Commit 030053d claims verification tolerates duplicate names, but the dictionary at `src/SavegameBunker/Services/BackupService.cs#L689@v1.0.2` still throws on one; it is reached only after extraction succeeded, which a duplicate name prevents, and an exception there would be caught by the caller and reported as a failed restore, so no user-visible outcome differs.
