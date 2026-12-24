---
type: behavior
description: "Which game-identifier behaviours the acceptance suite holds: deriving an id from a display name and the rule that makes an id safe"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/IdSlug.cs@v1.0.2
  - tests/SavegameBunker.Tests/IdSlugTests.cs@v1.0.2
---

# Game ids

A game's id names a folder under the backup root, so one rule decides which ids are safe and one
function derives a candidate id from a display name. The catalog loader holds a hand-edited id to the
same rule the Add Game dialog enforces. The tests hold the behaviour; this page maps each ID to its test
and does not restate the Given/When/Then. Path templates have their own page,
[Path resolution](path-resolution.md).

### BHV-IDS-001 — Derivation produces the expected id
- **Test:** `PathsContract.Derivation_produces_the_expected_id` (acceptance suite; seven display names)
- **Ported from:** `IdSlugTests.Derivation_produces_the_expected_id@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): the id is the backup folder's name, so the same display name must always yield the same folder.

### BHV-IDS-002 — Derivation is idempotent
- **Test:** `PathsContract.Derivation_is_idempotent_because_a_derived_id_is_valid_input_to_itself` (acceptance suite; seven display names)
- **Ported from:** `IdSlugTests.Derivation_is_idempotent_because_a_derived_id_is_valid_input_to_itself@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a derived id is stored and later fed back through the same rule, and it must not change on the way.

### BHV-IDS-003 — A well-formed id is safe
- **Test:** `PathsContract.Well_formed_id_is_safe` (acceptance suite; four ids)
- **Ported from:** `IdSlugTests.Well_formed_id_is_safe@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): lowercase letters, digits and hyphens are the whole alphabet of an id.

### BHV-IDS-004 — A malformed id is rejected
- **Test:** `PathsContract.Malformed_id_is_rejected_because_it_names_a_backup_folder` (acceptance suite; five ids)
- **Ported from:** `IdSlugTests.Malformed_id_is_rejected_because_it_names_a_backup_folder@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an id with a separator or a traversal segment would name a folder outside its own backup folder.

### BHV-IDS-005 — An empty id is not safe
- **Test:** `PathsContract.Empty_id_is_not_safe_because_it_names_no_folder_at_all` (acceptance suite)
- **Ported from:** `IdSlugTests.Empty_id_is_not_safe_because_it_names_no_folder_at_all@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): an empty id would put archives directly in the backup root.

### BHV-IDS-006 — A Windows reserved device name is not safe
- **Test:** `PathsContract.Windows_reserved_device_name_is_not_safe_even_though_it_passes_the_character_check` (acceptance suite; eight names)
- **Ported from:** `IdSlugTests.Windows_reserved_device_name_is_not_safe_even_though_it_passes_the_character_check@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): a folder called `con` or `nul` cannot be created or addressed normally, whatever backup root it sits under.

### BHV-IDS-007 — An id containing a reserved name as a substring is still safe
- **Test:** `PathsContract.Id_merely_containing_a_reserved_name_as_a_substring_is_still_safe` (acceptance suite; four ids)
- **Ported from:** `IdSlugTests.Id_merely_containing_a_reserved_name_as_a_substring_is_still_safe@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#data-model-gamesjson): only the literal device name is unusable, so `console` or `con-fig` must not be refused.

### BHV-PATHS-030 — A very long name derives an id that can be a folder name
- **Test:** `GameIdTests.A_very_long_name_derives_an_id_that_can_be_a_folder_name` (Core tests)
- **Why it matters:** Windows creates no folder with a name over 255 characters, so a game with such a name could be added and every backup of it failed. `GameId.Derive` cuts the id after 100 characters. An id written by hand is not cut.
