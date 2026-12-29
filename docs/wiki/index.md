---
type: index
description: "Map of every wiki page, one line each, grouped by folder; read first on every query"
last_verified: 2026-12-29
status: stable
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
- [Restore ordering](invariants/restore-ordering.md): restore protects the current save set first, extracts to a temp sibling, moves the old folder aside and renames the new one in, in that order; v2 asks first and renames the old folder to trash before deleting it (BHV-RESTORE-070, 090, 131 and 147).
- [The save folder is never left half-written](invariants/save-folder-never-half-written.md): after a restore the save folder holds the whole previous set or the whole archive, and a failed restore leaves it as it was.
- [Untrusted archive limits](invariants/untrusted-archive-limits.md): restore refuses an archive over 100,000 files or 32 GB uncompressed before extracting.

## behaviors

- [Archive relocation](behaviors/archive-relocation.md): the v2 relocator that copies each game's archives to a new backup folder through a staging file, verifies every copy and compares it with its original, never overwrites, is idempotent and refuses overlapping roots, with its fault rows (BHV-BACKUP-320 to 333) and a read-only source (BHV-BACKUP-342); Phase 7 wires it to the UI.
- [Backup archive](behaviors/backup-archive.md): what a backup writes, verifies and warns about, from the archive contents to skipped paths, empty and unreadable folders, links and name collisions (BHV-BACKUP-001 to 023 and 034).
- [Backup engine](behaviors/backup-engine.md): the v2 backup engine: the archive manifest (BHV-BACKUP-201 to 208) and the shared readers, the metadata-only walk, the exception classifier, the SHA-256 hasher and the free-space figure (BHV-BACKUP-220 to 237, 232 retired), the archive writer and verifier (BHV-BACKUP-260 to 277), the create path of EnsureBackup with its fault harness and progress (BHV-BACKUP-280 to 299), and its reuse decision with the session cache of proven-equal content (BHV-BACKUP-300 to 315), a game missing from the catalog (BHV-BACKUP-335), names that differ only in normalization form (BHV-BACKUP-336) and the cause of a failed verification (BHV-BACKUP-340).
- [Backup listing](behaviors/backup-listing.md): how a game's archives are listed, newest first, and the difference between none yet and cannot look (BHV-BACKUP-024 to 033), plus the v2 store: legacy and renamed archives, the retry on a locked archive, the fail-closed manifest reader, delete and the legacy instant (BHV-BACKUP-240 to 259), the write-time order (BHV-BACKUP-334) the shared damaged-ZIP filter (BHV-BACKUP-337) the `.zip` rule of delete (BHV-BACKUP-338) the one staging name (BHV-BACKUP-339) and the sweep of a read-only staging file (BHV-BACKUP-341) and the sweep's exact staging-name match (BHV-BACKUP-343) and the read-only flag a failed delete keeps (BHV-BACKUP-344) and the instant of a name at the edge of the date range (BHV-BACKUP-345).
- [Backup overlap](behaviors/backup-overlap.md): backups where the backup folder and a save folder are equal, nested or containing, refused in v2 (OD1) and honoured by stepping over the backup folder in v1 (BHV-BACKUP-121 to 127).
- [Backup size and progress](behaviors/backup-size-and-progress.md): the pre-restore archive name, save-data size, byte progress, entry times and free space of the backup volume (BHV-BACKUP-101 to 120).
- [Build enforcement](behaviors/build-enforcement.md): what the v2 build enforces by itself, starting with a registry call failing the build, proven by a failing fixture project (BHV-BUILD-001).
- [Bulk runs](behaviors/bulk-runs.md): which verdicts make a bulk run back a game up, which rows it covers and how a bulk backup or restore closes (BHV-STATUS-032 to 041).
- [Catalog load](behaviors/catalog-load.md): how a catalog file is found, seeded, read and validated, from absent versus malformed to the entries that are dropped and the backup folder it names (BHV-CATALOG-001 to 013, 030 to 038, 054 to 057, 059 and 067).
- [Catalog save](behaviors/catalog-save.md): how a catalog is written back, with game order, the atomic write, the changed-on-disk guard and what a failed save leaves behind, with the v2 writer rules D-01 to D-07 (BHV-CATALOG-014 to 029, 039 to 053, 058 and 060 to 066).
- [Feature inventory](behaviors/feature-inventory.md): every user-visible v1 function with its status and the page that describes it, the parity checklist for the rebuild.
- [Game ids](behaviors/game-ids.md): how a game id is derived from a display name and which ids are safe to name a backup folder (BHV-IDS-001 to 007).
- [Known-games scan](behaviors/known-games-scan.md): what the Find Games scan offers from the known-games table and what it leaves out as shared, already known, unsafe or empty (BHV-SCAN-001 to 022), and the v2 scanner on the v2 walker with the recorded assumption A7 (BHV-SCAN-101 to 105).
- [Layout overlap](behaviors/layout-overlap.md): the v2 rule on resolved paths that a backup root, an archive folder and a save folder may not be equal, inside or containing, under any spelling, behind a time limit with an Unknown verdict that fails closed (BHV-LAYOUT-001 to 020).
- [Path resolution](behaviors/path-resolution.md): path-template, template round-trip and path containment behaviours held by the acceptance suite (BHV-PATHS-001 to 029).
- [Restore limits](behaviors/restore-limits.md): what restore refuses before it writes anything: archives over 100,000 files or 32 GB declared, and layouts where replacing the save folder would delete archives, refused for more layouts in v2 (OD1); the inspection of an archive before the question, legacy archives and CRC-32 verification (BHV-RESTORE-007, 029 to 039, 080 to 088).
- [Restore recovery](behaviors/restore-recovery.md): the recovery state table of an interrupted restore as one pure function, the write-once journal it reads, the startup recovery facade and the leftover report (BHV-RESTORE-042 to 047, 049 to 053, 110 to 129, 139 to 146 and 148).
- [Restore safety backup](behaviors/restore-safety-backup.md): the safety copy a restore takes first and the question it asks, changed in v2 by ask first (OD13), plain safety archives (OD15), a readability probe (OD20), reuse (OD8) and two v1 defects closed by design (OD17) (BHV-RESTORE-002 to 006, 008 to 010, 012, 025, 026, 040, 041, 071 to 076 and 130).
- [Restore swap](behaviors/restore-swap.md): restore's extract, verify and swap stages as observable state after each failure point, the leftovers of an earlier run, the three progress steps and the recorded exception types and HResults of the swap, and the engine's call order (BHV-RESTORE-001, 011, 013 to 024, 027, 028, 048, 060 to 064, 070, 077 to 079, 090 to 105, 131 to 137 and 147).
- [Robustness](behaviors/robustness.md): hostile input never makes the engine throw or touch anything outside the save and backup folders: bad strings, damaged catalogs, unusable folders, missing and locked archives, and the crafted hostile and duplicate-name archives (BHV-ROBUST-001 to 020).
- [Save status scan](behaviors/save-status-scan.md): what the status scan reports about a save folder, its counts and write time, skipped paths and the size warning (BHV-STATUS-019 to 031).
- [Settings and log](behaviors/settings-and-log.md): how the v2 app keeps its machine-level preferences in settings.json: every entry optional, an invalid entry falling back alone, an unparsable file never written, unknown entries surviving a save and an atomic write (BHV-SETTINGS-001 to 009), and the rotated file log: levels, whole lines from many threads, rotation at 1 MB with five files kept, and a log that never throws into its caller (BHV-LOG-001 to 007).
- [Single instance](behaviors/single-instance.md): one copy of the app per Windows user, turned away by a per-user Global mutex, with the marker that names the games list the first copy has open (BHV-INSTANCE-001 to 007).
- [Status diff and need rules](behaviors/status-diff.md): the v2 status rules over snapshots: `Diff.Compare`, the pure "needs a backup" rule with newest-partial and not-fully-checked, bulk targets and outcomes (a bulk run claims all only when every target was covered, BHV-STATUS-142), and the oversize limit, with the recorded owner assumptions A1, A8 and A11 (BHV-STATUS-101 to 117), and the `StatusEngine` verdict precedence with its baseline choice and session cache (BHV-STATUS-120 to 141), and the older-archive match after a restore (BHV-STATUS-143 to 147).
- [Status comparison](behaviors/status-comparison.md): how a save folder's state is compared with the newest backup to give the status verdict, including partial archives and the hint after a restore (BHV-STATUS-001 to 018).
- [UI acceptance script](behaviors/ui-acceptance-script.md): the manual script for the v2 window as built in Phases 7 and 8, one item per active function of the feature inventory and one per v2 addition, with its precondition, steps by function and the texts of `Strings.resx` as expected text (UIA-001 to 066).
- [UI behaviour of the dialogs](behaviors/ui-dialogs.md): what the v1 dialogs, startup prompt and message surfaces do that no engine test can hold, from Add Game and Scan to the restore picker, About and error reports (BHV-UI-037 to 057).
- [UI behaviour of the main window](behaviors/ui-main-window.md): what the v1 main window does that no engine test can hold, from row actions and bulk runs to the status line, startup reminder, drag and drop, theme and scaling (BHV-UI-001 to 036).
- [UI shell (v2 window)](behaviors/ui-shell.md): what the v2 main window does through the operation queue: a backup from the window, the view-model boundary, the start and cancel rules, one writer of row state and a faulted body (BHV-UI-100 to 106, 110 to 251, with the start, the recovery, the backup-folder change, settings and log, the usable window and the pitfall checklist).
- [Unmapped v1 tests](behaviors/unmapped-v1-tests.md): every v1.0.2 test that was not ported, one section per test class, with the reason and where its knowledge now lives.
- [v1.0.2 test baseline](behaviors/v1-baseline.md): every v1.0.2 test method with its recorded result count and outcome from a real run at the tag.

