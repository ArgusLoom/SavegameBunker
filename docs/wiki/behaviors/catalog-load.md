---
type: behavior
description: "How a catalog file is found, seeded, read and validated: absent versus malformed, which entries are dropped and why, and how the backup folder resolves"
last_verified: 2026-12-10
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/GameCatalog.cs#L58-L132@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L240-L319@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L321-L352@v1.0.2
  - tests/SavegameBunker.Tests/GameCatalogTests.cs#L30-L249@v1.0.2
  - tests/SavegameBunker.Tests/GameCatalogTests.cs#L565-L596@v1.0.2
  - SPEC.md#catalog-bootstrap
  - docs/DECISIONS.md#catalog-and-configuration
---

# Catalog load

Entries for everything that happens between a catalog path and a usable list of games: which file is
chosen, what happens when it is absent or broken, which entries are dropped with a reason, and how the
backup folder it names is resolved. The tests hold the behaviour; this page maps each ID to its test and
does not restate the Given/When/Then. Writing the catalog back is on [Catalog save](catalog-save.md); the
promise behind the first group of entries is the invariant
[Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md).

The driver reports a load as `CatalogLoadResult`: whether the file was seeded, a fatal kind (`Malformed` or
`Unreadable`) with the engine's own report, the valid games and backup folder template, and the dropped
entries as `CatalogProblem` values. A dropped entry is identified by its kind and its subject, the label the
problem leads with (the display name, the id when the display name is what is missing, `entry N`, or
`backupRoot`); the engine's wording is not part of the contract. v1 reported problems and the fatal text as
prose only, so `V1Driver.Catalog.cs` classified them with rule tables that cited their `GameCatalog.cs` line and
threw on text they did not know. The fatal kind is `Malformed` when the content could not be parsed and
`Unreadable` when the file could not be read. Every catalog is written into the test's own world or copied
there from the fixture corpus first; no fixture is loaded in place.

The shipped `src/SavegameBunker/games.json` is pinned byte for byte against the seed template by a v1 test
(`GameCatalogTests.Shipped_games_json_is_the_same_empty_seed_template_a_fresh_run_would_write`). That is a
build-output detail with no driver-visible outcome, so it is listed in `unmapped-v1-tests.md` and not ported.
What it protects, a fresh build starting with an empty list, is BHV-CATALOG-001 and BHV-CATALOG-004.

### BHV-CATALOG-001 — A missing catalog file is seeded and the result says so
- **Test:** `CatalogContract.Missing_file_is_seeded_and_the_result_says_so` (acceptance suite)
- **Ported from:** `GameCatalogTests.Missing_file_is_seeded_and_the_result_says_so@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): an absent file is the one case where the app writes the template.

### BHV-CATALOG-002 — A catalog loads its games and its backup folder
- **Test:** `CatalogContract.Loads_games_and_backup_root` (acceptance suite)
- **Ported from:** `GameCatalogTests.Loads_games_and_backup_root@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the catalog is the app's entire configuration, the backup folder included.

### BHV-CATALOG-003 — Comments and trailing commas are accepted
- **Test:** `CatalogContract.Comments_and_trailing_commas_are_accepted` (acceptance suite)
- **Ported from:** `GameCatalogTests.Comments_and_trailing_commas_are_accepted@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the seeded template explains itself in comments, and hand-edited files keep working.

### BHV-CATALOG-004 — The seeded template loads cleanly on the next start
- **Test:** `CatalogContract.Seeded_template_loads_cleanly_on_the_next_start` (acceptance suite)
- **Ported from:** `GameCatalogTests.Seeded_template_loads_cleanly_on_the_next_start@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a seed that did not parse would turn the first start into a broken-catalog report.

### BHV-CATALOG-005 — A malformed catalog is reported and left byte for byte alone
- **Test:** `CatalogContract.Malformed_file_is_reported_and_left_byte_for_byte_alone` (acceptance suite)
- **Ported from:** `GameCatalogTests.Malformed_file_is_reported_and_left_byte_for_byte_alone@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): overwriting a broken file would destroy a catalog the user hand-edited. v1 compared the text; the contract compares the bytes and also requires the report to name the file.

### BHV-CATALOG-006 — A null games list is a fatal report, not a crash, and the file is left alone
- **Test:** `CatalogContract.Games_null_is_reported_as_fatal_not_a_crash` (acceptance suite)
- **Ported from:** `GameCatalogTests.Games_null_is_reported_as_fatal_not_a_crash@v1.0.2`
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): startup has no fatal path, so valid JSON of the wrong shape is reported like any other malformed file.

### BHV-CATALOG-007 — A null entry in the games list is named and dropped
- **Test:** `CatalogContract.A_null_entry_in_games_is_named_and_dropped_not_a_crash` (acceptance suite)
- **Ported from:** `GameCatalogTests.A_null_entry_in_games_is_named_and_dropped_not_a_crash@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#catalog-bootstrap): a problem in one entry is reported at load time, and the valid entries still load. The subject `entry 2` is the position v1's message named.

