---
type: behavior
description: "Which path-template behaviours the acceptance suite holds, by stable behaviour ID"
last_verified: 2026-12-09
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Services/PathResolver.cs#L25-L175@v1.0.2
  - tests/SavegameBunker.Tests/PathResolverTests.cs@v1.0.2
  - src/SavegameBunker/Services/PathCompare.cs@v1.0.2
  - tests/SavegameBunker.Tests/PathCompareTests.cs@v1.0.2
---

# Path resolution

Entries for how a path template from the catalog becomes an absolute path, how an absolute path
becomes a template again and how two paths are compared. The tests hold the behaviour; this page maps
each ID to its test and does not restate the Given/When/Then. Game identifiers have their own page,
[Game ids](game-ids.md).

Expected folder values in these tests come from the driver (`driver.Folders`), not from the machine. A
failed resolution is reported as a kind (`PathFailureKind`) and, where v1 asserted the message, the
offending token (`Subject`); v1's prose was mapped to the kind by the rule table in `V1Driver.Paths.cs`.

### BHV-PATHS-001 — Forward and back slashes resolve identically
- **Test:** `PathsContract.Forward_and_back_slashes_resolve_identically` (acceptance suite)
- **Ported from:** `PathResolverTests.Forward_and_back_slashes_resolve_identically@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md) accepts forward slashes in every path, so a template written either way must name the same folder.

### BHV-PATHS-002 — The Documents pseudo-variable resolves to the Documents folder
- **Test:** `PathsContract.Resolves_documents_pseudo_variable` (acceptance suite)
- **Ported from:** `PathResolverTests.Resolves_documents_pseudo_variable@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) offers `%DOCUMENTS%` because OneDrive can relocate Documents outside the profile; the template must follow the real folder.

### BHV-PATHS-003 — The Saved Games pseudo-variable resolves to the Saved Games folder
- **Test:** `PathsContract.Resolves_savedgames_pseudo_variable` (acceptance suite)
- **Ported from:** `PathResolverTests.Resolves_savedgames_pseudo_variable@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) offers `%SAVEDGAMES%` because Saved Games is relocatable and has no standard folder enumeration member.

### BHV-PATHS-004 — Forward and back slashes resolve identically after the Saved Games variable
- **Test:** `PathsContract.Forward_and_back_slashes_resolve_identically_for_savedgames` (acceptance suite)
- **Ported from:** `PathResolverTests.Forward_and_back_slashes_resolve_identically_for_savedgames@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) accepts forward slashes in every path, including after a pseudo-variable.

### BHV-PATHS-005 — An unknown variable next to the Saved Games variable is still unresolved
- **Test:** `PathsContract.Savedgames_mixed_with_an_unknown_variable_is_still_reported_as_unresolved` (acceptance suite)
- **Ported from:** `PathResolverTests.Savedgames_mixed_with_an_unknown_variable_is_still_reported_as_unresolved@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a template that cannot be fully resolved is reported, never guessed at.

### BHV-PATHS-006 — The documented environment variables resolve
- **Test:** `PathsContract.Resolves_standard_environment_variables` (acceptance suite)
- **Ported from:** `PathResolverTests.Resolves_standard_environment_variables@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) documents `%APPDATA%`, `%LOCALAPPDATA%` and `%USERPROFILE%` as the standard variables.

### BHV-PATHS-007 — An unknown variable is reported instead of becoming a relative path
- **Test:** `PathsContract.Unknown_variable_is_reported_instead_of_becoming_a_relative_path` (acceptance suite)
- **Ported from:** `PathResolverTests.Unknown_variable_is_reported_instead_of_becoming_a_relative_path@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): an unexpanded variable would otherwise turn into an absolute-looking path under the application folder, plausible and wrong.

### BHV-PATHS-008 — Other process environment variables are not expanded
- **Test:** `PathsContract.Process_environment_variables_outside_the_documented_five_are_not_expanded` (acceptance suite)
- **Ported from:** `PathResolverTests.Process_environment_variables_outside_the_documented_five_are_not_expanded@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) fixes the variable set; `%TEMP%` or `%PATH%` working by accident would make a catalog depend on the machine's environment.