## concepts

- [Accepted gaps of 2.0.0](concepts/accepted-gaps.md): gaps left for a later version and security risks accepted in review, beyond the limits SPEC names.
- [Archive layout](concepts/archive-layout.md): what is inside a backup archive, files at the root with forward-slash names and no directory entries, how it is verified, and the manifest folder of OD12.
- [Archive manifest](concepts/archive-manifest.md): the v2 manifest at `.savegamebunker/manifest.json`: its JSON members, the fail-closed parsing rules, the 64 MiB cap, deterministic bytes and why it has no archive kind.
- [Archive naming](concepts/archive-naming.md): how v1 names an archive, the timestamp, the `-pre-restore`, `-partial` and `-N` suffixes, the collision ladder and how a name is read back.
- [Fixture corpus](concepts/fixture-corpus.md): the static archives and catalogs the acceptance suite reads, what each proves for v2, how v1 wrote them, and why they are regenerated only by a deliberate decision.
- [Known folders](concepts/known-folders.md): why templates use the `%DOCUMENTS%` and `%SAVEDGAMES%` pseudo-variables, how they are resolved and converted back, and why `%USERPROFILE%` is wrong on a relocated machine.
- [Layout generators](concepts/layout-generators.md): which filesystem layout each acceptance-suite generator builds, the v1 risk it reproduces, and the layouts that cannot be built (OneDrive placeholder, writer-open).
- [Recovery state table](concepts/recovery-state-table.md): the specification of restore recovery, with its inputs, rows, step sequences and the one deletion rule.
- [Requirement ids](concepts/requirement-ids.md): what the v2.0 requirement ids cited in code and wiki stand for.
- [Reparse points](concepts/reparse-points.md): how junctions, symlinks and OneDrive cloud placeholders differ and how v1 treats each, with the two limits OD17 leaves to v2.
- [Threading and progress](concepts/threading-and-progress.md): how v1 keeps filesystem work off the UI thread, with Task.Run around synchronous services, progress reporters built on the UI thread and dialogs marshalled by one service.
- [V1 driver mapping](concepts/v1-driver-mapping.md): history: how V1Driver turned v1's prose failure messages into neutral codes: derivation order, matching rules, and one reviewed row per message-producing line of the v1 services.
- [Wall-clock comparison](concepts/wall-clock-comparison.md): how the save-versus-backup verdict compares two local wall-clock times, the restored-archive hint, the cases where the clock misleads and what v2 keeps of the rule.

