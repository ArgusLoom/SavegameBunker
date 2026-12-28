# Requirements: v2.0 — Architecture rebuild

**Defined:** 2026-12-08
**Core Value:** A user can put a game's save data somewhere safe and get it back again, from one
window, and can see at a glance whether either action is worth doing right now.

Sources: `.planning/MILESTONE-CONTEXT.md` (plan, guardrails §2, owner decisions OD1–OD25 in §6,
rejected options §7) and `.planning/research/SUMMARY.md` (findings (a), gap placements C1–C10).
Where this file and SPEC.md disagree during the milestone, this file wins (CLAUDE.md). Phases are
numbered 1–9 as in MILESTONE-CONTEXT §4; v1.0.1 used 01–02 and is archived under
`milestones/v1.0.1-phases/`.

## v2.0 Requirements

### Knowledge capture (KNOW)

- [x] **KNOW-01**: `docs/wiki/` exists per `.planning/WIKI-SCHEMA.md` (invariants, behaviour index, concepts, pitfalls, cases, sources), and every claim cites `@v1.0.2`, a commit or a document
- [x] **KNOW-02**: `scripts/lint-wiki.ps1` runs in CI on `ubuntu-latest` for changes under `docs/wiki/` and `tests/`, and fails on an unresolved behaviour ID or a test naming an unknown ID
- [x] **KNOW-03**: `tests/SavegameBunker.Acceptance` (net10.0, xunit.v3.mtp-off) and `tests/SavegameBunker.Acceptance.V1` (net10.0-windows) exist; tests talk only to slice interfaces of `IEngineDriver` (Paths, Catalog, Backup, Status, Scan, Restore) with a confirmation callback and a warning list, never to a v1 or v2 class
- [x] **KNOW-04**: Every v1 test that pins engine behaviour (services, plus pure rules such as `BulkRunRules.NeedsBackup`) is ported with a `[Trait("Behavior", "BHV-…")]` and passes against `V1Driver` on Windows; tests changed by a decision are tagged with it and skipped against `V1Driver`
- [x] **KNOW-05**: `V1Driver` derives outcome kinds from result fields and filesystem state, never from message text except a hand-reviewed known-message map that fails on unknown text; the mapping table is reviewed against v1 service code
- [x] **KNOW-06**: The full v1 test inventory at `v1.0.2` and its results are recorded, and every v1 test not ported is listed with a reason in `docs/wiki/behaviors/unmapped-v1-tests.md`
- [x] **KNOW-07**: The fixture corpus holds the static v1 archives (plain, `-partial`, `-pre-restore`, same-second collision, renamed `.zip`, case and NFC/NFD entry pairs), the catalogs (comments, trailing commas, forward slashes, malformed) and an entry-names corpus (`CON`, `a.`, `a `, `C:x`, `..\x`, `a:b`), with `.gitattributes` marking fixtures binary before the first fixture is committed
- [x] **KNOW-08**: Layout generators create junction, file symlink, linked save folder, locked file, transient sharing violation, denied ACL (including deny-read subfolder only), empty subfolders, overlapping backup folder and OneDrive placeholder; a capability probe turns an unsupported layout into a `platform:` skip with a reason
- [x] **KNOW-09**: A pending-skip CI gate parses test results and fails on `pending:` skips beyond the phase's allowance and on any unknown skip-reason prefix (`pending:` / `decision:` / `platform:`)
- [x] **KNOW-10**: `behaviors/feature-inventory.md` lists every user-visible v1 function (High Contrast, screen-reader support and Alt access keys marked "deferred"), and a v2 UI acceptance script derived from it and the v1 UAT files describes steps by function, not by control position

### Solution structure and boundaries (ARCH)