### BHV-PATHS-009 — A literal percent sign is not an unresolved variable
- **Test:** `PathsContract.A_literal_percent_sign_in_a_path_is_not_mistaken_for_an_unresolved_variable` (acceptance suite)
- **Ported from:** `PathResolverTests.A_literal_percent_sign_in_a_path_is_not_mistaken_for_an_unresolved_variable@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a folder such as `100% saves` is a valid folder name, and only a paired `%...%` is a variable. v2 also requires the pair to sit within one path segment, so `100%/50%` is literal text where v1 reported `%/50%` as unresolved; `PathResolverTests` pins that (code review WR-05).

### BHV-PATHS-010 — A relative template without a base directory is rejected
- **Test:** `PathsContract.Relative_template_without_a_base_directory_is_rejected` (acceptance suite)
- **Ported from:** `PathResolverTests.Relative_template_without_a_base_directory_is_rejected@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a relative template with no base directory has nothing to be relative to, so it is reported instead of resolved against the working directory.

### BHV-PATHS-011 — A relative template resolves against the base directory
- **Test:** `PathsContract.Relative_template_resolves_against_the_base_directory` (acceptance suite)
- **Ported from:** `PathResolverTests.Relative_template_resolves_against_the_base_directory@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a relative `backupRoot` resolves next to the catalog file, so the catalog can travel with its backups.

### BHV-PATHS-012 — An absolute template ignores the base directory
- **Test:** `PathsContract.Absolute_template_ignores_the_base_directory` (acceptance suite)
- **Ported from:** `PathResolverTests.Absolute_template_ignores_the_base_directory@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): only a relative template is anchored to the catalog; an absolute one names the folder the user chose.

### BHV-PATHS-013 — An empty template is rejected
- **Test:** `PathsContract.Empty_template_is_rejected` (acceptance suite; null, empty and whitespace rows)
- **Ported from:** `PathResolverTests.Empty_template_is_rejected@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): an empty template names no folder, and saying so is better than resolving it to the current directory.

### BHV-PATHS-014 — A folder under Documents becomes a Documents template
- **Test:** `PathsContract.ToTemplate_folder_directly_under_documents_returns_the_documents_template` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_folder_directly_under_documents_returns_the_documents_template@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a picked folder is stored as a template so the catalog survives Documents being relocated or the machine being replaced.

### BHV-PATHS-015 — The Documents folder itself becomes the bare token
- **Test:** `PathsContract.ToTemplate_documents_root_itself_returns_the_bare_token_with_no_trailing_separator` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_documents_root_itself_returns_the_bare_token_with_no_trailing_separator@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): `%DOCUMENTS%/` and `%DOCUMENTS%` must not be two spellings of one folder in a catalog.

### BHV-PATHS-016 — A folder under AppData becomes an AppData template
- **Test:** `PathsContract.ToTemplate_folder_under_appdata_returns_the_appdata_template` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_folder_under_appdata_returns_the_appdata_template@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): templates keep a catalog usable across user accounts and machines.

### BHV-PATHS-017 — The longest matching root wins
- **Test:** `PathsContract.ToTemplate_longest_matching_root_wins_when_two_candidates_both_match` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_longest_matching_root_wins_when_two_candidates_both_match@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): AppData normally lives inside the profile, and the more specific root is the one that survives a relocation; on a machine that redirects AppData out of the profile there is no second candidate and the test skips with `platform: known-folder`.

### BHV-PATHS-018 — A sibling sharing a name prefix is not templated against Documents
- **Test:** `PathsContract.ToTemplate_sibling_directory_sharing_a_prefix_is_not_templated_against_documents` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_sibling_directory_sharing_a_prefix_is_not_templated_against_documents@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a bare prefix match would store the wrong folder; the result must round-trip to the exact original path.

### BHV-PATHS-019 — A path outside every known root stays absolute with forward slashes
- **Test:** `PathsContract.ToTemplate_path_outside_every_known_root_returns_an_absolute_path_with_forward_slashes` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_path_outside_every_known_root_returns_an_absolute_path_with_forward_slashes@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson) prefers forward slashes in every path; doubled backslashes are JSON's one hand-editing hazard.

### BHV-PATHS-020 — A drive root stays a root
- **Test:** `PathsContract.ToTemplate_keeps_a_drive_root_a_root` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_keeps_a_drive_root_a_root@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): a backup folder on a whole drive is honoured, and `E:` without a separator would mean the current directory on that drive.

### BHV-PATHS-021 — A Documents template round-trips through resolution
- **Test:** `PathsContract.ToTemplate_output_round_trips_through_TryResolve` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_output_round_trips_through_TryResolve@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a stored template must resolve back to the folder that was picked.

### BHV-PATHS-022 — A folder under Saved Games becomes a Saved Games template
- **Test:** `PathsContract.ToTemplate_folder_under_saved_games_returns_the_savedgames_template` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_folder_under_saved_games_returns_the_savedgames_template@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): Saved Games is a relocatable known folder, so a template is stored instead of the machine's path.

### BHV-PATHS-023 — The Saved Games folder itself becomes the bare token
- **Test:** `PathsContract.ToTemplate_savedgames_root_itself_returns_the_bare_token_with_no_trailing_separator` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_savedgames_root_itself_returns_the_bare_token_with_no_trailing_separator@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): one spelling per folder keeps hand-edited catalogs comparable.

### BHV-PATHS-024 — Saved Games wins over the profile root
- **Test:** `PathsContract.ToTemplate_savedgames_wins_over_userprofile_when_both_match` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_savedgames_wins_over_userprofile_when_both_match@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): Saved Games normally lives inside the profile, and only the specific root survives a relocation.

### BHV-PATHS-025 — Documents wins over the profile root
- **Test:** `PathsContract.ToTemplate_documents_wins_over_userprofile_when_both_match` (acceptance suite)
- **Ported from:** `PathResolverTests.ToTemplate_documents_wins_over_userprofile_when_both_match@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): Documents normally lives inside the profile, and only the specific root survives a OneDrive relocation.