### BHV-CATALOG-008 — An entry with a missing field is named and dropped
- **Test:** `CatalogContract.Entry_with_a_missing_field_is_named_and_dropped` (acceptance suite)
- **Ported from:** `GameCatalogTests.Entry_with_a_missing_field_is_named_and_dropped@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an entry without a save folder could only fail later, at a button press, with no hint why. The contract asserts the kind `MissingSaveDir` and the entry's display name as the subject.

### BHV-CATALOG-009 — A duplicate id is reported and the second entry dropped
- **Test:** `CatalogContract.Duplicate_id_is_reported_and_the_second_entry_dropped` (acceptance suite)
- **Ported from:** `GameCatalogTests.Duplicate_id_is_reported_and_the_second_entry_dropped@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): the id names the backup folder, so two games sharing one would write into the same folder; the first entry wins and the second is named.

### BHV-CATALOG-010 — An unsafe id is rejected because it names a backup folder
- **Test:** `CatalogContract.Unsafe_id_is_rejected_because_it_names_a_backup_folder` (acceptance suite; four ids)
- **Ported from:** `GameCatalogTests.Unsafe_id_is_rejected_because_it_names_a_backup_folder@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an id is restricted to `a-z`, `0-9` and `-` so it can never escape the backup folder; a hand-edited id is held to the same rule as one typed in the Add Game dialog ([Game ids](game-ids.md)).

### BHV-CATALOG-011 — An unresolvable backup folder is reported without dropping the games
- **Test:** `CatalogContract.Unresolvable_backup_root_is_reported_without_dropping_the_games` (acceptance suite)
- **Ported from:** `GameCatalogTests.Unresolvable_backup_root_is_reported_without_dropping_the_games@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a bad `backupRoot` is a setting the user can fix, and must not hide the game list. The subject is `backupRoot`.

### BHV-CATALOG-012 — A relative backup folder resolves next to the catalog file
- **Test:** `CatalogContract.Relative_backup_root_resolves_next_to_the_catalog_file` (acceptance suite)
- **Ported from:** `GameCatalogTests.Relative_backup_root_resolves_next_to_the_catalog_file@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an executable and its catalog on a removable drive keep pointing at their own backups whatever drive letter Windows hands out.

### BHV-CATALOG-013 — An absent backup folder is not a problem but does not resolve
- **Test:** `CatalogContract.Absent_backup_root_is_not_a_problem_but_does_not_resolve` (acceptance suite)
- **Ported from:** `GameCatalogTests.Absent_backup_root_is_not_a_problem_but_does_not_resolve@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#1-catalog): until a backup folder is set, the first backup asks for one; a catalog without it is valid.

