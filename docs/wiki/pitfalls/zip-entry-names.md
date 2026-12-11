---
type: pitfall
description: "Why a ZIP entry name, the relative path in a skip list and the file it extracts to are three strings that must be compared in one key form, and what v1 left to the extraction API"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L790-L805@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L848-L905@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L66@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L141-L168@v1.0.2
  - e40fd20
  - 43c065b
  - 030053d
  - ../sources/dotnet-zip-and-file-apis.md
verified_by:
  - BHV-BACKUP-007
  - BHV-BACKUP-008
  - BHV-BACKUP-012
  - BHV-RESTORE-017
---

# ZIP entry names

## Trap

Treating the name of an archive entry as the same string as the file it came from or will become. Three forms meet:
the entry name in the archive, the relative path in a skip list or expected set, and the path on disk after extraction.
They differ in separator, in case and in what the extraction API does to them.

## Symptom

- A file that was unreadable during the archive pass but readable during the verification walk caused a false hard
  failure "missing from the archive" instead of the intended warning, because the skip callback reported absolute paths
  while the expected set used relative, case-insensitive keys (`e40fd20`).
- Nested skipped paths did not match the verification's subtree filter until the walk reported them with forward
  slashes, the archive key form (`43c065b`, and the walk's own comment at
  `src/SavegameBunker/Services/DirectoryWalk.cs#L53-L66@v1.0.2`).
- An entry named with a backslash is extracted into a nested folder, so the file on disk is `sub/file.dat` while the
  archive-side key stays `sub\file.dat`. Verification then reports a mismatch with no binary damage at all; the
  acceptance test for it builds exactly that archive (BHV-RESTORE-017).
- Two entries equal ignoring case, such as `Save.dat` and `save.dat`, cannot both live in a NTFS folder. v1 builds its
  expected set with `ToDictionary(..., StringComparer.OrdinalIgnoreCase)`, which throws on a duplicate key
  (`src/SavegameBunker/Services/BackupService.cs#L689@v1.0.2`). The subject of `030053d` says duplicates are tolerated
  first-wins, but that commit's diff changes only the skipped-subtree handling and line 689 at the tag is unchanged. No
  v1 test feeds a duplicate; extraction with `overwriteFiles: false` is expected to fail on the second entry first,
  which is the reading of the code and not a tested fact.

## Why it happens

Archive names use `/` and are compared without regard to case, because the target filesystem is case-insensitive
(`src/SavegameBunker/Services/BackupService.cs#L790-L805@v1.0.2`). Every list that crosses the walk, the archive and
the verification has to be converted to that form by hand. The ZIP API also rewrites some characters in names on
Windows, and its check that an entry stays inside the destination is documented as best effort; the research behind
the wiki read the encoding guidance as inconsistent ([.NET ZIP and file APIs](../sources/dotnet-zip-and-file-apis.md),
a source with low to medium confidence on names).

## What works

- One key form, relative to the save folder with forward slashes and compared without regard to case, used when the
  entry is written, when the skip set is built and when the expected set is built.
- The entry name is built from the same relative path that opens the file, and directory placeholder entries (names
  ending in `/`) are ignored by verification, because a hand-made archive may hold them.
- Verification compares names as they land on disk, not only as they are written in the archive (the v2 membership check
  that [.NET ZIP and file APIs](../sources/dotnet-zip-and-file-apis.md) points to).
- v1 has no name check of its own beyond what the extraction API does; the only name logic in
  `src/SavegameBunker/Services/RestoreService.cs#L141-L168@v1.0.2` is counting non-directory entries and the
  extraction call itself.

## Rebuild checklist

- [ ] One function converts any path into the archive key form, and a test feeds it a nested skipped path and a
  backslash-named entry (BHV-BACKUP-008, BHV-RESTORE-017).
- [ ] Restore is run against `hostile-names.zip` and `case-pair.zip` from the
  [Fixture corpus](../concepts/fixture-corpus.md) and writes nothing outside its target, overwrites nothing unnoticed
  and fails with a named detail. `nfc-nfd.zip` is not hostile in v2: both names are files on NTFS and both extract (WR-07).
- [ ] Duplicate and case-colliding entry names have an explicit rule (reject, or first wins) and a test; no code path
  relies on a dictionary throwing.

## Distilled from

- [Archive layout](../concepts/archive-layout.md), [Restore swap](../behaviors/restore-swap.md)
- Commits `e40fd20`, `43c065b`, `030053d`