- [x] **ARCH-01**: The v1 app project lives in `legacy/` with its own `Directory.Build.props` so v2 strictness never reaches it; `tests/SavegameBunker.Tests` is deleted after KNOW-06 is recorded
- [x] **ARCH-02**: `SavegameBunker.Core` (net10.0, no Windows or WPF API) and `SavegameBunker.App` (WPF) exist; an architecture test fails if Core references `System.Windows*` or if any v2 project except `Acceptance.V1` references `legacy/`
- [x] **ARCH-03**: `TreatWarningsAsErrors` and `AnalysisLevel=10.0-all` (OD21) apply to every v2 project with a curated, per-project suppression list
- [x] **ARCH-04**: BannedApiAnalyzers (build-only, OD3) bans every mutating file and ZIP API outside the one `IFileOperations` implementation, every wall-clock and delay API outside `TimeProvider`, `MessageBox` everywhere except the one pre-window file (OD22), and `System.Windows.Threading`/`System.Windows.Data` in view models, and `Microsoft.Win32.Registry`/`Microsoft.Win32.RegistryKey` in every v2 project without exception (enforces the no-registry invariant; added 2026-12-09 so `docs/wiki/invariants/no-registry.md` gains a verifying check)
- [x] **ARCH-05**: Ban-list guards prove the rules: every entry resolves to a symbol; a default-deny completeness test over `File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileStream`, `ZipFile` and `ZipArchive` finds no unlisted mutator; exemptions equal an allowlist; and one deliberately noncompliant fixture build per syntax category fails while a compliant control builds
- [x] **ARCH-06**: CI runs on every push to `dev/refactoring` and `main` and on pull requests: Core tests and the `V2Driver` acceptance suite on `ubuntu-latest` and `windows-latest`; the `V1Driver` suite and App tests on `windows-latest`
- [x] **ARCH-07**: Proven leaf code (path resolution, reparse rules, `known-games.json`, PCGamingWiki URL builder, formatters, icons, styles) is copied from `legacy/` and adapted to the v2 rules; Known Folders are resolved in App and handed to Core as data; the walk's overlap-exclusion logic is not copied
- [x] **ARCH-08**: CLAUDE.md states "exactly two shipped packages" with build-only analyzers and test-only packages (xUnit, TimeProvider.Testing) as the exceptions, and drops the stale "no async ZIP overload" sentence

### Contracts and domain model (CONT)

- [x] **CONT-01**: `GameId` validates its slug at construction so no path built from it can escape `backupRoot`
- [x] **CONT-02**: `ArchiveName` parses and produces timestamp, kind and sequence for v1 and v2 name forms and sorts by its own comparer, never by string
- [x] **CONT-03**: One portable `ArchiveEntryPath` validator (Windows rules: device names, colons, drive-relative names, trailing dots and spaces, `..`) and one `WindowsPathComparer` (NFC, then case-insensitive) are the only name and path rules used by both backup and restore
- [x] **CONT-04**: Services return typed outcomes and error codes with parameters, never preformatted text and never `out` parameters; every error code has a `.resx` string in App, proven by a coverage test
- [x] **CONT-05**: Every clock read, timer and delay goes through `TimeProvider`; tests use `FakeTimeProvider` instead of polling
- [x] **CONT-06**: `CancellationToken` flows through every service; one helper maps cancellation to a first-class `Cancelled` outcome, and cleanup runs with `CancellationToken.None`
- [x] **CONT-07**: Progress reports carry the operation id and are throttled at the producer; Core tests use a synchronous `IProgress` double
- [x] **CONT-08**: `IFileOperations` holds every mutation listed in a mutation inventory reviewed against phases 3–8 (including copy-new, log append, durable write, replace, temp files) plus a shared-read open (`FileShare.ReadWrite | Delete`); a fault-injecting wrapper fails or crashes at the N-th mutating call and enters a dead state afterwards
- [x] **CONT-09**: `IPathCanonicalizer` resolves existing paths (App: `GetFinalPathNameByHandle`; Core tests and `V2Driver`: a portable implementation that runs the same contract tests)
- [x] **CONT-10**: `Snapshot`, `Diff`, `EnsureBackup` with its results (`Created`, `Reused`, `Partial`, `NothingToProtect`, `Failed`, including `Failed(AllUnreadable)`) and the restore continuations they allow are fixed as contracts; outcome types are created only through factory methods
- [x] **CONT-11**: `OperationQueue` is implemented as a single-slot runner (user operations rejected when busy, the background status sweep pre-emptible) and reports state changes to an observer; `EngineServices.Create(...)` is the one wiring function used by App, `V2Driver` and Core integration tests
- [x] **CONT-12**: `V2Driver` exists and reports "not implemented" per operation, which the test infrastructure turns into a `pending:` skip with a reason

