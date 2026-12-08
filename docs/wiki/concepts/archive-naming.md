---
type: concept
description: "How v1 names a backup archive: the timestamp format, the -pre-restore, -partial and -N suffixes, how a name is read back, and what v2 changes"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Services/BackupService.cs#L31-L40@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L57-L64@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L196-L206@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L246-L303@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L510-L525@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L992-L1038@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L1060-L1066@v1.0.2
  - src/SavegameBunker/Models/BackupArchive.cs#L26-L58@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L98-L123@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L95-L121@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1239-L1281@v1.0.2
  - SPEC.md#3-backup
  - .planning/MILESTONE-CONTEXT.md
---

# Archive naming

In v1 the file name of an archive is its only metadata: the time it was taken, and whether it is a
safety copy or incomplete, are all read back from the name. This page holds the name format, the
suffixes, the collision ladder and the rules that decide which files in an archive folder count as
this app's own. [Archive layout](archive-layout.md) holds what is inside the file.

## Name format

An archive lives at `<backupRoot>/<id>/<yyyy-MM-dd_HHmmss><suffix>.zip`, one folder per game
(`src/SavegameBunker/Services/BackupService.cs#L100-L101@v1.0.2`, `SPEC.md#3-backup`).

- The timestamp is the local clock (`DateTime.Now`) formatted with `CultureInfo.InvariantCulture`
  (`src/SavegameBunker/Services/BackupService.cs#L196-L200@v1.0.2`). A user whose default calendar is
  not Gregorian (th-TH, fa-IR, ar-SA) would otherwise get an archive dated centuries ahead, and the
  game would read "up to date" forever (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L95-L121@v1.0.2`,
  BHV-BACKUP-002 in [Backup archive](../behaviors/backup-archive.md)).
- It is taken after the archive has been written and verified, so a long backup never dates itself
  earlier than the files it captured (BHV-BACKUP-023).
- While the archive is being written it is a dot-prefixed staging file, `.{guid}.zip.tmp`, never a timestamped
  name; a probe file is `.probe-{guid}.zip.tmp`. Staging names are neither listed (BHV-BACKUP-025) nor
  kept: the next backup of the game sweeps stale ones (BHV-BACKUP-018).

## Suffixes

Between the timestamp and `.zip` a name may carry three markers, always in this order. The shape the
app accepts as its own is the regular expression `^\d{4}-\d{2}-\d{2}_\d{6}(-pre-restore)?(-partial)?(-\d+)?\.zip$`
(`src/SavegameBunker/Services/BackupService.cs#L1014-L1016@v1.0.2`).

| Marker | Added when | Source |
|--------|------------|--------|
| `-pre-restore` | The backup was taken by restore as its safety copy; restore passes the suffix to the backup service | `src/SavegameBunker/Services/BackupService.cs#L57-L64@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L105-L107@v1.0.2` |
| `-partial` | The walk skipped at least one path it could not read, so the archive is not a complete copy | `src/SavegameBunker/Services/BackupService.cs#L202-L205@v1.0.2` |
| `-N` | An archive with the same timestamp and suffixes already exists in the folder (collision ladder below) | `src/SavegameBunker/Services/BackupService.cs#L272-L277@v1.0.2` |

So `2026-11-20_183000.zip` is a complete ordinary backup, `2026-11-20_183000-partial.zip` is one that
left files out, and `2026-11-20_183000-pre-restore.zip` is the copy restore took before replacing the
save folder. A safety backup that skipped paths is deleted by restore, which then refuses to continue
(`src/SavegameBunker/Services/RestoreService.cs#L109-L123@v1.0.2`), so `-pre-restore-partial` is a shape
the regular expression allows but a finished restore does not leave behind. Why a partial name matters is
on [A partial archive is named](../invariants/partial-archive-is-named.md).

## Reading a name back

`ParseTakenAt` parses the whole file name, minus `.zip`, against `yyyy-MM-dd_HHmmss`
(`src/SavegameBunker/Services/BackupService.cs#L517-L525@v1.0.2`). Only a bare timestamp parses. Any
suffix, and any hand-renamed file, falls back to the file's own last-write time (BHV-BACKUP-026 and
BHV-BACKUP-027 in [Backup listing](../behaviors/backup-listing.md)). The consequence is that `TakenAt` of a
`-partial`, `-pre-restore` or `-N` archive is not the number in its name but the time the staging file was
last written, which is shortly before the name's timestamp was taken. The kind is read from the name by
`BackupArchive.IsPartial` and `BackupArchive.IsSafetyBackup`, which accept a trailing `-N` only in the exact shape
the app writes, so a hand-renamed `before-pre-restore-2024` stays an ordinary archive
(`src/SavegameBunker/Models/BackupArchive.cs#L26-L58@v1.0.2`). The comparison rules that use `TakenAt`
are on [Wall-clock comparison](wall-clock-comparison.md).

