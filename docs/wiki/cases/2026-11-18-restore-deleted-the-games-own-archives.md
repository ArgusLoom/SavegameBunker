---
type: case
description: "A restore into a save folder that held the game's own archive folder would have deleted every archive of the game, the safety backup included"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - 995d9f7
  - src/SavegameBunker/Services/RestoreService.cs#L63-L90@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs@v1.0.2
  - CHANGELOG.md#L56-L61@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - .planning/ROADMAP.md@v1.0.2
---

# Restore could delete the archives it restores from

- **Status:** fixed in v1; v2 refuses more layouts (OD1)
- **Severity:** high if reached: every backup of the game destroyed in one restore
- **Found:** 2026-11-18, in the same audit scan as the [lost subfolders](2026-11-18-save-subfolders-silently-left-out.md); recorded as a known bug with a missing test (`.planning/codebase/CONCERNS.md@v1.0.2`)
- **Fixed in:** `995d9f7`
- **Area:** restore guards

## Symptom

No user was recorded as hit. The recorded risk: with backup folder `D:\B` and a save folder at `D:\B\<id>` or a parent
of it, restore's swap replaces the save folder, and the game's archive folder `<backupRoot>\<id>` goes with it,
including the safety backup written seconds earlier.

## Root cause

Restore checked only whether the backup root was equal to or inside the save folder. It did not check the per-game
archive folder `<backupRoot>\<id>`, which can be inside the save folder while the backup root is not
(`.planning/codebase/CONCERNS.md@v1.0.2`, "Restore can delete archives when the game's archive folder is the save
folder"). The restore order is safe only because the safety backup survives the step that deletes the old folder, and
here that archive was inside the deleted folder.

## How it was found

By reading restore's guard against the layouts the new backup rule allowed (the audit scan of 2026-11-18). It was
found by inspection; no run that deleted archives is recorded.

## Reproduction

Backup root `<D>/B`, save folder `<D>/B/<id>`, an archive in that folder. v1 before the fix: restore would proceed.
After: restore refuses before its first write, every archive survives, and the two layouts of the sibling case
(`A_save_folder_inside_the_backup_folder...` and the own-archive-folder one) round-trip through restore.

## Fix

Restore refuses when the game's archive folder is inside or equal to the save folder, before any write. The guard is a
strict superset of the old backup-root check and the restore order is untouched (`995d9f7`). Five new restore tests pin
every refused layout deleting nothing. A later pass added a refusal for a save folder that sits directly in the backup
root and holds another game's archives (`d5aae73`).

## Regression guard

BHV-RESTORE-034 (the game's own archive folder), BHV-RESTORE-035 (another game's), BHV-RESTORE-036 and BHV-RESTORE-037 in
[Restore limits](../behaviors/restore-limits.md); the v1 test keys include
`RestoreServiceTests.Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives`.

## How to spot this class of problem

A destructive step whose safety copy lives under the path being destroyed. Whenever an operation deletes a folder tree,
ask which backups, staging files or logs the protected data's owner keeps inside that tree.

## Related

- [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md)
- [Restore ordering](../invariants/restore-ordering.md)
- [Restore limits](../behaviors/restore-limits.md)
- [Backup overlap](../behaviors/backup-overlap.md)
