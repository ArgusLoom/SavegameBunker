---
type: invariant
description: "After a restore the save folder holds either the whole previous set or the whole archive, and a failed restore leaves it exactly as it was"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L138-L234@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L318-L352@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L648-L730@v1.0.2
  - SPEC.md#4-restore
  - SPEC.md#why-one-save-directory-per-entry
  - docs/DECISIONS.md#backup-and-restore
verified_by:
  - BHV-RESTORE-001
  - BHV-RESTORE-011
  - BHV-RESTORE-013
  - BHV-RESTORE-016
  - BHV-RESTORE-017
  - BHV-RESTORE-018
  - BHV-RESTORE-019
  - BHV-RESTORE-020
  - BHV-RESTORE-021
  - BHV-ROBUST-017
  - BHV-ROBUST-018
---

# The save folder is never left half-written

## Promise

The save folder afterwards holds exactly the archive contents with nothing left over from the previous
set, and when a restore fails it holds exactly what it held before.

## Why

[SPEC section 4](../../../SPEC.md#4-restore) states it as restore's strongest guarantee: the folder holds
either entirely the old set or entirely the new one. The reasoning for keeping one directory per catalog
entry ([why one save directory per entry](../../../SPEC.md#why-one-save-directory-per-entry)) rests on it:
N directories would mean N swaps and turn "guaranteed" into "merely likely". The order of the steps that
achieve it is in [restore-ordering](restore-ordering.md).

## Failure modes it guards against

- A recursive delete that meets a locked file partway and leaves old and new content mixed
  (dotnet/runtime#27958, cited in the code comment). The old folder is renamed aside instead.
- An extraction that fails or is cut off partway: it happens in a temp sibling, never in the live folder.
- A structurally valid archive whose content is corrupt: the extraction is hashed against the archive
  before the swap (`BackupService.DescribeVerificationFailure`), so corruption fails before the swap, not after.
- The final rename failing after the old folder was moved aside, leaving the game with no save folder.
- Leftover files from the previous save set surviving inside the restored folder.
- Stale temp siblings from an earlier failed attempt piling up or, worse, being swept when they hold
  the only copy of the user's data.

## v1 behaviour

- Extraction and verification happen in `<saveDir>.savegamebunker-restore-tmp-<guid>`
  (`src/SavegameBunker/Services/RestoreService.cs#L138-L166@v1.0.2`). A failure deletes the temp folder and returns a failed result.
- The swap is two same-volume renames (`#L168-L226`): the live folder moves to
  `<saveDir>.savegamebunker-restore-old-<guid>`, then the temp folder moves to `<saveDir>`.
- If the second rename fails, the aside folder is renamed straight back and the extracted copy is
  deleted. If that rename-back also fails, the aside folder stays beside the save folder and the
  extracted copy is kept. The cleanup sweep never matches `-old-` siblings, because one of them may be
  the user's only copy (`#L318-L352`).
- A restore afterwards holds exactly the archive: there is no merge with the old set.
- The old aside folder is deleted last, best effort. A failure there changes nothing about correctness.

## v2 change

None decided for the guarantee itself. Two owner decisions change what the swap acts on, and one adds
checks before it; both are described in [restore-ordering](restore-ordering.md) and
[links-are-never-followed](links-are-never-followed.md) (OD17 for a save folder that is a link). The v2
restore also sets each file's last-write time from the manifest after extraction, so the status right
after a restore reads "up to date" (milestone context, section C1).
