# Phase 4: Backup and status - Research

**Researched:** 2026-12-11
**Domain:** .NET 10 engine work in `SavegameBunker.Core`: filesystem walk, SHA-256 hashing, ZIP + JSON manifest, verified publish-by-rename, snapshot diff, legacy-archive reader, known-games scan, archive relocator
**Confidence:** HIGH for what the existing Core already gives (read this session); MEDIUM for the design choices below (they are recommendations the plan must confirm); LOW for the three items tagged `[ASSUMED]` that need a Windows run (cloud-file HResults, ZIP64 at 65,536 entries, `File.Copy` mtime on Linux)

<user_constraints>
## User Constraints (from CONTEXT.md)

No `04-CONTEXT.md` exists: the owner is unattended and no `/gsd-discuss-phase` ran. Per the coordinator, ROADMAP "Process" notes, REQUIREMENTS.md and the MILESTONE-CONTEXT §6 owner decisions are the locked decisions. Copied verbatim from `.planning/MILESTONE-CONTEXT.md` §6 (the five the ROADMAP names for this phase) and ROADMAP.md Phase 4 "Process" / "Cross-Phase Rules".

### Locked Decisions

| ID | Question | Decision |
|----|----------|----------|
| OD8 | Skip-if-unchanged: always, or a "back up anyway" override? | **Always skip; "Back up anyway" in the row menu** (C4) |
| OD12 | Reserved manifest path vs. a payload subfolder in the ZIP? | **Reserved path** `.savegamebunker/` with the game's files at the archive root; backup never packs that folder, restore never extracts it (C1). A payload subfolder would make every manual restore one level deeper for a collision no game is known to cause |
| OD15 | Keep an archive kind (`-pre-restore`) for new archives? | **No** (C1, C4): a safety copy is an ordinary backup; the restore result names it. v1 names stay readable |
| OD18 | OneDrive online-only files: may skip-if-unchanged treat equal metadata as equal? (B1) | **No.** Definitive equality stays SHA-256; online-only files are downloaded and hashed, with "Reading from OneDrive" progress and cancel (phase 4) |
| OD24 | Is "content equal although mtime changed" remembered? (B7) | **For the session only**, keyed by (path, length, mtime), so row, summary and startup reminder agree; one re-check per launch is accepted (phases 4, 7) |

ROADMAP Phase 4 Process (verbatim): "Build order: `Diff` and `WindowsPathComparer` tables (pure, Linux) → walker and hasher → store with legacy reader → writer and verifier → `EnsureBackup` → `StatusEngine` and `BackupNeed` → scan and relocator." / "Decisions: OD8, OD12, OD15, OD18, OD24. Tests changed by OD8 and OD12 are tagged and skipped against `V1Driver`. The CAT-03 pre-action check runs before every backup." / "Engine only: strings and the "Back up anyway" row-menu entry are Phase 7."

Tooling freeze (ROADMAP, owner 2026-12-10): "From Phase 3 on, no new guard, lint, gate, analyzer fixture or test about the test infrastructure is added. The one exception: a real defect that slipped through and that the new check would have caught; the plan names that defect." Behaviour tests, Core unit tests and wiki BHV entries are not tooling and are required.

### Claude's Discretion

The ROADMAP asks the plan to "Decide in the plan: time tolerance for v2 manifests on exFAT/FAT32 (status hint only; skip decisions use full content)". Everything else below (manifest schema, walker/hasher shape, store API, compression level, staging name, plan split) is open and researched here.

### Deferred Ideas (OUT OF SCOPE)

Strings and the "Back up anyway" row-menu entry (Phase 7); restore, journal, recovery (Phase 5); migration-offer UI (Phase 7, APP-08); `StatusKind` wording (Phase 6/7). Cut order: the copy offer (APP-08) moves first, but the relocator (BAK-15) stays in Phase 4. Owner declined cutting APP-09/APP-10/BAK-15 (2026-12-10).
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| BAK-01 | Manifest at `.savegamebunker/manifest.json`, files at archive root | Manifest schema, strict JSON, seam already writes the entry (`ArchivePayload.ManifestEntryName`) |
| BAK-02 | Manifest from packed bytes; changed-while-read noted | Seam hashes while packing and calls `BuildManifest(packed)`; needs a skipped-entries input and a post-pack re-stat |
| BAK-03 | Stage in destination, dispose, flush, rename without overwrite; stale staging swept | `CreateArchiveAsync` + `PublishNewAsync`; staging naming and sweep rule below |
| BAK-04 | Verifier reads every entry, SHA-256 vs manifest; legacy by names and lengths; `Corrupt` outcome | `ArchiveVerifier` design; .NET 10 does not check CRC-32 on read |
| BAK-05 | `.savegamebunker/` at save root never packed, named in a note | Walker excludes it; result needs a notes carrier (contract amendment) |
| BAK-06 | "Already backed up" by full SHA-256 equality with newest complete verified v2 archive | `Reused` algorithm, OD18 cost, corrupt-payload acceptance case |
| BAK-07 | "Back up anyway" forces new archive, never skips verification | `EnsureBackupOptions.ForBackupAnyway` already exists |
| BAK-08 | `-partial` named, unreadable listed, access denied never empty | Walker records `Unreadable`; seam must skip files that fail to open (finding F2) |
| BAK-09 | Status from one `Diff` by path/length/mtime, no file opened; legacy keeps v1 verdict; "not fully checked" | `StatusEngine`, `Diff.Compare` implementation, verdict precedence |
| BAK-10 | Proven-equal result remembered for the session, keyed (path, length, mtime) | `ProvenEqualCache` design |
| BAK-11 | Every v1 archive lists and restores through a legacy reader, no migration | `StoredArchive` listing type; contract gap for renamed `.zip` (finding F6) |
| BAK-12 | Shared-read archive open, bounded retry on sharing violations only; offline cloud differs from lock | Retry helper over `OpenSharedReadAsync`; HResult classifier |
| BAK-13 | Known-games scan on the v2 walker | `KnownGamesScanner` over `SnapshotWalker` |
| BAK-14 | `BackupNeed` counts newest `-partial` as needing a backup | Pure function; precedence below |
| BAK-15 | Relocator: per game, keep originals, verify each copy, never overwrite, idempotent | `ArchiveRelocator` design |
</phase_requirements>

## Summary

Phase 2 already fixed the contracts (`Snapshot`, `Diff` shape, `EnsureBackupResult`, `EnsureBackupOptions`, `ArchivePayload`, `IFileOperations`) and the seam already implements the hard I/O part: `PhysicalFileOperations.CreateArchiveAsync` writes a ZIP with `ZipArchive.CreateAsync`/`OpenAsync`, hashes with `IncrementalHash` while packing, reports cumulative bytes, and hands the packed lengths and SHA-256 to a `BuildManifest` callback, then writes `.savegamebunker/manifest.json` last. Phase 4 therefore builds *around* the seam: a metadata-only walker, a hasher, a manifest model, an archive store with a legacy reader, a verifier, `BackupEngine.EnsureBackup`, `StatusEngine`, a scanner and a relocator, then flips three driver slices (Backup, Status, Scan) from pending to live on `V2Driver`. The acceptance contracts for those slices are already written (about 134 test methods plus theory rows across `BackupContract`, `BackupLayoutContract`, `StatusContract`, `ScanContract` and the Backup/Status/Scan parts of `RobustnessContract`), so the plan's job is making the engine satisfy them, not authoring new black-box tests.

Seven findings change the plan compared with the ROADMAP text and must be decided in it (details in "Key Findings"): (F1) `IBackupEngine.EnsureBackupAsync(GameId, ...)` carries no catalog, no operation id and cannot express "save folder missing" versus "empty" or an informational note, all of which the acceptance contracts need; (F2) a metadata-only walk cannot see a locked or deny-ACL *file*, so `CreateArchiveAsync` must skip a source that fails to open and report it, or BHV-BACKUP-008/011 cannot pass; (F3) status for a legacy archive is v1's exact (no tolerance) mtime verdict, so `DiffOptions.LegacyMetadata` is not the legacy status path; (F4) a renamed `.zip` has no `ArchiveName`, so `BackupArchiveRef`/`RestoreRequest(GameId, ArchiveName)` cannot name it; (F5) definitive equality must hash *every* file once path set and lengths match (OD18), so reuse cost is a full read of the save set; (F6) the staging name must end in `.zip.tmp` and the sweep is safe only because OD1 makes the archive folder disjoint from any save folder; (F7) several new `ErrorCode`s need App `.resx` text because the coverage test fails without it.

