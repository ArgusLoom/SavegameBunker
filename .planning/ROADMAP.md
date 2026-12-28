# Roadmap: SavegameBunker

## Milestones

- 🚧 **v2.0 Architecture rebuild** - Phases 1-9 (in progress, started 2026-12-07)
- ✅ **v1.0.1 Hardening & Refactoring** - Phases 01-02 (released, archived)
- ✅ **v1.0 Initial Release** - shipped 2026-11-17

## Overview

v2.0 rebuilds SavegameBunker so that every safety promise is structurally enforced and provably
tested instead of held by comments and discipline. The user notices only fewer odd states,
clearer messages, more accurate status and the ability to cancel. The journey runs knowledge
before code (Phase 1: wiki, fixtures and a black-box acceptance suite proven against v1), then
contracts before features (Phase 2), then the engine in vertical slices (Phases 3-5: catalog,
backup and status, restore), then design and UI (Phases 6-8), then cutover (Phase 9). v1 stays in
`legacy/` behind `V1Driver` until Phase 9 (owner, 2026-12-12; previously Phase 5's exit) as the tie-breaker for "is v2 or the test wrong?";
v2 replaces v1 at the end of Phase 9.

The phase structure is fixed by the owner (`.planning/MILESTONE-CONTEXT.md` §4); phases were not
derived from `granularity` and were neither added, merged nor renumbered. All 85 v2.0
requirements map to exactly one phase.

## v2.0 Architecture rebuild

Active milestone. Everything from here to the History section belongs to v2.0.

## Phases

**Phase Numbering:**
- Phases are numbered 1-9 as in MILESTONE-CONTEXT §4. They were first numbered 0-8; GSD reserves
  phase 0 (with 999) as a backlog sentinel and does not resolve it as a real phase, so all nine moved
  up by one on 2026-12-08. v1.0.1's numbering (01-02) is not continued.
- Phase directories are named `01-...` through `09-...` under `.planning/phases/`. v1.0.1's
  `01-bugfixing-refactoring` and `02-audit-follow-ups` are archived under
  `.planning/milestones/v1.0.1-phases/`, so the names do not collide.
- Decimal phases (e.g. 2.1) are reserved for urgent insertions via `/gsd-phase --insert`.

- [x] **Phase 1: Knowledge capture** - Wiki, fixture corpus and a black-box acceptance suite proven green against v1, so nothing v1 knows is lost (completed 2026-12-09)
- [x] **Phase 2: Skeleton and contracts** - `legacy/` move, Core and App projects, enforced boundaries and API bans, and every cross-cutting contract fixed once (completed 2026-12-10)
- [x] **Phase 3: Catalog** - Load, seed and save without losing a hand edit; overlap rule on resolved paths; single instance (completed 2026-12-11)
- [x] **Phase 4: Backup and status** - Manifest-bearing, verified, never-partial archives; one comparison for status and skip-if-unchanged; legacy reader, scan and relocator (completed 2026-12-11)
- [x] **Phase 5: Restore** - Ask first, safety copy, swap at a link's target, write-once journal, recovery state table, crash-point tests; `legacy/` stays until Phase 9 (completed 2026-12-16)
- [x] **Phase 6: Design** - Screenshot inventory, main-window variants, owner decision and an approved `UI-SPEC.md` (completed 2026-12-10)
- [x] **Phase 7: App shell** - Operation queue as state, main window, Cancel, crash-recovery prompt, overlap fix, root change with copy offer, settings and log (completed 2026-12-28)
- [x] **Phase 8: Remaining UI** - Add Game, Scan, restore picker, change save folder, About, theme, shortcuts and 125-150 % scaling (completed 2026-12-28)
- [ ] **Phase 9: Cutover** - v2 documentation, deterministic release build, v2.0.0 with a v1 fallback note, merge to `main`

## Cross-Phase Rules

### Test status rule (Phases 2-5)

Every acceptance test runs against `V1Driver` and `V2Driver` and is reported per driver in three
buckets: passed, pending, failed. A test whose slice is not built yet is pending (`[Trait("Slice",
"...")]` plus a driver that reports "not implemented", which the test infrastructure turns into a
`pending:` skip with a reason). Failed is never acceptable at a phase exit. The pending-skip gate
(KNOW-09) enforces each phase's allowance and rejects any skip-reason prefix other than
`pending:`, `decision:` and `platform:`.

| Exit of | `V1Driver` | `V2Driver` |
|---------|------------|------------|
| Phase 2 | Everything passes; tests changed by a decision are skipped with its ID | Paths slice passed; every other slice pending with a reason; none failed |
| Phase 3 | Same | Catalog slice passed with zero pending; later slices still pending; none failed |
| Phase 4 | Same | Backup, Status and Scan slices passed with zero pending; Restore still pending; none failed |
| Phase 5 | Same | Whole suite passed, zero pending, none failed |
| Phase 9 | Deleted with `legacy/` as the cutover's last code commit | Same |

### Parallelism and order

- Phase 1 gates Phase 2. Inside Phase 1, tests are ported and ingested file by file in parallel
  agents with separate worktrees (`.planning/config.json`: `parallelization: 4`,
  `use_worktrees: true`, set 2026-12-08).
- Phase 6 (design) needs only the feature inventory and may run any time after Phase 1, in
  parallel with Phases 2-5.
- Phase 7 may start once Phases 2 and 6 are done, against a fake engine behind the Phase 2
  contracts, in parallel with Phases 3-5. It is accepted only after it has run against the real
  engine built through `EngineServices.Create(...)`.
- Phases 3, 4 and 5 run in that order: status reads what backup writes, restore needs both.
  Phase 8 follows Phase 7. Phase 9 follows Phases 5 and 8.

### Reviews and research flags

- Cross-AI plan review (`/gsd-review`) for Phase 2 (contracts) and Phase 5 (restore) only.
  Phase 5's plan contains the recovery state table before any code is written.
- `/gsd-ui-phase` produces `UI-SPEC.md` in Phase 6. `/gsd-ui-review` closes Phases 7 and 8
  against it.
- Spike or research before planning: Phase 2 (ban-list generation and completeness, path
  validator and comparer, `TimeProvider` bans, cancellation and progress contracts,
  `IPathCanonicalizer` shape, `10.0-all` suppression list), Phase 3 (Windows path-resolution and
  mutex spike), Phase 4 (manifest from packed bytes, OneDrive cost, archive naming and time,
  async ZIP APIs, entry-name encoding, compression level), Phase 5 (swap mechanics and recorded
  HResults, link-target swap, durability order). **The Phase 5 swap spike was pulled ahead of
  Phase 3 (owner, 2026-12-10)**, so the Phase 2 contracts (`IFileOperations`, `IRestoreEngine`)
  meet the riskiest mechanics before three phases build on them. Its result is in
  `.planning/spikes/`. Standard patterns, no research phase: 0 (apart
  from the xUnit spike), 5, 6, 7, 8.

### Progress metric (owner, 2026-12-10)

Milestone progress is measured by how many `_V2` acceptance results pass, not by completed phases.
Completed phases overstate progress: Phases 1, 2 and 6 were the easy ones to verify, while
Phases 3-5 hold most of the risk. The skip gate prints the figure as `V2 progress: <passed> of
<total> _V2 result(s) pass.` on every run. `STATE.md` records it at every phase exit.

| Date | V2 passed | V2 total | Note |
|------|-----------|----------|------|
| 2026-12-10 | 93 | 357 | Phase 2 exit: Paths slice plus the Paths part of Robustness |
| 2026-12-10 | 151 | 357 | Phase 3 exit: Catalog slice plus the Catalog part of Robustness |
| 2026-12-11 | 306 | 357 | Phase 4 exit: Backup, Status and Scan slices plus their Robustness parts |
| 2026-12-16 | 354 | 357 | Phase 5 exit: Restore slice plus its Robustness part; no pending slice |

### Tooling freeze (owner, 2026-12-10)

Phases 1 and 2 built enough meta-infrastructure: ban lists and their guards, analyzer fixtures, wiki
lint, the skip gate and contract-completeness guards. From Phase 3 on, no new guard, lint, gate,
analyzer fixture or test about the test infrastructure is added. The one exception: a real defect
that slipped through and that the new check would have caught; the plan names that defect.
Existing tooling is kept working, not extended.

### Cut order if time runs short

Scope check (2026-12-10): the open requirements were reviewed against MILESTONE-CONTEXT §1. APP-09,
APP-10 and BAK-15 with APP-08 only add function, so they were offered for v2.1. The owner kept the
full scope.

Decided up front. First to move to v2.1: screen-reader and High Contrast work (already out of
scope), Alt access keys (already out), the copy offer on a backup-root change (APP-08; the message
about where the old archives remain stays, and the relocator built in Phase 4 stays), then the
number of design variants (one instead of three, DSGN-02). Never cut: Phases 1-5, the single
instance (CAT-06), the overlap rule (CAT-03), the file log (APP-10), the settings file (APP-09)
and `UI-SPEC.md` itself.

### Placement notes

Requirement placement follows the owner's guidance (KNOW to 0; ARCH and CONT to 1; CAT to 2; BAK to
3 including scan, `BackupNeed` and the relocator; RST to 4; DSGN to 5; APP-01 to APP-12 to 6;
APP-13 and APP-14 to 7; REL to 8). One adjustment and several cross-phase touches:

