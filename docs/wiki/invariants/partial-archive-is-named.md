---
type: invariant
description: "A backup that could not read every file is named -partial and is never presented as a complete copy; a backup with nothing readable writes nothing"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L118-L123@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L178-L186@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L198-L205@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L665-L678@v1.0.2
  - src/SavegameBunker/Models/BackupArchive.cs#L41-L58@v1.0.2
  - src/SavegameBunker/Services/BackupComparer.cs#L56-L68@v1.0.2
  - src/SavegameBunker/ViewModels/GameActions.cs#L151-L153@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L100-L123@v1.0.2
  - SPEC.md#3-backup
  - docs/DECISIONS.md#backup-and-restore
verified_by:
  - BHV-BACKUP-008
  - BHV-BACKUP-009
  - BHV-BACKUP-010
  - BHV-BACKUP-011
  - BHV-STATUS-003
  - BHV-STATUS-004
  - BHV-BACKUP-262
  - BHV-BACKUP-263
  - BHV-BACKUP-281
  - BHV-BACKUP-287
  - BHV-BACKUP-295
  - BHV-BACKUP-306
---

# A partial archive is named

## Promise

An archive that is missing files says so in its name, never counts as the copy that makes a game "up to
date", is never picked automatically for restore, and a backup that could read no file writes no archive.

## Why

[SPEC section 3](../../../SPEC.md#3-backup) says a file the backup cannot read (locked by a running game,
access denied) is left out with a warning and the archive's name carries `-partial`. The archive stays
listed and restorable by hand. When nothing at all could be read, an empty archive would become the newest
backup, so the backup fails and writes nothing.

## Failure modes it guards against

- A silently incomplete archive passing verification: the skipped paths are removed from both sides of
  the comparison, so without the name an incomplete archive would verify clean
  (`BackupService.cs#L118-L123` and `#L665-L678@v1.0.2`).
- An incomplete archive that reads "up to date" and hides that a save was never captured.
- Bulk restore choosing an incomplete archive and replacing the live saves with a subset.
- A zero-entry archive becoming the newest backup and being restored over real saves.
- A safety backup with gaps that does not cover what restore is about to replace.

"Partial" here is the named, finished archive. It is not a half-written file: a backup is staged as
`.<guid>.zip.tmp` and renamed only after it is complete and verified, so an interrupted backup leaves no
`.zip` behind (SPEC section 3).

## v1 behaviour

- The suffix is added when the walk skipped at least one path: `-partial` after any caller suffix
  (`src/SavegameBunker/Services/BackupService.cs#L198-L205@v1.0.2`). With a collision number the shape is
  `yyyy-MM-dd_HHmmss[-pre-restore][-partial][-N].zip`.
- `BackupArchive.IsPartial` recognises the name, including the collision-suffixed form
  (`src/SavegameBunker/Models/BackupArchive.cs#L41-L58@v1.0.2`).
- `BackupComparer` takes the newest complete archive for "up to date"; when only a partial one is at or
  after the last change the verdict is its own, `LastBackupPartial`
  (`src/SavegameBunker/Services/BackupComparer.cs#L56-L68@v1.0.2`).
- Bulk restore picks the newest archive that is neither a safety backup nor partial
  (`src/SavegameBunker/ViewModels/GameActions.cs#L151-L153@v1.0.2`).
- When every file was skipped the backup fails and writes nothing (`src/SavegameBunker/Services/BackupService.cs#L178-L186@v1.0.2`).
- A safety backup that skipped files is deleted again and the restore aborts
  (`src/SavegameBunker/Services/RestoreService.cs#L100-L123@v1.0.2`).
- A partial backup succeeds with a warning that names the paths left out, and a bulk run keeps that
  warning in its closing message.

## v2 change

- **OD12** the name stops carrying the fact. Every new archive holds `.savegamebunker/manifest.json` with a
  completeness flag and the skipped paths, and the game's files stay at the archive root. Backup still
  marks an incomplete archive `-partial` and names what is missing. The legacy reader keeps interpreting
  v1 names, `-partial` included.
- **OD20** restore probes readability first and stops before any write when a file cannot be read, so it
  never writes a `-partial` archive just to refuse. A partial archive stays only after the Backup
  button.
- **OD8** skip-if-unchanged is never decided against a `-partial` or legacy archive.
- **OD15** new archives carry no `-pre-restore` suffix, which also changes the name shapes above.

### How v2 proves it (Phase 4)

The v2 backup engine keeps the promise and adds a reason for each case. A file that cannot be opened is skipped
before its entry exists and named in the manifest's `skipped` list with its cause (BHV-BACKUP-262); a held file
makes a `-partial` archive that names it (BHV-BACKUP-281); when every source fails nothing is left behind
(BHV-BACKUP-263, BHV-BACKUP-287). A caller that accepts no partial archive gets none (BHV-BACKUP-295), and a live
file that cannot be read is never used to call a game unchanged (BHV-BACKUP-306). Access denied is a named
partial or a named failure, never an empty archive. The manifest, not only the name, records completeness
([Archive manifest](../concepts/archive-manifest.md)).
