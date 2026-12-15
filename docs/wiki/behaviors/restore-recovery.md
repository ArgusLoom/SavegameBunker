---
type: behavior
description: "The recovery state table of an interrupted restore as one pure function: which row the journal and the four folders fall into, what is silent, what is asked, and why no prompt is a dead end (RST-07, RST-09)"
last_verified: 2026-12-15
status: stable
applies_to: v2
sources:
  - .planning/phases/05-restore/05-01-PLAN.md
  - .planning/phases/05-restore/05-DECISION-INPUTS.md
  - 18b69dd
---

# Restore recovery

Entries for `RestoreRecoveryTable.Decide` (RST-07, RST-09): the one function that says what happens after a restore was
interrupted. It reads only what the journal and the disk show (the journal condition, whether the save folder existed
before, the presence of the save folder and of its `-old-`, `-tmp-` and `-trash-` siblings, the state of the safety
archive and whether that archive holds everything in the aside folder) and never the catalog. The state table that is its
specification lives in `.planning/phases/05-restore/05-01-PLAN.md`; the plan was written before any restore code, so
the engine and the recovery facade can only agree with it. The tests hold the behaviour and this page maps each ID to its
test. The sentence a user reads is Phase 7's; the decision carries no text.

The function is pure: the same input gives the same decision, with no I/O, no clock and no catalog. A decision is either
exactly one silent action and no choice, or no silent action and a list of choices that always contains `KeepFolders`,
the choice that deletes only the journal file and leaves every folder under its marker name for the startup leftover
report. The order of the entries below follows the table: classification first, then the rows.

### BHV-RESTORE-042 — Decide is total, pure and never a dead end
- **Test:** `RestoreRecoveryTableTests.Decide_is_total_over_all_13608_inputs_and_every_decision_has_no_dead_end` (Core tests; the same class holds the unobservable, unpublished and coverage-normalisation cases)
- **Why it matters:** [Restore ordering](../invariants/restore-ordering.md): the recovery table is only a safety argument if it answers for every state the disk can be in. The test walks all 13608 combinations of journal condition (4), `LiveExistedBefore` (2), the four folder presences (3 each, one of them Unknown), the seven safety states and the three coverages, and requires a non-null decision that is either silent with no choice or a prompt that contains `KeepFolders`. A folder whose presence cannot be read, an unreadable journal and two journals for one target offer `KeepFolders` and nothing else, and a lone journal tmp file that the strict reader refuses is deleted silently, because the process stopped before the publish and no restore step had run. A coverage value counts only when the safety archive is verified and exactly one aside folder exists; for every other input `Decide` returns what it returns for coverage NotChecked.

### BHV-RESTORE-043 — Every input falls into the row the table names
- **Test:** `RestoreRecoveryTableTests.Every_input_maps_to_the_row_the_table_names` (Core tests; `R1_a_journal_beside_an_intact_save_folder_is_discarded_silently` and `The_row_list_covers_all_16_combinations_and_every_row_is_reachable` sit beside it)
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): each of the 16 present/absent combinations of the save folder, the old folder, the staging folder and the trash folder is listed once and maps to rows R1 to R12 (R10 holds two combinations and R11 four), with the four rows outside the grid (a folder that cannot be observed, an unreadable journal, an unpublished journal and two journals for one target). R1 is the case where only the journal is left beside an intact save folder: it is discarded silently, for both values of `LiveExistedBefore` and every safety state.
