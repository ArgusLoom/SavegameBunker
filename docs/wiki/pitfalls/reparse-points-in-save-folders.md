---
type: pitfall
description: "Why a reparse-point attribute cannot decide whether a folder is a link, and what a junction, a symlink and a OneDrive placeholder each need from backup, restore and the status scan"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L140-L150@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L98-L110@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - SPEC.md#known-limits-of-the-promise
  - 84e6292
  - ../sources/windows-reparse-points-and-cloud-files.md
verified_by:
  - BHV-BACKUP-019
  - BHV-BACKUP-020
  - BHV-BACKUP-109
  - BHV-STATUS-025
  - BHV-RESTORE-004
  - BHV-RESTORE-040
  - BHV-RESTORE-041
---

# Reparse points in save folders

## Trap

Deciding "this is a link, skip it" from `FileAttributes.ReparsePoint`, or letting a convenience API such as
`ZipFile.CreateFromDirectory` walk the folder. The attribute is set by three different things and only two of them are
links.

## Symptom

- Skipping every reparse-flagged folder leaves a OneDrive online-only folder out of every backup and safety backup,
  while restore's replace step still removes it (`84e6292`).
- Following every link packs whatever a junction beside the saves points at, such as Documents or SSH keys, into an
  archive; a junction that points back up the tree makes a walk run forever.
- If the empty check and the walk disagree, a folder holding only a symlinked file passes the check and a zero-entry
  archive can be written; v1 keeps them in step by sharing the predicates (BHV-BACKUP-020).
- In v1 a save folder that is itself a link is read through, and restore moves the link aside and puts a real folder
  in its place; and a subfolder that cannot be listed reads as "no files", so restore may owe no safety backup for it.
  Owner decision OD17 leaves both to v2 ([Reparse points](../concepts/reparse-points.md)).

## Why it happens

A junction, a symbolic link and a cloud placeholder all carry the reparse attribute. The BCL's `LinkTarget` is
resolved only for the first two, so it is the test that tells them apart
(`src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2`). The walk and the empty check are separate pieces of code,
and either can drift from the other.

## What works

- One pair of predicates, `ReparseFile.IsSymlink` for files and `ReparseFile.IsLinkDirectory` for folders, used by the
  walk, the empty check, the size figure and the status scan, so none of them can disagree.
- Our own walk instead of `ZipFile.CreateFromDirectory`, which would follow junctions
  (`src/SavegameBunker/Services/BackupService.cs#L140-L150@v1.0.2`).
- A placeholder is ordinary data: it is read like any file and the OS fetches the content on read.
- v1 steps over links without telling the user; the concerns note records that as a fragile area, and v2 should report
  what was left out by rule (`.planning/codebase/CONCERNS.md@v1.0.2`).

## Rebuild checklist

- [ ] Link detection lives in one place and uses `LinkTarget`; search the code base for a second test of
  `FileAttributes.ReparsePoint` alone.
- [ ] Walk, empty check, size figure and status scan share those predicates, and the acceptance suite builds a junction
  layout for each (BHV-BACKUP-019, BHV-BACKUP-020, BHV-BACKUP-109, BHV-STATUS-025; generators on
  [Layout generators](../concepts/layout-generators.md)).
- [ ] A save folder that is itself a link is resolved once and the swap runs at the target, and "access denied" is never
  "empty" (BHV-RESTORE-040, BHV-RESTORE-041, OD17); the placeholder rule has no executable test, so a review checks it.

## Distilled from

- [Reparse points](../concepts/reparse-points.md), [Links are never followed](../invariants/links-are-never-followed.md)
- [OneDrive cloud folders were skipped as if they were links](../cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md)
- Commit `84e6292`