- **RST-08 sits in Phase 7, not Phase 5.** It is a prompt the user sees, and MILESTONE-CONTEXT §4
  lists the "crash-recovery prompt" under Phase 7; Phase 5 has no window to show it in. Phase 5
  still fixes everything the prompt displays: allowed actions (RST-07), the "safe" sentence only
  after a fully verified safety archive, disk state re-read before acting, and the OD19 cleanup
  rule (RST-09). Phase 7 only presents them.
- **CAT-03's pre-action check** is built in Phase 3. Phases 4 and 5 call it before every backup
  and every restore swap and prove the refusal in their own slices' tests; no separate requirement.
- **RST-10 and RST-13** are engine rules in Phase 5 (a leftover-folder report; cancellation honoured
  only at stage boundaries). Phase 7's startup flow shows the report and its Cancel button shows
  "disabled with a reason" during the swap.
- **BAK-06 and BAK-07** are engine outcomes in Phase 4 ("already backed up since <time>", a force flag
  that skips only the reuse). The strings and the "Back up anyway" row-menu entry arrive in Phase 7.
- **OD22's single exempt `MessageBoxW` file** is created in Phase 2 (ARCH-04) and first used by the
  second-instance notice in Phase 3 (CAT-06).
- Research gaps C1-C10 are placed: scan, `BackupNeed`, relocator to Phase 4; `IPathCanonicalizer`,
  the mutation inventory, `Failed(AllUnreadable)` and `EngineServices.Create` to Phase 2; single
  instance to Phase 3; `SettingsStore` and `FileLog` logic in Core to Phase 7; the `Acceptance.V1`
  whitelist to Phase 2's architecture test; UX gaps G3, G4, G6, G8, G9 to `UI-SPEC.md` (Phase 6), with
  G8 and G9 first to cut.

## Phase Details

### Phase 1: Knowledge capture
**Goal**: Everything v1 knows and everything needed to prove it is captured as a wiki and an executable acceptance suite proven green against v1 at `v1.0.2`, before any v1 code moves or any v2 code exists
**Depends on**: Nothing (first phase)
**Requirements**: KNOW-01, KNOW-02, KNOW-03, KNOW-04, KNOW-05, KNOW-06, KNOW-07, KNOW-08, KNOW-09, KNOW-10
**Success Criteria** (what must be TRUE):
  1. Wiki lint runs clean in CI on `ubuntu-latest` for changes under `docs/wiki/` and `tests/`: every behaviour ID resolves to an acceptance test or a prose block, no test names an unknown ID, and every claim cites `@v1.0.2`, a commit or a document (KNOW-01, KNOW-02)
  2. The acceptance suite (`Acceptance` on net10.0, `Acceptance.V1` on net10.0-windows) passes completely against `V1Driver` on Windows; tests changed by a decision are tagged with its ID and skipped there; no test touches a v1 or v2 class; `V1Driver` derives outcomes from result fields and filesystem state and its known-message map fails on unknown text, with the mapping table reviewed against the v1 service code (KNOW-03, KNOW-04, KNOW-05)
  3. The full v1 test inventory at `v1.0.2` and its results are recorded, and every v1 test not ported is listed with a reason in `docs/wiki/behaviors/unmapped-v1-tests.md`, so the baseline survives deleting `tests/SavegameBunker.Tests` in Phase 2 (KNOW-06)
  4. The fixture corpus is committed with fixtures marked binary in `.gitattributes` before the first one; every layout generator (junction, file symlink, linked save folder, locked file, transient sharing violation, denied ACL including a deny-read subfolder only, empty subfolders, overlapping backup folder, OneDrive placeholder) builds its layout or skips with a `platform:` reason; the pending-skip CI gate fails on `pending:` skips beyond the phase's allowance and on any unknown skip-reason prefix (KNOW-07, KNOW-08, KNOW-09)
  5. Every user-visible v1 function is in `behaviors/feature-inventory.md` (High Contrast, screen-reader support and Alt access keys marked "deferred") and linked from the wiki, and the v2 UI acceptance script covers each one, written by function rather than control position (KNOW-10)
**Plans**: 24/24 plans complete in 7 waves (shared formats in `phases/01-knowledge-capture/01-CONVENTIONS.md`; plan numbers 22-24 were split off later and run in waves 2, 3 and 5)
**Wave 1**
  - [x] 01-01-PLAN.md — Tracer part 1: one ported behaviour from contract through V1Driver into a trx; .gitattributes, v1 test extractor

**Wave 2** *(blocked on Wave 1 completion)*
  - [x] 01-22-PLAN.md — Tracer part 2: the same behaviour through the TRX skip gate and the wiki lint; script self-tests; UD-1 note

**Wave 3** *(blocked on Wave 2 completion)*
  - [x] 01-02-PLAN.md — Full neutral driver surface, V1Driver core, message-map engine, decision-skip reason, contract completeness guard
  - [x] 01-03-PLAN.md — TempRoot, TestWorld, capability probes and all KNOW-08 layout generators with self-tests
  - [x] 01-04-PLAN.md — Full wiki lint with fixtures, exit-gate switch, 46-section unmapped skeleton
  - [x] 01-05-PLAN.md — Full pending-skip gate with fixtures; v1.0.2 baseline run recorded
  - [x] 01-06-PLAN.md — Invariant pages from SPEC and DECISIONS; about.md and CLAUDE.md "The Wiki"
  - [x] 01-07-PLAN.md — Static fixture corpus (v1-written archives, crafted archives, catalogs) with integrity tests
  - [x] 01-23-PLAN.md — CI: ubuntu wiki-lint job; trx and skip gate on the Windows test job