**Primary recommendation:** Build in the ROADMAP order but in eight sequential plans (pure core, walker+hasher+seam amendments, store+legacy reader, writer+verifier, `EnsureBackup` create path, `EnsureBackup` reuse path, status, scan+relocator+exit), amend the `IBackupEngine` request shape and the seam's archive-creation callback in plans 01/02 before anything depends on them, and keep every mutation behind `IFileOperations`.

## Project Constraints (from CLAUDE.md)

- Exactly two shipped packages (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2); Core ships none. Phase 4 needs no new package (System.Text.Json, System.IO.Compression, System.Security.Cryptography are in-box). Test-only packages already present: xUnit (`xunit.v3.mtp-off` 4.0.4, `xunit.runner.visualstudio` 4.0.2) and `Microsoft.Extensions.TimeProvider.Testing` [VERIFIED: tests/*/…csproj via grep this session; ROADMAP/STATE for TimeProvider.Testing 10.11.1].
- Core has no Windows or WPF API; Core tests and the `V2Driver` suite must run on Linux. The `Acceptance` project does not reference App (Phase 3 decision), so it uses `PortablePathCanonicalizer`.
- Disk mutations only through `IFileOperations`; BannedApiAnalyzers enforce it. Reads that open a stream (`File.Open*`, `FileStream` ctor, `ZipFile.OpenRead`) are banned too, so every read of a save file or archive goes through `OpenSharedReadAsync` [VERIFIED: build/BannedSymbols.Mutations.txt header: "Anything that opens a file stream or handle of any kind is banned too, reads included"]. Read-only enumeration (`Directory.EnumerateFileSystemEntries`, `FileInfo`/`DirectoryInfo` getters, `File.GetAttributes`, `ResolveLinkTarget`, `ZipArchive` read members) is allowed [VERIFIED: build/ReadOnlyApis.txt].
- Wall-clock reads and delays only through `TimeProvider` (`DateTime.Now`, `Task.Delay(TimeSpan)`, `Stopwatch.*` banned in Core and App) [VERIFIED: build/BannedSymbols.Time.txt]. The ban does not apply to test projects.
- Services return typed results and `ErrorCode`s with parameters, never sentences; every `ErrorCode` needs an `[ErrorParameters]` attribute and an `Error_<Member>` string in App `Strings.resx` (plus `Strings.Designer.cs`), or `ResxCoverageTests` fails [VERIFIED: ErrorCode.cs remarks].
- No registry, no launching, no install detection. Everything written to disk is English (code, comments, wiki, `.planning/`).
- `SPEC.md` is revised in the phase that implements a decision, reasoning inline; the stale sentence "verification compares only entry names and uncompressed lengths, never a checksum" is corrected in this phase (MILESTONE-CONTEXT C3). `docs/DECISIONS.md` alongside.
- A behaviour change updates its test and its `BHV` wiki entry in the same commit; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes. A v1 test is never deleted without being ported.
- Classes `sealed` unless there is a reason; file-scoped namespaces; XML doc comments on public types explaining *why*.
- Tooling freeze (see above).
- Test host has no `SynchronizationContext`; `Progress<T>` reports arrive late, so tests assert settled state with `WaitForAsync` or use a synchronous `IProgress` double (CONT-07).

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Walk, hash, manifest, archive write/verify, diff, status verdict, scan, relocate | Core (`SavegameBunker.Core`) | — | Must run on Linux; no Windows API (ARCH-02) |
| Every filesystem mutation and every stream open | Core `IFileOperations` / `PhysicalFileOperations` | — | Ban lists force it; the fault wrapper counts calls |
| Windows path canonicalization of the save folder (link target, `subst`, 8.3) | App (`WindowsPathCanonicalizer`) behind Core `IPathCanonicalizer` | Core `PortablePathCanonicalizer` for tests | Already built in Phase 3; `LayoutChecker.RequireDisjointAsync` returns the resolved save folder the walker must use |
| Message text, "Already backed up - nothing changed since <time>", "Back up anyway" menu entry | App (Phase 7) | — | Core returns codes and data only |
| Driver adaptation (Core types to acceptance vocabulary) | `tests/SavegameBunker.Acceptance/V2/V2Driver.*.cs` | — | The only place Core types are mapped; contracts never see Core types |
| Session memory of proven-equal results (OD24) | Core (in-memory, owned by `EngineServices`) | App reads it through `StatusEngine` | Row, summary and startup reminder must agree, so one owner |
| Background status sweep scheduling | Core `OperationQueue` (`StatusSweep` kind) | App (Phase 7) | Queue exists; Phase 4 supplies the per-game check only |

## Standard Stack

### Core (all in-box, no package)

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| `System.IO.Compression` (`ZipArchive.CreateAsync`, `ZipArchiveEntry.OpenAsync`) | .NET 10.0.405 SDK installed here | ZIP write (seam) and read (verifier, store) | Async create/open exist on .NET 10 and the seam already uses them [VERIFIED: PhysicalFileOperations.cs `ZipArchive.CreateAsync(file, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken)`] |
| `System.Security.Cryptography.IncrementalHash` (SHA-256) | in-box | Hash while copying/reading, per-chunk cancellation and MB/s | Same measurement and recommendation as STACK.md §6 [CITED: .planning/research/STACK.md §6]; seam already uses it |
| `System.Text.Json` | in-box | Manifest read/write | Strict options reject unknown member, duplicate property, missing required, comments, trailing commas [CITED: STACK.md §4, measured there] |
| `TimeProvider` | in-box | Archive name time, `createdUtc`, retry delay, time zone for legacy name stamps | Banned alternatives; `FakeTimeProvider` in tests |
| Existing Core types | repo | `Snapshot`, `FileEntry`, `UnreadablePath`, `Diff` shell, `EnsureBackupResult`, `ArchiveName`, `ArchiveNameComparer`, `ArchiveEntryPath`, `WindowsPathComparer`, `ReparseRules`, `LayoutChecker`, `OperationProgress`, `ProgressThrottle`, `Cancellable`, `KnownGamesCatalog` | Phase 2/3 output; reuse, do not duplicate |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `xunit.v3.mtp-off` | 4.0.4 | Core.Tests and Acceptance | all new tests [VERIFIED: csproj grep] |
| `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | `FakeTimeProvider` for Core tests (DST, createdUtc, retry delay) | Core.Tests; the Acceptance driver keeps `TimeProvider.System` (see F8) |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `ZipArchive` hand-rolled reader | SharpZipLib / DotNetZip | Forbidden: third shipped package |
| Source-generated JSON context | reflection `JsonSerializer` | Trimming is off, either works; the source-generated context makes the schema a reviewable type. Recommend the context (STACK.md §4); the smoke host note in 03-01 (file-based apps disable reflection JSON) is irrelevant to the shipped app |
| Manifest sorted by `createdUtc` for listing | sort by `ArchiveNameComparer` | Listing 100 archives by reading 100 manifests is too slow; list by name, read manifests only for baseline selection (F4) |

**Installation:** none. **Version verification:** `dotnet --version` returned `10.0.405`; `global.json` pins `10.0.400` with `rollForward: latestFeature` [VERIFIED: tool output]. No registry lookups apply because no package is added.

## Package Legitimacy Audit

No external package is installed by this phase (in-box libraries only; test-only packages already present). `gsd-tools query package-legitimacy check` was not run because there is nothing to check.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| (none) | — | — | — | — | — | — |

**Packages removed due to [SLOP] verdict:** none
**Packages flagged as suspicious [SUS]:** none

## Architecture Patterns

### System Architecture Diagram

```
 Backup button / bulk / restore safety copy (App, Phase 7)        Status sweep (App, Phase 7)
              |                                                            |
              v                                                            v
  BackupEngine.EnsureBackup(request)                           StatusEngine.Check(catalog, game)
   1 resolve template -> Failed(Path*)                          1 resolve template -> NoSaveData/PathError
   2 LayoutChecker.RequireDisjointAsync (CAT-03)                2 root reachable? -> BackupFolderNotAvailable
        -> Failed(Layout*) ; returns resolved save root         3 SnapshotWalker.Walk (metadata only, never opens)
   3 SweepStaging(<root>/<id>/*.zip.tmp)  [DeleteFile x n]      4 ArchiveStore.Newest(...) -> newest archive(s)
   4 SnapshotWalker.Walk (metadata, never opens a file)         5 baseline = newest COMPLETE v2 manifest, else legacy
   5 IsProvablyEmpty -> NothingToProtect(reason)                6 v2: ProvenEqualCache hit? else Diff(Metadata)
      nothing readable but Unreadable -> Failed(AllUnreadable)       legacy: LegacyComparer (v1 rules, exact)
   6 AllowReuse && no Unreadable:                               7 StatusVerdict (Changed / NotFullyChecked /
        base = Store.NewestCompleteV2                              LastBackupPartial / UpToDate / NeverBackedUp)
        lengths+paths differ -> not equal (no hashing)                          |
        else Hasher.FillAsync(ALL files) [progress, MB/s]                       v
        Diff(Content) equal && Verifier.Verify(base) -> Reused          BackupNeed(verdict) -> bulk targets
        (corrupt payload falls through, never reused)
   7 CreateDirectory(<root>/<id>); ArchiveWriter -> IFileOperations.CreateArchiveAsync(staging)
        hashes while packing; skipped sources -> manifest.skipped; BuildManifest(packed, skipped)
   8 Verifier.Verify(staging)  -> Failed(VerificationFailed) + delete staging
   9 name = ArchiveName.ForBackup(Clock.GetLocalNow(), kind) AFTER verify; PublishNewAsync; collision ladder -N
  10 Created | Partial(unreadable)                 all failures and cancel -> Failed / Cancelled, staging deleted

 ArchiveStore (list, parse, legacy reader, newest selection, delete, root reachable)  <-- used by 6, 8, 4, relocator
 SnapshotWalker  <-- also KnownGamesScanner (hit = readable file present) and ComputeSaveDataSize
 ArchiveRelocator: for each game: list old -> CopyNew to .guid.zip.tmp -> Verify -> PublishNew -> list new
```

### Recommended Project Structure

```
src/SavegameBunker.Core/
├── Backup/
│   ├── Snapshot.cs, Diff.cs, EnsureBackupResult.cs, IBackupEngine.cs   (exist; Diff gets its logic, others amended)
│   ├── SnapshotWalker.cs        # metadata-only walk, link rules, unreadable recording
│   ├── Hasher.cs                # Fill(snapshot, only, progress, ct) -> new Snapshot with hashes
│   ├── Manifest.cs              # record + strict JSON + ToSnapshot(); version probe
│   ├── ArchiveStore.cs          # list, parse, legacy reader, newest selection, delete, reachability, staging sweep
│   ├── StoredArchive.cs         # listing entry (renamed .zip safe)
│   ├── ArchiveWriter.cs, ArchiveVerifier.cs
│   ├── BackupEngine.cs          # EnsureBackup
│   ├── StatusEngine.cs, StatusVerdict.cs, LegacyComparer.cs, BackupNeed.cs, ProvenEqualCache.cs
│   ├── ArchiveRelocator.cs
│   └── UnreadableClassifier.cs  # exception -> UnreadableReason (HResult sets)
├── Scan/KnownGamesScanner.cs
└── Domain/ArchiveInstant.cs     # name stamp -> instant with DST rule, via TimeProvider.LocalTimeZone
tests/SavegameBunker.Core.Tests/Backup/…      # unit, Linux
tests/SavegameBunker.Acceptance/V2/V2Driver.{Backup,Status,Scan}.cs   # flip pending -> live
```

### Pattern 1: Walk records facts, consumers decide (C2)
**What:** `SnapshotWalker.WalkAsync(root, ct)` returns `Snapshot` with `FileEntry(rel, length, lastWriteUtc, null)`, empty directories and `Unreadable`. It never opens a file (so status never hydrates cloud placeholders). Hashes come from `Hasher`. **When:** every action.
**Rules to copy from v1 / existing leaves:** reparse files and folders are skipped as links via `ReparseRules.IsFileLink`/`IsDirectoryLink` (OneDrive placeholders are content); a throw while listing a directory records `UnreadablePath` for that directory and continues; an unreadable root records `"."`; the top-level `.savegamebunker` entry is excluded and reported as a note; relative paths use `/`; a path rejected by `ArchiveEntryPath.Validate` is recorded unreadable (`Other`), never silently dropped, and a second path that collides under `WindowsPathComparer` is recorded unreadable instead of letting `Snapshot.Create` throw. Enumerate with `AttributesToSkip = 0` as `DeleteTree` does. [VERIFIED: ReparseRules.cs, Snapshot.cs, PhysicalFileOperations.cs read this session]
**Root:** the walker takes the already-resolved folder from `LayoutChecker.RequireDisjointAsync` (it returns the canonical save path), so a save folder that is itself a link is walked at its target (D5) and `Snapshot.Root` is that target.

### Pattern 2: Seam does the I/O, engine owns the meaning
`BuildManifest` runs inside the seam call with what was actually packed. The manifest records the walk's `lastWriteUtc` (pre-read stat) and the packed `length` + `sha256`. A file is "changed while read" when the packed length differs from the walk length or a re-stat after the call shows a different length or mtime; it is listed in the manifest (`changedWhileRead`) and the archive is still `Created` (the bytes it holds are consistent with its own manifest, which is what the verifier checks). SPEC states a hash does not make a consistent snapshot if the game writes mid-backup (MILESTONE-CONTEXT §5).

### Pattern 3: Newest is decided in two steps
List by `ArchiveNameComparer` (cheap, name only). For the *baseline* read manifests newest-name-first until the first complete v2 archive, then use its `createdUtc`. `createdUtc` (from `TimeProvider.GetUtcNow()`) is the instant for v2; a legacy archive's instant is its name stamp interpreted in `TimeProvider.LocalTimeZone` with an ambiguous (DST fall-back) stamp resolved to the earlier instant [CITED: ROADMAP Phase 4 Process]. A renamed legacy `.zip` falls back to file `LastWriteTimeUtc` (BHV-BACKUP-027).

### Anti-Patterns to Avoid
- **Merging the decision hash pass and the pack hash pass.** The manifest must describe packed bytes; a file can change between passes [CITED: ARCHITECTURE.md §5.2 note]. Reuse never reaches the second pass.
- **Treating `Diff(Metadata)` equal as proof.** OD18/C2: equal metadata is a hint; only `Content` equality skips a write.
- **Calling `Directory.Exists` to decide "missing".** Phase 3 walks ancestors by error code; the walker decides missing by `DirectoryNotFoundException`/`FileNotFoundException` on the root listing, and `UnauthorizedAccessException`/other `IOException` is `Unreadable("." )`, never missing or empty.
- **Throwing across the engine boundary.** Every failure and cancel is a result case (`Cancellable` helper exists from Phase 2).
- **Creating `<root>/<id>` before there is something to write** (BHV-BACKUP-021: repeated aborts leave the backup root untouched).
- **Sorting archives by string.** Use `ArchiveNameComparer`.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| ZIP create/extract | own ZIP writer, `ZipFile.CreateFromDirectory`, `ExtractToDirectory` | `IFileOperations.CreateArchiveAsync` / `ExtractArchiveAsync`, `ZipArchive.CreateAsync(Read)` for reading | Ban lists; seam already hashes while packing |
| Entry-name rules | new validator | `ArchiveEntryPath.Validate` + `ZipName` | One rule for backup and restore (CONT-03) |
| Path keys/equality | `OrdinalIgnoreCase` | `WindowsPathComparer.Instance`, `IsSameOrInside` | NFC then case-insensitive; Linux ordinal is a trap |
| Archive names and order | string compare/regex | `ArchiveName.Parse/ForBackup/WithSequence`, `ArchiveNameComparer` | Culture-safe digits, numeric `-N` order |
| Overlap check | own path logic | `LayoutChecker.RequireDisjointAsync` | CAT-03/04 tri-state, time limit |
| Retry delay | `Thread.Sleep`, `Task.Delay(ms)` | `Task.Delay(span, TimeProvider, ct)` | Ban list; fake clock in tests |
| Progress throttling | own timer | `ProgressThrottle` (producer-side) | Exists, forwards under lock |
| Cancellation to outcome | try/catch per method | `Cancellable` helper | Cleanup under `CancellationToken.None` |
| Game id safety | string checks | `GameId.Create` | Folder-name guarantee |
| Link detection | attribute check alone | `ReparseRules` | OneDrive placeholders are reparse-flagged content |
| Hash rendering | `BitConverter` | `Convert.ToHexStringLower` | Lowercase hex used by `PackedEntry` |
| JSON dialect | hand parser | `System.Text.Json` Strict options | Fail-closed manifest |

**Key insight:** almost every risky primitive already exists behind a tested seam; the phase's risk is in wiring and ordering (reuse decision, verify-before-publish, name after verify), not in new primitives.

## Key Findings (decisions the plan must take)

### F1. `IBackupEngine.EnsureBackupAsync(GameId, options, progress, ct)` is too thin
[VERIFIED: IBackupEngine.cs read this session; nothing else in `src/` or `tests/` implements or calls `IBackupEngine`, so changing it is cheap now.]
Needed by the acceptance contracts and ARCHITECTURE §5.2 step 1: the game's save-dir template, the backup root template, the catalog path (relative root resolves beside the catalog), every game (archive folders enter the overlap check) and the operation id (`OperationProgress.Id`). Recommendation: one request record `EnsureBackupRequest(CatalogLoad Catalog, GameId Game, EnsureBackupOptions Options, OperationId Operation)`; `CatalogLoad` already carries `Path`, `Data` (`BackupRootTemplate`, `Games`) and `Layout`. Also amend the result union (still through factories, Phase 2 contract tests updated in the same plan):
- `NothingToProtect(NothingToProtectReason)` with `SaveFolderMissing | SaveFolderEmpty`: BHV-BACKUP-005 expects `SaveFolderMissing`, 014 expects `SaveFolderEmpty` [VERIFIED: BackupContract.cs lines for 005/014 and `BackupFailureCode` enum in IBackupDriver.cs]. The driver maps NothingToProtect to `OutcomeKind.Failed` + that code for the Backup button (v1 parity); the restore gate keeps treating it as "continue".
- `Notes` (`IReadOnlyList<BackupNote>`, e.g. `ReservedFolderSkipped`) on `Created`, `Partial` and `Reused` for BAK-05.
- New `ErrorCode`s (each with `[ErrorParameters]` and an `Error_<Member>` resx string, F7): `BackupRootUnavailable(path)`, `SaveFolderUnreadable(path)` (root cannot be listed; BHV-BACKUP-016 expects `SaveFolderUnreadable` while 011 "every file locked" expects `AllFilesUnreadable`, which maps from the existing `AllUnreadable`), `VerificationFailed(archive)`, `ArchiveCorrupt(path)` / `ArchiveManifestInvalid(path)` for the verifier and store, `RenameLimitReached(folder)` (v1's 100-name ladder, BHV-BACKUP-022), `WriteFailed(path)` (disk full and other I/O; `Detail` carries exception text). Path-resolution failures reuse the existing `Path*` codes (driver maps to `PathUnresolvable`, `Subject` = display name).

### F2. A metadata-only walk cannot see a locked or deny-ACL file
The walk must never open files (BAK-09, no hydration), but `File` stat works on a locked file and on a file whose ACL denies read; only the open fails. v1 found these at pack time. So `CreateArchiveAsync` must tolerate a source that fails to open and report it, or BHV-BACKUP-008 (locked file, partial) and 011 (every file locked, nothing written) cannot pass. `PackAsync` already opens the source *before* `CreateEntry`, so skipping leaves no half entry [VERIFIED: PhysicalFileOperations.cs `PackAsync`]. Amend the seam: catch `IOException`/`UnauthorizedAccessException` from the *source open only*, classify with `UnreadableClassifier`, add to a skipped list, and change the callback to `BuildManifest(IReadOnlyList<PackedEntry> packed, IReadOnlyList<SkippedEntry> skipped)`. Zero packed entries with skipped entries: the engine must not publish (`Failed(AllUnreadable)`); the seam call still produces a staging file, so the engine deletes it. A failure *after* the entry was created (mid-read I/O error) stays a whole-call failure: `Failed(WriteFailed)`, staging deleted, documented as an accepted limit (rare; share mode already tolerates writers).

### F3. Legacy status is v1's exact mtime rule, not `DiffOptions.LegacyMetadata`
`StatusContract` BHV-STATUS-002..018 is a pure truth table over `Compare(SaveSnapshot, reachable, ArchiveInfo[], restoredHint)` and asserts "backup one tick earlier returns SavesChangedSinceBackup" (no tolerance), plus the restored-archive hint (BHV-STATUS-015/016) [VERIFIED: IStatusDriver.cs; wiki concepts/wall-clock-comparison.md rules 1-8]. REQUIREMENTS BAK-09 says legacy keeps v1's mtime verdict. Therefore implement `LegacyComparer` (the eight v1 rules, pure) and use it whenever the baseline is a legacy archive; `Diff` is used only against v2 manifests. `DiffOptions.LegacyMetadata` (2 s) stays as a Phase 2 contract preset, unused in production unless the plan finds a caller; do not delete it (a Core test pins it, SnapshotTests.cs:129-130). Baseline rule: if any complete v2 archive exists, the newest complete v2 manifest is the baseline; otherwise the legacy verdict applies "until the first v2 backup exists" [CITED: MILESTONE-CONTEXT C2].

### F4. Renamed `.zip` has no `ArchiveName`
`ArchiveName.Parse` returns null for any name outside the app's shape, but v1 listed every `.zip` and fell back to file write time (BHV-BACKUP-027, wiki archive-naming "Reading a name back"). `BackupArchiveRef(GameId, ArchiveName, FullPath)` and Phase 5's `RestoreRequest(GameId, ArchiveName)` cannot express such an archive, yet BAK-11 requires restoring it. Recommendation: Phase 4 introduces `StoredArchive(GameId, string FileName, string FullPath, ArchiveName? Name, DateTimeOffset Instant, ArchiveKind Kind, bool IsLegacySafetyCopy, long SizeBytes, bool HasManifest)`; `BackupArchiveRef` stays for archives this phase writes (always parsed names). Record in the plan that Phase 5 must change `RestoreRequest` to take a `StoredArchive` (or its path); do not change Phase 5's file now.

### F5. Definitive equality reads every byte
Equal path set and equal lengths do not prove equal content (OD18). So reuse hashes **all** live files, with early exit on the first differing hash; any added/removed path or length difference proves "changed" with zero reads. ARCHITECTURE §5.2 says "hash only candidates whose metadata already matches"; that is incorrect for files whose metadata differs only in mtime and loose for files whose metadata matches. Use: Added/Removed/length-Modified → definitely changed, stop; otherwise hash everything (progress phase `Hashing`, MB/s derived by the consumer) and compare. This is the cost OD18 accepts; no further optimization is permitted. Before returning `Reused`, `ArchiveVerifier.Verify(base)` re-reads the archive payload and checks each entry hash against its manifest (acceptance criterion 1: a corrupt payload with a matching manifest is never reused and never a safety copy). Order matters for cost: hash live files first (cheap to abort), verify the archive second.

### F6. Staging naming and the sweep
Tests seed `2020-01-01_000000.zip.tmp` and `2026-07-25_143013.zip.tmp` and require removal/non-listing [VERIFIED: BackupContract.cs lines 383, 545]. Use `.{guid:N}.zip.tmp` in `<root>/<id>` for the writer and the relocator. The sweep deletes every `*.zip.tmp` in the game's archive folder at the start of `EnsureBackup` (one `DeleteFileAsync` per file, counted). It is safe to delete any `*.zip.tmp` there because OD1 makes an archive folder disjoint from every save folder, so v1's "a game's own `.autosave.zip.tmp`" case cannot occur; the single-instance guard (OD14) means no other process owns a live staging file. Listing never returns `.tmp`.

### F7. New error codes force resx text
`ResxCoverageTests` fails on an `ErrorCode` member without an `Error_<Member>` string and on a text whose format items do not match the declared parameters [VERIFIED: ErrorCode.cs remarks; Phase 3 did the same in 03-01]. The plan must add English placeholder strings to `src/SavegameBunker.App/Properties/Strings.resx` and `Strings.Designer.cs` for every new code. Phase 7 owns the final wording. This is not tooling.

### F8. Driver clock
`V2Driver` currently builds the engine with `TimeProvider.System` and `PhysicalFileOperations(TimeProvider.System)` [VERIFIED: V2Driver.cs]. `NextBackupMomentAsync` (currently pending) must return once the next archive gets a different name. Recommendation: keep the system clock in the Acceptance driver and wait for the local wall-clock second to change (the test project may use `Task.Delay`; the ban lists apply only to Core and App); Core.Tests use `FakeTimeProvider` for deterministic naming, collision and DST cases. A shared fake clock would also freeze `BoundedCanonicalizer.WaitAsync` and the lock-retry delay unless advanced. BHV-BACKUP-002 compares `TakenAt` to `DateTime.Now ± 1 s`, which a fake clock seeded at real now would also satisfy, but the system clock is the lower-risk option.

### F9. Time tolerance for v2 manifests (the ROADMAP's explicit "decide in the plan")
Recommendation: **exact comparison (tolerance 0) for v2 manifests**, with `DiffOptions.ManifestMetadata = new(DiffLevel.Metadata, TimeSpan.Zero)`. Reasoning: the error directions differ. A 2 s tolerance can report a same-length edit within 2 s of the backup as "up to date" (a false safe signal, the one thing the milestone exists to prevent); exact comparison can report "changed" on a FAT32/exFAT live volume after a cross-volume restore rounded times, which is a false alarm that one "Already backed up" press resolves and OD24 then remembers for the session. Restore (Phase 5) sets mtimes from the manifest, so the common NTFS case is exact. Mark `[ASSUMED]` until the owner confirms; the mechanism (one preset) makes the alternative a one-line change.

### F10. Encoding of entry names
Docs [CITED: learn.microsoft.com ZipArchive constructors page, fetched this session]: with `entryNameEncoding` null, a write of ASCII-only names sets no language-encoding flag and uses the system default code page, non-ASCII sets the flag and UTF-8; with a UTF-8 encoding specified, the flag is set. On read with null, a name without the flag is decoded with the system default code page. The seam passes `null` for both create and read [VERIFIED: PhysicalFileOperations.cs]. Recommendation: pass `new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)` explicitly in the seam's create and in every read in the store, verifier and relocator, so names never depend on the machine's code page. ASCII names are identical in both encodings, so v1 archives read the same. Test: a name with non-ASCII BMP and a surrogate pair round-trips through backup, list and verify, and a raw parse of the local headers confirms bit 11 set. The "docs conflict" in the ROADMAP is the best-practices page versus this constructor page; the constructor page quoted above is unambiguous, so test once and record the result in the wiki source page.

### F11. Compression level
The seam uses `CompressionLevel.Optimal` for files and the manifest and `NoCompression` for empty-directory entries [VERIFIED]. Measure `Optimal` versus `Fastest` on two or three real save sets (size, wall time of pack plus verify) and record the table in a wiki page; keep `Optimal` unless `Fastest` is at least about 2x faster for under ~15 % larger archives on a representative set (this threshold is a recommendation `[ASSUMED]`). If it changes, add a field to `ArchivePayload` rather than a constant in the seam.

### F12. 65,536-entry fixture
Success criterion 1 names it. Generate in a temp folder at test time (tiny files), never commit. `ZipArchive` Zip64 support for more than 65,535 entries should hold, and the manifest is built in memory by the callback `[ASSUMED: Zip64 end-of-central-directory written automatically; the fixture test is the proof]`. Budget its run time on both CI legs; if it exceeds roughly 60 s, run it on the Windows leg only with a `platform:` skip reason on the other, which the skip gate allows.

### F13. Retry on sharing violation for archives (BAK-12)
Add a Core helper over `IFileOperations.OpenSharedReadAsync` (no seam change) that retries only when the thrown `IOException.HResult` is in `PhysicalFileOperations.TransientLockHResults` (0x80070020, 0x80070021), up to `MaxAttempts` with `RetryDelay` on the injected `TimeProvider` [VERIFIED: constants in PhysicalFileOperations.cs; `Task.Delay(span, TimeProvider, ct)` is the allowed form]. Apply it to archive opens (store, verifier, relocator) and **not** to live save files in the pack loop, where a permanent lock must become a skipped path immediately (a 100-file locked tree would otherwise wait 100 x 800 ms). Cloud: classify HResult `0x8007016A` as `CloudUnavailable` (the community lookup lists it as ERROR_CLOUD_FILE_PROVIDER_NOT_RUNNING) [CITED: windows-hexerror.linestarve.com/0x8007016A, community source]; the other `ERROR_CLOUD_FILE_*` values were not confirmed (the Microsoft 0-499 page fetched this session does not list them). Tag the whole cloud set `[ASSUMED]`, fetch the 1000-1299/6000-8199 pages or record observed HResults on a machine with an offline OneDrive before fixing the set, and until then classify every unrecognised open failure as `Other` (still partial, never "empty").

### F14. OneDrive and progress
Opening an online-only placeholder downloads it. Reuse hashing and the pack loop both open files, so both hydrate (OD18, accepted). Progress: `Hashing` phase reports cumulative bytes with `BytesTotal` = sum of lengths of the files to hash; `Packing` reports the seam's cumulative source bytes. The driver forwards **only `Packing` reports** as `IProgress<long>` because BHV-BACKUP-110 requires the last report to equal `ComputeSaveDataSize` and reports to be monotonic [VERIFIED: BackupLayoutContract BHV-BACKUP-110]. Use one `ProgressThrottle` per operation, `IsFinal` set by the producer.

### F15. Contracts that stay as they are
`EnsureBackupOptions` presets, `RestoreGate`, `Snapshot.IsProvablyEmpty`, the six-case union and `Match` stay. `ArchiveName.ForBackup(localNow, kind)` + `WithSequence(n)` supply names; the collision limit is the plan's to own (ArchiveName remarks): keep v1's bare name plus `-1`..`-100`, fail with `RenameLimitReached` on the 101st.

## Common Pitfalls

### Pitfall 1: Hash-then-pack on a changing file
**What goes wrong:** manifest hashes from the decision pass describe bytes the archive does not hold. **Why:** merging passes. **Avoid:** manifest only from `PackedEntry`; the decision pass hashes are never written. **Warning sign:** a stale-walk test (file rewritten between walk and pack) where manifest length differs from the walk length without a `changedWhileRead` note.

### Pitfall 2: Verification that re-derives its expectation from the same walk
**What goes wrong:** the check cannot fail (wiki pitfall verification-must-be-independent, case torn-file). **Avoid:** verifier compares archive bytes against the *manifest*, never against a fresh walk; legacy archives against entry names and lengths only (BAK-04), and the SPEC states that a legacy archive's hash is not available.

### Pitfall 3: .NET does not validate CRC-32 on read
[CITED: wiki sources/dotnet-zip-and-file-apis.md, from the milestone research; not re-fetched this session.] A flipped bit in a deflate stream can decode without an exception. The SHA-256 check is the integrity check; truncated or malformed streams throw `InvalidDataException`, which maps to `Corrupt`, never a crash. Test with a hand-corrupted byte in the middle of a stored (uncompressed) entry and with a truncated file.

### Pitfall 4: Name after verify, not before
BHV-BACKUP-023: take `GetLocalNow()` after write and verify, then `PublishNewAsync`. On `IOException` because the name exists, step to `WithSequence(n)`; any other `IOException` is `WriteFailed`, not folded into the ladder (wiki archive-naming "Collisions").

### Pitfall 5: `Snapshot.Create` throws on two paths that collide under `WindowsPathComparer`
On Linux two files differing only in case are legal and would throw `ArgumentException` out of the walker. Record the second as unreadable.

### Pitfall 6: Access denied read as empty
`IsProvablyEmpty` already handles the model; the walker must record the *directory* as unreadable when its listing throws, and `"."` when the root listing throws (BHV-STATUS-031, BHV-BACKUP-016, success criterion 4).

### Pitfall 7: Permanent `-partial` loop
A game with a permanently unreadable file always has a newest `-partial`, so "Back up all changed" writes a new partial every run. This is v1's behaviour (`LastBackupPartial` needs backup) and BAK-14 requires it; record it in the wiki so Phase 7 can say so in its copy rather than treat it as a bug.

### Pitfall 8: DST ambiguity in legacy names
A fall-back hour makes two stamps identical. Resolve to the earlier instant: `GetAmbiguousTimeOffsets` and take the larger offset (earlier UTC); a stamp inside the spring-forward gap is invalid, so advance by the gap. Use `TimeProvider.LocalTimeZone` so `FakeTimeProvider.SetLocalTimeZone` makes it testable on Linux `[ASSUMED: LocalTimeZone/SetLocalTimeZone behave as documented; one Core test proves it]`.

### Pitfall 9: Disposing a Create-mode ZipArchive after cancellation
`await using` still writes a central directory to the staging file. Harmless because the engine deletes staging under `CancellationToken.None`, but a test must assert that no `.tmp` and no archive remain after a cancel at each stage.

### Pitfall 10: `File.Copy` and mtime on Linux
The relocator keeps an unparsable (renamed) legacy archive ordered by its file write time, so the copy must preserve it. Windows `CopyFile` preserves it; Linux behaviour `[ASSUMED]`. Test the order on the Windows leg; on Linux compare only parsed names.

## Code Examples

### Manifest shape (recommended; field names are a plan decision)
```jsonc
// .savegamebunker/manifest.json - strict, UTF-8 without BOM, machine-written
{
  "format": "savegamebunker-archive",
  "version": 1,
  "gameId": "test-game",
  "saveDirTemplate": "%DOCUMENTS%/My Games/Test",
  "createdUtc": "2026-12-11T10:00:01.5+00:00",   // never truncated (STACK.md §4)
  "complete": true,
  "skipped": [ { "path": "slot2/locked.dat", "reason": "SharingViolation" } ],
  "notes": [ "ReservedFolderSkipped" ],
  "files": [ { "path": "save.dat", "length": 7, "lastWriteUtc": "...", "sha256": "ab12...", "changedWhileRead": false } ],
  "emptyDirectories": [ "empty/sub" ]
}
```
Read: probe `format` and `version` with `JsonDocument` first, then strict-parse the matching type, so a future version reads "unsupported", not "malformed" [CITED: STACK.md §4]. A manifest larger than a fixed ceiling (suggest 64 MiB, about 400k entries) or with any path that `ArchiveEntryPath.Validate` refuses, or duplicate paths under `WindowsPathComparer`, is malformed. An archive that has the reserved entry but a bad manifest is `Corrupt`/`ManifestInvalid`, never a legacy archive (C1).

### Skip-on-unreadable in the seam (shape of the amendment)
```csharp
// PackAsync: open source first (no entry exists yet), so a failed open leaves the ZIP untouched.
Stream source;
try { source = await OpenSharedReadAsync(entry.SourcePath, cancellationToken).ConfigureAwait(false); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    return PackOutcome.Skipped(new SkippedEntry(entry.EntryPath, UnreadableClassifier.Classify(ex)));
}
```

### Legacy instant with the DST rule
```csharp
// stamp is Unspecified local wall clock from the name; zone comes from TimeProvider.LocalTimeZone.
static DateTimeOffset ToInstant(DateTime stamp, TimeZoneInfo zone)
{
    if (zone.IsInvalidTime(stamp)) { stamp = stamp.AddHours(1); }            // spring-forward gap
    TimeSpan offset = zone.IsAmbiguousTime(stamp)
        ? zone.GetAmbiguousTimeOffsets(stamp).Max()                          // larger offset = earlier UTC instant
        : zone.GetUtcOffset(stamp);
    return new DateTimeOffset(stamp, offset);
}
```

### Reuse decision (order is load-bearing)
```csharp
// 1 metadata Diff against the newest complete v2 manifest: Added/Removed/length-Modified => changed, no reads.
// 2 otherwise hash ALL live files (early exit on first mismatch) with Hashing progress.
// 3 Diff(Content) equal => Verifier.Verify(base) (full payload re-read, hashes vs manifest).
// 4 verified => Reused(base) and ProvenEqualCache.Remember(game, base, metadataSignature(live)).
// any failure at 1-3 falls through to the writer; a corrupt base is never reused.
```

## Runtime State Inventory

Not a rename/refactor/migration phase. The relocator copies user archives but renames nothing. Stored data created by this phase: archives (user folder), no database, no OS registration, no new secret or env var, no build artifact. Nothing to inventory.

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| v1: verify against a fresh walk, kind in file name, mtime verdict | v2: manifest from packed bytes, verify against manifest, `Diff` of two snapshots | Phase 4 | Persisted hashes allow later verification and skip-if-unchanged |
| `Task.Run` around `ZipFile.CreateFromDirectory` (CLAUDE.md wording, stale) | `ZipArchive.CreateAsync` / `OpenAsync` with tokens | .NET 10 | Entry-level cancellation; already in the seam |
| v1 sorted archive path as a string | `ArchiveNameComparer` numeric `-N` | Phase 2 | "Newest" can differ from v1 in a mixed folder (documented) |

**Deprecated/outdated:** the SPEC sentence "never a checksum" (corrected this phase); `ArchiveWalkRules`-style exclusion of the backup folder (OD1 removed the need).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | Exact (tolerance 0) manifest mtime comparison is the right default (F9) | Key Findings F9 | More false "changed" on FAT32/exFAT; one-line preset change; owner should confirm |
| A2 | `Fastest` is chosen only if it is about 2x faster for under about 15 % larger archives (F11) | F11 | Wrong default compression; measurement task settles it |
| A3 | Cloud-file `ERROR_CLOUD_FILE_*` HResults beyond 0x8007016A are unconfirmed (F13) | F13 | Offline provider reported as `Other` instead of `CloudUnavailable`; still partial, never empty |
| A4 | ZipArchive writes Zip64 automatically beyond 65,535 entries (F12) | F12 | 65,536-entry test fails; would need a seam change |
| A5 | `File.Copy` preserves last-write time on Linux (Pitfall 10) | Pitfalls | Ordering test only on Windows leg |
| A6 | `TimeProvider.LocalTimeZone`/`SetLocalTimeZone` drive DST tests as documented (Pitfall 8) | Pitfalls | Use `TimeZoneInfo` injected another way |
| A7 | A scan hit requires at least one readable file (an unreadable-only folder is not offered) | Open Questions | Scan misses a game whose saves are all unreadable; the v1 contract tests do not cover it |
| A8 | `NotFullyChecked` counts as needing a backup in `BackupNeed` | Open Questions | Bulk backup skips a game that is not provably protected |
| A9 | Phase 7 may adopt `EnsureBackupRequest` without friction because no code uses `IBackupEngine` yet | F1 | Fake-engine work in Phase 7 would need rework (low: nothing implements it) |
| A10 | Exact count of `_V2` results that flip (about 134 methods plus theory rows) | Summary | The gate prints the real figure; plan records it |

## Open Questions

1. **Does `NotFullyChecked` need a backup (BackupNeed)?** Known: BAK-14 names only newest `-partial`. Unclear: unreadable live paths with a complete newest archive. Recommendation: yes (never claim protection over unread data); a backup will write `-partial` or `Failed(AllUnreadable)`, matching v1's partial behaviour.
2. **Scan hit for an unreadable-only folder.** Recommendation: not offered (A7), but surface nothing silently: add it to no list. Plan decides; low impact.
3. **Where the catalog context for status comes from.** Same `CatalogLoad` as `EnsureBackupRequest` (F1); `StatusEngine.Check(CatalogLoad, GameId, ...)`.
4. **`ProvenEqualCache` key.** Recommendation: `(game id, baseline archive full path + length + mtime, per-live-file (path, length, mtimeTicks))`; a newer archive changes the key so stale proofs never apply. In memory, per `EngineServices`, thread-safe.
5. **Should the baseline manifest be cached across sweeps?** ARCHITECTURE §5.3 says only if the 100-game target fails. Reading one manifest per game per sweep opens 100 ZIP central directories. Cheap to add a `(path, length, mtime) -> Manifest` cache; recommend adding it in plan 07 because Phase 7 cannot measure until it runs.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK | build/test | ✓ | 10.0.405 | — |
| PowerShell 7 (`pwsh`) | skip gate, wiki lint, Linux leg script | ✓ | 7.7.1 | — |
| Docker | `scripts/test-linux-leg.ps1` (Linux leg in SDK container) | ✓ client present; daemon status not confirmed (`docker info` printed only the client header) | 29.10.1 | CI `ubuntu-latest` runs the leg |
| Windows 11 host | App tests, V1 suite, ACL/junction/lock fixtures | ✓ (this machine) | 10.0.26300 | — |
| OneDrive offline provider | observing real cloud HResults | not probed | — | Treat unknown as `Other`; record on owner's machine |
| git | commits | ✓ | — | — |

**Missing dependencies with no fallback:** none found. **With fallback:** OneDrive HResult recording (A3).

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with `xunit.runner.visualstudio` 4.0.2 |
| Config file | per-project `.csproj`; skip gate config `scripts/skip-allowance.json` (`{ "pendingAllowedSlices": ["Backup", "Status", "Scan", "Restore"] }`) |
| Quick run command | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~Backup"` |
| Full suite command | `dotnet test SavegameBunker.sln` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` (flags as in `.github/workflows/test.yml`) |
| Linux leg | `pwsh -NoProfile -File scripts/test-linux-leg.ps1` (Core.Tests + Acceptance by project path) |

### Phase Requirements → Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| BAK-01 | manifest present, files at root | Acceptance + Core unit | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~BackupContract_V2"` (BHV-BACKUP-001, 007, 012) | ✅ contract / ❌ Wave 0 Core manifest tests |
| BAK-02 | manifest from packed bytes; stale-walk; 65,536 entries | Core unit/integration | `--filter "FullyQualifiedName~ArchiveWriterTests"` | ❌ Wave 0 |
| BAK-03 | staging + flush + rename no overwrite; stale sweep; call-index crash over backup path | Acceptance (BHV-BACKUP-018, 022) + Core fault harness | `--filter "FullyQualifiedName~BackupCrashTests"` | ✅ contract / ❌ crash test |
| BAK-04 | verifier hash vs manifest; legacy names+lengths; `Corrupt` | Core unit | `--filter "FullyQualifiedName~ArchiveVerifierTests"` | ❌ Wave 0 |
| BAK-05 | `.savegamebunker/` never packed, noted | Core unit | `--filter "FullyQualifiedName~SnapshotWalkerTests"` | ❌ Wave 0 |
| BAK-06 | Reused by SHA-256 equality; corrupt payload never reused | Acceptance BHV-BACKUP-034 + Core | `--filter "FullyQualifiedName~EnsureBackupReuseTests"` | ✅ 034 / ❌ rest |
| BAK-07 | force new archive, verification kept | Acceptance BHV-BACKUP-013, 022 (`AllowReuse:false`) | `BackupContract_V2` | ✅ |
| BAK-08 | `-partial` named, unreadable listed, denied != empty | Acceptance BHV-BACKUP-008/009/011/016, STATUS-024/028/031 | `BackupContract_V2`, `StatusContract_V2` | ✅ |
| BAK-09 | status from one Diff; legacy verdict; not fully checked | Acceptance STATUS-001..031 + Core Diff tables | `StatusContract_V2`; `--filter "FullyQualifiedName~DiffTests"` | ✅ / ❌ Diff tables |
| BAK-10 | session memory | Core unit | `--filter "FullyQualifiedName~ProvenEqualCacheTests"` | ❌ Wave 0 |
| BAK-11 | v1 archives list and restore | Acceptance BHV-BACKUP-024..033, 101, 105 + fixture archives | `BackupContract_V2`, `BackupLayoutContract_V2` | ✅ listing / restore half Phase 5 |
| BAK-12 | shared open, bounded retry, cloud vs lock | Core unit with scripted `IFileOperations` | `--filter "FullyQualifiedName~SharedReadRetryTests"` | ❌ Wave 0 |
| BAK-13 | scan on v2 walker | Acceptance SCAN-001..022 | `ScanContract_V2` | ✅ |
| BAK-14 | `BackupNeed` | Acceptance STATUS-032..034 + Core | `StatusContract_V2` | ✅ |
| BAK-15 | relocator copy/verify/never overwrite/idempotent | Core integration | `--filter "FullyQualifiedName~ArchiveRelocatorTests"` | ❌ Wave 0 |
| (CAT-03 gate) | refusal before every backup | Acceptance BHV-BACKUP-122..127 (OD1) | `BackupLayoutContract_V2` | ✅ |

### Sampling Rate
- **Per task commit:** the matching Core.Tests filter above (< 30 s each) plus `dotnet build SavegameBunker.sln -warnaserror`.
- **Per wave merge:** `dotnet test tests/SavegameBunker.Core.Tests -c Release` and `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~_V2"`; skip gate.
- **Phase gate:** full `dotnet test SavegameBunker.sln`, the Linux leg, skip gate with `pendingAllowedSlices` reduced to `["Restore"]`, `scripts/lint-wiki.ps1`, V2 progress figure recorded in STATE.md and ROADMAP.

### Wave 0 Gaps
- [ ] `tests/SavegameBunker.Core.Tests/Backup/` folder: `DiffTests`, `ManifestTests`, `LegacyComparerTests`, `ArchiveInstantTests`, `SnapshotWalkerTests`, `HasherTests`, `ArchiveStoreTests`, `ArchiveWriterTests`, `ArchiveVerifierTests`, `EnsureBackupTests` (+ reuse, crash), `StatusEngineTests`, `ProvenEqualCacheTests`, `SharedReadRetryTests`, `KnownGamesScannerTests`, `ArchiveRelocatorTests`.
- [ ] Update `SnapshotTests.cs` (line ~138 asserts `Diff.Compare` throws `NotImplementedException`) and any Core contract test that asserts `NothingToProtect()` or `IBackupEngine` shape.
- [ ] Shared Core test helper for a temp save world and a scripted `IFileOperations` (extends `TestEngine`/`Faults`; not new infrastructure tooling).
- [ ] Framework install: none.

The acceptance tests are the oracle: when a `_V2` test fails, run it on `V1Driver` to decide whether v2 or the test is wrong (OD11).

## Security Domain

`security_enforcement` is not set to false in config; section included.

### Applicable ASVS Categories
| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | single-user desktop app |
| V3 Session Management | no | — |
| V4 Access Control | partial | never read outside the resolved save folder and backup root; links never followed (`ReparseRules`); CAT-03 refusal before every backup |
| V5 Input Validation | yes | `ArchiveEntryPath.Validate` for every manifest path and ZIP entry; strict JSON; size ceilings; `GameId` for folder names |
| V6 Cryptography | yes | SHA-256 via `IncrementalHash`; never hand-rolled; used for integrity, not secrecy |
| V12 Files and Resources | yes | staging + verify + `PublishNewAsync` (no overwrite); zip-slip containment (restore, Phase 5); bounded retries; no `ExtractToDirectory` |

### Known Threat Patterns for this stack
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Crafted/renamed archive with `..`, drive-relative or device names | Tampering | one `ArchiveEntryPath` validator on read (store, verifier, relocator) and on manifest paths |
| Manifest bomb / huge or duplicate entries | DoS | manifest size ceiling, duplicate check under `WindowsPathComparer`, entry-count ceiling aligned with restore's 100,000-file refusal |
| ZIP bomb during verify | DoS | verifier reads each entry to the manifest's declared length and stops; `ZipArchive` does not yield more bytes than the declared length (docs, wiki source) |
| Junction/symlink in the save folder reaching other data | Info disclosure | links skipped, root resolved once, never followed |
| Backup folder inside save folder (self-archive) | Tampering/DoS | CAT-03 pre-action check, fail closed on `Unknown` |
| Overwriting an earlier archive or a user's same-named archive | Tampering | `PublishNewAsync`/`CopyNewAsync` fail when the target exists; relocator reports a conflict |
| Torn or partial archive visible as good | Repudiation | staging name never matches the listing; verify before publish |
| Path disclosure in logs/results | Info disclosure | `Detail` is diagnostics only, never shown; no personal data beyond paths |

## Recommended Plan Split

Eight plans, run sequentially on `dev/refactoring` (owner's sequential-degrade note in memory; plans 01 and 02 are independent and could share a wave if parallelism returns). Each plan has at most four tasks and stays within the ~35k-token, 28-30 file size Phase 3 plans actually ran at; Phase 4 is roughly four times the size of Phase 3, so splitting finer than the ROADMAP's seven build-order steps is deliberate (the ROADMAP's own note: Phase 3 had to be split because one plan exceeded the context window).

| Wave | Plan | Covers | Requirements | Exit check |
|------|------|--------|--------------|------------|
| 1 | 04-01 Pure core | `Diff.Compare` logic and tables (case-only, NFC/NFD, unreadable, missing hash, tolerance presets incl. `ManifestMetadata`); `WindowsPathComparer` table additions; `Manifest` record, strict JSON, version probe, `ToSnapshot`; `LegacyComparer` (v1 eight rules) and `BackupNeed`; `ArchiveInstant` (DST rule); `UnreadableClassifier`; contract amendments F1 (request record, `NothingToProtect` reason, `Notes`, new `ErrorCode`s with resx text F7); update `SnapshotTests` | BAK-09 (pure part), BAK-14, BAK-01 (model) | Core.Tests green on Windows and Linux; Status truth-table tests (STATUS-001..018) can already pass on a direct call |
| 2 | 04-02 Walker, hasher, seam | `SnapshotWalker` (rules in Pattern 1), `Hasher`, `ComputeSaveDataSize`, `TryGetAvailableFreeSpace`, `IsBackupRootReachable` leaves; seam amendments: skip-on-unreadable + `BuildManifest(packed, skipped)` (F2), explicit UTF-8 (F10), shared-read retry helper (F13) | BAK-02 (seam half), BAK-05, BAK-08 (walk half), BAK-12 | Walker tests incl. denied dir, junction loop, link-at-root, case collision on Linux; BackupLayout 104-109, 115-120 live |
| 3 | 04-03 Store and legacy reader | `ArchiveStore`: list (all `.zip`, never `.tmp`), parse, renamed fallback to mtime, `StoredArchive` (F4), manifest read, newest-complete selection, delete, staging sweep, root reachable; fixtures v1 archives (plain, partial, pre-restore, same-second, renamed, case/NFC pairs); flip `ListArchivesAsync`, `DeleteArchiveAsync` | BAK-11 (list half), BAK-12 | BackupContract 024-033, BackupLayout 101, 105 live on V2; ROBUST-012/013 live |
| 4 | 04-04 Writer and verifier | `ArchiveWriter` (payload from walk, empty dirs, `changedWhileRead`, skipped), `ArchiveVerifier` (manifest, legacy names+lengths, `Corrupt`), 65,536-entry fixture, stale-walk test, encoding test, compression measurement + wiki table (F11) | BAK-01, BAK-02, BAK-04 | Round-trip, corrupt byte, truncation, malformed manifest, cancel at each stage leaves no archive |
| 5 | 04-05 EnsureBackup create path | `BackupEngine` steps 1-5 and 7-10: CAT-03 check, sweep, walk, nothing-to-protect, `AllUnreadable`/`SaveFolderUnreadable`, writer, verify, publish with collision ladder, partial naming, `Created`/`Partial`/`Failed`/`Cancelled`, progress with operation id; `EngineServices.Backup`; call-index crash test over the backup path; flip `BackupAsync`, `NextBackupMomentAsync` | BAK-03, BAK-05, BAK-08 | `BackupContract_V2` and `BackupLayoutContract_V2` pass (except 034), Backup/Robustness backup parts pass; no partial archive at any call index |
| 6 | 04-06 EnsureBackup reuse path | Step 6: metadata short-cut, full hashing with progress/cancel (OD18), `Diff(Content)`, verify-before-reuse, `AllowReuse:false`, corrupt-payload-never-reused and unreadable-only-subfolders acceptance cases (MILESTONE §5 criteria 1 and 2, backup half), session `ProvenEqualCache.Remember` | BAK-06, BAK-07 | BHV-BACKUP-034 and 013/022 (force) pass; Core tests for both §5 cases |
| 7 | 04-07 Status | `StatusEngine` (precedence in F3 and Pitfall 7), baseline selection, `ProvenEqualCache` read side, optional manifest cache, `StatusVerdict` to `ComparisonKind` mapping in `V2Driver`, `GetStatusAsync`, `Compare`, bulk members; `EngineServices.Status` | BAK-09, BAK-10, BAK-14 | `StatusContract_V2` (41) and Status parts of Robustness pass; "not fully checked" test; proven-equal remembered |
| 8 | 04-08 Scan, relocator, exit | `KnownGamesScanner` on the walker (sync driver wrapper via `GetAwaiter().GetResult()`), `ArchiveRelocator` (temp copy, verify, publish, list-check, conflict report, idempotent, same-root refusal), SPEC and DECISIONS notes (C3 sentence, OD8/OD12/OD15/OD18/OD24), wiki BHV entries and index/log, `skip-allowance.json` to `["Restore"]`, STATE/ROADMAP exit with the V2 progress figure | BAK-13, BAK-15, exit | Backup, Status and Scan slices zero pending and none failed; V1Driver unchanged green; lint-wiki clean |

Sequencing constraints: 01 before everything (contracts); 02 before 03-05 (walker, seam); 03 before 05-07 (store); 04 before 05; 05 before 06; 06 before 07 only for `Remember` (07 can read an empty cache). Keep each plan's driver flips in the same plan as the Core code they exercise so no plan leaves a slice half-live.

## Sources

### Primary (HIGH confidence)
- Repo files read this session: `.planning/ROADMAP.md`, `STATE.md`, `REQUIREMENTS.md`, `MILESTONE-CONTEXT.md`, `phases/03-catalog/03-01-SUMMARY.md`, `03-02-SUMMARY.md`; `.planning/research/ARCHITECTURE.md` §5 and §9-10, `STACK.md` §4-6; `src/SavegameBunker.Core/{EngineServices, Backup/*, IO/{IFileOperations,ArchiveContracts,PhysicalFileOperations,ReparseRules}, Domain/{ArchiveName,ArchiveNameComparer,GameId}, Paths/ArchiveEntryPath, Layout/LayoutChecker, Operations/OperationContracts, Outcomes/*, Progress/*, Restore/IRestoreEngine}.cs`; `build/{ReadOnlyApis,BannedSymbols.*}.txt`; `tests/SavegameBunker.Acceptance/{Driver/*, V2/*, Contracts/{Backup,BackupLayout,Status}Contract.cs, Infrastructure/DecisionSkipReason.cs}`; `tests/SavegameBunker.Core.Tests/TestEngine.cs`; `docs/wiki/{index.md, behaviors/backup-archive.md, concepts/{archive-layout,archive-naming,wall-clock-comparison}.md, sources/dotnet-zip-and-file-apis.md}`; `scripts/skip-allowance.json`.
- Microsoft Learn, ZipArchive constructors (entry-name encoding rules, quoted in F10): https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchive.-ctor
- Tool output this session: `dotnet --version` = 10.0.405, `pwsh` 7.7.1, docker client 29.10.1.

### Secondary (MEDIUM confidence)
- Microsoft Learn system error codes 0-499 (confirms 0x20 sharing violation, 0x21 lock violation; does not list cloud codes): https://learn.microsoft.com/en-us/windows/win32/debug/system-error-codes--0-499-

### Tertiary (LOW confidence)
- Community HRESULT lookup for 0x8007016A (cloud provider not running): https://windows-hexerror.linestarve.com/0x8007016A (verify against the Windows SDK before relying on it)
- CRC-32 not validated on read in .NET 10: carried from `docs/wiki/sources/dotnet-zip-and-file-apis.md`, which says it was written from milestone research notes and not re-fetched.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, all in-box and already exercised by the seam.
- Architecture: MEDIUM, a recommended design built on read contracts; F1-F4 are contract amendments the plan must ratify.
- Pitfalls: MEDIUM-HIGH for those derived from v1 wiki and read code; LOW for A3-A6.

**Research date:** 2026-12-11
**Valid until:** 2026-12-25 (the repo moves fast; re-check `IBackupEngine`/`Diff` shapes against HEAD before planning)