## pitfalls

- [Ban lists that ban nothing](pitfalls/banned-api-list-gaps.md): a BannedApiAnalyzers entry can match nothing without any diagnostic, and the guards that cover it (BHV-BUILD-001).
- [Busy gating](pitfalls/ui-busy-gating.md): why row actions must stay inert during a bulk run, a Refresh or a folder pick, and why one counted gate beats per-command flags (BHV-UI-002, BHV-UI-012).
- [Dialog thread marshalling](pitfalls/ui-dialog-thread-marshalling.md): services call back from background threads, so one dialog service marshals every call and no view model touches a window (BHV-UI-054, BHV-UI-055).
- [Files locked during backup](pitfalls/files-locked-during-backup.md): an unreadable file, a vanished file and a failing listing are three outcomes, and a partial archive is never complete (BHV-BACKUP-008, BHV-BACKUP-011).
- [Final paths on Windows](pitfalls/final-paths-on-windows.md): junctions, `subst` drives, volume GUIDs and loopback shares are other names for one folder, and a dead share blocks a resolve for 21 s, so overlap checks compare resolved paths behind a time limit (BHV-LAYOUT-004, 009, 015 to 018 and 020).
- [Folder swap on Windows](pitfalls/folder-swap-on-windows.md): a held file makes a folder move fail with ACCESS_DENIED whatever its share mode, and a failed tree delete leaves a half-deleted folder (BHV-RESTORE-019, 023, 048 and 060).
- [Hand-edited JSON](pitfalls/hand-edited-json.md): the catalog is edited by hand and while the app runs, so loading tolerates the dialect and every save survives an external change (BHV-CATALOG-022, BHV-CATALOG-027).
- [OneDrive Known Folder Move](pitfalls/onedrive-known-folder-move.md): why `%USERPROFILE%\Documents` is wrong where Documents or Saved Games is relocated, and why a failed known-folder lookup must surface as the unresolved token (BHV-PATHS-002, BHV-PATHS-007).
- [Overlapping backup and save folders](pitfalls/overlapping-backup-and-save-folders.md): excluding the backup folder by location or name took nine review-pass commits, so v2 refuses overlapping layouts instead (BHV-BACKUP-121 to 127).
- [Progress on the thread pool](pitfalls/ui-progress-on-the-thread-pool.md): progress reports land late without a synchronization context, so tests wait for settled state and row writes go through the UI thread (BHV-UI-019, BHV-UI-020).
- [Read-only grid bindings](pitfalls/ui-readonly-grid-bindings.md): a read-only DataGrid never commits a CellTemplate control's binding, so the tick box flushes its own value (BHV-UI-013).
- [Reparse points in save folders](pitfalls/reparse-points-in-save-folders.md): why the reparse attribute cannot decide whether a folder is a link, so junctions and symlinks are skipped and OneDrive placeholders are data (BHV-BACKUP-019, BHV-STATUS-025).
- [Resource lookups that fail quietly](pitfalls/ui-silent-resource-failures.md): a missing DynamicResource key renders the default, and a lazily loaded resource dictionary is not safe to read from worker threads (BHV-UI-016, BHV-UI-017).
- [Same-second archive names](pitfalls/same-second-archive-names.md): a wall-clock name is neither unique nor culture-safe, so the final publish never overwrites and one reader parses every suffix (BHV-BACKUP-002, BHV-BACKUP-022).
- [Verification must be independent](pitfalls/verification-must-be-independent.md): a check that derives its expectation from the same walk, or compares only names and lengths, cannot fail (BHV-RESTORE-017).
- [WPF-UI style keys](pitfalls/ui-wpfui-style-keys.md): a style of a `ui:` control must name the `ui:` type, or the window fails when it loads.
- [ZIP entry names](pitfalls/zip-entry-names.md): the entry name, the relative skip path and the extracted file are three strings that must be compared in one key form (BHV-RESTORE-017).