**Wave 4** *(blocked on Wave 3 completion)*
  - [x] 01-08-PLAN.md — Returns merge check; merge wave 3; port PathResolver, IdSlug and PathCompare tests
  - [x] 01-10-PLAN.md — Port BackupServiceTests lines 78-756 (OD8, OD12 handling)
  - [x] 01-11-PLAN.md — Port KnownGamesScannerTests
  - [x] 01-12-PLAN.md — Feature inventory and BHV-UI prose blocks
  - [x] 01-15-PLAN.md — Port comparer, status scanner and bulk-rule tests

**Wave 5** *(blocked on Wave 4 completion)*
  - [x] 01-09-PLAN.md — Port GameCatalogTests through ICatalogDriver
  - [x] 01-13-PLAN.md — Port BackupServiceTests lines 757-1626 (OD1 overlap block, size, progress, free space)
  - [x] 01-14-PLAN.md — Port RestoreServiceTests with decision tags; two new OD17 tests
  - [x] 01-16-PLAN.md — List the 34 view-model, coordinator and leaf classes; UI pitfalls
  - [x] 01-17-PLAN.md — Merge wave 4
  - [x] 01-24-PLAN.md — Concept and source pages (returns merged by 01-18)

**Wave 6** *(blocked on Wave 5 completion)*
  - [x] 01-18-PLAN.md — Merge wave 5; retarget the inventory; UI acceptance script
  - [x] 01-19-PLAN.md — Fix-commit ledger, cases and pitfalls from v1 history
  - [x] 01-20-PLAN.md — Hostile-input robustness tests; V1Driver mapping review

**Wave 7** *(blocked on Wave 6 completion)*
  - [x] 01-21-PLAN.md — Merge wave 6; exit gate; retire WIKI-SCHEMA.md; owner sign-off

**Process**:
  - No plan review. Research: standard, apart from an xUnit spike settled before the first port (`xunit.v3.mtp-off` for new projects; the v1 project stays on 2.9.3 until Phase 2 deletes it).
  - The `InternalsVisibleTo` line is the only v1 edit and lands before the move. Exit gate: lint clean; suite green on `V1Driver`; every v1 test ported or listed; every inventory entry linked.
  - Pending-reason vocabulary (`pending:` / `decision:` / `platform:`) is fixed here. Decisions that change a test: OD1, OD8, OD12, OD13, OD15, OD17, OD20 (tagged `[Trait("Decision", "ODn")]`, skipped against `V1Driver`); OD15 and OD20 were added by the owner on 2026-12-08 (UD-1).

### Phase 2: Skeleton and contracts
**Goal**: The solution has its final shape and every cross-cutting contract is fixed once and enforced by the build, so no later phase retrofits cancellation, the clock, typed outcomes, the filesystem seam, the operation queue or string ownership
**Depends on**: Phase 1
**Requirements**: ARCH-01, ARCH-02, ARCH-03, ARCH-04, ARCH-05, ARCH-06, ARCH-07, ARCH-08, CONT-01, CONT-02, CONT-03, CONT-04, CONT-05, CONT-06, CONT-07, CONT-08, CONT-09, CONT-10, CONT-11, CONT-12
**Success Criteria** (what must be TRUE):
  1. v1 builds and runs unchanged from `legacy/` with its own `Directory.Build.props`; `tests/SavegameBunker.Tests` is deleted after Phase 1's inventory; `SavegameBunker.Core` (net10.0, no Windows API) and `SavegameBunker.App` build; an architecture test fails if Core references `System.Windows*` or any v2 project except `Acceptance.V1` references `legacy/`; CLAUDE.md says "exactly two shipped packages" and no longer claims ZIP has no async overload (ARCH-01, ARCH-02, ARCH-08)
  2. Every v2 project builds under `TreatWarningsAsErrors` and `AnalysisLevel=10.0-all` with a curated per-project suppression list, and every API ban is proven: each ban entry resolves to a symbol, a default-deny completeness test finds no unlisted mutator on `File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileStream`, `ZipFile` and `ZipArchive`, exemptions equal an allowlist, and one deliberately noncompliant fixture build per syntax category fails while a compliant control builds (ARCH-03, ARCH-04, ARCH-05)
  3. CI runs on every push to `dev/refactoring` and `main` and on pull requests, with Core tests and the `V2Driver` suite on `ubuntu-latest` and `windows-latest` and the `V1Driver` suite and App tests on `windows-latest`; at exit the path tests pass on `V2Driver` over leaf code copied from `legacy/` and adapted (Known Folders resolved in App and handed to Core as data), every other test is pending with a reason, none failed, and `V1Driver` still passes everything (ARCH-06, ARCH-07, CONT-12)
  4. Unsafe names and ids cannot get through: `GameId` builds no path that escapes `backupRoot`, `ArchiveName` parses and orders v1 and v2 names by its own comparer, one `ArchiveEntryPath` validator and one `WindowsPathComparer` reject the entry-names corpus (`CON`, `a.`, `a `, `C:x`, `..\x`, `a:b`, NFC/NFD pairs), and services return typed outcomes and error codes with parameters (never text, never `out` parameters) with a coverage test proving every code has a `.resx` string in App (CONT-01, CONT-02, CONT-03, CONT-04)
  5. The seams are fixed and testable: every clock read, timer and delay goes through `TimeProvider` with `FakeTimeProvider` in tests; cancellation flows through every service and maps to a first-class `Cancelled` outcome with cleanup under `CancellationToken.None`; progress reports carry the operation id and are throttled at the producer; `IFileOperations` covers a mutation inventory reviewed against Phases 3-8 plus a shared-read open, and its fault-injecting wrapper fails or crashes at the N-th mutating call then goes dead; `IPathCanonicalizer`, `Snapshot`/`Diff`/`EnsureBackup` (including `Failed(AllUnreadable)` and the restore continuations they allow), the single-slot `OperationQueue` and the one `EngineServices.Create(...)` wiring function exist (CONT-05, CONT-06, CONT-07, CONT-08, CONT-09, CONT-10, CONT-11)
**Plans**: 16/16 plans complete in 12 waves (execute-phase runs them in sequence on `dev/refactoring`)
**Wave 1**
  - [x] 02-01-PLAN.md — Tracer: Core skeleton, `V2Driver` with pending skips, one Paths test live on Windows and Linux; gate `_V2` rule and `-MinV2Results` with fail-closed fixtures
**Wave 2** *(blocked on Wave 1 completion)*
  - [x] 02-14-PLAN.md — v1 moved to `legacy/` byte-identical, old Tests project deleted, release workflow and command paths repointed
  - [x] 02-15-PLAN.md — The other seven `_V2` contract classes, one shared completeness guard, Linux leg green on the whole Acceptance project
**Wave 3** *(blocked on Wave 2 completion)*
  - [x] 02-02-PLAN.md — Strict props for src/ and tests/, Core.Tests, strictness, portability, reference, package and convention guards
**Wave 4** *(blocked on Wave 3 completion)*
  - [x] 02-16-PLAN.md — App project and App.Tests: Known Folders handed to Core, OD22 pre-window error box, App registry guard
**Wave 5** *(blocked on Wave 4 completion)*
  - [x] 02-03-PLAN.md — Ban lists generated by reflection, wiring and exemptions, one failing fixture per syntax category plus controls
**Wave 6** *(blocked on Wave 5 completion)*
  - [x] 02-04-PLAN.md — Ban guards (resolve, default-deny, exemption and P/Invoke allowlists, exempt-folder scan); OD3 in CLAUDE.md, DECISIONS, README and the wiki
**Wave 7** *(blocked on Wave 6 completion)*
  - [x] 02-05-PLAN.md — Error codes with resx coverage, Cancelled outcome and cancellation helper, TimeProvider rule, throttled progress
  - [x] 02-06-PLAN.md — `IPathCanonicalizer`: portable and Windows implementations, one shared contract
