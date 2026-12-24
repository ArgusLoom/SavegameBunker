# Milestone context: v2.0 — Architecture rebuild

Draft input for `/gsd-new-milestone`. Status: **all owner decisions made (§6); external reviews
done and worked in (§8)**. Nothing here is a commitment until the milestone is created from it;
SPEC.md, docs/DECISIONS.md and CLAUDE.md change only in the phase that implements a decision.

## 1. Goal

Rebuild SavegameBunker so that every safety promise is *structurally enforced and provably
tested* instead of held by comments and discipline, and so that whole classes of special cases
disappear at their root. The user should notice nothing except fewer odd states, clearer
messages, more accurate status and the ability to cancel.

"Best sensible architecture", not "maximal architecture": every item must either delete
complexity, turn a documented limitation into a non-issue, or make a guarantee verifiable.
Items that only add layers are listed in §7 as rejected, including several that were trimmed
from earlier drafts of this plan.

## 2. Guardrails (apply to every phase)

### 2.1 User-facing

- **No regression in what a user can do.** Every function stays reachable: one-click
  backup/restore, the Ctrl+B/Ctrl+R row shortcuts, text scaling, the same catalog file format
  (additive changes only). Layout and presentation may change (§6 OD16): the design phase (E5)
  decides them, and the main window stays one window with the game list at its centre. The parity
  checklist is the wiki's `behaviors/feature-inventory.md` (W4), which lists functions, not
  layouts.
  - *Out of scope for v2.0 (owner, 2026-12-07):* High Contrast support, screen-reader support
    (UI Automation names beyond what WPF-UI provides by default) and Alt access keys on the
    toolbar. All three are low priority. Both stay in the feature inventory marked "deferred", move to the wishlist, and SPEC.md
    says so in the phase that drops them.
  - *Deliberate exception (OD1):* a backup folder that overlaps a save folder is no longer
    accepted. Affected rows explain why in plain language and offer a guided fix (F4). The catalog
    still loads, and nothing is deleted or moved without the user's explicit choice.
- **Every archive v1 could restore stays restorable.** v1.x archives (no manifest, kind encoded in
  the file name, including renamed `.zip` files v1 listed) are read by a legacy path forever. The
  user never has to run a migration step.
- **Catalog loading keeps v1's rules**: an absent catalog is seeded, a malformed one is reported
  and left untouched, and the catalog that is loaded is never chosen silently (F2).
- **New behaviour explains itself in the UI at the moment it matters.** No settings screen is
  needed to benefit from any of it; defaults are the recommended behaviour.
- *Deliberate change (OD14):* only one copy of the app runs at a time; a second launch says so
  and exits.
- *Deliberate change (OD13):* restore asks before it writes the safety backup, not after, so a
  declined restore leaves no archive behind and never deletes one.
- **Crash recovery is a plain-language prompt, never a silent action on user data**, and it offers
  only actions that are safe for the state actually found on disk (D2).
- Every phase that changes UI gets a UI review (`/gsd-ui-review`) against these guardrails before
  it closes.

### 2.2 Engineering

- **New design, preserved knowledge, reused leaves** (§6 OD4).
  - *Architecture is new.* Contracts, engine structure, view models and state handling are
    written in the final design and never shaped by v1.
  - *Knowledge is preserved*: executable where a test can hold it (the acceptance suite, W2),
    as prose where it cannot (the wiki, W1).
  - *Proven leaf code is reused, not retyped* (R1): self-contained utilities, data files and XAML
    are copied and adapted to the new contracts. A leaf never dictates architecture.
