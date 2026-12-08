---
type: index
description: "Map of every wiki page, one line each, grouped by folder; read first on every query"
last_verified: 2026-12-08
status: draft
applies_to: both
---

# Wiki index

## top level

- [About this wiki](about.md): origin, layout, frontmatter, page-type rules, operations, lint and the adaptations from Keystone.

## invariants

- [Absent is not the same as malformed](invariants/absent-versus-malformed-catalog.md): an absent `games.json` is seeded, a malformed one is reported and never overwritten.
- [The destination is the user's choice](invariants/destination-is-the-users-choice.md): v1 honours any backup folder including one on the save data's own volume; v2 refuses overlapping folders only (OD1).
- [Links are never followed](invariants/links-are-never-followed.md): backup, the empty-check and the status scan never walk into a junction or symlink, while OneDrive cloud files are ordinary data.
- [No registry, no install detection](invariants/no-registry.md): the app never reads the registry, detects installs, launches or uninstalls games.
- [No silent failure](invariants/no-silent-failure.md): every failed action gives visible feedback; services return results instead of throwing.
- [A partial archive is named](invariants/partial-archive-is-named.md): a backup that could not read every file is named `-partial`, never counts as complete, and a backup with nothing readable writes nothing.
- [Restore ordering](invariants/restore-ordering.md): restore protects the current save set first, extracts to a temp sibling, moves the old folder aside and renames the new one in, in that order.
- [The save folder is never left half-written](invariants/save-folder-never-half-written.md): after a restore the save folder holds the whole previous set or the whole archive, and a failed restore leaves it as it was.
- [Untrusted archive limits](invariants/untrusted-archive-limits.md): restore refuses an archive over 100,000 files or 32 GB uncompressed before extracting.

## behaviors

- [Backup archive](behaviors/backup-archive.md): what a backup writes, verifies and warns about, from the archive contents to skipped paths, empty and unreadable folders, links and name collisions (BHV-BACKUP-001 to 023 and 034).
- [Backup listing](behaviors/backup-listing.md): how a game's archives are listed, newest first, and the difference between none yet and cannot look (BHV-BACKUP-024 to 033).
- [Bulk runs](behaviors/bulk-runs.md): which verdicts make a bulk run back a game up, which rows it covers and how a bulk backup or restore closes (BHV-STATUS-032 to 041).
- [Feature inventory](behaviors/feature-inventory.md): every user-visible v1 function with its status and the page that describes it, the parity checklist for the rebuild.
- [Game ids](behaviors/game-ids.md): how a game id is derived from a display name and which ids are safe to name a backup folder (BHV-IDS-001 to 007).
- [Known-games scan](behaviors/known-games-scan.md): what the Find Games scan offers from the known-games table and what it leaves out as shared, already known, unsafe or empty (BHV-SCAN-001 to 022).
- [Path resolution](behaviors/path-resolution.md): path-template, template round-trip and path containment behaviours held by the acceptance suite (BHV-PATHS-001 to 029).
- [Save status scan](behaviors/save-status-scan.md): what the status scan reports about a save folder, its counts and write time, skipped paths and the size warning (BHV-STATUS-019 to 031).
- [Status comparison](behaviors/status-comparison.md): how a save folder's state is compared with the newest backup to give the status verdict, including partial archives and the hint after a restore (BHV-STATUS-001 to 018).
- [UI behaviour of the dialogs](behaviors/ui-dialogs.md): what the v1 dialogs, startup prompt and message surfaces do that no engine test can hold, from Add Game and Scan to the restore picker, About and error reports (BHV-UI-037 to 057).
- [UI behaviour of the main window](behaviors/ui-main-window.md): what the v1 main window does that no engine test can hold, from row actions and bulk runs to the status line, startup reminder, drag and drop, theme and scaling (BHV-UI-001 to 036).
- [Unmapped v1 tests](behaviors/unmapped-v1-tests.md): every v1.0.2 test that was not ported, one section per test class, with the reason and where its knowledge now lives.
- [v1.0.2 test baseline](behaviors/v1-baseline.md): every v1.0.2 test method with its recorded result count and outcome from a real run at the tag.

## concepts

- [Fixture corpus](concepts/fixture-corpus.md): the static archives and catalogs the acceptance suite reads, what each proves for v2, how v1 wrote them, and why they are regenerated only by a deliberate decision.
- [Layout generators](concepts/layout-generators.md): which filesystem layout each acceptance-suite generator builds, the v1 risk it reproduces, and the layouts that cannot be built (OneDrive placeholder, writer-open).

## pitfalls

## cases

## sources