### Catalog and configuration (CAT)

- [x] **CAT-01**: User sees an absent catalog seeded with a commented template, and a malformed one reported and left untouched, as in v1
- [x] **CAT-02**: User's catalog is resolved as in v1 (command-line path, else `games.json` beside the .exe); a catalog whose folder is missing or unreachable is reported, never replaced by a seeded template, and no other catalog is ever chosen silently
- [x] **CAT-03**: User cannot configure a backup root, archive folder or save folder that equals, contains or lies inside another (OD1); the check runs on resolved paths at load, when the backup folder is chosen, when a game is added or changed, and again before every backup and every restore swap
- [x] **CAT-04**: Overlap resolution is tri-state (`Overlap`, `Disjoint`, `Unknown`): catalog load never blocks on `Unknown`, an action refuses on it; resolution runs off the UI thread with a time limit and a per-volume cache, and compares on segment boundaries (`D:\Backup` is not inside `D:\Backups`)
- [x] **CAT-05**: User's catalog edits from the UI never overwrite an external edit: the writer re-reads the file and compares it byte-for-byte with what this session loaded before replacing it, writes via a temp file in the same folder, and resolves a linked catalog path once
- [x] **CAT-06**: User who launches a second copy is told "SavegameBunker is already running" (naming the open catalog) and the second copy exits; the guard is a `Global\SavegameBunker.<user SID>` mutex (OD14, OD25)

### Backup and status (BAK)

- [x] **BAK-01**: Every new archive carries `.savegamebunker/manifest.json` (format and version, game id, save-dir template, per-file path, length, last-write UTC and SHA-256, empty directories, completeness flag and skipped paths, creation time) with the game's files at the archive root (OD12)
- [x] **BAK-02**: The manifest is produced from the bytes actually packed, never from the walk; a file that changed while reading is noted
- [x] **BAK-03**: Archives are written by staging in the destination folder, disposing the ZIP, flushing to disk and renaming without overwrite, so no partial archive is left and no earlier archive is replaced; stale staging files are cleaned on the next run
- [x] **BAK-04**: The verifier reads every entry to the end and checks SHA-256 against the manifest (legacy archives: entry names and lengths); a corrupt stream is a `Corrupt` outcome, not a crash
- [x] **BAK-05**: Backup never packs a `.savegamebunker/` folder found at the save-folder root and names it in an informational note
- [x] **BAK-06**: User who presses Backup on an unchanged game gets "Already backed up — nothing changed since <time>" and no new archive, decided only by full SHA-256 equality with the newest complete, verified v2 archive (never a legacy or `-partial` one); online-only OneDrive files are downloaded and hashed with progress (OD8, OD18)
- [x] **BAK-07**: User can force a new archive with "Back up anyway" in the row menu; it skips only the reuse, never the verification
- [x] **BAK-08**: User sees a `-partial` archive named as such, with the unreadable files listed, when some files could not be read; "access denied" is never treated as empty
- [x] **BAK-09**: User sees status computed from one `Diff` against the newest complete archive's manifest by path, length and mtime, without opening or hydrating any file; legacy archives keep v1's mtime verdict until the first v2 backup; unreadable paths show "not fully checked"
- [x] **BAK-10**: A proven-equal content result is remembered, across launches since the owner decision of 2026-12-24, keyed by (path, length, mtime), so row, summary and startup reminder agree (OD24)
- [x] **BAK-11**: User can restore and list every archive v1 could, including renamed `.zip` files and `-pre-restore` names, through a legacy reader that needs no migration step
- [x] **BAK-12**: Archive files are opened for reading with shared access and a bounded retry on sharing violations only; an offline cloud provider is reported differently from a locked file
- [x] **BAK-13**: User can still scan for known games and add several at once; the scan is built on the v2 walker
- [x] **BAK-14**: Bulk "back up all changed" uses a pure `BackupNeed` rule that counts a newest `-partial` archive as needing a backup
- [x] **BAK-15**: An archive relocator copies archives to a new backup root per game, keeps the originals, verifies each copy like a fresh backup, never overwrites a same-named different archive, and is idempotent

