---
type: concept
description: "The specification of restore recovery: the inputs, the rows R1 to R12, RU, RJ, RT and RC, the step sequence of each action and the one rule for deleting an old save folder"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - docs/DECISIONS.md#backup-and-restore
  - docs/wiki/behaviors/restore-recovery.md
verified_by:
  - BHV-RESTORE-042
  - BHV-RESTORE-043
  - BHV-RESTORE-045
  - BHV-RESTORE-121
  - BHV-RESTORE-122
  - BHV-RESTORE-148
---

# Recovery state table

`RestoreRecoveryTable.Decide` in Core implements this table (RST-07), and this page is its specification. The table
was written before any restore code, so the engine and the startup recovery can only agree with it. Change the table
first, then the code: no row is added, merged or read differently in the code alone. The tests of
[Restore recovery](../behaviors/restore-recovery.md) hold it; ids such as "D-01" are decisions of the plans, and the
ones that still matter are rows of [Design decisions](../../DECISIONS.md#backup-and-restore).

## Inputs

All inputs come from the journal and the disk, never from the games list.

| Symbol | Meaning | Values |
|--------|---------|--------|
| J | Journal condition | `Valid`: a `.json`, or a lone `<id>.json.tmp`, that parses and whose every folder name is the recorded target plus marker plus restore id. `Invalid`: a `.json` that does not parse or fails that check. `StagingOnly`: a lone tmp that the strict reader refuses. `Conflicting`: two valid journals name one target |
| B | The save folder existed before the restore (`LiveExistedBefore`) | true, false |
| L, O, N, T | Live (the save folder), old (`<target>.savegamebunker-restore-old-<id>`), new (`…-tmp-<id>`, the staging folder), trash (`…-trash-<id>`) | `P` a folder is there. `A` not found, and the parent exists. `U` unknown: access denied, an I/O error, the parent missing, or a file where a folder belongs |
| S | The safety archive the journal names | `NoSafetyArchive`, `NotChecked`, `Verified` (the full verification passed and the manifest names this game), `VolumeNotFound` (backup folder unreachable), `Missing` (reachable, file gone), `Unavailable` (locked, cloud offline, access denied), `Corrupt` (verification or manifest failed, or another game) |
| C | Coverage: does the safety archive hold everything in the aside folder? The aside folder is O when O = P and T = A, and T when T = P and O = A | `NotChecked`, `Covered`, `NotCovered`. C counts only when S = `Verified` and exactly one of O and T is present; otherwise `Decide` reads it as `NotChecked` |

`Covered` means that every file in the aside folder has the same path, length and SHA-256 in the safety manifest and
every file was read. Empty folders do not count, and a file that only the manifest has is fine. A known uncovered
file gives `NotCovered` even when another file could not be read. A link, or a top-level `.savegamebunker` folder
that the walk leaves out, gives `NotChecked`, because it was never compared.

A lone tmp that parses counts as a journal because the publish is a rename that nothing flushes, and the journal
folder can sit on another volume than the saves. The content was flushed before the publish. Only a tmp that the
reader refuses proves that the process stopped before any restore change.

## Rows

J = `Valid`. All 16 combinations of L, O, N and T are listed.

| Row | Name | L | O | N | T | How it arises | Decision |
|-----|------|---|---|---|---|---------------|----------|
| R1 | JournalLeft | P | A | A | A | Crash before extraction or after the last cleanup step, or the journal could not be deleted after a complete swap | silent `DiscardJournal` |
| R2 | StagingBesideLive | P | A | P | A | Crash before the swap (the staging folder is never trusted), or a stop inside `PutOldBack` at R3 | silent `CleanStaging` |
| R3 | MidSwap | A | P | P | A | Crash between move-aside and move-in | prompt `FinishRestore`, `PutOldBack`, `KeepFolders`; no `FinishRestore` when C = `NotCovered` |
| R4 | OldOnly | A | P | A | A | Live and staging removed by someone | prompt `PutOldBack`, `KeepFolders` |
| R5 | OldLeftAfterSwap | P | P | A | A | Crash after move-in, before the rename to trash | S = `Verified` and C = `Covered`: silent `CleanLeftover`; else prompt `KeepFolders` |
| R6 | TrashLeftAfterSwap | P | A | A | P | Crash after the rename to trash, before the delete finished | as R5 |
| R7 | LiveRecreatedMidSwap | P | P | P | A | The game created the folder again between move-aside and move-in | prompt `KeepFolders` |
| R8 | StagingAlone | A | A | P | A | Crash before move-in with nothing to protect (B false), or live and old both gone | B false: silent `CleanStaging`. B true and S = `Verified`: prompt `PutOldBack` from the safety archive, `KeepFolders`. Else prompt `KeepFolders` |
| R9 | NothingFound | A | A | A | A | Crash before extraction with no save folder (B false), or the save folder vanished | B false: silent `DiscardJournal`. Else as R8 |
| R10 | TrashAlone | A | A | P or A | P | Live removed by someone after the rename to trash, or a stop inside `PutOldBack` at R10 | B true, S = `Verified`, C = `Covered`: prompt `PutOldBack` from the safety archive, `KeepFolders`. Else prompt `KeepFolders` |
| R11 | OldAndTrash | P or A | P | P or A | P | Never produced by the swap (PPPP, PPAP, APPP, APAP) | prompt `KeepFolders` |
| R12 | Unexpected | P | A | P | P | Never produced by the swap | prompt `KeepFolders` |

Rows outside the presence grid:

| Row | Name | Condition | Decision |
|-----|------|-----------|----------|
| RU | CannotObserve | J = `Valid` and any of L, O, N, T is `U` | prompt `KeepFolders` |
| RJ | JournalUnreadable | J = `Invalid` | prompt `KeepFolders`, which deletes only that file; "Open folder" shows the journal folder |
| RT | JournalNotPublished | J = `StagingOnly` | silent `DeleteUnpublishedJournal` |
| RC | JournalConflict | J = `Conflicting` | prompt `KeepFolders` for each journal |

S and C change only these things: `PreviousSavesAreSafe` (J = `Valid`, nothing unknown, S = `Verified`, and either
no aside folder or a covered one), silent or prompted in R5 and R6, whether R3 offers `FinishRestore` and whether
that deletes the old folder, and whether R8, R9 and R10 offer the safety archive as a source. `PutOldBack` from the
old folder in R3 and R4 is offered in every safety state, so an unreachable backup drive never blocks it. No row
takes saves from the trash folder, and no row offers to undo a finished swap.

## One deletion rule

An old folder (O or T) is deleted only when S = `Verified` and C = `Covered`, proven by content (owner decision,
2026-12-12). A click never replaces the proof. Where it is missing, the folder keeps its name, is named in the result
and appears in the report of leftover folders at the next start. It may be the last copy of the previous saves.

## Choices and steps

`KeepFolders` deletes only the journal and leaves every folder under its name. Every prompt offers it, so no state
blocks a game for good. "Not now" and "Open folder" change nothing and are not part of the decision. Each step
sequence can be stopped after any step: the disk then falls into another row, which settles it.

| Action at row | Steps | Rows after each step |
|---------------|-------|----------------------|
| `DiscardJournal`, `DeleteUnpublishedJournal`, `KeepFolders` | delete the journal | none |
| `CleanStaging` | delete N; delete the journal | R1 or R9, none |
| `FinishRestore` at R3 | check N against the restored archive (manifest hashes; a v1 backup by length and CRC-32). C = `Covered`: check O again; move N to L; move O to T; delete T; delete the journal. Else: move N to L; delete the journal; O stays as a leftover | covered: R3, R3, R5, R6, R1, none. Else: R3, R5, none |
| `CleanLeftover` at R5 | check O again; move O to T; delete T; delete the journal | R5, R6, R1, none |
| `CleanLeftover` at R6 | check T again; delete T; delete the journal | R6, R1, none |
| `PutOldBack` at R3 | move O to L; delete N; delete the journal | R2, R1, none |
| `PutOldBack` at R4 | move O to L; delete the journal | R1, none |
| `PutOldBack` at R8 and R9 | delete N if present; extract the safety archive to N; verify N; move N to L; delete the journal | R9, R8, R8, R1, none |
| `PutOldBack` at R10 | as at R8; then check T again, delete T, delete the journal | R10, R10, R10, R6, R6, R1, none |

A failed delete of a staging or trash folder, or a failed move of O to T, ends the action as done with a leftover:
the journal is deleted and the folder is named. So a folder that is still named `-old-` is always complete. At R10
the trash is deleted last, because until the move-in it may be the only local copy.

**The check again.** The decision was made when the folders were assessed, and a prompt can stay open for hours
while a sync client writes into them. So an action that deletes an aside folder computes its coverage again, by
content, as its last read before its first change (at R10 after the move-in, right before the delete). Any result
but `Covered` stops with nothing changed, or at R10 keeps the trash as a leftover. Execute also reads the four
folders and the safety archive's length and time again and returns "state changed" when anything differs from what
the player saw. What remains: a file written after its hash and before the delete is deleted unseen.

## Failures of a running restore

A restore that fails while it runs uses the same table, so there is one set of rules.

| Failure | Row | What the engine does |
|---------|-----|----------------------|
| Extraction or verification, before the move-aside | R1, R2 or R8 | deletes staging and journal; if a delete fails, the journal stays and the next start settles it silently |
| Move-aside | R2 | cleans staging and journal; the save folder is untouched |
| A save changed since the read check (compared by length and time) | R3 | puts the old folder back itself |
| Move-in, the save folder absent | R3 (B true), R8 or R2 (B false) | puts the old folder back, or cleans staging; the journal stays only if that fails too |
| Move-in, the save folder was created again | R7 | changes nothing; the question comes at the next start |
| The content check after the move-in is not `Covered` | R5 | keeps the old folder, deletes the journal, names the folder in the result |
| Rename to trash or delete of the trash | R5 or R6 | names the leftover, deletes the journal |
| Delete of the journal after a complete swap | R1 | the next start discards it silently; until then a restore of that folder is refused |

The first check after the move-aside compares length and time only, against the read check that ran before the safety
copy: a hash pass there would lengthen the time without a save folder. A writer that keeps both passes it, and the
content check after the move-in catches it.

## Totality

The input space is 4 journal conditions, 2 values of B, 3 presences for each of 4 folders, 7 safety states and
3 coverages: 13,608 inputs. The tests walk all of them and hold that every decision is either one silent action and
no choice, or a list of choices that contains `KeepFolders`.
