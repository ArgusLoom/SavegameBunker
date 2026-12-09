---
type: case
description: "The backup walk skipped every reparse-flagged folder, so a OneDrive online-only folder was missing from every backup while restore still replaced it"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - 84e6292
  - src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L141-L160@v1.0.2
  - CHANGELOG.md#L103-L104@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - ../sources/windows-reparse-points-and-cloud-files.md
---

# OneDrive cloud folders were skipped as if they were links

- **Status:** fixed in v1; the rule carries over to v2 unchanged
- **Severity:** high: save data silently absent from backups and safety backups
- **Found:** 2026-11-25, in the fourteenth of the review passes of 2026-11-24 and 2026-11-25 (the pass reports are not in the repository; the commit message is the record)
- **Fixed in:** `84e6292`
- **Area:** directory walk, reparse points

## Symptom

A save folder, or a subfolder of one, that OneDrive keeps online-only was left out of the backup without a word. The
backup verified, because verification used the same walk. A restore still replaced the whole save folder, and its
recursive removal of the old tree took the cloud folder with it. The changelog line for the fix reads: folders that
OneDrive keeps online-only "were skipped without a word, so they were in no backup, and a restore then replaced them"
(`CHANGELOG.md#L103-L104@v1.0.2`).

## Root cause

The walk decided "is this a link" from `FileAttributes.ReparsePoint` alone. Junctions and symbolic links set it, and so
does a OneDrive Files On-Demand placeholder, which is real data. An earlier concerns note already named the shape of
the risk: OneDrive placeholder files are reparse points, so a file the user can see may be absent from the archive
(`.planning/codebase/CONCERNS.md@v1.0.2`, "Walk skips reparse points and symlinks without reporting them").

## How it was found

By a review pass, not by a user report. The commit message names the interaction with restore; no OneDrive machine
reproduction is recorded.

## Reproduction

Needs a Windows machine with OneDrive Files On-Demand and a save folder under an online-only folder. The acceptance
suite cannot build one: the placeholder generator is a capability probe that always answers with a `platform:` reason
([Layout generators](../concepts/layout-generators.md)).

## Fix

A directory is treated as a link only when `LinkTarget` resolves, which the OS does for a junction or a directory
symbolic link and never for a cloud placeholder
(`src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2`, `src/SavegameBunker/Services/DirectoryWalk.cs#L141-L160@v1.0.2`).
The same commit made a backup that skipped paths carry `-partial` and fail when it read nothing.

## Regression guard

The link half of the rule is held by BHV-BACKUP-019 in [Backup archive](../behaviors/backup-archive.md) and BHV-STATUS-025
in [Save status scan](../behaviors/save-status-scan.md). The placeholder half has no executable guard in either v1 or
the acceptance suite; it rests on the documented behaviour of `LinkTarget`
([Reparse points](../concepts/reparse-points.md)).

## How to spot this class of problem

A filter that excludes by an attribute shared by several kinds of object. Ask what else sets the attribute, and what the
operation that follows (here restore's replace step) does to the objects the filter let through unseen.

## Related

- [Reparse points in save folders](../pitfalls/reparse-points-in-save-folders.md)
- [OneDrive Known Folder Move](../pitfalls/onedrive-known-folder-move.md)
- [Reparse points](../concepts/reparse-points.md)
- [Links are never followed](../invariants/links-are-never-followed.md)
- [Windows reparse points and cloud files](../sources/windows-reparse-points-and-cloud-files.md)
