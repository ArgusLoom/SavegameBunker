# Phase 4: Backup and status - Pattern Map

**Mapped:** 2026-12-11
**Files analyzed:** 40 (new or modified, from 04-RESEARCH.md structure, Wave 0 gaps and the 8-plan split)
**Analogs found:** 38 / 40 (all analog paths verified git-tracked via `git ls-files`)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `Core/Backup/Diff.cs` (modify: logic) | utility (pure) | transform | `Core/Backup/Snapshot.cs` (WindowsPathComparer set use) | role-match |
| `Core/Backup/Manifest.cs` | model | transform (JSON) | `Core/Catalog/CatalogFile.cs` (strict JSON read/write) | role-match |
| `Core/Backup/LegacyComparer.cs`, `BackupNeed.cs`, `StatusVerdict.cs` | utility (pure) | transform | `Core/Layout/LayoutVerdict.cs` (union + `Match`) | role-match |
| `Core/Backup/UnreadableClassifier.cs` | utility | transform | `PhysicalFileOperations.IsTransientLock` / `TransientLockHResults` | role-match |
| `Core/Domain/ArchiveInstant.cs` | utility | transform | `Core/Domain/ArchiveName.cs` | role-match |
| `Core/Backup/SnapshotWalker.cs` | service | file-I/O (read-only metadata) | `PhysicalFileOperations.DeleteTree` (enumeration) + `ReparseRules` | partial |
| `Core/Backup/Hasher.cs` | service | streaming | `PhysicalFileOperations.CopyAsync` / `PackAsync` | role-match |
| `Core/Backup/ArchiveStore.cs`, `StoredArchive.cs` | service | CRUD (file listing) | `Core/Catalog/CatalogService.cs` | role-match |
| `Core/Backup/ArchiveWriter.cs` | service | file-I/O | `PhysicalFileOperations.CreateArchiveAsync` callers (`ArchivePayload`) | role-match |
| `Core/Backup/ArchiveVerifier.cs` | service | streaming | `PhysicalFileOperations.PackAsync`/`CopyAsync` (read side) | partial |
| `Core/Backup/BackupEngine.cs` | service | request-response | `Core/Layout/LayoutChecker.RequireDisjointAsync` + `Cancellable` | role-match |
| `Core/Backup/StatusEngine.cs`, `ProvenEqualCache.cs` | service | request-response | `Core/Layout/LayoutChecker.cs` | role-match |
| `Core/Backup/ArchiveRelocator.cs` | service | batch file copy | `CatalogSession` (writer rules) | partial |
| `Core/Scan/KnownGamesScanner.cs` | service | batch | `Core/KnownGames/KnownGamesCatalog.cs` | role-match |
| `Core/IO/PhysicalFileOperations.cs` (modify: skip-on-unreadable, UTF-8) | seam | file-I/O | itself (lines 141-182, 455-473) | exact |
| `Core/IO/ArchiveContracts.cs` (modify: `BuildManifest(packed, skipped)`) | model | n/a | itself | exact |
| `Core/Backup/IBackupEngine.cs`, `EnsureBackupResult.cs` (modify) | contract | request-response | themselves | exact |
| `Core/Outcomes/ErrorCode.cs` + App `Strings.resx`/`Strings.Designer.cs` (modify) | config | n/a | Phase 3 `Layout*` code additions | exact |
| `Core/EngineServices.cs` (modify: `Backup`, `Status`) | config (wiring) | n/a | itself lines 29-48 | exact |
| `Acceptance/V2/V2Driver.Backup.cs`, `.Status.cs`, `.Scan.cs` (flip) | driver | request-response | `V2Driver.Catalog.cs` | exact |
| `Core.Tests/Backup/*Tests.cs` (15 classes) | test | mixed | `Core.Tests/Layout/LayoutCheckerTests.cs`, `Catalog/CatalogWorld.cs` | exact |
| `Core.Tests/Backup/BackupWorld.cs` (helper) | test helper | n/a | `Core.Tests/Catalog/CatalogWorld.cs` | exact |
| `SnapshotTests.cs` (modify) | test | n/a | itself | exact |

(`Core/` = `src/SavegameBunker.Core/`; `Acceptance/` = `tests/SavegameBunker.Acceptance/`; `Core.Tests/` = `tests/SavegameBunker.Core.Tests/`.)

## Pattern Assignments

### `Core/Backup/BackupEngine.cs`, `StatusEngine.cs` (service, request-response)

**Analog:** `src/SavegameBunker.Core/Layout/LayoutChecker.cs`

**Internal ctor, sealed, doc explains why** (lines 18-28): `public sealed class X` with `internal X(deps)`; built only in `EngineServices`.

