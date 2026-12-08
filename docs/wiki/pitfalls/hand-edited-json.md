---
type: pitfall
description: "Why games.json cannot be treated as machine-owned: users edit it by hand and while the app runs, so loading must tolerate the dialect and every write must survive an external change"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/GameCatalog.cs#L40-L60@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L76-L131@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L136-L245@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L321-L353@v1.0.2
  - src/SavegameBunker/ViewModels/CatalogSession.cs#L28-L112@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - SPEC.md#data-model-gamesjson
  - 4132c95
  - e320396
  - 4b1fa61
verified_by:
  - BHV-CATALOG-003
  - BHV-CATALOG-005
  - BHV-CATALOG-020
  - BHV-CATALOG-022
  - BHV-CATALOG-024
  - BHV-CATALOG-026
  - BHV-CATALOG-027
  - BHV-CATALOG-028
  - BHV-CATALOG-029
  - BHV-CATALOG-033
---

# Hand-edited JSON

## Trap

Treating the catalog file as owned by the program. The user opens it in an editor, adds comments and trailing commas,
types backslashes, and may do so while the app is running; a sync client or a second instance can touch it too.

## Symptom

- Backslashes in a path doubled by hand are JSON's one real editing hazard; a single backslash is an invalid escape and
  the file does not load. The seeded template therefore shows forward slashes (`SPEC.md#data-model-gamesjson`).
- The first save from the app rewrites the whole file, and the hand-written comments are gone. The seed text says so
  (`src/SavegameBunker/Services/GameCatalog.cs#L321-L353@v1.0.2`) and the concerns note keeps it as a documented
  trade-off (`.planning/codebase/CONCERNS.md@v1.0.2`).
- An edit made between the app's load and its save is lost without a guard. The guard compares the file's last-write
  time with the one taken at load. On FAT32 the 2-second resolution can miss a collision, and a sync client that only
  touches the file can cause a false "changed on disk" refusal (concerns note, "Cross-process catalog guard").
- The file deleted externally between the existence check and `File.Replace` threw `FileNotFoundException` out of the
  save (`4132c95`), and a bare read of the new last-write time after a save could throw into an async-void command
  (`e320396`).
- Two in-app writes that overlapped shared a stale stamp or rolled back each other's change, and the guard then saw
  the app's own write as an external one (`4b1fa61`).
- A hand-edited entry whose template resolves to a very broad folder, such as `%DOCUMENTS%` itself, is accepted by the
  loader, and restore would move that whole folder aside. v1 recorded this as an open concern and did not refuse it
  (concerns note, "Security Considerations").

## Why it happens

JSON allows neither comments nor trailing commas by default, yet users expect both in a file they edit. The app is
the second writer to a file it does not own, and the only cross-process signal it has is a timestamp. The file's two
absent-or-malformed states need different handling, or the app overwrites what the user wrote.

## What works

- A tolerant reader: comments skipped, trailing commas allowed, names case-insensitive
  (`src/SavegameBunker/Services/GameCatalog.cs#L40-L60@v1.0.2`). Forward slashes accepted everywhere.
- An absent file is seeded once with a commented template. A malformed or unreadable file is reported and left byte for
  byte as it was, never overwritten ([Absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md)).
- Every write goes through one gate, writes a temp file with a unique name in the same folder, checks the stamp
  inside the gate and publishes with `File.Replace`, falling back to a move when the file vanished. A failed save leaves the old
  file unchanged. The session runs every mutate-save-rollback sequence under one lock
  (`src/SavegameBunker/ViewModels/CatalogSession.cs#L28-L112@v1.0.2`).
- The stamp read after a save is guarded; on failure the old stamp is kept, which at worst makes the next save a named
  refusal.

## Rebuild checklist

- [ ] The reader accepts comments, trailing commas and forward slashes, never writes on load, seeds only an absent file,
  and leaves a malformed file untouched (BHV-CATALOG-003, BHV-CATALOG-005, BHV-CATALOG-020, BHV-CATALOG-033).
- [ ] Every save passes through one gate, carries the stamp from load, refuses a file changed on disk with a named
  message, recreates a file deleted on disk and leaves the old file byte for byte when it fails (BHV-CATALOG-022,
  BHV-CATALOG-027, BHV-CATALOG-028, BHV-CATALOG-029).
- [ ] The comment loss on save is said before it happens, and a save-folder template that resolves to a drive root or a
  whole known folder has an explicit rule and test; v1 left it open and v2 must decide it (BHV-CATALOG-026).

## Distilled from

- [Catalog load](../behaviors/catalog-load.md), [Catalog save](../behaviors/catalog-save.md)
- [Busy gating](ui-busy-gating.md) for the command-level gates that sit above the file gate
- Commits `4132c95`, `e320396`, `4b1fa61`