**Wave 8** *(blocked on Wave 7 completion)*
  - [x] 02-07-PLAN.md — `GameId`, `ArchiveName`, `ArchiveEntryPath`, `WindowsPathComparer`; Paths slice fully live on `V2Driver`
**Wave 9** *(blocked on Wave 8 completion)*
  - [x] 02-08-PLAN.md — `IFileOperations`, `PhysicalFileOperations`, fault wrapper with dead state, harness, reviewed mutation inventory
  - [x] 02-09-PLAN.md — Core leaf copies: known games, PCGamingWiki URL, reparse rules
  - [x] 02-10-PLAN.md — App leaf copies: formatters, relative-time converter, drive hints, help path, icons, styles
**Wave 10** *(blocked on Wave 9 completion)*
  - [x] 02-11-PLAN.md — `EnsureBackupResult` and restore gate, `Snapshot`, `Diff` contract, backup and restore facades
**Wave 11** *(blocked on Wave 10 completion)*
  - [x] 02-12-PLAN.md — `OperationQueue` (observer delivered outside its lock) and the final `EngineServices.Create` in App, `V2Driver` and Core tests
**Wave 12** *(blocked on Wave 11 completion)*
  - [x] 02-13-PLAN.md — CI on Windows and Linux, documentation, phase exit check
**Process**:
  - Cross-AI plan review (`/gsd-review`) before execution. It must cover the mutation inventory, the ban-list completeness strategy, the `EnsureBackup`/`Snapshot`/`Diff`/queue contracts and `IPathCanonicalizer`. Each plan lists its items under `## Review items`; plan 02-01 holds the phase-wide index.
  - Decisions: OD3 (build-only analyzers), OD20 (an `AllowPartial` choice in the `EnsureBackup` contract), OD21 (`10.0-all`), OD22 (one exempt `MessageBoxW` file in the exemptions allowlist).
  - `legacy/` is never edited after the move. Strictness must not reach it (`legacy/Directory.Build.props` chained or standalone). Fixture builds live outside the test project directory and outside the `.sln`; the Linux CI job names projects, not the solution.
  - Phase 7 may start right after this phase and Phase 6, so `OperationQueue` is fully implemented here.

### Phase 3: Catalog
**Goal**: The user's catalog loads, seeds and saves without ever losing a hand edit, a layout where a backup folder overlaps a save folder is refused before any file is touched, and a second copy of the app cannot run
**Depends on**: Phase 2
**Requirements**: CAT-01, CAT-02, CAT-03, CAT-04, CAT-05, CAT-06
**Success Criteria** (what must be TRUE):
  1. An absent catalog is seeded with a commented template and a malformed one is reported and left untouched; the catalog is the command-line path, else `games.json` beside the .exe, and one whose folder is missing or unreachable is reported and never replaced by a seeded template or another catalog; the Catalog slice's acceptance tests pass on `V2Driver` with none pending or failed (CAT-01, CAT-02)
  2. A backup root, archive folder or save folder that equals, contains or lies inside another is refused on resolved paths at catalog load, when the backup folder is chosen, when a game is added or changed, and by a pre-action check Phases 4 and 5 call before every backup and restore swap; junction, `subst`, 8.3, SMB-loopback, nonexistent-subfolder, trailing-separator and `..` fixtures give the same verdict as the plain path, and `D:\Backup` is not inside `D:\Backups` (CAT-03)
  3. Overlap resolution is tri-state: catalog load never blocks on `Unknown` while an action refuses on it, and resolution runs off the UI thread with a time limit and a per-volume cache so a dead network share cannot freeze startup (CAT-04)
  4. A catalog edit from the UI never overwrites an external edit: the writer re-reads and byte-compares with what the session loaded, writes through a temp file in the same folder and resolves a linked catalog path once; tests cover an edit between load and save, first creation, external deletion and symlinked, read-only and held-open catalogs (CAT-05)
  5. A user who launches a second copy is told "SavegameBunker is already running", with the open catalog named, and the second copy exits; the guard is a `Global\SavegameBunker.<user SID>` mutex, an elevated or cross-session `UnauthorizedAccessException` counts as "already running", and a GC test proves the guard survives collection (CAT-06)
**Plans**: 2/2 plans complete run in sequence (owner Planning Shape: Step 0 spike, then writer rules with overlap and single instance, then tests; split in two on 2026-12-10 because one plan exceeded the context window)

Plans:
**Wave 1**
- [x] 03-01-PLAN.md — Step 0 spike, catalog load/seed/save with D-01..D-07, overlap rule (tri-state, time-limited) (Tasks 1-4)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 03-02-PLAN.md — single instance (CAT-06), Core and App tests with BHV entries, SPEC/DECISIONS notes and the 151-of-357 exit gate (Tasks 5-8; depends on 03-01)
**Process**:
  - Start with a short Windows spike (Step 0): final-path resolution for a junction, a directory symlink (skips without privilege), `subst`, a mapped drive, SMB loopback (`\\localhost\C$`), an unlettered volume and a dead SMB share; mutex ACL under elevation and cross-session scope. Record findings in the wiki. Decide in the plan whether the Windows leg of `Acceptance` references App for the real canonicalizer.
  - Decisions: OD1, OD14, OD22 (the second-instance notice uses the one exempt file), OD25. Core owns the nearest-existing-ancestor walk (by error code, not `Directory.Exists`); App owns the P/Invoke.
  - Single instance has no driver slice: App-level class plus App tests, named explicitly in this phase's exit.
  - CAT-03's refusal on `Unknown` and on `Overlap` is proven again in Phases 4 and 5 for backup and restore.

### Phase 4: Backup and status
**Goal**: A backup writes a self-describing, verified, never-partial archive; status and skip-if-unchanged come from one comparison of two snapshots without opening a file where metadata suffices; every archive v1 could list and restore stays restorable
**Depends on**: Phase 3
**Requirements**: BAK-01, BAK-02, BAK-03, BAK-04, BAK-05, BAK-06, BAK-07, BAK-08, BAK-09, BAK-10, BAK-11, BAK-12, BAK-13, BAK-14, BAK-15
**Success Criteria** (what must be TRUE):
  1. Every backup writes an archive that opens in Explorer with the game's files at the archive root and `.savegamebunker/manifest.json` built from the bytes actually packed (a file that changed while read is noted; a stale-walk test and a 65,536-entry fixture pass); staging in the destination folder, flush and rename without overwrite leave no partial archive and replace no earlier one; stale staging files are cleaned on the next run; a `.savegamebunker/` folder at the save-folder root is never packed and is named in a note (BAK-01, BAK-02, BAK-03, BAK-05)
  2. The verifier reads every entry to the end and checks SHA-256 against the manifest (legacy archives: entry names and lengths), and a corrupt stream is a `Corrupt` outcome, not a crash; an existing archive whose manifest matches the live saves but whose payload is corrupt is never reported as "already backed up" (BAK-04)
  3. Backup on an unchanged game reports "Already backed up - nothing changed since <time>" and writes no new archive, decided only by full SHA-256 equality with the newest complete, verified v2 archive (never a legacy or `-partial` one); "Back up anyway" forces a new archive but never skips verification; online-only OneDrive files are downloaded and hashed with progress and cancel (BAK-06, BAK-07)
  4. A save set with unreadable files yields a `-partial` archive named as such with the unreadable files listed, and "access denied" is never treated as empty (a save folder whose files sit only in unreadable subfolders is not "nothing to protect"); archives open for reading with shared access and a bounded retry on sharing violations only, and an offline cloud provider is reported differently from a locked file (BAK-08, BAK-12)
  5. Status comes from one `Diff` against the newest complete archive's manifest by path, length and mtime without opening or hydrating any file; legacy archives keep v1's mtime verdict until the first v2 backup; unreadable paths show "not fully checked"; a proven-equal result is remembered for the session so row, summary and startup reminder agree; `BackupNeed` counts a newest `-partial` as needing a backup; every v1 archive (renamed `.zip`, `-pre-restore` names) lists and restores through the legacy reader with no migration step; the known-games scan finds and adds several games on the v2 walker; the relocator copies per game, keeps originals, verifies each copy, never overwrites a different archive of the same name and is idempotent; at exit the Backup, Status and Scan slices pass on `V2Driver` with none pending or failed (BAK-09, BAK-10, BAK-11, BAK-13, BAK-14, BAK-15)