- **v1 stays beside v2 as a reference until the engine is complete** (§6 OD11). Phase 1 runs while
  v1 is still in `src/`. Phase 2 moves the v1 app project to `legacy/` (never edited, excluded from
  the strict-build rules and from the v2 solution's product projects) and deletes
  `tests/SavegameBunker.Tests` after phase 1 has recorded its inventory and results. The
  acceptance suite (`tests/SavegameBunker.Acceptance`, created in phase 1) is kept. An
  architecture test forbids every v2 project from referencing `legacy/`. Phase 5's exit deletes
  `legacy/` and `V1Driver`. Tag `v1.0.2` remains the reference for every v1 citation.
- **Test status rule, phases 2–5.** Every acceptance test runs against `V1Driver` and `V2Driver`
  and is reported in three buckets per driver: passed, pending, failed.
  - Against `V1Driver` every test passes, except those changed by a decision (below), which are
    skipped there with the decision ID.
  - Against `V2Driver` a test whose slice is not built yet is *pending*: it carries
    `[Trait("Slice", "backup")]` and the driver reports "not implemented" for that operation,
    which the test infrastructure turns into a skip with a reason. Failed is never acceptable at a
    phase exit; pending must be zero for the phase's own slice, and zero overall at phase 5's exit.
  - When a test fails against `V2Driver`, running it against `V1Driver` tells at once whether v2
    or the test is wrong.
- **Cross-cutting shapes are decided once, in phase 2**: cancellation, clock, typed outcomes, the
  filesystem seam, the operation queue contract, string ownership and the `V2Driver` skeleton. No
  later phase retrofits them; this is RETROSPECTIVE lesson 1.
- Every acceptance test carries a behaviour ID (`[Trait("Behavior", "BHV-…")]`). Every v1 test is
  ported or listed with a reason in `docs/wiki/behaviors/unmapped-v1-tests.md`.
- A deliberate behaviour change (manifest, overlap rule, skip-if-unchanged) updates the affected
  acceptance test to the v2 expectation in the phase that implements it, tagged with the decision
  (`[Trait("Decision", "OD1")]`) and skipped against `V1Driver`. The wiki entry records the v1
  behaviour it replaced.
- v2 is developed on `dev/refactoring`; `main` keeps shipping v1.x fixes until v2 replaces it.
  A behaviour-changing fix on `main` during the rebuild gets an acceptance test (while `V1Driver`
  exists) or a wiki entry plus a v2 regression test, so v2 inherits it.
- SPEC.md describes v2 behaviour by the end of the milestone. Each phase revises the sections it
  implements, with the reasoning inline, and updates docs/DECISIONS.md where a decision changes.
  Stale v1 statements are corrected where found (C3).
- Comments state *why the current form is what it is*; history belongs in git, DECISIONS.md and
  the wiki. Large files are a review trigger: split a type when it has two jobs, not at a line
  count.

### 2.3 Process (kept lean on purpose)

- GSD per phase: discuss → plan → execute, with one review per pull request.
- Cross-AI plan review (`/gsd-review`) only for the two phases where a wrong design is expensive:
  phase 2 (contracts) and phase 5 (restore). Phase 5's plan must contain the recovery state table
  (D2) before any code is written.
- Parallel work where it is independent: phase 1 ports and ingests test file by test file in
  parallel agents with separate worktrees (raise `parallelization` in `.planning/config.json`);
  phase 6 (design) needs only the feature inventory and may run any time after phase 1, in
  parallel with phases 2–5; phase 7 (app shell) may start once phases 2 and 6 are done, against a
  fake engine behind the phase-2 contracts, in parallel with phases 3–5, but is accepted only
  after running against the real engine.

## 3. Workstreams

IDs are provisional handles for requirements; the roadmapper assigns final REQ-IDs.

### W. Knowledge capture (phase 1)

- **W1 Wiki** in `docs/wiki/` per `docs/wiki/about.md` (Karpathy pattern + OKF field
  names + Keystone's proven rules): invariants, behaviour index (IDs pointing at acceptance tests,
  plus prose blocks only for behaviour no test can hold), concepts, pitfalls, a few cases, sources.
  Every claim cites `@v1.0.2`, a commit or a document. The knowledge in v1's view-model and
  coordinator tests (roughly 280–350 of the 676 test methods at `v1.0.2`, depending on where the
  line is drawn) goes here as pitfalls and feature-inventory entries, not as ported tests, because
  v2's view models have a different shape. Pure rules among them that guard data, such as
  `BulkRunRules.NeedsBackup` (which counts a newest `-partial` archive as needing a backup), are
  ported as engine tests instead. Wiki lint (`scripts/lint-wiki.ps1`, Keystone-based, extended)
  runs in CI on `ubuntu-latest` for changes under `docs/wiki/` *and* `tests/`.
- **W2 Boundary acceptance suite** (`tests/SavegameBunker.Acceptance`). Black-box tests of the
  form *given a catalog and a folder tree (W3) → run backup / status / restore / catalog load /
  path resolution → then archive contents, outcome kind, warning kinds, prompts answered,
  archives retained, resulting folder tree*. They talk only to an `IEngineDriver` interface owned
  by the test project, never to a v1 or v2 class. The driver takes a confirmation callback and
  exposes the warning list, so a declined destructive operation and a successful no-op can never
  look alike.
  - Phase 1 ports every v1 test that pins engine behaviour (services: backup, restore, catalog,
    paths, comparison, status scan, known-games scan; plus pure rules such as `BulkRunRules`) and
    proves each green against `V1Driver` on Windows. Tests of implementation details are listed in
    the wiki instead.
  - `V1Driver` derives outcome kinds from the call, the v1 result fields (`Success`,
    `Cancelled`, `HasWarning`, skipped paths, the archive path and its `-partial`/`-pre-restore`
    suffix) and the filesystem state, never from matching the message text. Where text must be
    read, only known v1 messages match and unknown text fails the test. The mapping table is
    reviewed by hand against the v1 service code in phase 1.
  - `V2Driver` exists from phase 2 and reports "not implemented" per operation until its slice is
    built (§2.2 test status rule).
  - Phase 1 records the full v1 test inventory and its results, so the baseline survives the
    deletion of `tests/SavegameBunker.Tests`.
- **W3 Fixture corpus.** Static fixtures checked in: archives written by v1 (plain, `-partial`,
  `-pre-restore`, same-second collision names, a renamed `.zip`, entries differing only in case
  or Unicode normalization), and catalogs (comments, trailing
  commas, forward slashes, malformed). Layout *generators*, because these cannot live in git:
  junction, file symlink, a save folder that is itself a junction or directory symlink, locked
  file, a transient sharing violation, denied ACL (including a save folder whose only files sit
  in a deny-read subfolder), empty subfolders, overlapping backup folder, and OneDrive
  placeholder where the machine supports it (skipped with a reason otherwise). Two drills on real
  files are part of the corpus and must not be trimmed: an **upgrade drill** (a v1 backup folder
  with two games and a renamed archive, opened by v2, listed and actually restored, including a
  change of backup root, F4) and a **recovery drill** (D3).
- **W4 Feature inventory and UI acceptance script.** `behaviors/feature-inventory.md` lists every
  user-visible v1 feature. From it and the v1 UAT files comes a v2 UI acceptance script for what
  only a person at the window can check: bindings, keyboard focus, dialogs, scaling. v1 strings
  are the starting expectations for unchanged flows; the script describes steps by function
  ("back up the game"), not by control position, so the redesign (E5) does not invalidate it; intended new behaviour (skip, recovery,
  overlap fix, improved copy) gets an approved new expectation in the phase that changes it, so
  the script tracks the current copy instead of freezing v1's.

### R. Reuse of proven leaves

- **R1 Copy, then adapt**, from `legacy/` (phase 2, plus phases 7–8 for XAML): `PathResolver`
  with the pseudo-variable logic, the reparse-point and junction rules from
  `DirectoryWalk`/`ReparseFile`, `known-games.json`, the PCGamingWiki URL builder, the size and
  elapsed-time formatters, icons, styles, and as much of `MainWindow.xaml` and the dialogs as fits
  the new view models. Rules on arrival:
  - Each copied file meets the v2 rules: strict build, typed outcomes, mutations only through
    `IFileOperations`, comments trimmed to the *why*.
  - OS-dependent parts move behind a Core interface at once: `PathResolver` calls
    `KnownFolders.SavedGames` directly (`PathResolver.cs:69,145@v1.0.2`); the Known Folders
    P/Invoke lives in App and Core receives the resolved folder. Windows path semantics (drive
    letters, UNC) are tested on Windows; Linux `Path` behaviour is no oracle for a Windows catalog.
  - The walk's exclusion logic for overlapping layouts is *not* copied (F1 makes it unnecessary).
  - XAML is copied only after the view model it binds to exists, and only with a working binding
    check, so v1 bindings never dictate v2's view-model shape.
  - A copied leaf is checked against the current SPEC and the ported tests, not against
    `.planning/codebase/CONCERNS.md`, whose analysis (2026-11-18) predates fixes such as
    `cba9165` and `f5bcaf8`.

### A. Solution structure and enforced boundaries

- **A1 Two projects.** `SavegameBunker.Core` (`net10.0`, no Windows or WPF APIs: catalog, paths,
  planning, archive format, comparison, restore, journal, operation queue) and
  `SavegameBunker.App` (WPF, view models, views, composition root, and the Windows-only
  implementations of small Core interfaces such as Known Folders and shell open).
  Payoff: Core tests run on Linux/macOS CI too, which closes the RETROSPECTIVE lesson that
  verification could not be refreshed without a Windows machine.
- **A2 Architecture tests for project boundaries** (reflection over assembly references, no
  package): Core references no `System.Windows*`; no v2 project references `legacy/`. Assembly
  references cannot tell a permitted read from a forbidden write, so method-level rules live in
  A3.
- **A3 Build strictness and API bans.** `TreatWarningsAsErrors`, `AnalysisLevel=latest-all` (with a
  curated suppression list). Banned-API lists per project (BannedApiAnalyzers, allowed by §6 OD3)
  ban whole mutating overloads outside the single `IFileOperations` implementation, which is the
  one place allowed to call them: `File.Move`, `File.Delete`, `File.Replace`, the `File.Write*`
  family, `Directory.Move`, `Directory.Delete` (both overloads; an analyzer cannot ban only
  `recursive: true`), `ZipFile.Open`/`CreateFromDirectory` in create mode, plus `DateTime.Now`
  and `MessageBox` everywhere. View-model rules (no `System.Windows.Threading`/`System.Windows.Data`)
  use the same per-namespace or symbol-level mechanism, since view models and views share the App
  assembly. Each rule is proven by a deliberately noncompliant fixture build that must fail.
- **A4 CI** on every push to `dev/refactoring` and `main`, and on pull requests. Core tests and
  the acceptance suite against `V2Driver` on `ubuntu-latest` and `windows-latest` (Windows-only
  layout generators skip on Linux with a reason); the acceptance suite against `V1Driver` and the
  App tests on `windows-latest` only.

### B. Domain model and contracts

- **B1 Two value types where safety depends on them:** `GameId` (validated slug at construction,
  so a path can never escape `backupRoot`) and `ArchiveName` (parses and produces timestamp and
  kind, including the v1 name forms). Paths stay strings with validation at the boundary.
- **B2 Typed outcomes.** Services return data (`BackupOutcome { Archive, SkippedPaths, Kind }`,
  `RestoreOutcome`, error *codes* with parameters), never preformatted sentences and never `out`
  parameters. Message text is produced only in the App layer.
- **B3 Strings owned by the App layer** in a `.resx`. No XAML resource loading outside the UI, so
  no thread-safety workaround of the kind v1 needed. Makes a German UI possible without
  committing to it (§6 OD6).
- **B4 `TimeProvider`** (BCL) for every clock read and debounce. Tests use a fake clock instead of
  polling.

### C. Archive format: manifest-based truth

- **C1 `manifest.json` inside every new archive**, at the reserved path
  `.savegamebunker/manifest.json`; the game's own files stay at the archive root, so manual
  restore from Explorer keeps working as in v1 (§6 OD12).
  - Contents: format discriminator and version, game id, save-dir template, per-file relative
    path + length + last-write time (UTC) + SHA-256, empty directories (some games need their
    folder structure), completeness flag + skipped paths, creation time (UTC). No archive kind: since OD13 a safety copy is an ordinary backup, often a reused
    one, so a "pre-restore" label would be inconsistent (§6 OD15).
  - Backup never packs a `.savegamebunker/` folder found at the save-folder root: it can only come
    from a v2 archive copied back by hand. The result names it in an informational note. The user
    guide says so in its manual-restore section ("do not copy the `.savegamebunker` folder back;
    it does no harm if you do").
  - Restore never extracts `.savegamebunker/`. Before the swap it validates the manifest: supported
    version, game identity, unique destination paths compared as Windows does (case-insensitive,
    after Unicode NFC normalization, so `Save.dat` and `save.dat` can never overwrite each other;
    tests on Linux must use the same comparer, not ordinal), and exact membership (every payload entry
    is in the manifest and every manifest entry is in the payload). An archive that carries the
    reserved path but has a malformed or unsupported manifest fails closed; it is never treated as
    a legacy archive. Extraction containment (zip-slip) and v1's size limits stay.
  - ZIP entry times have 2-second (DOS) precision. After extraction, restore sets each file's
    last-write time from the manifest, so the status right after a restore says "up to date", not
    "changed". Legacy archives have no manifest; their comparison allows the 2-second tolerance.
- **C2 One `Snapshot`, one comparison.** A directory walk produces a `Snapshot`: per file the
  relative path, length, last-write time (UTC) and optional SHA-256, plus the paths it could *not*
  read, and whether the folder was missing. The walk only records facts; each action decides
  whether they are enough:
  - status shows "not fully checked" for unreadable paths and reads nothing more;
  - backup packs what it could read and marks the archive `-partial`, naming what is missing;
  - restore stops before the swap, because an unreadable file may be exactly the save the swap
    would replace.
  "Access denied" is never "empty": a folder counts as having nothing to protect only when it is
  provably missing or every entry was read and none is a file to back up. The manifest is the
  `Snapshot` of what went into the archive. Status, skip-if-unchanged and the restore membership
  check (C1) are all one `Diff` between two snapshots, at one of two levels:
  - *Status (provisional)*: path, length and last-write time per file against the newest
    complete archive's manifest. Cheap enough for the status sweep; never hydrates cloud files.
    Equal metadata on coarse-timestamp filesystems or after date-preserving copies is a hint, not
    proof.
  - *Equality (definitive)*: full SHA-256 of a completely readable file set. Required before any
    decision that skips writing (C4).
  - The baseline is chosen per archive, so mixed v1/v2 histories and a newer `-partial` archive
    are handled explicitly. *Legacy archives* (no manifest) keep v1's mtime-based verdict until
    the first v2 backup exists; legacy mtime is never grounds for skipping.
  - This removes v1's in-memory-only "which archive was restored" state (wrong "up to date" after
    a restart following a restore of an older backup) and cross-machine mis-compares.
- **C3 Persisted hashes.** v1 already hashes: backup records SHA-256 while writing and re-hashes
  the archive entries to verify, and restore hashes entries against the extracted files
  (`BackupService.cs:609–728, 839–915@v1.0.2`). What v1 cannot do is keep those hashes. v2
  persists them in the manifest, so an archive can be verified later without the live save folder,
  and C2/C4 become possible. The SPEC sentence that v1 verification compares "only entry names and
  uncompressed lengths, never a checksum" is stale and is corrected in phase 4.
- **C4 Skip-if-unchanged** (§6 OD8). A backup whose content is definitively equal (C2) to the
  newest complete, verified archive writes nothing and says so ("Already backed up — nothing
  changed since <time>"). "Back up anyway" in the row menu forces a new archive. Never skipped
  against a legacy or `-partial` archive. The hashing runs with progress and cancellation on the
  single-row path too, not only in bulk runs.
  - *`EnsureBackup`* is the one function behind the Backup button and the restore's safety copy.
    Its result is one of:
    - `Created`: a new complete archive was written and verified;
    - `Reused`: an existing v2 archive's payload was just re-read and verified against its
      manifest, and equals the completely read live set (never a legacy or `-partial` archive);
    - `Partial`: a new archive was written, but at least one file could not be read;
    - `NothingToProtect`: the save folder is provably missing or holds no file to back up (C2);
    - `Failed`: no sufficient backup exists, with a known reason.
    "Back up anyway" skips only the reuse, never the verification.
  - *Restore order* (§6 OD13): confirm → `EnsureBackup` → extract into a sibling folder and verify
    → move the old folder aside → move the new one in. Restore continues only on `Created`,
    `Reused` or `NothingToProtect`; on `Partial` or `Failed` the save folder stays untouched and
    the partial archive stays as an ordinary `-partial` backup. Because the question comes first, a
    declined restore writes nothing, and **restore never deletes an archive**. New archives carry
    no `-pre-restore` suffix (OD15); the restore result names the archive that served as the
    safety copy. The legacy reader still understands `-pre-restore` on v1 archives.
- **C5 Legacy reader.** Archives without a manifest keep v1's name-based interpretation, including
  renamed `.zip` files v1 listed, pinned by the W3 fixtures and the upgrade drill.

### D. Backup/restore engine

- **D1 Engine structure.** The contracts come before the class split: `Snapshot` and `Diff`
  (C2), `EnsureBackup` and its five results, and the restore continuations they allow (C4) are
  fixed in phase 2. Behind them: a directory walk that returns a `Snapshot`, `ArchiveWriter`,
  `ArchiveVerifier`, `ArchiveStore` (list/delete/name/legacy parsing). Restore: a `RestorePlan`
  record (operation id, save folder, staging and aside folder names, safety archive), which is
  also the journal's whole content, then four straight-line steps (extract and verify, move
  aside, move in, delete aside). No generic step executor shared by backup and restore:
  cancellation, progress and crash tests are already uniform through `CancellationToken`,
  `IProgress` and the seam (D3). No further services. v1 kept all
  of this in one 1,073-line `BackupService`.
- **D2 Restore journal and recovery.**
  - *Location*: one journal per operation in `%LOCALAPPDATA%\SavegameBunker\journals\`. It is
    always reachable at startup, found without scanning every game, and never inside the swapped
    folder. A removable backup volume being absent at startup does not hide it.
  - *Durability*: the journal is the serialised `RestorePlan` (D1), written once and flushed to
    disk (`FileStream.Flush(true)`) before the first mutation, and deleted when the restore ends.
    It is never updated per step: progress is read from the disk.
  - *Ownership*: one restore per save folder at a time, by the operation queue (E1); a second
    process cannot exist (§6 OD14).
  - *Truth is the disk*: the aside and staging folders carry the operation's id in their names
    (`<save>.savegamebunker-restore-old-<id>`, `<save>.savegamebunker-restore-tmp-<id>`), so which
    of live / old / new exist tells how far the swap got, whatever the journal's last step says.
    Recovery is a pure function from the `RestorePlan` and (live present, old present, new
    present, safety archive readable) to the allowed actions, written as a state table in phase 5's plan; for example live + new = before
    the swap, old + new without live = mid-swap, live + old = swap done, cleanup pending,
    live + old + new = something (usually the running game) recreated the save folder mid-swap:
    touch nothing, report. Recovery uses only the absolute paths in the `RestorePlan` and never
    re-resolves the catalog, which may have been edited, replaced or be on an unplugged stick. Each state maps to the actions
    that are valid and idempotent for it. A state that does not match the table is preserved
    untouched and reported, never cleaned up.
  - *Prompt*: "A restore of <game> was interrupted. Your previous saves are safe in <path>.
    [Finish restore] [Put old saves back]" appears only with the actions the table allows, and the
    sentence about safety appears only when the safety archive was verified.
  - *Not a crash*: cancellation before the swap deletes the journal and causes no prompt.
  - *Fallback*: startup also scans for v1's leftover `*.savegamebunker-restore-old-*` folders,
    which v1 deliberately never deletes, and for stray `*-restore-tmp-*` staging folders, and
    reports them.
  - *Limits*: the guarantee covers a process crash or kill at any point. Power loss is covered as
    far as the filesystem persists flushed data and renames; exFAT/FAT32 have no metadata
    journaling, and SPEC states that limit.
  - Backup needs no journal: staging in the destination folder, flush, verification and a rename
    without overwrite, with stale staging files cleaned on the next run, already leave no partial
    archive and never replace an earlier good one.
- **D3 Crash-point tests by call index, and recovery drill.** A test wrapper around
  `IFileOperations` makes the N-th mutating call fail, or stops the operation right after it
  succeeds. A test counts N = 1, 2, 3 … until the operation completes without hitting the fault,
  and after each run asserts that no data is lost and the state is recoverable. Every step is
  covered without a hand-written test per step, including steps added later, and the same harness
  covers backup and catalog writes. Extraction counts as one call. The recovery drill then
  restarts in a fresh process against the same real directory, including a stop during recovery itself, a torn
  journal, a missing original folder and an offline backup volume. Real-filesystem tests (ACL deny,
  junctions, OneDrive placeholders) stay alongside.
- **D5 Filesystem realities** (each with a W3 fixture):
  - *Save folder that is itself a link.* A junction or directory symlink at the save-folder path
    (users redirect saves to another drive) is resolved once, and the restore swap runs at the
    link's target, with staging and aside folders beside the target; the link itself is never
    moved or replaced. v1 moves the link and puts a real folder in its place
    (`RestoreService.cs:180,199@v1.0.2`, not yet proven by a test): the saves silently move to
    the link's drive. v2 fixes this by design; v1 is not investigated or patched (§6 OD17).
  - *Transient locks.* Antivirus, the search indexer and OneDrive briefly open freshly written
    files. The `IFileOperations` adapter retries move and delete on a sharing violation only, a
    few times with a short delay and a fixed limit; every other error fails at once.
  - *A running game.* Open handles make the move aside fail before anything changed; a game that
    recreates the folder mid-swap is the "live + old + new" state (D2). "Close the game first"
    stays a documented limit.
  - *Disk full* on either volume is an ordinary failing call and is covered by the call-index
    crash tests (D3).
- **D4 Cancellation.** `CancellationToken` through every service from phase 2; restore honours it
  only at stage boundaries, never mid-swap. UI: Cancel on running bulk operations and on a
  single-row backup while it hashes or writes.

### E. Application layer

- **E1 One operation queue; its current item is the state.** No separate state machine: command
  enablement is derived from whether the queue is idle and what it is running (scan, backup,
  restore, bulk), so "no row action during a bulk run" is structural. Only the queue writes row state, always on the UI thread. v1 needed several
  separate flags plus a hand-maintained requery list for this.
- **E2 Small view models**: toolbar/commands, row list + filter + selection, status
  line/advisories, startup flow, dialogs. All are newed in `App.OnStartup` (no DI container).
- **E3 Thread-agnostic view models**: UI-thread marshalling and timers behind small interfaces;
  filtering is done in the view model, not in `CollectionViewSource`.
- **E4 App tests where order is the behaviour.** Deterministic queue and view-model tests for:
  other actions blocked mid-bulk, per-game confirmation in order (`MainViewModelGuardPinTests`
  at `v1.0.2` pins both), cancel, window close during an operation, rescan, partial failure in
  a bulk run. Every item of a `pitfalls/` rebuild checklist that concerns the UI (for example the
  read-only DataGrid that never commits a CellTemplate binding, or `RelativeSource` across a
  ContextMenu's separate visual tree) gets an App test or an explicit, dated deferral.
- **E5 Design phase** (§6 OD16), before any v2 XAML is written:
  1. *Inventory*: screenshots of every v1 window and state (main list, empty state, busy and bulk
     states, restore progress, every dialog, both themes, 150 % scaling) and a heuristic review
     against them. Known findings from v1.0.2 screenshots: no hierarchy in the toolbar (the main
     action "Back up all changed" looks like "Switch theme"); the status column is the core
     information and the least clear ("Up to date / just now"; a warning-coloured "less than a
     minute of play not backed up" beside "backed up just now"); icon-only up/down arrows for
     backup and restore, with the destructive action given equal weight; low-value columns
     (Files, Size) and two competing times; no overall summary ("4 of 6 games protected");
     technical status-bar wording ("games.json", "1.5 KB / 1146.9 GB"); always-visible
     selection checkboxes; restore progress squeezed into the actions column.
  2. *Variants*: two or three variants of the main window, explored with Claude Design. The brief
     fixes the constraints so every variant can be built: WPF-UI 4.x Fluent controls, Windows 11
     look, light and dark themes, 100–150 % scaling, keyboard operation, no new packages.
  3. *Decision* by the owner, ideally after showing the chosen variant to two or three players.
  4. *Specification*: `UI-SPEC.md` through `/gsd-ui-phase`, covering the main window and every
     dialog, the status vocabulary and copy, and the hierarchy of actions. Phases 7–8 build
     against it, and `/gsd-ui-review` checks against it.

### F. Configuration and layout rules

- **F1 Overlap rule** (§6 OD1). One symmetric rule on *resolved* locations: the backup root, any
  game's archive folder `<backupRoot>\<id>` and any game's save folder must not be equal to,
  inside, or contain one another (another game's archive folder included). Applied when the
  catalog loads, when the backup folder is chosen, when a game is added or changed, and again
  immediately before every backup and every restore swap, because an edited catalog, a changed
  environment variable or a junction can invalidate a layout that was valid earlier. Paths are
  compared after resolution: existing folders through `GetFinalPathNameByHandle` (resolves
  junctions, symlinks, `subst` drives and 8.3 short names), folders that do not exist yet through
  their nearest existing ancestor, compared case-insensitively. A path that cannot be resolved
  unambiguously fails closed. The v2 engine therefore needs no exclusion machinery in the walk
  (`ArchiveWalkRules`, left-out / not-backed-up lists), and wishlist WR-01 disappears; only the
  final check remains.
- **F2 `settings.json` for machine-level preferences** (§6 OD2) in
  `%LOCALAPPDATA%\SavegameBunker\`: window state, and the last catalog *as a "Reopen" offer only*.
  Catalog resolution stays as in v1: a command-line path wins; otherwise `games.json` beside the
  executable; a different catalog only when the user explicitly opens one in this session. A
  catalog whose folder is missing or unreachable (an unplugged USB stick) is reported, never
  replaced by a newly seeded template.
  - *Every entry is optional.* Absent file = all defaults; `{}` is a valid file; a missing entry
    takes its default; an unknown entry is ignored; an invalid value falls back to its default
    and is logged; a file that is not valid JSON is reported and left untouched.
  - *Entries*: window state, last catalog (Reopen offer), `logLevel` (`error` / `warning` /
    `info` / `debug`, default `info`).
  - *Writing*: when the app saves its own entries (window state, last catalog) it re-reads the
    file and changes only those entries, so a hand-set `logLevel` or an unknown entry survives.
    It never writes a file it could not parse.
- **F3 Catalog writes** through an instance (no static gate). Before replacing the file the writer
  re-reads it and compares it byte-for-byte with what this session loaded. This closes the FAT32
  2-second window. The race between two running copies that v1 documents at
  `GameCatalog.cs:190–196@v1.0.2` disappears with the single instance (F5). Tests: an external
  edit between load and save, first creation, external deletion. A text editor saving in the
  instant between the compare and the replace remains a documented limit.
- **F5 Single instance** (§6 OD14). A named per-user mutex at startup; a second launch says
  "SavegameBunker is already running" and exits. This removes every cross-process concern at once:
  the catalog write race (F3), concurrent restores of one save folder (D2), and stale-temp cleanup
  deleting another run's file. Cost: two catalogs cannot be open in two windows at the same
  time.
- **F4 Guided fix and changing the backup root.** When the user picks a new backup root (from the
  overlap fix or the toolbar) and the old root holds archives, the app offers to copy them into
  the new root, per game, originals preserved, then verifies each copy like a fresh backup
  (`ArchiveVerifier`, hashes against the manifest; legacy archives by entry names and lengths)
  and checks that it lists there. No trial restore. If
  the user declines, the message says the old archives remain in the old folder and how to switch
  back.

### G. Release and diagnostics

- **G1 Deterministic release build** (`Deterministic`, `ContinuousIntegrationBuild`; no code
  signing, §6 OD5). Keep the existing SmartScreen explanation in README and the user guide.
  Mutation testing, SBOM and winget move to v2.1 (§6 OD10).
- **G2 Minimal file log** (hand-written, no library) in `%LOCALAPPDATA%\SavegameBunker\logs`,
  rotated, no personal data beyond paths; level from `settings.json` (`logLevel`, default
  `info`, F2); "Open log folder" in About. Wishlist DIAG-01..02. Core scope: never cut (§4).
- **G3 Release safety net.** v1.0.x stays downloadable from the releases page, and the release
  notes say how to go back. Going back is safe for archives (v1 restores a v2 archive and only
  extracts a harmless `.savegamebunker/` folder) and for the catalog as long as v2 writes only
  fields v1 knows; a field v2 adds is lost when v1 saves the catalog, and SPEC says so.

## 4. Phase order

Vertical slices, each built in its final design from the start. Phase 1 must pass its exit gate
before phase 2 starts. Phases 2–5 follow the test status rule (§2.2). v2 replaces v1 at the end of
phase 9.

| # | Phase | Workstreams | Exit check |
|---|-------|-------------|------------|
| 1 | **Knowledge capture**: wiki + lint + CI, fixture corpus, engine tests ported into the acceptance suite and proven against `V1Driver`, v1 test inventory and results recorded, `V1Driver` mapping table reviewed, feature inventory + UI acceptance script | W1–W4 | Lint clean; acceptance suite green on `V1Driver`; every v1 test ported or listed; every inventory entry linked |
| 2 | **Skeleton and contracts**: move v1 app to `legacy/`, delete `tests/SavegameBunker.Tests`; two projects, architecture tests, strict build and API bans with failing fixtures, CI; value types, typed outcomes, strings, `TimeProvider`, cancellation, `IFileOperations`, operation-queue contract, `V2Driver` skeleton; copy and adapt the engine-side leaves | A1–A4, B1–B4, D4 (contract), R1 | Every API ban proven; path tests passed on `V2Driver`, all others pending, none failed |
| 3 | **Catalog**: load/seed/save, validation, overlap rule, compare-before-replace, catalog resolution order, single instance | F1, F2 (resolution), F3, F5 | Catalog tests passed on `V2Driver`; none failed |
| 4 | **Backup and status**: walk returning a `Snapshot`, `EnsureBackup`, writer with manifest, verifier, skip-if-unchanged, archive store with legacy reader, two-level comparison, status sweep | C1–C5, D1, D5 (locks) | Backup and status tests passed on `V2Driver`; none failed |
| 5 | **Restore**: `RestorePlan` + four steps, swap at a link's target, confirm-first order with the `EnsureBackup` gate, journal, recovery state table, crash-point tests, recovery drill, stage-boundary cancellation; then delete `legacy/` and `V1Driver` | C4 (restore side), D1–D5 | Whole acceptance suite passed on `V2Driver`, zero pending; crash and recovery tests green |
| 6 | **Design** (may run any time after phase 1): screenshot inventory and heuristic review, two or three main-window variants with Claude Design, owner decision, `UI-SPEC.md` for every window | E5 | `UI-SPEC.md` approved by the owner; every feature-inventory entry has a place in it |
| 7 | **App shell** (may start after phases 2 and 6, against a fake engine): operation queue, main window, row actions, bulk actions with Cancel, startup reminder and health check, crash-recovery prompt, overlap fix and backup-root change with copy offer, settings file, file log | E1–E4, F2, F4, G2, R1 (XAML) | UI acceptance script: main-window part; App tests for E4; upgrade drill passes; UI review against `UI-SPEC.md` |
| 8 | **Remaining UI**: Add Game (known-games type-ahead, PCGamingWiki search, drag and drop), Scan, restore picker with delete, change save folder, About, theme, Ctrl+B/Ctrl+R, 125–150 % scaling | E2, E4, R1 (XAML) | UI acceptance script complete; every UI pitfall tested or deferred; UI review against `UI-SPEC.md` |
| 9 | **Cutover**: wiki exit-gate lint; SPEC, DECISIONS, CLAUDE.md, README, user guide (en, de) and CHANGELOG for v2; deterministic release build; v2.0.0 release with the v1 fallback note; merge to `main` | G1, G3 | §5 success criteria |

Rationale: knowledge before code, so nothing is lost, and in executable form wherever a test can
hold it; contracts before features, so no feature is retrofitted; engine before UI, because the
engine carries the safety promises and the acceptance suite can prove it against v1 and v2 side
by side; backup and status together because status reads what backup writes, restore after both;
v1 kept exactly as long as it can answer "is v2 or the test wrong?"; design decided before any
v2 XAML exists, so the UI is built once; the UI split so the main window is usable before the
secondary dialogs, and allowed to run in parallel with the engine once the contracts and the
design exist. Settings and the file log move to phase 7, where the app shell first needs them,
which keeps phase 2 to contracts only.

**Cut order if time runs short** (decided up front, so scope cuts are not negotiated under
pressure). First to move to v2.1: screen-reader and High Contrast work (already out of scope),
then Alt access keys (already out), then the copy offer on a backup-root change (F4; the
message about where the old archives are stays), then the number of design variants (one
variant instead of three). Never cut: phases 1–5 (every safety promise), the single instance,
the overlap rule, the file log (G2), the settings file (F2) and the `UI-SPEC.md` itself.

## 5. Success criteria for the milestone

- The acceptance suite passes completely against `V2Driver`. Until phase 5 it also passed against
  `V1Driver`, except the tests changed by a named decision.
- Wiki lint clean with the exit-gate rules: every behaviour ID resolves to a test or a prose
  block; no test names an unknown ID.
- The UI acceptance script (W4) passes completely against the current approved copy, and every
  UI pitfall has an App test or a dated deferral.
- Every guarantee in SPEC.md's Backup/Restore sections maps to at least one test; restore is
  covered for every crash point, and the recovery drill passes.
- Two acceptance tests pass in the normal flow, without a special path: (1) an existing archive
  whose manifest matches the live saves but whose payload is corrupt is neither reported as
  "already backed up" nor used as a safety copy, and the save folder is not replaced until a fresh
  complete backup succeeded; (2) a save folder whose files sit only in unreadable subfolders is
  not treated as empty, and restore stops before the swap.
- The upgrade drill passes: a real v1 backup folder is listed and restored by v2, including after
  a change of backup root.
- Known limits removed from or corrected in SPEC.md: wall-clock comparison, archives that cannot
  be re-verified later, the FAT32 catalog guard window, the catalog write race between two copies;
  the stale "never a checksum" sentence is corrected; SPEC states that correct hashes do not
  make a consistent snapshot if the game writes during a backup; SPEC lists what an archive does
  not carry (alternate data streams, hard links, file attributes, ACLs), that a manual restore in
  Explorer can fail on paths over 260 characters, and that v1 restoring a v2 archive extracts a
  harmless `.savegamebunker/` folder, which v2 skips on the next backup; the overlap paragraphs shrink to the rule
  (OD1).
- Core tests and the `V2Driver` acceptance suite build and run on Linux.
- No service returns preformatted UI text.
- Performance targets, measured on the reference machine and recorded in SPEC: the main window
  is usable within 1 second of launch with 100 games in the catalog (the status sweep continues
  in the background); the status sweep never blocks the UI thread; hashing for skip-if-unchanged
  shows progress with a throughput figure (MB/s), so "working" is never mistaken for "hung".
- SPEC and README state that a portable run (catalog on a USB stick) still leaves
  `settings.json`, restore journals and logs under `%LOCALAPPDATA%\SavegameBunker\` on each
  machine it runs on.
- A user upgrading from 1.0.x needs to do nothing and sees no new prompt unless something actually
  needs one (an interrupted restore, an overlapping layout, a backup-root change).

## 6. Owner decisions

Decided by the owner on 2026-12-07. OD1–OD3 revise hard constraints in `CLAUDE.md` and rules in
`SPEC.md`/`docs/DECISIONS.md`; those files change in the phase that implements each decision,
with the reasoning inline, not before.

| ID | Question | Decision |
|----|----------|----------|
| OD1 | Forbid overlapping backup and save folders? Narrows the "honoured without comment" rule's *scope*; the volume rule stays untouched. | **Yes** (phase 3, F1; guided fix in phase 7, F4) |
| OD2 | Introduce `settings.json` for machine-level preferences? Revises the CLAUDE.md "no settings.json" constraint. | **Yes** (phase 7, F2); never changes which catalog loads by itself; prerequisite for auto-backup |
| OD3 | Allow build-only analyzer packages (`PrivateAssets=all`, not shipped)? Rewords the rule to "exactly two *shipped* packages". | **Yes** (phase 2, A3) |
| OD4 | Incremental restructuring vs. clean-slate rewrite? | **New design, preserved knowledge, reused leaves**: new architecture; v1 engine knowledge kept executable in the acceptance suite, the rest in the wiki; proven leaf code copied and adapted |
| OD5 | Code signing? | **No signing.** The SmartScreen explanation in README and the user guide stays |
| OD6 | German UI as a deliverable, or only make it possible? | **Only make it possible** (B3) |
| OD7 | Online known-games source (Ludusavi manifest) in this milestone? | **Deferred to the next milestone**; stays on the wishlist |
| OD8 | Skip-if-unchanged: always, or a "back up anyway" override? | **Always skip; "Back up anyway" in the row menu** (C4) |
| OD9 | Wiki schema as drafted (now `docs/wiki/about.md`)? | **Yes** |
| OD10 | One milestone, or split it? | **Split.** v2.0 = phases 1–9 with a lean cutover. v2.1 = mutation testing (Stryker.NET as a `dotnet tool`), SBOM, winget manifest |
| OD11 | Trim the plan against overengineering? | **Yes**: only engine tests ported, leaf reuse, two projects, no event reducer, journal for restore only, two value types, cross-AI review only for phases 2 and 5. **Revised after the review:** v1 stays in `legacy/` with `V1Driver` until the end of phase 5, as the tie-breaker when a v2 test fails |
| OD12 | Reserved manifest path vs. a payload subfolder in the ZIP? | **Reserved path** `.savegamebunker/` with the game's files at the archive root; backup never packs that folder, restore never extracts it (C1). A payload subfolder would make every manual restore one level deeper for a collision no game is known to cause |
| OD13 | Restore: back up first and ask after (v1), or ask first? | **Ask first.** Then `EnsureBackup`, then the swap. A declined restore writes nothing, so restore never deletes an archive and needs no ownership model for its safety copy (C4) |
| OD14 | Allow only one running instance? | **Yes** (F5): removes the cross-process catalog lock and restore ownership; two catalogs in two windows at once is given up |
| OD15 | Keep an archive kind (`-pre-restore`) for new archives? | **No** (C1, C4): a safety copy is an ordinary backup; the restore result names it. v1 names stay readable |
| OD16 | May the UI's layout and presentation change in v2.0? | **Yes**, decided in a design phase (phase 6, E5) before any v2 XAML: every function and shortcut stays, the feature inventory remains the checklist, the main window stays one window with the game list at its centre |
| OD17 | Reproduce or fix the two suspected v1 defects (unreadable subfolder read as empty; save folder that is a link)? | **No. Focus on v2.** v1 gets no further investigation or fix for them; v2 closes both by design (C2, D5) and proves it with its own acceptance tests. Phase 1 runs against `v1.0.2`; a ported test that touches either case asserts v2's behaviour, tagged with the decision and skipped against `V1Driver` |

Decided by the owner on 2026-12-08 after the milestone research (`.planning/research/SUMMARY.md`
section (b), items B1–B7), all as the research recommended:

| ID | Question | Decision |
|----|----------|----------|
| OD18 | OneDrive online-only files: may skip-if-unchanged treat equal metadata as equal? (B1) | **No.** Definitive equality stays SHA-256; online-only files are downloaded and hashed, with "Reading from OneDrive" progress and cancel (phase 4) |
| OD19 | After a finished swap, is the leftover `old` folder cleaned up silently? (B2) | **Only when the safety archive is verified and the state is exactly live + old with matching operation ids**; every other state prompts (phase 5) |
| OD20 | May restore write a `-partial` archive before refusing an unreadable save set? (B3) | **No.** Restore probes readability first and stops before any write, naming the unreadable file; C4's "the partial archive stays" applies to the Backup button only (phases 2, 5) |
| OD21 | `AnalysisLevel` `latest-all` or `10.0-all`? (B4) | **`10.0-all`**, so a new SDK feature band cannot break a build nobody touched; A3 changes accordingly (phase 2) |
| OD22 | How is a message shown before any window exists (second instance, last-resort crash)? (B5) | **One exempt file** wrapping `MessageBoxW` by P/Invoke, named in the ban-exemption allowlist test (phases 2, 3) |
| OD23 | Comments in `settings.json`? (B6) | **Not supported.** The file is documented as comment-free and round-tripped with `JsonObject`; SPEC says so (phase 7) |
| OD24 | Is "content equal although mtime changed" remembered? (B7) | **For the session only**, keyed by (path, length, mtime), so row, summary and startup reminder agree; one re-check per launch is accepted (phases 4, 7). Changed by the owner 2026-12-24: the proof is kept across launches |
| OD25 | Single-instance mutex scope? | **`Global\SavegameBunker.<user SID>`**, so a second session of the same user (fast user switching, RDP) is also refused; `UnauthorizedAccessException` counts as "already running" (phase 3) |

The status word ("backed up" vs. "protected") stays open for the design phase (phase 6); the
research recommends "backed up".

**OD16 clarified (owner, 2026-12-09):** "the game list at its centre" means the games are the
centre of the one main window, not that they must be a table: cards, a list with a detail panel,
or a summary above a list all qualify; a dashboard that hides the games behind a click does not.
The toolbar, the restore picker as a separate dialog and the v1 visual identity are not fixed. The
design brief (`phases/06-design/06-DESIGN-BRIEF.md`) asks for three variants, one of them a
wildcard bound only by the technical and safety limits.

## 7. Considered and rejected

- DI container, MediatR, CQRS layers: ceremony at ~10k lines and one maintainer; one explicit
  composition root reads better.
- Clean Architecture with 4–5 projects, and a separate `Platform.Windows` project: there is
  exactly one real boundary (WPF/Windows vs. domain), and two projects express it.
- Event + reducer state management, and a separate state machine beside the queue: one window
  with one queue whose current item is the state is enough (E1).
- A generic step executor shared by backup and restore: cancellation, progress and crash tests are
  uniform without it (D1, D3).
- A cross-process catalog lock and per-step journal updates: the single instance (OD14) and
  reading progress from the disk (D2) make both unnecessary.
- A journal for backup: staging, verification and a rename without overwrite already leave no
  partial archive.
- Value types for every kind of path: ceremony; only `GameId` and `ArchiveName` carry safety.
- Paired v1/v2 tests for every changed behaviour: one test tagged with its decision and skipped
  against `V1Driver` says the same.
- Porting v1's view-model tests: they pin v1's UI structure; their knowledge goes to the wiki and
  to new App tests where order is the behaviour (E4).
- Retyping proven leaf code in the name of a clean slate: slower and riskier than copying it
  under the new rules.
- Cross-AI plan review in every phase: reserved for the two phases where a wrong design is
  expensive.
- A fixed line limit per file: a review trigger instead; split by responsibility.
- A ZIP payload subfolder for the manifest's sake (OD12).
- Safety-copy ownership states (`None`/`CreatedHere`/`Reused`) with delete-on-decline: replaced by
  asking first (OD13); restore never deletes an archive.
- Backup and restore as two variants of one "copy files" engine: they share only the question
  "is there a readable archive that fully holds these saves?" (`EnsureBackup`); publishing a ZIP
  and replacing user data stay separate on purpose.
- Content-addressed deduplicating store (restic/borg style): breaks "open the backup in
  Explorer", the most important property of a backup tool for this audience.
- UI framework switch (WinUI 3, Avalonia, MAUI): WPF fits.
- Plugin system for game sources: build it when a second source exists.
- VSS (shadow copy) for locked files: needs elevation, which conflicts with "runs with no setup".
  Wishlist, opt-in only. Hashing is not a snapshot either; "close the game first" stays a
  documented limit.
- Incremental restructuring of v1: v1's shape would keep constraining the new design.
- Pure clean slate with prose knowledge only: a wiki cannot fail a build.
- High Contrast, screen-reader support and Alt access keys in v2.0: deferred by the owner as low
  priority; wishlist, first in the cut order.

## 8. External review (2026-12-07)

Three independent reviews of commit `99df6f6`, all with the verdict "ready after fixes" and no
challenge to an owner decision. Worked in:

- Phase 2 deleted `tests/`, which would have taken the acceptance suite with it; and "green after
  every phase" was impossible without a `V2Driver` and a pending state (§2.2 test status rule).
- v1 already hashes during backup and restore; C3 now claims only persistence, and the stale SPEC
  sentence is corrected.
- Restore journal: location, flushing, ownership (later simplified by OD14), a state table, no cleanup of unknown states,
  cancel without prompt, the v1 leftover scan, stated limits (D2), and three-way crash tests plus a
  fresh-process recovery drill (D3).
- Verification of a reused safety archive (C4); the ownership states proposed here were later
  replaced by asking first (OD13).
- Two-level comparison: metadata for status, full hashes for any skip (C2); cancel and progress
  for single-row hashing (C4, D4).
- Manifest validation, fail-closed for broken v2 archives, and the hand-restored `.savegamebunker/`
  folder (C1, OD12).
- The overlap rule applied again right before every backup and swap (F1).
- Archives must follow a change of backup root (F4, upgrade drill).
- Catalog write race between two copies (F3, later removed by the single instance, OD14) and the
  catalog resolution order (F2).
- Method-level API bans need analyzers with proven failing fixtures, not assembly-reference
  checks (A2, A3).
- `V1Driver` maps from result shape and filesystem state, not text (W2).
- New App tests where order is the behaviour, and a UI script that tracks current copy (E4, W4).
- `legacy/` kept until phase 5 (OD11 revised).
- Settings and file log moved to the app-shell phase (now phase 7); the line limit became a review trigger.

Not adopted: a ZIP payload subfolder (OD12), and audit of copied leaves against `CONCERNS.md`,
whose relevant bug was fixed after that analysis (R1).

A fourth external review (core design, 2026-12-07) proposed the walk result shared by every
action and the `EnsureBackup` result type; both are worked in (C2, C4, D1), together with asking
first (OD13) and recovery from folder presence (D2). It also surfaced a possible v1 defect: an
unreadable subfolder makes a save folder look empty, so restore skips the safety copy
(`ReparseFile.cs:44-76@v1.0.2`). v2 closes it by design (C2); v1 is not investigated (OD17).

A final simplification pass (2026-12-07) made the journal a write-once `RestorePlan`, replaced
per-step crash tests by call-index fault injection, dropped the separate state machine, the
archive kind (OD15) and the trial restore after a root change, and introduced the single instance
(OD14).

An edge-case pass (2026-12-07) added: swapping at a link's target (D5), manifest mtimes applied
after extraction (C1), Windows-style path uniqueness (C1), the "live + old + new" state and
catalog-independent recovery (D2), bounded retry on sharing violations (D5), the path-resolution
mechanism for the overlap rule (F1), empty directories (C1), and the documented limits of the
archive format and of downgrading to v1 (§5).

A UI pass (2026-12-07) added the design phase (phase 6, E5, OD16) with the findings from the
v1.0.2 screenshots; later phases were renumbered.

A completeness pass (2026-12-07) added: optional settings entries and `logLevel` (F2, G2), the
release safety net and catalog downgrade limit (G3), the cut order (§4), performance targets and
the portable-run note (§5), screen-reader support deferred with High Contrast, and OD17.

Open questions for phase-level reviews: phase 2 (are the contracts and the API bans complete?) and
phase 5 (does the recovery state table cover every observable state?).
