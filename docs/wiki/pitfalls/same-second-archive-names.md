---
type: pitfall
description: "Why an archive name built from the local wall clock cannot be treated as unique or as safe metadata, from same-second collisions and calendar cultures to the suffix grammar every reader must share"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L31-L40@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L196-L206@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L246-L303@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L510-L525@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L992-L1038@v1.0.2
  - src/SavegameBunker/Models/BackupArchive.cs#L26-L58@v1.0.2
  - .planning/phases/01-bugfixing-refactoring/01-REVIEW.md@v1.0.2
  - 89de244
  - 70e0458
  - bfb2920
  - 575f5ef
  - 69b9cbf
  - 8ad0cf8
verified_by:
  - BHV-BACKUP-002
  - BHV-BACKUP-013
  - BHV-BACKUP-022
  - BHV-BACKUP-023
  - BHV-BACKUP-026
  - BHV-BACKUP-027
  - BHV-BACKUP-101
---

# Same-second archive names

## Trap

Building an archive's file name from `DateTime.Now`, with one-second resolution and the machine's culture, and then
treating the name as unique and as the place where the archive's time and kind are stored.

## Symptom

- Two backups of one game in the same second ask for the same name. The collision threw, and the cleanup deleted the
  archive that had just been verified (`89de244`,
  [case](../cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md)). The clock going back when daylight
  saving time ends repeats a second too.
- A regional format whose default calendar is not Gregorian wrote the year 2569 for 2026, and every game read "up to
  date" ([case](../cases/2026-11-18-archive-name-in-the-users-calendar.md)).
- A renamed safety backup `...-pre-restore-1` was classified as an ordinary archive, and `...-pre-restore-partial` was
  not recognised as a safety backup, because each reader had its own idea of the suffixes (`575f5ef`, `8ad0cf8`,
  `69b9cbf`). The rule that settled it accepts a trailing `-N` only in the exact shape the app writes, so a hand-renamed
  `before-pre-restore-2024` stays ordinary (`src/SavegameBunker/Models/BackupArchive.cs#L26-L58@v1.0.2`).
- An archive with a suffix takes its time from the file's last-write time and not from its name, so `TakenAt` is
  slightly earlier than the name says. The review recorded it as an open info finding (IN-03 in
  `.planning/phases/01-bugfixing-refactoring/01-REVIEW.md@v1.0.2`) and v1 never changed it.

## Why it happens

The name carries three things at once: the time, the kind (`-pre-restore`, `-partial`) and a collision counter. Each
piece is written in one place and read in several, and each reader that re-implements the grammar can drift. The clock
has second resolution and a zone, and the culture decides the calendar. The grammar is on
[Archive naming](../concepts/archive-naming.md).

## What works

- The final publish uses the two-argument `File.Move`, which refuses to overwrite, and on a taken name tries `-1`,
  `-2` and so on up to a named limit (`MaxRenameRetries = 100`) before failing with a message of its own. Any other
  failure is reported as itself (`src/SavegameBunker/Services/BackupService.cs#L246-L303@v1.0.2`).
- The timestamp is formatted with `InvariantCulture` where the name is built and parsed with it where it is read.
- One definition of "a name this app writes" (`IsOwnArchiveFileName`, and the kind tests on `BackupArchive`) used by
  listing, walking and the picker, so every reader agrees which files are archives and which kind they are.
- The v2 manifest moves kind and completeness out of the name, but v1 names stay in users' backup folders, so the
  reader must still parse every v1 form ([Archive naming](../concepts/archive-naming.md), OD12).

## Rebuild checklist

- [ ] Name building and name reading share one format definition and `InvariantCulture`, and a test runs the backup
  under `th-TH`, `fa-IR` and `ar-SA` (BHV-BACKUP-002).
- [ ] The publish step never overwrites and never deletes a verified file because its name was taken; a test
  pre-creates the name, and another pre-creates the ladder up to its limit (BHV-BACKUP-013, BHV-BACKUP-022).
- [ ] Time and kind come from one function that accepts only the exact names the app writes, and a test reads every
  v1 name form including `-pre-restore-1`, `-pre-restore-partial` and a hand-renamed file (BHV-BACKUP-026,
  BHV-BACKUP-027, BHV-BACKUP-101).

## Distilled from

- [Archive naming](../concepts/archive-naming.md), [Backup archive](../behaviors/backup-archive.md),
  [Backup listing](../behaviors/backup-listing.md)
- Cases [same-second collision](../cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md) and
  [archive name in the user's calendar](../cases/2026-11-18-archive-name-in-the-users-calendar.md); commits `89de244`,
  `70e0458`, `bfb2920`, `575f5ef`, `69b9cbf`, `8ad0cf8`