**Plans**: 10/10 plans complete, run in sequence (one per wave; each leads with a tracer task and keeps its driver flips with the Core code they exercise)

Plans:
**Wave 1**
- [x] 04-01-PLAN.md — Pure status rules: Diff, LegacyComparer, BackupNeed, bulk rules; pure Status members on V2 (BAK-09, BAK-14)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 04-02-PLAN.md — Manifest format (strict, fail-closed) and engine contract amendments with new error codes (BAK-01)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 04-03-PLAN.md — Walker, hasher, unreadable classifier; size and free space on V2 (BAK-05, BAK-08, BAK-09, BAK-12)

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 04-04-PLAN.md — Archive store with legacy reader, bounded archive-open retry, legacy instants; list/delete/reachable on V2 (BAK-11, BAK-12)

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 04-05-PLAN.md — Seam skip-on-open and UTF-8 names, writer and verifier, 65,536 entries, compression measured (BAK-01, BAK-02, BAK-04)

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 04-06-PLAN.md — EnsureBackup create path, crash harness, collision ladder, progress (D-P1); BackupAsync without reuse on V2 (BAK-03, BAK-05, BAK-08)

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 04-07-PLAN.md — Reuse by full SHA-256 with re-verification, session proof cache; Backup slice closed (BAK-06, BAK-07, BAK-10)

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 04-08-PLAN.md — StatusEngine with baseline selection and "not fully checked"; Status slice closed (BAK-09, BAK-10, BAK-14)

**Wave 9** *(blocked on Wave 8 completion)*
- [x] 04-09-PLAN.md — Known-games scan on the v2 walker, archive relocator; Scan slice closed, only Restore pending (BAK-13, BAK-15)

**Wave 10** *(blocked on Wave 9 completion)*
- [x] 04-10-PLAN.md — SPEC and DECISIONS for OD8/OD12/OD15/OD18/OD24, exit verification (V2 progress 306 of 357), STATE and ROADMAP
**Process**:
  - Research flagged: manifest-from-bytes and symmetric name validation, OneDrive hashing cost (decided, OD18), archive naming and time ("newest" is manifest `createdUtc`; legacy uses the name stamp with ambiguous DST resolved to the earlier instant), async ZIP APIs for entry-level cancellation (exist on .NET 10, not yet exercised), ZIP entry-name encoding (explicit UTF-8 without BOM; docs conflict, test it), compression level measured on a real save set. Decide in the plan: time tolerance for v2 manifests on exFAT/FAT32 (status hint only; skip decisions use full content).
  - Build order: `Diff` and `WindowsPathComparer` tables (pure, Linux) → walker and hasher → store with legacy reader → writer and verifier → `EnsureBackup` → `StatusEngine` and `BackupNeed` → scan and relocator.
  - Decisions: OD8, OD12, OD15, OD18, OD24. Tests changed by OD8 and OD12 are tagged and skipped against `V1Driver`. The CAT-03 pre-action check runs before every backup.
  - Engine only: strings and the "Back up anyway" row-menu entry are Phase 7.