**Pre-action check to call first in EnsureBackup** (lines 54-77): returns `Result<string>` carrying the resolved save folder; the walker takes that value as root.
```csharp
public async Task<Result<string>> RequireDisjointAsync(string backupRoot, IReadOnlyList<LayoutGame> games, GameId gameId, CancellationToken cancellationToken)
...
return verdict.Match(
    _ => Result.Ok(canonicalSave!),
    overlap => Result.Fail<string>(OperationError.Of(ErrorCode.LayoutSaveFolderContainsBackup/InsideBackup, overlap.BackupFolder)),
    unknown => Result.Fail<string>(OperationError.Of(ErrorCode.LayoutUnknown, unknown.Path)));
```
Failures are `OperationError.Of(ErrorCode, params)`, never sentences.

**Cancellation** (`Outcomes/Cancellable.cs` lines 39-73): `Cancellable.RunAsync(body, onCancelled, cleanup, ct)`. Cleanup (delete staging) runs under `CancellationToken.None`. Use it for every EnsureBackup stage.

**Backup-root resolution** (`Catalog/CatalogService.cs` lines 89-93): `ResolveBackupRoot(template, catalogPath)` relative resolves beside the catalog. Reuse, do not re-implement.

**Wiring** (`EngineServices.cs` lines 29-48, 76-95): add `Backup`/`Status` properties constructed in the private ctor next to `Layout`/`Catalog`; `Create` signature stays. Internals (`FileOperations`, `Clock`, `Canonicalizer`) are what engines receive.

---

### `Core/IO/PhysicalFileOperations.cs` (seam amendments F2, F10)

**Analog:** itself.

**Create flow to amend** (lines 141-182): the `packed` loop and `payload.BuildManifest(packed)` at line 170 become `BuildManifest(packed, skipped)`; `ZipArchive.CreateAsync(..., entryNameEncoding: null, ...)` at line 149 becomes the existing `Utf8NoBom` static (line 47).

**Source open before entry creation** (lines 455-473): `OpenSharedReadAsync` happens before `archive.CreateEntry`, so catching `IOException or UnauthorizedAccessException` around line 457 only leaves the ZIP untouched.

**Transient lock set for retry helper** (lines 24-40): `MaxAttempts`, `RetryDelay`, `TransientLockHResults` (internal) and `IsTransientLock` (line 270). The BAK-12 retry helper copies this shape and uses `Task.Delay(span, TimeProvider, ct)`.

**Enumeration options** (line 325): `new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false }`. Copy for the walker.

**Progress contract** (`CopyAsync` 488-502): cumulative bytes via `IProgress<long>`.

---

### `Core/Backup/SnapshotWalker.cs` (service, file-I/O read-only)

**Analog:** `PhysicalFileOperations.DeleteTree` (lines 302-340, enumeration with `AttributesToSkip = 0`) plus `Core/IO/ReparseRules.cs`.

**Link rule** (ReparseRules lines 34-45): skip only when `IsFileLink` / `IsDirectoryLink`; OneDrive placeholders are content. A throw means "unreadable", never guess.

**Output** (`Backup/Snapshot.cs` lines 103-130): build only through `Snapshot.Create(root, presence, files, emptyDirs, unreadable)`. It throws on two paths equal under `WindowsPathComparer`, so the walker must record the second as `UnreadablePath(..., Other)` first (Pitfall 5). `Missing` takes no files or unreadable entries. `FileEntry(rel, length, lastWriteUtc, null)`; `/` separators. `IsProvablyEmpty` (line 96) is the only emptiness test.

---

### `Core/Backup/Manifest.cs` (model, JSON transform)

**Analog:** `src/SavegameBunker.Core/Catalog/CatalogFile.cs` (strict catalog JSON read/write; not read in full by this mapper, planner reads it for dialect options before writing). Hash strings: `Convert.ToHexStringLower` (`PhysicalFileOperations` line 471). Entry names: `ArchivePayload.ManifestEntryName` (`ArchiveContracts.cs` line 38). Path validation: `ArchiveEntryPath.Validate`.

---

### `Core/Backup/ArchiveStore.cs`, `ArchiveWriter.cs`, `ArchiveVerifier.cs`, `ArchiveRelocator.cs`

**Analog for store/service shape:** `CatalogService.cs` (lines 18-51: sealed, internal ctor, internal dependency properties, XML doc citing requirement IDs).
**Writer payload:** `ArchiveContracts.cs` lines 5-39 (`ArchivePayloadEntry(EntryPath, SourcePath, LastWriteUtc)`, `PackedEntry`, `ArchivePayload`). Staging name `.{guid:N}.zip.tmp` (F6); publish via `IFileOperations.PublishNewAsync` / `CopyNewAsync` (no overwrite). Names: `ArchiveName.ForBackup` / `WithSequence` / `Parse`, order by `ArchiveNameComparer`.
**Verifier:** read entries via `OpenSharedReadAsync` then `ZipArchive` read members (allowed by `build/ReadOnlyApis.txt`); no direct `FileStream` (banned).

