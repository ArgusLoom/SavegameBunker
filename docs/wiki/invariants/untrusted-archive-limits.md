---
type: invariant
description: "Restore refuses an archive over 100,000 files or 32 GB uncompressed before extracting, and only restores archives from the game's own backup folder"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L22-L27@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L78-L92@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L242-L276@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L141-L166@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L363-L372@v1.0.2
  - SPEC.md#known-limits-of-the-promise
  - docs/DECISIONS.md#backup-and-restore
verified_by:
  - BHV-RESTORE-008
  - BHV-RESTORE-014
  - BHV-RESTORE-015
  - BHV-RESTORE-029
  - BHV-RESTORE-030
  - BHV-RESTORE-031
  - BHV-RESTORE-038
  - BHV-RESTORE-039
  - BHV-ROBUST-019
  - BHV-ROBUST-020
---

# Untrusted archive limits

## Promise

A backup zip is untrusted input. Restore refuses, before it extracts anything, an archive that declares
more than 100,000 files or more than 32 GB uncompressed, and an entry that would write outside the
extraction folder is refused too.

## Why

[SPEC, known limits](../../../SPEC.md#known-limits-of-the-promise) states the caps as a zip-bomb guard, not a
size limit on legitimate saves, and notes that .NET's `ExtractToDirectory` refuses entries that would write
outside the extraction folder (zip slip). It also says a games list or backup zip from someone else is
untrusted: the app will restore the bytes of a zip the user picks, so the user is expected not to point it
at a folder they would not open in Explorer.

## Failure modes it guards against

- A decompression bomb filling the save volume during extraction.
- A crafted entry name escaping the temp extraction folder and writing elsewhere on the disk.
- Restore pointed at an arbitrary zip outside the app's own archives.
- An archive the app wrote but can never restore going unnoticed until the day it is needed.

## v1 behaviour

The numbers live in two constants, `MaxArchiveEntries = 100_000` and
`MaxArchiveUncompressedBytes = 32L * 1024 * 1024 * 1024` (`src/SavegameBunker/Services/RestoreService.cs#L22-L27@v1.0.2`); cite
them there, not from this page.

- `ExceedsArchiveLimits` reads only the central directory, skips directory entries and sums the declared
  entry lengths; it never extracts (`src/SavegameBunker/Services/RestoreService.cs#L242-L276@v1.0.2`). An unreadable archive counts as
  within limits, so restore then fails at extraction with the real IO error.
- Restore calls it after the layout check and before the stale sweep, the safety backup and any write
  (`src/SavegameBunker/Services/RestoreService.cs#L78-L92@v1.0.2`).
- Restore also requires the archive to lie inside `<backupRoot>/<game id>`, so a caller cannot point it
  at an arbitrary zip (`src/SavegameBunker/Services/RestoreService.cs#L84-L89@v1.0.2`).
- v1 does not validate entry names itself. Containment comes from `ZipFile.ExtractToDirectory` into a
  fresh temp folder, and the extraction is then hashed against the archive before the swap
  (`src/SavegameBunker/Services/RestoreService.cs#L141-L166@v1.0.2`).
- Backup is never capped, but a just-written archive that exceeds the restore caps gets a warning in its
  success message (`src/SavegameBunker/Services/BackupService.cs#L363-L372@v1.0.2`).

## v2 change

The limits and the extraction containment stay. **OD12** adds a manifest at the reserved path
`.savegamebunker/manifest.json`, so restore never extracts that folder and validates the manifest before
the swap: supported version, game identity, unique destination paths compared the way Windows compares them
(ordinal and case-insensitive, with no normalization folding because NTFS keeps NFC and NFD spellings apart, WR-07), and exact membership between payload entries and
manifest entries. An archive that carries the reserved path with a malformed or unsupported manifest fails
closed and is never treated as a legacy archive. A manifest that parses but does not match the files fails
closed too, with one exception (D-04): a v1 backup that carries the stale manifest of a v2 archive is
restored after a question that says so, and is never counted as verified against that manifest. BHV-RESTORE-156
and BHV-RESTORE-157 say which archives these are, BHV-RESTORE-158 what stays refused, BHV-RESTORE-159 what
happens when the archive could not be read before the question, and BHV-RESTORE-162 what passes beyond a v1
backup.