### Phase 5: Restore
**Goal**: A restore replaces a save folder only after the user confirmed and a verified safety copy exists, any crash or kill at any point leaves a state the app can finish or undo; v1 (`legacy/`) stays until Phase 9 (D-10)
**Depends on**: Phase 4
**Requirements**: RST-01, RST-02, RST-03, RST-04, RST-05, RST-06, RST-07, RST-09, RST-10, RST-11, RST-12, RST-13
**Success Criteria** (what must be TRUE):
  1. Restore asks before anything is written, so a declined restore leaves no archive behind and restore never deletes an archive; after confirmation `EnsureBackup` runs and restore continues only on `Created`, `Reused` or `NothingToProtect`; a readability probe stops it before any write when a file is unreadable, naming the file; the result names the archive that served as the safety copy and new archives carry no `-pre-restore` suffix; the CAT-03 check refuses before the swap (RST-01, RST-02, RST-05)
  2. Extraction uses its own extractor (never `ExtractToDirectory`) into a sibling staging folder, rejects every entry the validator refuses, skips `.savegamebunker/`, verifies against the manifest (version, game identity, unique Windows-style destination paths, exact membership), sets each file's last-write time from the manifest and fails closed on a broken v2 manifest; when the save folder is a junction or directory symlink the swap runs at its resolved target, the link is never moved, and the target is re-resolved immediately before the move-aside (RST-03, RST-04)
  3. A write-once `RestorePlan` journal in `%LOCALAPPDATA%\SavegameBunker\journals\` is flushed before the first mutation and deleted when the restore ends, and cancelling before the swap deletes it with no prompt; recovery is a pure function from the plan and the folders found on disk to the allowed actions, specified as a state table in the plan before code and covered by a totality test, preserving and reporting unknown states, never re-resolving the catalog, and offering "safe" wording only after a fully verified safety archive; a leftover old folder is cleaned silently only in exactly the live + old state with matching ids and a verified safety archive (RST-06, RST-07, RST-09)
  4. Move and delete retry a bounded number of times only on the error codes recorded for transient locks on `windows-latest`; the aside-folder delete clears read-only attributes and never follows reparse points; a failed cleanup after the swap is "succeeded with a leftover", not a failed restore; startup reports v1's leftover `*.savegamebunker-restore-old-*` folders and stray `*-restore-tmp-*` staging folders without touching them (RST-10, RST-12)
  5. Call-index crash tests make each mutating call of backup, restore and catalog write fail or crash in turn and assert no data loss and a recoverable state, and a recovery drill restarts in a fresh process against a real directory, including a stop during recovery, a torn journal, a missing original folder and an offline backup volume; restore can be cancelled at every stage boundary and not during the swap; the whole acceptance suite passes on `V2Driver` with zero pending and none failed; `legacy/` and `V1Driver` stay until Phase 9 (owner, 2026-12-12) (RST-11, RST-13)
**Plans**: 11/11 plans complete in 8 waves, run in sequence on `dev/refactoring` (each leads with a tracer task; the recovery state table is in 05-01 and every swap and recovery plan depends on it)

Plans:
**Wave 1**
- [x] 05-01-PLAN.md — Recovery state table (with aside coverage and a KeepFolders choice in every prompt), pure `Decide` with a totality test, HResult probe recorded on windows-latest (RST-07, RST-09, RST-12)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 05-02-PLAN.md — Restore contracts (StoredArchive, prompt data, typed results), error codes, write-once `RestorePlan` journal under `LocalDataRoot/journals` (RST-01, RST-05, RST-06)
- [x] 05-03-PLAN.md — Seam: folder-move retry set from the recording, link-safe tree delete (IN-04), bounded and flushed extraction, `FaultPlan.RunAfter` and `OnRead` (RST-03, RST-12)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 05-04-PLAN.md — Restore engine end to end: ask first, game identity, readability probe, safety gate, journal, extract, verify, swap with trash rename, late writes put back (RST-01, RST-02, RST-03, RST-05, RST-06)

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 05-05-PLAN.md — Pre-question archive inspection (limits, names, membership, empty, game identity) and legacy archives verified by CRC-32 (RST-03)
- [x] 05-08-PLAN.md — Status after a restore reads up to date, naming the restored archive (D-04; RST-03, RST-05)

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 05-06-PLAN.md — Swap failures through the table, leftovers reported, cancel boundaries and the point of no return (RST-06, RST-10, RST-12, RST-13)

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 05-07-PLAN.md — Swap at the resolved link target, re-resolve before the swap, V2Driver restore flip; Restore slice passes (RST-04)
- [x] 05-09-PLAN.md — Recovery facade over journal and disk, startup leftover report (RST-07, RST-09, RST-10)

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 05-10-PLAN.md — Crash sweeps over restore and recovery, fresh-process recovery drill (RST-11)

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 05-11-PLAN.md — Exit: no pending slice, full chain with V1 present, SPEC, DECISIONS, CLAUDE.md, wiki, STATE and ROADMAP (all RST)
**Process**:
  - Cross-AI plan review (`/gsd-review`) before execution. The plan contains the recovery state table before any code: inputs are the plan, live, old and new present, safety archive readable and `LiveExistedBefore`; "new is trusted only when old exists without live"; recovery validates that staging and aside names carry the plan's operation id and sit beside the recorded save folder.
  - Record HResults on `windows-latest` for (a) an open `FileStream` inside the folder, (b) a child process with its cwd inside, (c) an ACL deny on the parent, and key the retry classifier on them before fixing it. Inject "live + old + new" through the fault wrapper (Linux renames over empty directories). Fixtures: dangling link, volume-root target, link in an ancestor.
  - Decide in the plan: full (recommended) versus cheap verification of the safety archive at recovery; distinguishing "volume not found" from "corrupt" without disabling "Put old saves back"; the prompt re-reads disk state on click and refuses if it changed.
  - Decisions: OD13, OD15, OD17 (tests for the two v1 defects assert v2's behaviour and are skipped against `V1Driver`), OD19, OD20. The prompt itself is Phase 7 (RST-08).

### Phase 6: Design
**Goal**: The owner has chosen a main-window design and `UI-SPEC.md` specifies the main window and every dialog before any v2 XAML is written, so the UI is built once
**Depends on**: Phase 1
**Requirements**: DSGN-01, DSGN-02, DSGN-03
**Success Criteria** (what must be TRUE):
  1. A screenshot inventory of every v1 window and state (main list, empty, busy, bulk, restore progress, every dialog, both themes, 150 % scaling) exists with a heuristic review (DSGN-01)
  2. Two or three main-window variants were explored within the fixed constraints (WPF-UI 4.x Fluent, light and dark, 100-150 % scaling, keyboard operation, no new packages) and the owner chose one (DSGN-02)
  3. `UI-SPEC.md` covers the main window and every dialog, the closed status vocabulary and its word ("backed up" or "protected"), the hierarchy of actions and the list control chosen with the DataGrid and ContextMenu pitfalls in hand (DSGN-03)
  4. `UI-SPEC.md` carries the copy for restore confirmation, recovery prompt, close-while-running, bulk outcome summary, overlap explanation and migration offer, every feature-inventory entry has a place in it, and the owner has approved it (DSGN-03)
**Plans**: none. A design phase: the documents are the result. The evidence for criteria 1–4 is `06-SCREENSHOT-INVENTORY.md`, the canvas variants A–C with B chosen (`06-DESIGN-BRIEF.md` §6), and `06-UI-SPEC.md` (verified 7/7, approved by the owner 2026-12-10, amended for the Phase 3 writer decisions).
**Process**:
  - May run any time after Phase 1, in parallel with Phases 2-5. `/gsd-ui-phase` produces `UI-SPEC.md`; variants are explored with Claude Design, ideally shown to two or three players before the owner decides. Cut candidate: one variant instead of three.
  - Decisions: OD16. The status word ("backed up" per research, versus "protected") is decided here. The list control choice weighs P-21: DataGrid sort glyph desync, ContextMenu as a separate visual tree, right-click not selecting, row state living only on the row view model.
  - Cover the UX gaps G3 (non-committal recovery choice), G4 (close dialog), G6 (bulk outcome summary), G8 (result links) and G9 ("Show details" route to the log); G8 and G9 are first to cut.
**UI hint**: yes

### Phase 7: App shell
**Goal**: The main window runs on one operation queue whose current item is the state, with Cancel, progress, the crash-recovery prompt, the overlap fix, backup-root change, settings and a log, accepted only against the real engine
**Depends on**: Phase 2, Phase 6
**Requirements**: APP-01, APP-02, APP-03, APP-04, APP-05, APP-06, APP-07, APP-08, APP-09, APP-10, APP-11, APP-12, RST-08
**Success Criteria** (what must be TRUE):
  1. The user sees the main window per `UI-SPEC.md` with one-click backup and restore per row, Ctrl+B/Ctrl+R and an overall summary; the window is usable within 1 second with 100 games while the status sweep continues, and startup shows the unbacked-up-changes reminder, the backup-destination health check and any leftover-folder report (APP-03, APP-11)
  2. No row action can start during a bulk run because command enablement is derived from the operation queue's state and only the queue writes row state, on the UI thread; view models are small and thread-agnostic behind dispatcher and timer interfaces; App tests cover actions blocked mid-bulk, per-game confirmation in order, cancel, window close during an operation, rescan with selection kept, partial failure in a bulk run, late progress ignored and menu target versus selection, and every UI pitfall in the wiki has an App test or a dated deferral (APP-01, APP-02, APP-12)
  3. The user can cancel a running bulk operation and a single-row backup while it hashes or writes (finished games stay finished), sees phase, bytes and an MB/s figure so hashing is never mistaken for a hang, is asked what to do when closing during an operation, and gets one count per outcome kind at the end of a bulk run (APP-04, APP-05, APP-06)
  4. A user whose restore was interrupted sees a plain-language prompt offering only the actions the state allows; startup runs recovery before the leftover-folder report, so the silent actions the state table allows run without a prompt and every other interrupted restore reaches the prompt, including a journal that cannot be read; a user with an overlapping layout sees the affected rows explain why, naming both paths, with one guided fix; a user who picks a new backup root while the old one holds archives is offered a copy per game, and declining says where the old archives remain and how to switch back; the upgrade drill passes against the real engine (a v1 backup folder with two games and a renamed archive is listed and restored, including after a change of backup root) (RST-08, APP-07, APP-08)
  5. Window state and the last catalog (as a "Reopen" offer only) persist in `%LOCALAPPDATA%\SavegameBunker\settings.json` (every entry optional, invalid values fall back and are logged, an unparsable file is reported and left untouched, unknown entries survive a save, no comments), and a rotated file log in `%LOCALAPPDATA%\SavegameBunker\logs` writes at the `logLevel` from settings and opens from About (APP-09, APP-10)
**Plans**: 14/14 plans complete in 14 waves (owner acceptance in 07-14 after Phase 8), run in sequence on `dev/refactoring` (07-01 leads with the tracer task; the plans share the wiki log and the string resources, so no two can run side by side; 07-14 needs the owner)

Plans:
**Wave 1**
- [x] 07-01-PLAN.md — Tracer: one game backed up from the window through queue and real engine; `CommandGate` and `QueueBridge` under every queue state; the approved amendments moved into `06-UI-SPEC.md` (APP-01, APP-02, APP-03)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 07-02-PLAN.md — Core status for the window: sweep results reach the observer, number of unreadable files, missing folder told apart from a missing drive (APP-03, APP-11)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 07-03-PLAN.md — Core relocation: flushed copy with bytes, archives done and total, a queue kind for the copy, comparison of old and new backup folder (APP-08, APP-05)

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 07-04-PLAN.md — `SettingsStore` and `FileLog` in Core (APP-09, APP-10)

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 07-05-PLAN.md — Time and size formats of the spec, color tokens with the Windows theme, one state per game with its words (APP-03)

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 07-06-PLAN.md — View models of the window: list, search, selection, background sweep, detail pane, verdict band, progress, status bar (APP-01, APP-02, APP-03, APP-05, APP-12)

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 07-07-PLAN.md — Main window XAML with a binding check, menus and shortcuts with their target, one dialog host, one snackbar (APP-03, APP-12)

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 07-08-PLAN.md — Backup flows: one game, Back up anyway, first backup folder, refused list changes, bulk run with cancel and one count per kind (APP-01, APP-03, APP-04, APP-05, APP-06, APP-12)

**Wave 9** *(blocked on Wave 8 completion)*
- [x] 07-09-PLAN.md — Restore of one and of several games, and closing the window while something runs (APP-01, APP-03, APP-04, APP-06, APP-12)

**Wave 10** *(blocked on Wave 9 completion)*
- [x] 07-10-PLAN.md — Startup order: recovery prompt, leftovers, games-list report, health check, reminder (RST-08, APP-03, APP-11)

**Wave 11** *(blocked on Wave 10 completion)*
- [x] 07-11-PLAN.md — Overlap notice with a working Change save folder, backup-folder change with a resumable copy (APP-07, APP-08, APP-05)

**Wave 12** *(blocked on Wave 11 completion)*
- [x] 07-12-PLAN.md — Window state, Reopen offer, log, About, unexpected errors (APP-09, APP-10, APP-03)

**Wave 13** *(blocked on Wave 12 completion)*
- [x] 07-13-PLAN.md — Upgrade drill on the real engine, usable-window test with 100 games, UI pitfall checklist, SPEC, decisions and wiki (APP-08, APP-11, APP-12)

**Wave 14** *(blocked on Wave 13 completion)*
- [x] 07-14-PLAN.md — Owner steps: restore cases 9, 10 and 7 with test data, window acceptance, start time on the reference machine, assumptions (APP-03, APP-08, APP-11, RST-08)
**Process**:
  - May start once Phases 2 and 6 are done, against a fake engine behind the Phase 2 contracts, in parallel with Phases 3-5; accepted only after running against the real engine (Phases 3-5 complete) through `EngineServices.Create(...)`. UI acceptance script (main-window part) and `/gsd-ui-review` against `UI-SPEC.md` close the phase.
  - XAML is copied from `legacy/` only after the view model it binds to exists and only with a working binding check. `CommandGate` is the only command factory; the VM-boundary test is green before any XAML.
  - `SettingsStore` and `FileLog` logic lives in Core with paths from App via `AppLocations`; the logger receives the unwrapped `RealFileOperations` so log writes do not shift call indices. Decisions: OD1 (fix), OD2, OD23, OD24. The migration copy offer is idempotent, never overwrites a same-named different archive and offers nothing when the old root is gone or the new root already has every archive of the old one by game and file name (owner, 2026-12-12); it is the first v2.0 item to move to v2.1.
  - Measure the 1-second startup target on the reference machine; spike the DataGrid sort-glyph desync for an hour if DataGrid is kept.
  - "Complete" for this phase means the owner has run the window on Windows and accepted it against `UI-SPEC.md`. A ticked planning checkbox, green CI or a passing `/gsd-ui-review` is not acceptance of the window.
  - The phase UAT runs three restore cases for real that Phase 5 accepted without a test run (`05-UAT.md` tests 7, 9 and 10; owner, 2026-12-16): a save folder under a OneDrive-redirected Documents, a save folder with an online-only OneDrive subfolder, and a volume mounted inside a save folder. Tests 9 and 10 come first: they show that deleting the old folder changes nothing outside it. Use test data only.
**UI hint**: yes

### Phase 8: Remaining UI
**Goal**: Every remaining v1 dialog and shortcut works again in the v2 UI, at 125-150 % text scaling, and the UI acceptance script passes completely
**Depends on**: Phase 7
**Requirements**: APP-13, APP-14
**Success Criteria** (what must be TRUE):
  1. The user can add a game with known-games type-ahead, a PCGamingWiki search and drag and drop, and can scan for known games and add several at once, as in v1 (APP-13)
  2. The user can open the restore picker and delete an archive from it, change a save folder, open About and switch the theme, as in v1 (APP-13)
  3. Every dialog and menu popup is usable at 125-150 % text scaling (APP-14)
  4. Ctrl+B and Ctrl+R act on the selection with a focused search box and after filtering, never on a stale selection (APP-14)
  5. The UI acceptance script passes completely against the current approved copy and the wiki's UI pitfalls for these dialogs each have an App test or a dated deferral, closing the checklist APP-12 opened (APP-13, APP-14)
**Plans**: 18/18 plans complete, run one after another
Plans:
**Wave 1**
- [x] 08-01-PLAN.md — tracer: Add a game end to end, ShellContext, the save-folder probe for a new game

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 08-02-PLAN.md — Add a game rules and entry points, the scaling spike with its transform-free fallback

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 08-03-PLAN.md — Core: known-games ranking, scan progress and last played

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 08-04-PLAN.md — known-games type-ahead in Add a game, the known-game exception of D-03

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 08-05-PLAN.md — PCGamingWiki in Add a game and Change save folder

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 08-06-PLAN.md — drop a save folder onto the window

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 08-07-PLAN.md — Remove from list

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 08-08-PLAN.md — Find games end to end

**Wave 9** *(blocked on Wave 8 completion)*
- [x] 08-09-PLAN.md — Find games gating, cancel and a second scan

**Wave 10** *(blocked on Wave 9 completion)*
- [x] 08-10-PLAN.md — Find games results: order, select all, left out (D-06), nothing found, taken meanwhile

**Wave 11** *(blocked on Wave 10 completion)*
- [x] 08-11-PLAN.md — OperationKind.Delete (D-05) and a delete that only takes a listed archive

**Wave 12** *(blocked on Wave 11 completion)*
- [x] 08-12-PLAN.md — delete one backup: the flow, the refusal while a restore is unfinished (D-02), the button

**Wave 13** *(blocked on Wave 12 completion)*
- [x] 08-13-PLAN.md — session theme (D-01)

**Wave 14** *(blocked on Wave 13 completion)*
- [x] 08-14-PLAN.md — user guide link in About

**Wave 15** *(blocked on Wave 14 completion)*
- [x] 08-15-PLAN.md — Ctrl+B and Ctrl+R on the visible focused game (D-04), every dialog and popup at 125 and 150 percent

**Wave 16** *(blocked on Wave 15 completion)*
- [x] 08-16-PLAN.md — last placeholder, SPEC, DECISIONS, wishlist

**Wave 17** *(blocked on Wave 16 completion)*
- [x] 08-17-PLAN.md — wiki deferrals, pitfall checklist, acceptance script

**Wave 18** *(blocked on Wave 17 completion)*
- [x] 08-18-PLAN.md — whole-solution gate, real app, UI review, owner acceptance (blocking)
**Process**:
  - Standard patterns. Keyboard shortcut tests (Ctrl+B and Ctrl+R with a focused search box and a stale selection after filtering) and menu-popup scaling checks come from P-21. `/gsd-ui-review` against `UI-SPEC.md` closes the phase.
  - XAML copied from `legacy/` only after its view model exists. Wiki marks High Contrast, screen-reader support and Alt access keys as deferred; SPEC says so.
  - "Complete" for this phase means the owner has run the window on Windows and accepted it against `UI-SPEC.md`. A ticked planning checkbox, green CI or a passing `/gsd-ui-review` is not acceptance of the window.
**UI hint**: yes

### Phase 9: Cutover
**Goal**: v2.0.0 is released with documentation that describes v2, a reproducible release build and a v1 fallback note, and `dev/refactoring` is merged to `main`
**Depends on**: Phase 5, Phase 8
**Requirements**: REL-01, REL-02, REL-03, REL-04
**Success Criteria** (what must be TRUE):
  1. SPEC.md, docs/DECISIONS.md, CLAUDE.md, README, the user guide (en, de) and CHANGELOG describe v2, including the known limits listed in MILESTONE-CONTEXT §5 and the portable-run note that settings, journals and logs stay under `%LOCALAPPDATA%` (REL-01)
  2. The release build is deterministic (`Deterministic`, `ContinuousIntegrationBuild` on CI only, `eol=lf` for source files) and README and SPEC word the claim as "rebuild on the same CI image" (REL-02)
  3. A user can still download v1.0.x from the releases page, and the v2.0.0 release notes say how to go back and what a downgrade loses (REL-03)
  4. The whole acceptance suite passes against `V2Driver` with zero pending, the UI acceptance script passes, wiki lint passes with the exit-gate rules, `legacy/`, `V1Driver` and `Acceptance.V1` are deleted with every dependent (solution, CI V1 job and `-MinV1Results`, release workflow repointed to `src/`, CLAUDE.md catalog and command lines, legacy-only App test facts), and v2.0.0 is released and merged to `main` (REL-04)
  5. The v2.0.0 download carries the license notices (MIT and the `ThirdPartyNotices.txt` of each package) of WPF-UI and CommunityToolkit.Mvvm as a file, and the notices of the .NET runtime in the self-contained exe are checked and added where its license asks for them (owner, 2026-12-28)
**Plans**: 11/15 plans executed, run one after another
Plans:
**Wave 1**
- [x] 09-01-PLAN.md — real v1.0.2 backups over a v2 manifest as fixtures, and the restore question that can name the case (D-04) (REL-03)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 09-02-PLAN.md — tracer: v2 recognises and restores such a backup after the question; neighbours stay refused; SPEC, DECISIONS, wiki (D-04) (REL-03)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 09-03-PLAN.md — D-04 in recovery, status, reuse and relocation; the corrupt-payload acceptance test (D-11); branch-only hashes replaced (D-08) (REL-03, REL-04)

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 09-04-PLAN.md — publishable v2 exe with its final name, LF line endings (REL-02)

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 09-05-PLAN.md — release workflow with dry run, license notices, CHANGELOG 2.0.0 with the way back to 1.0.2 (REL-02, REL-03)

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 09-06-PLAN.md — SPEC.md for v2, up to backup and backup destination (REL-01)

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 09-07-PLAN.md — SPEC.md for v2, restore, UI, known limits, performance, reproducibility claim (REL-01, REL-02)

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 09-08-PLAN.md — DECISIONS without open markers, new screenshot, README (REL-01, REL-02)

**Wave 9** *(blocked on Wave 8 completion)*
- [x] 09-09-PLAN.md — user guide, English (REL-01)

**Wave 10** *(blocked on Wave 9 completion)*
- [x] 09-10-PLAN.md — user guide, German (REL-01)

**Wave 11** *(blocked on Wave 10 completion)*
- [x] 09-11-PLAN.md — `legacy/`, `V1Driver` and `Acceptance.V1` deleted with every dependent, CLAUDE.md and wiki (REL-01, REL-04)

**Wave 12** *(blocked on Wave 11 completion)*
- [ ] 09-12-PLAN.md — full gate, CI, dry run, upgrade over a 1.0.2 folder, the owner's file (REL-02, REL-03, REL-04)

**Wave 13** *(blocked on Wave 12 completion)*
- [ ] 09-13-PLAN.md — owner re-run and decisions (blocking), the approved history built locally (REL-01, REL-04)

**Wave 14** *(blocked on Wave 13 completion)*
- [ ] 09-14-PLAN.md — owner's OK for `main` (blocking), push, check, dry run on `main` and upgrade with its exe (REL-02, REL-04)

**Wave 15** *(blocked on Wave 14 completion)*
- [ ] 09-15-PLAN.md — owner tags v2.0.0 (blocking), the published release checked (REL-02, REL-03, REL-04)
**Process**:
  - Standard. Confirm the pending-skip gate is green and wired into CI. SPEC states: ZIP entry times are DOS-time local and untrusted (the manifest is truth); directory-entry durability is not forced and exFAT/FAT32 have no metadata journal; restore into a synced folder causes sync churn; per-directory case-sensitive folders are unsupported; manual restore in Explorer can fail beyond 260 characters; v1 restoring a v2 archive extracts a harmless `.savegamebunker/` folder; a catalog field v2 adds is lost when v1 saves the catalog; ZIP verification relies on hashes because .NET does not check CRC-32 on read.
  - Success criteria of the milestone (MILESTONE-CONTEXT §5) are verified here: both §5 acceptance cases, the upgrade drill, Linux build of Core and `V2Driver` suite, no service returning preformatted UI text, performance figures recorded in SPEC.

## Progress

**Execution Order:**
Phases execute in numeric order 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9, with the permitted overlaps in "Parallelism and order": Phase 6 any time after Phase 1, Phase 7 once Phases 2 and 6 are done.

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Knowledge capture | 24/24 | Complete    | 2026-12-09 |
| 2. Skeleton and contracts | 16/16 | Complete    | 2026-12-10 |
| 3. Catalog | 2/2 | Complete    | 2026-12-11 |
| 4. Backup and status | 10/10 | Complete    | 2026-12-11 |
| 5. Restore | 11/11 | Complete    | 2026-12-16 |
| 6. Design | 0/0 | Complete    | 2026-12-10 |
| 7. App shell | 14/14 | Complete    | 2026-12-28 |
| 8. Remaining UI | 18/18 | Complete    | 2026-12-28 |
| 9. Cutover | 11/15 | In Progress | - |

## History

<details>
<summary>✅ v1.0.1 Hardening & Refactoring (Phases 01-02) - RELEASED</summary>

Behaviour-preserving hardening of v1.0. Phase 01 (Bugfixing & Refactoring, 5 plans) closed the
remaining audit defects and split the 1,885-line `MainViewModel.cs` into sealed coordinators.
Phase 02 (Audit follow-ups, 18 plans) fixed save subfolders left out of a backup, the startup
prompt race, the first-run concurrent bulk backup and the network-drive probe, and cleaned up
duplication in services, view models, views and tests. The 629-test suite stayed green. Full
detail: `.planning/milestones/v1.0.1-ROADMAP.md`, requirements in
`.planning/milestones/v1.0.1-REQUIREMENTS.md`, phase artifacts in
`.planning/milestones/v1.0.1-phases/`. Tag `v1.0.2` is the reference for every v1 citation in v2.0.

</details>

<details>
<summary>✅ v1.0 Initial Release - SHIPPED 2026-11-17</summary>

A self-contained Windows desktop app that backs up PC game save data to a folder the user chooses
and restores it again: catalog management, a known-games scan, bulk backup and restore with
selection and search, startup health checks, and keyboard and text-scaling accessibility. Full
detail in `CHANGELOG.md`'s `[1.0.0]` entry.

</details>
