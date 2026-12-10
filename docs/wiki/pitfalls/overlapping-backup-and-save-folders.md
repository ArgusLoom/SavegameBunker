---
type: pitfall
description: "Why excluding the backup folder from a save-folder walk by location or by name needed many fixes in v1, and what the rebuild checks instead now that overlapping folders are refused"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L302-L361@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L992-L1038@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L63-L90@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1289-L1626@v1.0.2
  - CHANGELOG.md#L56-L61@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - 34db26f
  - f5bcaf8
  - f8a03ed
  - 43c065b
  - 995d9f7
verified_by:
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
---

# Overlapping backup and save folders

## Trap

Letting the backup folder, a game's archive folder and a save folder equal, contain or sit inside each other, and then
keeping backups out of backups with exclusion rules: by location ("skip anything inside the backup folder") or by name
("skip files that look like our archives").

The v2 rule that replaced the exclusion is held on [Layout overlap](../behaviors/layout-overlap.md): it compares resolved paths, behind a time limit, and the Windows spellings of one folder are in [Final paths on Windows](final-paths-on-windows.md).

## Symptom

- Every subfolder of a save folder under the backup folder was pruned and nothing said so
  ([case](../cases/2026-11-18-save-subfolders-silently-left-out.md), `34db26f`); a subfolder that merely contained the
  backup folder was pruned too (`f5bcaf8`).
- A game's own `slot1.zip`, or a timestamp-prefixed `.zip.tmp` of its own, was taken for one of the app's archives
  and skipped or swept. The fix was to match only the exact shapes the app writes (`f8a03ed`, `f488d24`, `b0741b3`,
  `d5aae73`).
- The status scan counted the backup folder's contents as changed saves, so the row always read "saves changed"
  (`b0741b3`), and the size figure counted earlier archives (`69b9cbf`).
- A save folder holding only the backup folder produced a zero-entry archive that verified (`a3e858c`); one that is
  another game's archive folder packed that game's archives (`43c065b`).
- Restore replaced a save folder that held the game's own archives and deleted all of them
  ([case](../cases/2026-11-18-restore-deleted-the-games-own-archives.md), `995d9f7`).

## Why it happens

The walk can only tell "backup" from "save" by where a folder is or what a file is called. Both are guesses: a save
folder can sit above, inside or equal to the backup folder, and a game may name its files like the app does. Backup,
verification, the size figure, the status scan, listing and restore each ask the question, and each answer had to be
corrected to match the others (`CHANGELOG.md#L56-L61@v1.0.2`).

## What works

- v1: one shared rule set (`ArchiveWalkRules`) used by backup, verification, size and scan, with exclusions reported
  as "left out on purpose" and never as unreadable. The overlap layouts are on [Backup overlap](../behaviors/backup-overlap.md).
- v2 does not guess. It resolves both paths and refuses a backup, before any write, whenever the backup folder is equal
  to, inside or containing a save folder, or a save folder is at or below an archive folder (OD1,
  [Backup overlap](../behaviors/backup-overlap.md)). A folder that only shares a name prefix is not an overlap.
- Restore refuses the layouts where replacing the save folder would delete archives, before its first write
  ([Restore limits](../behaviors/restore-limits.md)).
- The volume rule is untouched: a backup folder on the save data's own volume, a removable drive or a share stays
  valid when the folders do not overlap ([The destination is the user's choice](../invariants/destination-is-the-users-choice.md)).

## Rebuild checklist

- [ ] The overlap check runs on resolved paths, on segment boundaries, before the first write, for equal, inside and
  containing layouts, for a save folder shared by two games and for a drive root, and a refused backup leaves every file
  byte for byte (BHV-BACKUP-121 to BHV-BACKUP-127, BHV-PATHS-027 to BHV-PATHS-029).
- [ ] Backup, restore, the size figure and the status scan call one layout predicate; none re-derives it (v1 needed
  nine review-pass commits to align them).
- [ ] No code path guesses from file names which files are archives; the layouts that needed it are refused. Restore
  refuses before its first write for each overlap and deletes nothing (BHV-RESTORE-032 to BHV-RESTORE-037).

## Distilled from

- [Backup overlap](../behaviors/backup-overlap.md), [Restore limits](../behaviors/restore-limits.md)
- Cases [save subfolders silently left out](../cases/2026-11-18-save-subfolders-silently-left-out.md) and
  [restore deleted the game's own archives](../cases/2026-11-18-restore-deleted-the-games-own-archives.md)
- Commits `34db26f`, `f5bcaf8`, `f8a03ed`, `f488d24`, `b0741b3`, `d5aae73`, `43c065b`, `69b9cbf`, `a3e858c`, `995d9f7`
