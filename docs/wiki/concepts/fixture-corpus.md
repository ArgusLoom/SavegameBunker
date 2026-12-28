---
type: concept
description: "The static fixture corpus of archives and catalogs: what each file proves for v2, how it was made, and why it is regenerated only by a deliberate decision"
last_verified: 2026-12-28
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L198-L205@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L261-L300@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L517-L526@v1.0.2
  - src/SavegameBunker/Models/BackupArchive.cs#L38-L55@v1.0.2
  - .planning/phases/01-knowledge-capture/01-07-SUMMARY.md
---

# Fixture corpus

`tests/SavegameBunker.Acceptance/Fixtures/` holds the static inputs the acceptance suite reads
instead of generating: ZIP archives and catalog files. It exists because v2 must read archives that
v1 wrote, and those can only come from v1, and only while v1 still exists. Every file is listed with
its SHA-256 in `Fixtures/fixtures.sha256`; `FixtureIntegrityTests` checks every hash and that no
unlisted file sits in the folder, on every run. `Fixtures/README.md` records the generation date,
runtime, SDK, the v1 commit and the name v1 gave each archive.

Two rules protect the bytes. `.gitattributes` marks `*.zip binary` and
`tests/SavegameBunker.Acceptance/Fixtures/** -text`, and that commit comes before the first fixture
commit, so no checkout ever rewrote a line ending in a catalog or a byte in an archive (the
`-text` rule sits below the `*.json` and `*.md` rules because the last matching pattern wins). And
no test extracts a fixture archive: the integrity tests read entry names only, because the hostile
archive is dangerous exactly when something writes its entries to disk, and only the engine under
test may do that.

## Corpus

| Fixture | Made by | What it proves for v2 |
|---------|---------|-----------------------|
| `archives/v1/plain.zip` | v1 `BackupService.Backup`, two-file save folder with a nested subfolder | A bare `yyyy-MM-dd_HHmmss.zip` archive, as v1 names it (`src/SavegameBunker/Services/BackupService.cs#L198-L205@v1.0.2`), can be read and listed |
| `archives/v1/partial.zip` | v1, one file held open with `FileShare.None` during the backup | A `-partial` archive written by v1 is still recognised as partial and never counts as a complete copy (`src/SavegameBunker/Models/BackupArchive.cs#L38-L55@v1.0.2`); it holds only the file v1 could read |
| `archives/v1/pre-restore.zip` | v1 suffix overload with `-pre-restore` | The safety-backup name does not parse as a timestamp, so its time comes from the file's last-write time (`src/SavegameBunker/Services/BackupService.cs#L517-L526@v1.0.2`) |
| `archives/v1/collision-a.zip`, `collision-b.zip` | v1, two backups inside one wall-clock second | The second archive carries the `-1` collision suffix (`src/SavegameBunker/Services/BackupService.cs#L261-L300@v1.0.2`); the pair is the reading input for the collision-number and last-write-time fallback |
| `archives/v1/renamed-by-user.zip` | copy of `plain.zip` under a name v1 never writes | A hand-renamed archive stays listed, with its time taken from the file |
| `archives/v1-over-v2/changed-flat.zip` | v1.0.2 `RestoreService` restored a v2 archive, one file was overwritten with the same length, v1.0.2 `BackupService` backed up | A stale `.savegamebunker/manifest.json` over changed bytes whose names and lengths still match it |
| `archives/v1-over-v2/changed-tree.zip` | the same, with a file added, one removed and one changed; the v2 save folder had an empty folder | A stale manifest whose file list no longer matches the files |
| `archives/v1-over-v2/unchanged.zip` | the same, with no change and no empty folder | A v1 repack whose manifest still matches its files |
| `archives/v1-over-v2/unchanged-empty-folder.zip` | the same, with no change and one empty folder | v1 writes no folder entry, so the manifest lists an empty folder the archive does not hold |
| `archives/crafted/case-pair.zip` | `ZipArchive`, entries `Save.dat` and `save.dat` with different content | Two entries that collide on a case-insensitive filesystem such as NTFS; extraction must not let one overwrite the other unnoticed |
| `archives/crafted/nfc-nfd.zip` | `ZipArchive`, `café.sav` precomposed (NFC) and decomposed (NFD), UTF-8 name flag set | Names that differ as bytes and are equal once normalized; NTFS keeps them as two files, so the v2 verifier accepts the archive (BHV-BACKUP-336); the integrity test proves the byte difference and the FormC equality |
| `archives/crafted/hostile-names.zip` | `ZipArchive` with raw entry names `CON`, `a.`, `a `, `C:x`, `..\x`, `a:b` | Windows-reserved names, trailing dot and space, drive-relative names, parent traversal and alternate-data-stream names; a restore that reads this archive must not write outside its target for any of them |
| `archives/crafted/empty.zip` | `ZipArchive` with zero entries | A zero-entry archive reads as an archive with no files, not as an error in the reader |
| `catalogs/comments.json` | written by the generator | A hand-edited catalog with `//` and `/* */` comments loads |
| `catalogs/trailing-commas.json` | written by the generator | Trailing commas in objects and arrays load |
| `catalogs/forward-slashes.json` | written by the generator | Forward slashes in `backupRoot` and `saveDirTemplate` are valid separators |
| `catalogs/malformed.json` | written by the generator, ends inside the first game entry | A malformed catalog is reported and the file is left untouched |
| `catalogs/empty-games.json` | written by the generator, `backupRoot` set, `games` empty | A valid catalog with no games is not an error |

The catalogs are UTF-8 without a byte-order mark and use LF line endings, whatever the generator's
source file uses, so the manifest hash is the same on every machine.

## How it was made

`legacy/SavegameBunker.FixtureGen` is a one-shot console tool. It is not in `SavegameBunker.sln`, the
app grants it no `InternalsVisibleTo`, and it calls only the public `BackupService.Backup`
overloads, so the v1 archives are exactly what a user's v1 install writes. It takes one output folder
and refuses to run when that folder is not empty. The crafted archives cannot come from v1: v1
writes only entries a real directory walk found, and NTFS cannot hold a `Save.dat` and `save.dat`
pair or a name such as `a:b` as plain files, so the walk can never produce them.

The generator ran against v1 source that differs from tag `v1.0.2` only by the one
`InternalsVisibleTo` line the acceptance suite needs.

The four archives under `archives/v1-over-v2` were made on 2026-12-28 by a one-off program that is not in
the repository: v2 backed up invented saves under a fixed clock, then v1.0.2's `RestoreService` and
`BackupService` restored and backed them up again. `Fixtures/README.md` holds the recipe and the name v1
gave each archive. Like `archives/v1`, they cannot be made again once v1 is gone.

## When the corpus may change

Only by a deliberate decision, never as a side effect of a test run. The archives under `archives/v1`
cannot be recreated after v1 is gone: a new run would write archives from whatever engine exists then.
Adding a fixture is allowed (add it to the manifest in the same commit); changing or removing one
changes what v2 is proven to read, so it needs the same care as changing a decision.