## cases

- [v1 fix history](cases/README.md): ledger of the 61 v1 fix commits up to v1.0.2, each with the page that now holds its knowledge, and the list of case pages.
- [OneDrive cloud folders skipped as links](cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md): the walk skipped every reparse-flagged folder, so online-only OneDrive folders were in no backup while restore still replaced them.
- [The restore picker's delete confirmation was hidden](cases/2026-11-20-restore-picker-delete-confirmation-hidden.md): the question rendered behind the modal picker, and a UI Automation check first reported it as working.
- [Save subfolders silently left out](cases/2026-11-18-save-subfolders-silently-left-out.md): a save folder inside the backup folder lost every subfolder from its backups with no message.
- [Restore could delete the game's own archives](cases/2026-11-18-restore-deleted-the-games-own-archives.md): the restore guard missed the case where the game's archive folder lies inside the save folder.
- [Archive name in the user's calendar](cases/2026-11-18-archive-name-in-the-users-calendar.md): a Thai, Persian or Arabic regional format named backups in another calendar's year, so every game read up to date.
- [Same-second collision deleted the verified archive](cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md): a taken final name threw, and the cleanup deleted the archive that had just been verified.
- [Incomplete walk verified clean](cases/2026-11-17-incomplete-walk-verified-clean.md): unreadable subtrees were dropped silently and verification re-ran the same walk, so an incomplete archive read as a plain success.
- [Torn file passed verification](cases/2026-11-17-torn-file-passed-verification.md): name-and-length verification could not see a file torn mid-write whose length survived.

## sources

- [.NET ZIP and file APIs](sources/dotnet-zip-and-file-apis.md): the Microsoft Learn pages on ZIP extraction, entry-name encoding and the entry last-write-time limits.
- [Karpathy's LLM-wiki pattern](sources/karpathy-llm-wiki.md): the three layers, the three operations and the index and log files this wiki is built on.
- [Keystone's wiki](sources/keystone-wiki.md): the working wiki and lint script this one is adapted from, and what was kept and changed.
- [Ludusavi](sources/ludusavi.md): an open-source game save backup tool, read as peer precedent for skip-if-unchanged, change status, validation and restore guards.
- [Open Knowledge Format frontmatter](sources/okf-frontmatter.md): the type, description and status fields this wiki adopts from the format, pinned to the v0.3 naming.
- [Windows reparse points and cloud files](sources/windows-reparse-points-and-cloud-files.md): Microsoft's placeholder guidance and a user report on what opening a OneDrive placeholder does.
