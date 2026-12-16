---
type: invariant
description: "Restore protects the current save set first, then extracts to a temp sibling, moves the old folder aside and renames the new one in, in that order"
last_verified: 2026-12-16
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L7-L21@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L96-L234@v1.0.2
  - src/SavegameBunker/Services/ReparseFile.cs#L33-L76@v1.0.2
  - SPEC.md#4-restore
  - docs/DECISIONS.md#backup-and-restore
  - .planning/MILESTONE-CONTEXT.md
verified_by:
  - BHV-RESTORE-002
  - BHV-RESTORE-003
  - BHV-RESTORE-005
  - BHV-RESTORE-006
  - BHV-RESTORE-008
  - BHV-RESTORE-009
  - BHV-RESTORE-010
  - BHV-RESTORE-012
  - BHV-RESTORE-019
  - BHV-RESTORE-023
  - BHV-RESTORE-024
  - BHV-RESTORE-025
  - BHV-RESTORE-026
  - BHV-RESTORE-027
  - BHV-RESTORE-028
  - BHV-RESTORE-040
  - BHV-RESTORE-070
  - BHV-RESTORE-090
  - BHV-RESTORE-131
  - BHV-RESTORE-147
---

# Restore ordering

## Promise

Restore never deletes or replaces the current save set before a verified copy of it exists on the
backup destination and the replacement has been extracted and verified beside it.

## Why

Restore is the only destructive operation in the app. Replacing the save folder is only defensible
because the step before it put the current set somewhere safe, and the class remarks in
`RestoreService` call the order "a one-way decision": changing it invalidates every restore guarantee
at once, with no non-destructive fallback to migrate to. The same reasoning is written down in
[SPEC, section 4 Restore](../../../SPEC.md#4-restore) and in the
[design decisions](../../DECISIONS.md#backup-and-restore) ("the order must not change"). The project
rule is repeated for contributors in [CLAUDE.md](../../../CLAUDE.md).

## Failure modes it guards against

- Deleting the live save folder first and then failing to extract: the player has neither set.
- Extracting straight into the live folder: a failure partway leaves old and new files mixed.
- Swapping in an extraction nobody verified: a corrupt archive replaces good saves.
- A safety backup that failed, or that could not read every file, and so does not cover what the swap
  removes (see [partial-archive-is-named](partial-archive-is-named.md)).
- Reordering "for speed" in a later change, because each step looks independent. They are not.

## v1 behaviour

`RestoreService.Restore` runs these stages in this order (`src/SavegameBunker/Services/RestoreService.cs#L96-L234@v1.0.2`):

1. Sweep this game's stale `*.savegamebunker-restore-tmp-*` siblings (never the `-old-` ones).
2. Safety backup: an ordinary backup with the `-pre-restore` suffix. It is owed only when the save
   folder exists and holds a file (`ReparseFile.HasAnyFile`); a failed safety backup aborts, and so does
   one that skipped any file (the archive is deleted again).
3. Confirmation prompt. A declined restore deletes the safety backup it just wrote and changes nothing.
4. Extract into `<saveDir>.savegamebunker-restore-tmp-<guid>`, a same-volume sibling.
5. Verify the extraction against the archive by hashing each entry against the extracted file.
6. Rename the old save folder aside (`...-restore-old-<guid>`), never a recursive delete.
7. Rename the extracted folder into place, then delete the aside folder on a best-effort basis.

Restore also refuses layouts where the swap would delete the archives themselves; that part lives in
[destination-is-the-users-choice](destination-is-the-users-choice.md).

## v2 change

Owner decisions of 2026-12-07 change the front of the sequence and keep the rest:

- **OD13** restore asks first: confirm, then the shared `EnsureBackup` step, then extract and verify
  beside the live folder, then move the old folder aside, then move the new one in. A declined restore
  writes nothing and restore never deletes an archive.
- **OD15** a safety copy is an ordinary backup, often a reused one, so new archives carry no
  `-pre-restore` suffix; the restore result names the archive that served. The legacy reader still
  understands the suffix on v1 archives.
- **OD20** restore probes readability first and stops before any write when a file cannot be read,
  naming it.
- **OD17** `ReparseFile.HasAnyFile` skips a subfolder that throws while it is listed (the `continue`
  statements at `ReparseFile.cs#L53`, `#L63` and `#L72`), so a save folder whose only files sit in an
  unreadable subfolder may read as "nothing to protect" and skip the safety backup. This is a suspected
  v1 defect that no v1 test covers and that v1 will not be investigated for. v2 treats "access denied"
  as never "empty" and proves it with its own tagged acceptance test.

What stays: a verified copy of the current set exists before anything is replaced, the old folder is
moved aside by rename rather than deleted, and the new folder is renamed in only after verification.

### The v2 order as built

The steps are: ask first, then `EnsureBackup`, then extract to a staging sibling, move the live folder
aside, move the new one in, prove by content that the safety copy holds the aside folder,
rename the aside folder to trash, and delete it;
without that proof the aside folder stays and is named in the result.

- The readability probe (OD20) runs after the yes and before `EnsureBackup`.
- A write-once journal is flushed after `EnsureBackup` and before the first restore mutation.
- The swap runs at the resolved target of a linked save folder, which is resolved again right before it.
- A save written between the safety copy and the move-aside puts the old folder back.
- The trash rename comes before the delete, so a folder still named as the old saves is complete.

`RestoreEngine` in `src/SavegameBunker.Core` carries the order, and its call-log tests pin it
(BHV-RESTORE-131 and 147). A failed step takes the decision startup recovery would take on the same
disk ([Restore recovery](../behaviors/restore-recovery.md)).