## Collisions

Two archives of one game in the same second would get the same name. The final step moves the verified
staging file with the two-argument `File.Move`, which refuses to overwrite, and on a name already taken it
tries `-1`, `-2` and so on up to `-100` (`MaxRenameRetries`) before giving up
(`src/SavegameBunker/Services/BackupService.cs#L31-L37@v1.0.2`, `#L246-L303@v1.0.2`). The bare name plus
`-1` to `-100` is 101 names; the 101st attempt in one second fails.

- The code names a second cause of a repeated wall-clock second besides two quick backups: the clock going
  back at the end of daylight saving time (`src/SavegameBunker/Services/BackupService.cs#L267-L271@v1.0.2`).
- At the limit the backup fails with its own "rename retry limit reached" message, deletes the staging file
  and leaves every existing archive untouched. Any other `IOException` (disk full, the folder gone) is not
  folded into that message; it reaches the caller's own failure report.
- The acceptance suite holds only that a collision never loses or overwrites an archive (BHV-BACKUP-022). The
  limit itself is v1's choice and pins no behaviour: the two tests of it, at one name below the limit and at the
  limit (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1239-L1281@v1.0.2`), are listed as implementation
  detail in [Unmapped v1 tests](../behaviors/unmapped-v1-tests.md).

## Which files are "own" archives

When a game's save folder is its own archive folder (`<backupRoot>/<id>` equal to the save folder), listing and
walking tell archives from saves by name alone. `IsOwnArchiveFileName` accepts a staging or probe name, or a name
that matches the shape above and starts with a parseable timestamp (`src/SavegameBunker/Services/BackupService.cs#L992-L1038@v1.0.2`,
`#L1060-L1066@v1.0.2`). A game's own `2026-11-20_183000_slot2.zip` does not match, so it stays save data and is
archived, and a game's own `.autosave.zip.tmp` is not taken for staging. In every other layout a hand-renamed
`.zip` in the folder stays listed.

## What v2 changes

These are owner decisions recorded in `.planning/MILESTONE-CONTEXT.md` section 6; the code does not exist yet,
so this is a requirement for the rebuild, not a description.

- **OD8, skip if unchanged.** A backup of saves that have not changed since the newest complete archive writes
  no new name; the result names the existing archive (BHV-BACKUP-034). "Back up anyway" forces a new archive.
- **OD12, manifest at `.savegamebunker/`.** What the name carried beyond the time moves into a manifest inside the
  archive (see [Archive layout](archive-layout.md)); the name stays a timestamp. Completeness is also a manifest
  flag, and the design keeps `-partial` in the name as well.
- **OD15, no `-pre-restore`.** A safety copy is an ordinary backup, so no new archive carries the suffix (BHV-BACKUP-102,
  in [Backup size and progress](../behaviors/backup-size-and-progress.md)). v1 archives that carry it must stay
  readable and listed (BHV-BACKUP-101).
- **Names still parse.** The rebuild's `ArchiveName` type must read every v1 name form above, because v1 archives
  stay in users' backup folders.
