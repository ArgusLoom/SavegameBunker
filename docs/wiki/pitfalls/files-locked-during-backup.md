---
type: pitfall
description: "Why a file that cannot be opened, a file that vanished and a folder whose listing fails must be three different outcomes, and what a backup and a restore owe the user for each"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L140-L206@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L848-L905@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L220@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L98-L135@v1.0.2
  - src/SavegameBunker/Services/FileSystemFault.cs@v1.0.2
  - .planning/phases/01-bugfixing-refactoring/01-REVIEW.md@v1.0.2
  - CHANGELOG.md#L99-L108@v1.0.2
  - 5c94f3c
  - 61a8a6e
  - 84e6292
  - b8dde53
  - 43c065b
  - e9e7c78
verified_by:
  - BHV-BACKUP-008
  - BHV-BACKUP-009
  - BHV-BACKUP-010
  - BHV-BACKUP-011
  - BHV-STATUS-003
  - BHV-STATUS-024
  - BHV-STATUS-028
  - BHV-STATUS-031
  - BHV-RESTORE-002
  - BHV-RESTORE-040
---

# Files locked during a backup

## Trap

Handling every filesystem fault the same way, either by aborting the run or by dropping the path without a trace. A
running game holds its save file open, an autosave rotates a file away between the listing and the read, and a network
share can drop in the middle of one folder's listing. These are three events, not one.

## Symptom

- One locked file threw out of `File.OpenRead` and failed the whole backup (`61a8a6e`).
- An unreadable subtree was dropped silently, and verification re-derived its expectation with the same walk, so an
  incomplete archive read as a plain success ([case](../cases/2026-11-17-incomplete-walk-verified-clean.md), `5c94f3c`).
- A file deleted between the listing and the read was reported as unreadable, which made restore refuse its own
  safety backup because an autosave had rotated (`43c065b`, after the same fix at other call sites in `69b9cbf` and
  `f8a03ed`).
- A folder listing that failed midway aborted the walk, or was reported twice when both the file and the folder
  listings failed (`e9e7c78`, `2051ffb`).
- With every file locked, an empty archive would become the newest backup, read "up to date" and could be restored over
  the real saves; a partial archive likewise counted as complete until it was named `-partial` (`84e6292`, and the
  comment at `src/SavegameBunker/Services/BackupService.cs#L176-L186@v1.0.2`).
- Restore deleted files its safety backup could not read, because the swap that follows removes them
  (`b8dde53`, `CHANGELOG.md#L99-L108@v1.0.2`).
- A file that can never be read makes its game a permanent "back up all changed" target; the review left it as an open
  info finding (IN-01 in `.planning/phases/01-bugfixing-refactoring/01-REVIEW.md@v1.0.2`).

## Why it happens

v1 opens each source with the default share mode, which allows other readers but not a writer, so a file held for
writing cannot be opened. Between a lazy directory listing and the open, files come and go. The walk is shared by
backup, verification, the size figure and the status scan, so one rule change reaches all four, which is also why each
had to be fixed in all four (`src/SavegameBunker/Services/DirectoryWalk.cs#L53-L220@v1.0.2`).

## What works

- Three outcomes. A file that cannot be opened is skipped, named in the warning (up to five paths) and makes the
  archive `-partial`. A file that vanished is left out silently. A listing that fails ends that listing and reports its
  folder once.
- The same filesystem-fault predicate everywhere (`FileSystemFault.Is`: an I/O error or access denied), so a site
  never decides ad hoc what counts as a skippable fault.
- A partial archive never counts as complete: it never makes a game "up to date" and bulk restore never picks it on its
  own ([A partial archive is named](../invariants/partial-archive-is-named.md)).
- A backup that could read no file fails and writes nothing, and a bulk backup keeps each game's warning in its
  closing message.
- Restore aborts, removes the incomplete safety archive and changes nothing when its safety backup skipped a path
  (`src/SavegameBunker/Services/RestoreService.cs#L98-L135@v1.0.2`).

## Rebuild checklist

- [ ] The walk contract separates unreadable (reported, archive partial), vanished (silent) and listing fault
  (folder skipped once), each with a test (BHV-BACKUP-008, BHV-BACKUP-011, BHV-STATUS-024, BHV-STATUS-028).
- [ ] A partial archive is named and never satisfies "up to date" or an automatic restore pick, and a backup with
  nothing readable writes no archive (BHV-STATUS-003, BHV-BACKUP-009, BHV-BACKUP-011).
- [ ] Restore stops before the swap whenever the copy it just took did not read everything, and a test holds a save file
  open to prove it (BHV-RESTORE-002, BHV-RESTORE-040); the generator that holds a file is on
  [Layout generators](../concepts/layout-generators.md).

## Distilled from

- [Backup archive](../behaviors/backup-archive.md), [Save status scan](../behaviors/save-status-scan.md),
  [Restore safety backup](../behaviors/restore-safety-backup.md)
- Case [incomplete walk verified clean](../cases/2026-11-17-incomplete-walk-verified-clean.md); commits `5c94f3c`,
  `61a8a6e`, `84e6292`, `b8dde53`, `43c065b`, `e9e7c78`
