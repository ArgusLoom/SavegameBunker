---
type: invariant
description: "v1 honours whatever backup folder the user chose, including one on the save data's own volume, and never refuses, warns or relocates by where it points"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Services/BackupService.cs#L9-L28@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L302-L330@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L547-L576@v1.0.2
  - src/SavegameBunker/Services/DriveHints.cs#L5-L43@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L278-L310@v1.0.2
  - SPEC.md#backup-destination
  - SPEC.md#3-backup
  - docs/DECISIONS.md#backup-and-restore
  - .planning/MILESTONE-CONTEXT.md
verified_by:
  - BHV-BACKUP-115
  - BHV-BACKUP-116
  - BHV-BACKUP-118
  - BHV-BACKUP-121
  - BHV-BACKUP-122
  - BHV-BACKUP-123
  - BHV-BACKUP-124
  - BHV-BACKUP-125
  - BHV-BACKUP-126
  - BHV-BACKUP-127
  - BHV-RESTORE-007
  - BHV-RESTORE-032
  - BHV-RESTORE-033
  - BHV-RESTORE-034
  - BHV-RESTORE-035
  - BHV-RESTORE-036
  - BHV-RESTORE-037
  - BHV-ROBUST-009
---

# The destination is the user's choice

## Promise

In v1 the backup destination is whatever folder the user picked: a USB stick, an external SSD, a NAS
share, a second disk or the same disk as the saves. No code path refuses, warns about, redirects or
relocates a backup because of where it points, and volume type is never a rule.

## Why

[SPEC, backup destination](../../../SPEC.md#backup-destination) says same-disk backups still cover the way
save data is lost most often (the game overwriting a save, a corrupt file, a bad patch or mod, an uninstall
cleaning up the save folder, wanting a state before trying something) and that refusing them would trade
the common cases for the rare one, disk failure. The trade-off is stated in the document and respected at
runtime without comment. `DriveType.Removable` is not a rule anywhere because external USB drives report as
`Fixed`. The [design decisions](../../DECISIONS.md#backup-and-restore) repeat both rules.

## Failure modes it guards against

- A removable-only rule leaving users without a USB stick unable to back up, and failing on external SSDs.
- A warning about a deliberate choice becoming noise that users learn to ignore.
- A silent redirect putting archives where the user did not look for them.
- Treating "writable" as a property of the volume. v1 proves it with a real write-then-delete probe on
  every backup (`src/SavegameBunker/Services/BackupService.cs#L547-L576@v1.0.2`) and never reads `DriveInfo` or an ACL for it.

## v1 behaviour

- The class remarks of `BackupService` forbid inspecting the volume
  (`src/SavegameBunker/Services/BackupService.cs#L9-L28@v1.0.2`). A destination that is unreachable or not writable fails the backup
  with a message naming the path, and writes nothing.
- A backup folder inside the game's own save folder, or equal to it, is honoured: the archive walk steps
  over exactly the folders that hold backups (`BackupService.ArchiveWalkRules`, `#L302-L330`).
- Volume type picks only a starting folder in the picker (`src/SavegameBunker/Services/DriveHints.cs#L5-L43@v1.0.2`); it never feeds
  the stored `backupRoot` or the backup.
- Restore is the one place a layout is refused, and for a different reason: restore renames the save
  folder aside and deletes it, which would delete archives that lie inside it, including the safety backup
  just written (`RestoreService.DescribeLayoutRefusal`, `src/SavegameBunker/Services/RestoreService.cs#L278-L310@v1.0.2`). Backing up
  in such a layout stays supported. See [restore-ordering](restore-ordering.md).

## v2 change

**OD1** narrows the scope of "no refusal at all" and leaves the volume rule alone. v2 refuses a layout in
which a backup root, any game's archive folder `<backupRoot>/<id>` and any game's save folder are equal
to, inside or contain one another. The check runs on resolved paths when the catalog loads, when the
backup folder is chosen, when a game is added or changed, and again before every backup and every restore
swap. Affected rows say why in plain language and offer one guided fix; the catalog still loads and
nothing is moved or deleted without the user's choice. This also removes the exclusion machinery from the
walk.

Unchanged in v2: the volume rule. OD1 narrows only the scope of the "honoured without comment" rule, so
a same-disk backup, a removable drive and a network share stay valid as long as the folders do not
overlap, and volume type stays out of every rule.