### BHV-PATHS-026 — A Saved Games template round-trips through resolution
- **Test:** `PathsContract.Savedgames_template_round_trips_through_TryResolve` (acceptance suite)
- **Ported from:** `PathResolverTests.Savedgames_template_round_trips_through_TryResolve@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a stored template must resolve back to the folder that was picked.

### BHV-PATHS-027 — A folder contains itself and everything below it
- **Test:** `PathsContract.IsSameOrInside_holds_for_a_folder_and_everything_below_it` (acceptance suite; nine path pairs, including drive roots, case, forward slashes and UNC shares)
- **Ported from:** `PathCompareTests.IsSameOrInside_holds_for_a_folder_and_everything_below_it@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): backup leaves its own archive folder out of the walk of the save folder by containment, wherever the user put it, so a drive root must contain what is on it.

### BHV-PATHS-028 — Siblings, parents and prefix lookalikes are not inside
- **Test:** `PathsContract.IsSameOrInside_rejects_siblings_parents_and_prefix_lookalikes` (acceptance suite; five path pairs)
- **Ported from:** `PathCompareTests.IsSameOrInside_rejects_siblings_parents_and_prefix_lookalikes@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): a bare prefix check would treat `E:\xy` as inside `E:\x` and leave an unrelated folder out of the walk as if it were the backup's own.

### BHV-PATHS-029 — A drive root keeps its separator and any other trailing separator is trimmed
- **Test:** `PathsContract.Normalize_keeps_a_drive_root_and_trims_any_other_trailing_separator` (acceptance suite; three paths, observed through `ToTemplate`)
- **Ported from:** `PathCompareTests.Normalize_keeps_a_drive_root_and_trims_any_other_trailing_separator@v1.0.2`
- **Why it matters:** [The destination is the user's choice](../invariants/destination-is-the-users-choice.md): backup compares normalised paths when it decides which folders to leave out, and a trimmed `E:` would mean the current directory on that drive.

### BHV-PATHS-031 — A path that depends on the current directory is never resolved through it
- **Test:** `PathResolverTests.A_path_that_depends_on_the_current_directory_is_never_resolved_through_it` (Core tests; Windows only)
- **Why it matters:** Windows reads `C:` as the current directory of that drive, so typing `C:` on the way to a path offered the app's own folder as "Folder found". A bare drive now means its top. `C:saves`, and `/saves` where no base folder applies, are `PathNotAbsolute`. v1 resolved them through the current directory.