### BHV-CATALOG-030 — A command-line catalog path wins over the default location
- **Test:** `CatalogContract.Command_line_argument_wins_over_the_default_location` (acceptance suite)
- **Ported from:** `GameCatalogTests.Command_line_argument_wins_over_the_default_location@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#which-catalog-is-loaded): resolution is stateless, so one executable can drive any number of catalogs. The default is read from the driver (`DefaultCatalogPath`), which v1's test read from the engine.

### BHV-CATALOG-031 — The comments fixture loads its game and its relative backup folder
- **Test:** `CatalogContract.The_comments_fixture_loads_its_game_and_relative_backup_root` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): line, block and inline comments in a hand-edited file must not stop it loading; this is the fixture corpus entry that covers all three forms.

### BHV-CATALOG-032 — The trailing-commas fixture loads both games
- **Test:** `CatalogContract.The_trailing_commas_fixture_loads_both_games` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): trailing commas are the commonest hand-editing slip and are accepted, in objects and in the games list alike.

### BHV-CATALOG-033 — The forward-slashes fixture keeps every template as written
- **Test:** `CatalogContract.The_forward_slashes_fixture_keeps_every_template_as_written` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): forward slashes are valid in every catalog path and are the form the seeded template shows, because doubled backslashes are JSON's one hand-editing hazard. A load must not rewrite them.

### BHV-CATALOG-034 — The malformed fixture is reported and left byte for byte alone
- **Test:** `CatalogContract.The_malformed_fixture_is_reported_and_left_byte_for_byte_alone` (acceptance suite)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): the fixture is a truncated, realistic hand-edit, and the bytes after the load are compared with the fixture's own.

### BHV-CATALOG-035 — The empty-games fixture loads with no games and a backup folder beside the catalog
- **Test:** `CatalogContract.The_empty_games_fixture_loads_with_no_games_and_a_backup_root_beside_the_catalog` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#catalog-bootstrap): a valid catalog with no games is the normal first-run state after seeding and is not a problem.

### BHV-CATALOG-036 — A catalog that cannot be read is reported unreadable and left alone
- **Test:** `CatalogContract.A_catalog_that_cannot_be_read_is_reported_unreadable_and_left_alone` (acceptance suite)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a file that exists but cannot be opened is neither absent (no seed over it) nor malformed (nothing to parse), and is never touched. The test locks the file with an exclusive open for the duration of the load.

### BHV-CATALOG-037 — An entry without an id is named and dropped
- **Test:** `CatalogContract.An_entry_without_an_id_is_named_and_dropped` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the id names the backup folder, so an entry without one cannot be backed up and is reported by its display name.

### BHV-CATALOG-038 — An entry without a display name is named by its id and dropped
- **Test:** `CatalogContract.An_entry_without_a_display_name_is_named_by_its_id_and_dropped` (acceptance suite)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the display name is what the UI shows, so with nothing to show the problem names the id instead.

### BHV-CATALOG-054 — CAT-02: a catalog in a missing folder is reported and nothing is created
- **Test:** `CatalogLoadTests.A_catalog_in_a_missing_folder_is_unavailable_and_nothing_is_created` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a missing or unreachable folder is `CatalogFolderUnavailable`, never a reason to create the folder or to seed a file somewhere else.

### BHV-CATALOG-055 — CAT-02, CAT-04: a catalog path that does not resolve in time is unavailable
- **Test:** `CatalogLoadTests.A_catalog_path_that_does_not_resolve_within_the_time_limit_is_unavailable_without_waiting` (Core tests)
- **Why it matters:** [Design decisions](../../DECISIONS.md#catalog-and-configuration) (CAT-02): a blocked canonicalizer on a fake clock stands in for a dead share. The load ends when the time limit passes, while the resolve is still blocked, and reports `CatalogFolderUnavailable`.

### BHV-CATALOG-056 — A damaged entry reports the line its object starts on
- **Test:** `CatalogLoadTests.A_damaged_entry_reports_the_line_its_object_starts_on_with_a_bom_and_comments_present` (Core tests)
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the line counts on the BOM-stripped bytes and skips line and block comments, so it matches what the user sees in the editor (UI-SPEC section 9).

### BHV-CATALOG-057 — A file over MaxCatalogBytes is malformed and untouched
- **Test:** `CatalogLoadTests.A_file_over_the_size_limit_is_malformed_and_untouched` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a catalog above 4 MiB is not a catalog this app wrote, so it is reported as malformed and left alone.

### BHV-CATALOG-059 — T-03-01: the size check runs before the read
- **Test:** `CatalogLoadTests.The_size_check_runs_before_the_read_so_a_one_gibibyte_file_is_reported_without_reading_it` (Core tests)
- **Why it matters:** [Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md): a 1 GiB file, made with `SetLength`, is reported as malformed while the file cannot be read at all (an exclusive handle on Windows, mode 000 elsewhere). A load that read the file first would end as `CatalogUnreadable`, so the proof needs no timer and no allocation count. Skipped with `platform: file-lock` where the user reads a file with no permission bits, which is root (the Linux leg runs as root).

### BHV-CATALOG-067 — A command-line argument that is not a path loads as unreadable and never throws
- **Test:** `CatalogLoadTests.A_command_line_argument_that_is_not_a_path_does_not_throw_and_loads_as_unreadable` (Core tests)
- **Why it matters:** [SPEC.md](../../../SPEC.md#catalog-bootstrap): startup has no fatal path. `ResolveCatalogPath` runs before the window exists, so an illegal first argument must not escape as an exception and end in the "could not start" box. It comes back as given, and the session reports `CatalogUnreadable` in the window like any other unreadable catalog.