---

### `Acceptance/V2/V2Driver.Backup.cs`, `.Status.cs`, `.Scan.cs` (driver)

**Analog:** `tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs`

**Flip pattern**: replace `Pending.Op<...>(Slice.X, nameof(M))` (current Backup stub lines 5-30) with real calls on `_engine`, as the Catalog driver does:
```csharp
var session = await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None);
```
Map Core types to acceptance vocabulary in `private static ToXxx(...)` helpers (Catalog lines 75-100: `ToLoadResult`, `ToSaveOutcome`, `Describe(error)`, `ToFatalKind(code)`). Failures map `error.Code` to the contract enum. Contracts never see Core types. Use `using CoreCatalog = ...` aliasing for name clashes. The `CatalogLoadResult` supplies the `CatalogLoad` for `EnsureBackupRequest`. Driver keeps `TimeProvider.System` (F8); forward only `Packing` progress as `IProgress<long>` (F14).

---

### `Core.Tests/Backup/*Tests.cs` and `BackupWorld.cs` (tests)

**Analogs:** `Core.Tests/Layout/LayoutCheckerTests.cs`, `Core.Tests/Catalog/CatalogWorld.cs`

**Class shape** (LayoutCheckerTests lines 17-25):
```csharp
public sealed class LayoutCheckerTests : IDisposable
{
    private readonly CatalogWorld _world = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    public void Dispose() => _world.Dispose();
```
**World helper** (CatalogWorld lines 15-66): `TempFolder`, `KnownFolderValues`, `AppLocations`, `Engine(files?, clock?, canonicalizer?)` default `new FakeTimeProvider()` through `TestEngine.Create(...)`. Build `BackupWorld` the same way (or extend `CatalogWorld`) with save-folder and archive helpers.
**Platform skips** (lines 39-70): `Assert.Skip("platform: ...")` for links/ACL; skip reasons need the `platform:` prefix for the skip gate.
**Fault injection:** `Core.Tests/Faults/FaultInjectingFileOperations.cs` (call-index crash test, BAK-03). **Seam tests:** `Core.Tests/IO/PhysicalFileOperationsTests.cs`.
**Wave 0:** `SnapshotTests.cs` line ~138 asserts `Diff.Compare` throws `NotImplementedException`; replace in plan 01.

## Shared Patterns

### Result and error codes
**Source:** `Outcomes/OperationError.cs`, `Result.cs`, `ErrorCode.cs`. `OperationError.Of(code, params)`; every new `ErrorCode` needs `[ErrorParameters]` and `Error_<Member>` in App `Strings.resx` + `Strings.Designer.cs` or `ResxCoverageTests` fails (F7). **Apply to:** every Core service.

### Cancellation
**Source:** `Outcomes/Cancellable.cs`. **Apply to:** `BackupEngine`, `ArchiveRelocator`, hashing.

### Disk access
All mutations and stream opens through `IFileOperations` (`IO/IFileOperations.cs`); read-only enumeration APIs only per `build/ReadOnlyApis.txt`. Time only via `TimeProvider` (`Task.Delay(span, clock, ct)`, `GetLocalNow`, `GetUtcNow`). **Apply to:** all new Core files.

### Path comparison
`WindowsPathComparer.Instance` for every path key and set; never `OrdinalIgnoreCase`. **Apply to:** Diff, walker, store, manifest duplicate check.

### Conventions
`sealed` classes, file-scoped namespaces, XML docs explaining why and citing requirement IDs (BAK-xx, OD-xx), English only, `ConfigureAwait(false)` in Core awaits, `ArgumentNullException.ThrowIfNull` at public entry.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `Core/Backup/ProvenEqualCache.cs` | service | in-memory cache | No cache or session-state class exists in Core; use RESEARCH Open Question 4 key design, thread-safe `ConcurrentDictionary` owned by `EngineServices` |
| `Core/Backup/ArchiveVerifier.cs` (read side of ZIP) | service | streaming read | No ZIP-read code in Core yet; use `ZipArchive.CreateAsync(Read)` and RESEARCH F10/Pitfall 3, seam `CopyAsync` for the loop shape |

## Metadata

**Analog search scope:** `src/SavegameBunker.Core/{Catalog,Layout,IO,Backup,Outcomes,KnownGames}`, `tests/SavegameBunker.{Core.Tests,Acceptance}`
**Files read:** about 12; not read in full (planner should read): `CatalogFile.cs`, `KnownGamesCatalog.cs`, `ArchiveName.cs`, `IFileOperations.cs`, `FaultInjectingFileOperations.cs`
**Pattern extraction date:** 2026-12-11
