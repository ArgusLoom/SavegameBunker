---
type: case
description: "A save folder inside the backup folder lost every subfolder from its backups, with no message, and a restore then removed those subfolders"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - 34db26f
  - f5bcaf8
  - 68f2372
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L302-L361@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1289-L1307@v1.0.2
  - CHANGELOG.md#L56-L61@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - .planning/ROADMAP.md@v1.0.2
---

# Save subfolders were silently left out of a backup

- **Status:** fixed in v1; in v2 the layout is refused (OD1), so the rule below no longer applies there
- **Severity:** high: silent partial backups, and data removed by a later restore
- **Found:** 2026-11-18, in the audit scan of the released app, added as "item 0" when the phase plan was revised (`.planning/ROADMAP.md@v1.0.2`)
- **Fixed in:** `34db26f` (2026-11-18); refined by `f5bcaf8` (2026-11-24) and `68f2372` (2026-11-24)
- **Area:** directory walk, backup folder exclusions

## Symptom

With the backup folder set to `Documents` and a game that saves under `Documents\My Games\X`, a backup held only the
files at the top of `X`. Every subfolder was skipped and nothing was reported. A restore replaced the whole save folder
with that archive, so the subfolders were removed, and the safety backup taken just before it had the same gap
(`CHANGELOG.md#L56-L61@v1.0.2`, `.planning/codebase/CONCERNS.md@v1.0.2`, "Known Bugs").

## Root cause

The walk is told to step over the backup folder and the game's own archive folder, so an archive never packs earlier
archives. The prune rule skipped every subfolder that was equal to or inside an excluded folder. A save folder that sits
inside the backup folder has every subfolder inside the excluded folder, so every subfolder was pruned, though none of
them held an archive of this app (`34db26f` commit message).

## How it was found

By the audit scan of 2026-11-18, while a plan was being checked against the code. No user report is recorded. The
review passes of the following week then found further variants of the same rule (`f5bcaf8`, `68f2372`, and the commits
that carry the overlap rows of the [ledger](README.md)).

## Reproduction

Backup folder `<D>/Documents`, save folder `<D>/Documents/My Games/X` with a file and a subfolder holding a file. Back
up and list the archive: before the fix only the top-level file is present.

## Fix

The walk computes, once, which exclusions are the walk root or lie inside it, and prunes a subfolder only when it is or
contains an exclusion, or lies inside an exclusion that is itself the walk root or inside it (`34db26f`). The later
passes narrowed it further: a subfolder that merely contains the backup folder is walked, so save files beside a nested
backup folder are archived again; the subfolders pruned only because the save folder is the backup folder are named in
a "NOT in this backup" warning instead of being called backup folders (`f5bcaf8`); and a save folder that is the game's
own archive folder archives all its subfolders (`68f2372`). What is left out on purpose is reported as an
informational note, not as unreadable paths.

## Regression guard

v1 tests `BackupServiceTests.A_save_folder_inside_the_backup_folder_is_archived_with_all_its_subfolders` and
`BackupServiceTests.A_save_folder_inside_its_own_games_archive_folder_is_archived_in_full`, now held by BHV-BACKUP-122
and BHV-BACKUP-123 in [Backup overlap](../behaviors/backup-overlap.md). Those contract tests assert the v2 expectation
(the layout is refused and nothing is written) and were skipped against v1, which still honoured the layout.

## How to spot this class of problem

A prune that works by "is inside X" on a path where X can be an ancestor of the root. Whenever a rule excludes by
location, test the root equal to, inside and containing the excluded folder, and make every exclusion report what it
left out.

## Related

- [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md)
- [Backup overlap](../behaviors/backup-overlap.md)
- [The destination is the user's choice](../invariants/destination-is-the-users-choice.md)
- [Restore ordering](../invariants/restore-ordering.md)
