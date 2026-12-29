---
type: concept
description: "What is inside a backup archive: files at the archive root with forward-slash names, no directory entries, entry times, what is left out, how it is verified, and the OD12 manifest folder"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L790-L805@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L843-L896@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L316-L330@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L141-L146@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L249-L276@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1062-L1079@v1.0.2
  - SPEC.md#3-backup
  - ../sources/dotnet-zip-and-file-apis.md
  - docs/DECISIONS.md#owner-decisions-od-numbers
---

# Archive layout

A backup archive is a plain ZIP holding the game's save files. v1 puts nothing else in it, which is why a
user can restore by hand with any ZIP tool. This page is the contract for what goes in, what stays out
and how an archive is checked. The file name is on [Archive naming](archive-naming.md); the ZIP APIs it
relies on are summarised in [.NET ZIP and file APIs](../sources/dotnet-zip-and-file-apis.md).

## What goes in

- **Files only, at the archive root.** The save folder's own contents sit at the top of the archive, with no
  game or folder name wrapped around them. An entry name is the file's path relative to the save folder with
  forward slashes (`src/SavegameBunker/Services/BackupService.cs#L790-L805@v1.0.2`, `#L843-L896@v1.0.2`).
- **No directory entries.** Entries are created only inside the per-file loop of `ArchiveSaveDir`, and
  verification states that this app's own archives never contain placeholder entries for folders
  (`src/SavegameBunker/Services/BackupService.cs#L685-L688@v1.0.2`). A folder with no files in it is therefore
  not in the archive, and restore, which swaps a freshly extracted tree for the whole save folder, does not
  recreate it. No v1 test pins this; it is read from the code.
- **No promised order.** Entries follow the directory enumeration order. The acceptance suite compares entry
  names as a set and never depends on order, compression level, archive size or the number of a collision suffix.
- **Entry time is the source file's last-write time**, local clock, clamped to 1980 to 2107 because the ZIP
  format cannot hold a year outside that range (`src/SavegameBunker/Services/BackupService.cs#L884-L890@v1.0.2`).
  The format's resolution is two seconds, so the suite compares with a two-second tolerance
  (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1062-L1079@v1.0.2`, BHV-BACKUP-112 in
  [Backup size and progress](../behaviors/backup-size-and-progress.md)). How that time is used is on
  [Wall-clock comparison](wall-clock-comparison.md).

## What stays out

The walk that feeds the archive is the same walk the status scan and the size figure use, so none of them
can disagree about what a backup holds (`src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2`).

- Directory junctions, directory symlinks and file symlinks are not followed or archived; see
  [Reparse points](reparse-points.md). OneDrive cloud files are ordinary content.
- A backup folder that lies inside the save folder is stepped over, and so are this app's own archives and staging
  files when the save folder is the game's archive folder
  (`src/SavegameBunker/Services/BackupService.cs#L316-L330@v1.0.2`, `SPEC.md#3-backup`). The cases are on
  [Backup overlap](../behaviors/backup-overlap.md).
- A file the walk cannot read is left out and named in the result, and the archive is named `-partial`
  ([A partial archive is named](../invariants/partial-archive-is-named.md)).

## How an archive is checked

After writing, the archive is reopened and compared with a fresh walk of the save folder: the same set of names
(compared without regard to case, as NTFS does), the same length for each, and each entry's SHA-256 against the hash
taken while the file was copied (`src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2`). Restore runs
the same check in the other direction, hashing the archive entry against the extracted file before it swaps
anything. Entries whose names end in `/` are ignored by both, because a hand-made or third-party ZIP may hold
them. Restore also refuses an archive over 100,000 files or 32 GB uncompressed before extracting, counting only
non-directory entries (`src/SavegameBunker/Services/RestoreService.cs#L249-L276@v1.0.2`,
[Untrusted archive limits](../invariants/untrusted-archive-limits.md)).

## What v2 changes (OD12)

Owner decision OD12 ([Design decisions](../../DECISIONS.md#owner-decisions-od-numbers)) fixes the v2 layout as a requirement.

- Every new archive carries a manifest at the reserved path `.savegamebunker/manifest.json`. The game's files stay
  at the archive root, so restoring by hand still works as it does for a v1 archive. A payload subfolder was
  rejected because it would make every manual restore one level deeper for a name collision no game is known to cause.
- The manifest records, among other things, the empty directories, which closes the gap above: some games need
  their folder structure, and v1 loses an empty folder across a restore.
- Backup never packs a `.savegamebunker/` folder found at the save-folder root, and restore never extracts it.
- The format of the manifest (members, fail-closed parsing, size cap) is on [Archive manifest](archive-manifest.md); the
  v2 writer and verifier that use it are on [Backup engine](../behaviors/backup-engine.md) (BHV-BACKUP-260 to 277).
- The acceptance suite therefore asserts "the game's files are present at the archive root" and ignores a
  `.savegamebunker/` folder, so one assertion holds for v1 and v2 archives alike (BHV-BACKUP-001 in
  [Backup archive](../behaviors/backup-archive.md)). The static archives the suite reads are described on
  [Fixture corpus](fixture-corpus.md).