### Restore and recovery (RST)

- [x] **RST-01**: User is asked to confirm before anything is written; a declined restore leaves no archive behind, and restore never deletes an archive (OD13)
- [x] **RST-02**: After confirmation restore runs `EnsureBackup` and continues only on `Created`, `Reused` or `NothingToProtect`; a readability probe stops it before any write when a file is unreadable, naming the file (OD20)
- [x] **RST-03**: Restore extracts with its own extractor (never `ExtractToDirectory`) into a sibling staging folder, rejects any entry the validator refuses, skips `.savegamebunker/`, verifies against the manifest (supported version, game identity, unique Windows-style destination paths, exact membership) and sets each file's last-write time from the manifest; a broken v2 manifest fails closed
- [x] **RST-04**: The swap is move-aside then move-in at the resolved target of a save folder that is a junction or directory symlink; the link itself is never moved, and the target is re-resolved immediately before the move-aside
- [x] **RST-05**: User sees the restore result name the archive that served as the safety copy; new archives carry no `-pre-restore` suffix (OD15)
- [x] **RST-06**: A write-once `RestorePlan` journal in `%LOCALAPPDATA%\SavegameBunker\journals\` is flushed to disk before the first mutation and deleted when the restore ends; cancellation before the swap deletes it and causes no prompt
- [x] **RST-07**: Recovery is a pure function from the `RestorePlan` and the folders found on disk (live, old, new, safety archive readable) to the allowed actions, specified as a state table in phase 5's plan before code, covered by a totality test; unknown states are preserved and reported, and recovery never re-resolves the catalog
- [x] **RST-08**: User whose restore was interrupted sees a plain-language prompt offering only the actions the state allows ("Finish restore", "Put old saves back", "Not now", "Open folder"); the "previous saves are safe" sentence appears only when the safety archive was fully verified, and the disk state is re-read before acting
- [x] **RST-09**: A leftover old folder after a completed swap is cleaned silently only when the safety archive is verified and the state is exactly live + old with matching ids; otherwise the user is prompted (OD19)
- [x] **RST-10**: Startup reports v1's leftover `*.savegamebunker-restore-old-*` folders and stray `*-restore-tmp-*` staging folders without touching them
- [x] **RST-11**: Call-index crash tests make each mutating call of backup, restore and catalog write fail or crash in turn and assert no data loss and a recoverable state; a recovery drill restarts in a fresh process against a real directory, including a stop during recovery, a torn journal, a missing original folder and an offline backup volume
- [x] **RST-12**: Move and delete retry a bounded number of times only on the error codes recorded for transient locks on `windows-latest`; the aside-folder delete clears read-only attributes and never follows reparse points; a failed cleanup after the swap is "succeeded with a leftover", not a failed restore
- [x] **RST-13**: User can cancel a restore at stage boundaries; Cancel is disabled with a reason during the swap

### Design (DSGN)

- [x] **DSGN-01**: A screenshot inventory of every v1 window and state (main list, empty, busy, bulk, restore progress, every dialog, both themes, 150 %) with a heuristic review exists
- [x] **DSGN-02**: Two or three main-window variants were explored within the fixed constraints (WPF-UI 4.x Fluent, light and dark, 100–150 % scaling, keyboard operation, no new packages), and the owner chose one
- [x] **DSGN-03**: `UI-SPEC.md` covers the main window and every dialog, the closed status vocabulary and its word ("backed up" or "protected"), the hierarchy of actions, the list control chosen with the DataGrid/ContextMenu pitfalls in hand, and the copy for restore confirmation, recovery prompt, close-while-running, bulk outcome summary, overlap explanation and migration offer; every feature-inventory entry has a place in it

### Application (APP)

- [x] **APP-01**: Command enablement is derived from the operation queue's state, so no row action can start during a bulk run; only the queue writes row state, on the UI thread
- [x] **APP-02**: View models are small (toolbar and commands, row list with filter and selection, status line, startup flow, dialogs), newed in `App.OnStartup`, thread-agnostic behind dispatcher and timer interfaces, and filter in the view model
- [x] **APP-03**: User sees the main window per `UI-SPEC.md` with one-click backup and restore per row, Ctrl+B/Ctrl+R, and an overall summary
- [x] **APP-04**: User can cancel a running bulk operation and a single-row backup while it hashes or writes; finished games in a bulk run stay finished
- [x] **APP-05**: User sees progress with phase, bytes and a throughput figure (MB/s), so hashing is never mistaken for a hang
- [x] **APP-06**: User who closes the window during an operation is asked what to do, and a bulk run ends with one count per outcome kind (backed up, already up to date, blocked, failed, cancelled)
- [x] **APP-07**: User with an overlapping layout sees the affected rows explain why in plain language, naming both paths, with one guided fix (OD1)
- [x] **APP-08**: User who picks a new backup root while the old one holds archives is offered a copy per game; declining says where the old archives remain and how to switch back (F4; the copy offer is first in the cut order)
- [x] **APP-09**: User's window state and last catalog (as a "Reopen" offer only) persist in `%LOCALAPPDATA%\SavegameBunker\settings.json`; every entry is optional, invalid values fall back and are logged, an unparsable file is reported and left untouched, unknown entries survive a save, and the file is comment-free (OD2, OD23)
- [x] **APP-10**: User can open the log folder from About; a hand-written, rotated file log in `%LOCALAPPDATA%\SavegameBunker\logs` writes at the `logLevel` from settings (default `info`) with no personal data beyond paths
- [x] **APP-11**: Startup shows the reminder for games with unbacked-up changes and the backup-destination health check, and the window is usable within 1 second with 100 games while the status sweep continues in the background
- [x] **APP-12**: App tests cover the order-sensitive behaviour: actions blocked mid-bulk, per-game confirmation in order, cancel, window close during an operation, rescan with selection kept, partial failure in a bulk run, late progress ignored, menu target versus selection; every UI pitfall in the wiki has an App test or a dated deferral
- [x] **APP-13**: User can add a game (known-games type-ahead, PCGamingWiki search, drag and drop), scan, use the restore picker with delete, change a save folder, open About and switch theme, as in v1
- [x] **APP-14**: User can use every dialog at 125–150 % text scaling, and Ctrl+B/Ctrl+R act on the selection with a focused search box and after filtering

### Release (REL)

- [ ] **REL-01**: SPEC.md, docs/DECISIONS.md, CLAUDE.md, README, the user guide (en, de) and CHANGELOG describe v2, including the known limits listed in MILESTONE-CONTEXT §5 and the portable-run note that settings, journals and logs stay under `%LOCALAPPDATA%`
- [ ] **REL-02**: The release build is deterministic (`Deterministic`, `ContinuousIntegrationBuild` on CI, `eol=lf` for source files), and the reproducibility claim reads "rebuild on the same CI image"
- [ ] **REL-03**: User can download v1.0.x from the releases page, and the v2.0.0 release notes say how to go back and what a downgrade loses
- [ ] **REL-04**: The whole acceptance suite passes against `V2Driver` with zero pending, the UI acceptance script passes, wiki lint passes with the exit-gate rules, and v2.0.0 is released and merged to `main`

## Deferred: v2.1 and later

Deferred, tracked, not in this roadmap.

- **QUAL-01**: Mutation testing with Stryker.NET as a `dotnet tool` (OD10)
- **QUAL-02**: SBOM and winget manifest (OD10)
- **GAMES-01**: Online known-games source (Ludusavi manifest) (OD7)
- **A11Y-01**: Windows High Contrast support, screen-reader names beyond WPF-UI's defaults, Alt access keys on the toolbar (deferred by the owner 2026-12-07; first in the cut order)
- **UX-01**: Restore preview from `Diff`, persisted "verified" badge, raising the first window on a second launch (beyond the notice)

## Out of Scope

| Feature | Reason |
|---------|--------|
| DI container, MediatR, CQRS, 4–5 projects, `Platform.Windows` project | Ceremony for ~10k lines and one maintainer; one real boundary, two projects (§7) |
| Event + reducer state, separate state machine, generic step executor | The operation queue's current item is the state; cancellation and crash tests are uniform without an executor (§7) |
| Journal for backup, cross-process catalog lock | Staging + verify + rename leaves no partial archive; the single instance removes cross-process races (OD14) |
| ZIP payload subfolder for the manifest | Every manual restore would be one level deeper (OD12) |
| Content-addressed deduplicating store | Breaks "open the backup in Explorer" |
| UI framework switch, plugin system for game sources | WPF fits; build a plugin seam when a second source exists |
| VSS shadow copies | Needs elevation; "close the game first" stays a documented limit |
| Code signing | Owner decision OD5; SmartScreen explanation stays |
| German UI as a deliverable | Only made possible by `.resx` (OD6) |
| Fixing the two suspected v1 defects in v1 | v2 closes them by design (OD17) |
| Registry access, launching, uninstalling, cloud sync, encryption, auto-update, automatic pruning | Unchanged product boundaries (PROJECT.md) |

## Traceability

Filled by the roadmapper on 2026-12-08. Phases are those of `.planning/ROADMAP.md`.

| Requirement | Phase | Status |
|-------------|-------|--------|
| KNOW-01 | Phase 1 | Complete |
| KNOW-02 | Phase 1 | Complete |
| KNOW-03 | Phase 1 | Complete |
| KNOW-04 | Phase 1 | Complete |
| KNOW-05 | Phase 1 | Complete |
| KNOW-06 | Phase 1 | Complete |
| KNOW-07 | Phase 1 | Complete |
| KNOW-08 | Phase 1 | Complete |
| KNOW-09 | Phase 1 | Complete |
| KNOW-10 | Phase 1 | Complete |
| ARCH-01 | Phase 2 | Complete |
| ARCH-02 | Phase 2 | Complete |
| ARCH-03 | Phase 2 | Complete |
| ARCH-04 | Phase 2 | Complete |
| ARCH-05 | Phase 2 | Complete |
| ARCH-06 | Phase 2 | Complete |
| ARCH-07 | Phase 2 | Complete |
| ARCH-08 | Phase 2 | Complete |
| CONT-01 | Phase 2 | Complete |
| CONT-02 | Phase 2 | Complete |
| CONT-03 | Phase 2 | Complete |
| CONT-04 | Phase 2 | Complete |
| CONT-05 | Phase 2 | Complete |
| CONT-06 | Phase 2 | Complete |
| CONT-07 | Phase 2 | Complete |
| CONT-08 | Phase 2 | Complete |
| CONT-09 | Phase 2 | Complete |
| CONT-10 | Phase 2 | Complete |
| CONT-11 | Phase 2 | Complete |
| CONT-12 | Phase 2 | Complete |
| CAT-01 | Phase 3 | Complete |
| CAT-02 | Phase 3 | Complete |
| CAT-03 | Phase 3 | Complete |
| CAT-04 | Phase 3 | Complete |
| CAT-05 | Phase 3 | Complete |
| CAT-06 | Phase 3 | Complete |
| BAK-01 | Phase 4 | Complete |
| BAK-02 | Phase 4 | Complete |
| BAK-03 | Phase 4 | Complete |
| BAK-04 | Phase 4 | Complete |
| BAK-05 | Phase 4 | Complete |
| BAK-06 | Phase 4 | Complete |
| BAK-07 | Phase 4 | Complete |
| BAK-08 | Phase 4 | Complete |
| BAK-09 | Phase 4 | Complete |
| BAK-10 | Phase 4 | Complete |
| BAK-11 | Phase 4 | Complete |
| BAK-12 | Phase 4 | Complete |
| BAK-13 | Phase 4 | Complete |
| BAK-14 | Phase 4 | Complete |
| BAK-15 | Phase 4 | Complete |
| RST-01 | Phase 5 | Complete |
| RST-02 | Phase 5 | Complete |
| RST-03 | Phase 5 | Complete |
| RST-04 | Phase 5 | Complete |
| RST-05 | Phase 5 | Complete |
| RST-06 | Phase 5 | Complete |
| RST-07 | Phase 5 | Complete |
| RST-08 | Phase 7 | Complete |
| RST-09 | Phase 5 | Complete |
| RST-10 | Phase 5 | Complete |
| RST-11 | Phase 5 | Complete |
| RST-12 | Phase 5 | Complete |
| RST-13 | Phase 5 | Complete |
| DSGN-01 | Phase 6 | Complete |
| DSGN-02 | Phase 6 | Complete |
| DSGN-03 | Phase 6 | Complete |
| APP-01 | Phase 7 | Complete |
| APP-02 | Phase 7 | Complete |
| APP-03 | Phase 7 | Complete |
| APP-04 | Phase 7 | Complete |
| APP-05 | Phase 7 | Complete |
| APP-06 | Phase 7 | Complete |
| APP-07 | Phase 7 | Complete |
| APP-08 | Phase 7 | Complete |
| APP-09 | Phase 7 | Complete |
| APP-10 | Phase 7 | Complete |
| APP-11 | Phase 7 | Complete |
| APP-12 | Phase 7 | Complete |
| APP-13 | Phase 8 | Complete |
| APP-14 | Phase 8 | Complete |
| REL-01 | Phase 9 | Pending |
| REL-02 | Phase 9 | Pending |
| REL-03 | Phase 9 | Pending |
| REL-04 | Phase 9 | Pending |

**Placement note:** RST-08 (interrupted-restore prompt) is in Phase 7, not Phase 5. It is a prompt
the user sees, and MILESTONE-CONTEXT §4 lists the "crash-recovery prompt" under Phase 7. Phase 5
still fixes the allowed actions (RST-07), the verified-only "safe" wording, the re-read of disk
state and the silent-cleanup rule (RST-09); Phase 7 presents them. All other requirements follow
the owner's placement guidance.

**Coverage:**
- v2.0 requirements: 85 total
- Mapped to phases: 85
- Unmapped: 0 ✓

| Phase | Requirements | Count |
|-------|--------------|-------|
| 1. Knowledge capture | KNOW-01 to KNOW-10 | 10 |
| 2. Skeleton and contracts | ARCH-01 to ARCH-08, CONT-01 to CONT-12 | 20 |
| 3. Catalog | CAT-01 to CAT-06 | 6 |
| 4. Backup and status | BAK-01 to BAK-15 | 15 |
| 5. Restore | RST-01 to RST-07, RST-09 to RST-13 | 12 |
| 6. Design | DSGN-01 to DSGN-03 | 3 |
| 7. App shell | APP-01 to APP-12, RST-08 | 13 |
| 8. Remaining UI | APP-13, APP-14 | 2 |
| 9. Cutover | REL-01 to REL-04 | 4 |
| **Total** | | **85** |

---
*Requirements defined: 2026-12-08*
*Last updated: 2026-12-09 — ARCH-04 also bans the registry API (no-registry invariant)*
