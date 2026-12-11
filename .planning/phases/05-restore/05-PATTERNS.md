# Phase 5: Restore - Pattern Map

**Mapped:** 2026-12-12
**Files analyzed:** 27 new or modified
**Analogs found:** 26 / 27 (one partial: the Drill console project has no analog)

Binding inputs: `05-DECISION-INPUTS.md` (D-01..D-12) wins over `05-RESEARCH.md` where they differ. Key overrides: D-10 (`legacy/`, `V1Driver`, `Acceptance.V1` stay; no retirement plan, no `skip-allowance.json` edit to anything but `[]` at exit), D-01 (trash rename), D-02 (`StoredArchive` in request/prompt), D-04 (status vs non-newest archive), D-11 (journal root injected into `EngineServices.Create`).

All analog paths below are git-tracked source (checked with `git ls-files`; no `.gsd` mirrors involved).

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `src/SavegameBunker.Core/Restore/IRestoreEngine.cs` (modify) | contract / closed union | request-response | itself + `Backup/EnsureBackupResult.cs` | exact |
| `src/SavegameBunker.Core/Restore/RestoreEngine.cs` (new) | service (engine) | request-response, file-I/O | `Backup/BackupEngine.cs` | exact |
| `src/SavegameBunker.Core/Restore/RestorePlan.cs` (new) | model (record + derived names) | transform | `Backup/Manifest.cs` + `Backup/StagingAttempt.cs` | role-match |
| `src/SavegameBunker.Core/Restore/RestorePlanJson.cs` (new) | utility (strict JSON) | transform | `Backup/ManifestJson.cs` | exact |
| `src/SavegameBunker.Core/Restore/JournalStore.cs` (new) | service (store) | CRUD, file-I/O | `Backup/ArchiveStore.cs` (+ `ArchiveWriter.cs` staging/publish) | role-match |
| `src/SavegameBunker.Core/Restore/RestoreFacts.cs`, `RestoreRecoveryTable.cs` (new) | utility (pure decision) | transform | `Backup/EnsureBackupResult.cs` `RestoreGate` + `Backup/BackupNeed.cs` / `BulkRunRules.cs` | role-match |
| `src/SavegameBunker.Core/Restore/RestoreRecovery.cs` (new) | service | request-response, file-I/O | `Backup/ArchiveRelocator.cs` (verifies, never overwrites, public facade on `EngineServices`) | role-match |
| `src/SavegameBunker.Core/Restore/ArchiveInspector.cs` (new) | utility (central-directory pass) | transform | `Backup/ArchiveVerifier.cs` + `ArchiveStore.ReadManifestAsync` | exact |
| `src/SavegameBunker.Core/Restore/ExtractionVerifier.cs` (new) | utility | transform | `Backup/Diff.cs` + `Backup/Hasher.cs` + `ArchiveVerifier` | role-match |
| `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs` (modify) | seam implementation | file-I/O | itself | exact |
| `src/SavegameBunker.Core/IO/ArchiveContracts.cs` (modify `ExtractionEntry`) | contract record | file-I/O | itself | exact |
| `src/SavegameBunker.Core/Outcomes/ErrorCode.cs` (modify) | enum | n/a | itself | exact |
| `src/SavegameBunker.App/Properties/Strings.resx` + `Strings.Designer.cs` (modify) | resource | n/a | existing `Error_*` entries | exact |
| `src/SavegameBunker.Core/EngineServices.cs` (modify) | composition | n/a | itself | exact |
| `src/SavegameBunker.Core/Backup/StatusEngine.cs` (modify, D-04) | service | request-response | itself (`FindBaselineAsync`, `CompareWithBaseline`) | exact |
| `tests/.../Faults/FaultInjectingFileOperations.cs` (modify: `RunAfter` mode) | test infra | event-driven | itself | exact |
| `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs` (modify) | driver adapter | request-response | `V2Driver.Backup.cs` (`BackupAsync` + `MapFailure`) | exact |
| `tests/SavegameBunker.Acceptance/V2/V2Driver.cs` (modify: journal folder arg) | driver wiring | n/a | itself | exact |
| `scripts/skip-allowance.json` (modify at exit to `{ "pendingAllowedSlices": [] }`) | config | n/a | itself | exact |
| `tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs` | test | request-response | `Backup/BackupEngineTests.cs` (`BackupWorld`) | exact |
| `.../Restore/RestoreEngineFaultTests.cs`, `RestoreRecoveryFaultTests.cs` | test (crash sweep) | event-driven | `Backup/BackupEngineFaultTests.cs`, `Catalog/CatalogFaultTests.cs` | exact |
| `.../Restore/RestorePlanJsonTests.cs`, `RestoreRecoveryTableTests.cs` (totality) | test | transform | `Backup/ManifestTests.cs`, `Backup/BackupNeedTests.cs` | role-match |
| `.../IO/PhysicalFileOperationsTests.cs` (modify) + `Restore/RestoreSwapHResultProbeTests.cs` | test | file-I/O | `IO/PhysicalFileOperationsTests.cs` (`FakeTimeProvider` retry tests) | exact |
| `.../Backup/StatusEngineTests.cs` (modify, D-04) | test | request-response | itself | exact |
| `tests/SavegameBunker.Core.Tests/TestEngine.cs` (modify: journal folder) | test infra | n/a | itself | exact |
| `docs/wiki/behaviors/restore-swap.md` (+ new restore-recovery page), `invariants/restore-ordering.md`, `log.md`, `index.md` | wiki | n/a | `behaviors/restore-swap.md` | exact |
| `tests/SavegameBunker.Drill/` (new console exe, D17) | test host | process boundary | none | none |

## Pattern Assignments

### `src/SavegameBunker.Core/Restore/IRestoreEngine.cs` (modify; closed union, request-response)

Analog: itself, plus `EnsureBackupResult` for the Match style. Changes: D-02 types, D-05 prompt, D-08 new typed cases, `RecoveryPending` on `RestoreFailed`, `onSwapBegin` callback (research D14). `IRestoreEngine` must stay at exactly one member (`OutcomeFactoryTests.cs:127-134` asserts `Assert.Single`), and the union case count is pinned at `OutcomeFactoryTests.cs:99`. Recovery therefore lives on a separate class.

**Existing request/prompt to change** (lines 15, 20):
```csharp
public sealed record RestoreRequest(GameId Game, ArchiveName Archive);
public sealed record RestorePrompt(GameId Game, ArchiveName Archive);
```
Target (D-02, D-05): `RestoreRequest(GameId Game, StoredArchive Archive)`; `RestorePrompt(GameId Game, StoredArchive Archive, string SaveFolder, string Target, DateTime? LiveNewestWriteUtc)`. Remove the "adds no second request shape" remark (lines 11-14) or reword it to say it concerns the journal. The engine uses only `Archive.FullPath` and re-lists, so a caller cannot smuggle `Kind`/`TakenAt`.

**Closed-union pattern to copy for any new case** (lines 26-71 for the base, 102-118 for a case):
```csharp
public abstract class RestoreOutcome : GameOutcome
{
    private protected RestoreOutcome() { }
    public static RestoreOutcome Declined() => new RestoreDeclined();
    public abstract T Match<T>(
        Func<RestoreRestored, T> restored, Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped, Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled);
}

public sealed class RestoreDeclined : RestoreOutcome
{
    internal RestoreDeclined() { }
    public override T Match<T>(/* same five params */)
    {
        ArgumentNullException.ThrowIfNull(declined);
        return declined(this);
    }
}
```
Rules: private-protected base ctor, `internal` case ctors, factories on the base only, `ArgumentNullException.ThrowIfNull` on the one function that is called. Adding a case means adding a `Func<>` parameter to every `Match` (compile error everywhere = intended). `RestoreFailed` gains `bool RecoveryPending` following the `RestoreRestored(safetyCopy, leftoverPath)` ctor/property style (lines 76-86). If the startup leftovers report (D-08, RST-10) is a typed result, make it a plain sealed record, not a union case.

**Gate** to call, never re-implement (`EnsureBackupResult.cs:398-411`): `RestoreGate.MayContinue(result)`; on false return `RestoreOutcome.Stopped(result)`.

---

### `src/SavegameBunker.Core/Restore/RestoreEngine.cs` (new; service, request-response + file-I/O)

Analog: `src/SavegameBunker.Core/Backup/BackupEngine.cs` (the same step-ordered, never-throws, `Cancellable.RunAsync` shape; `ForRestoreSafetyCopy` already exists).

**Class doc style** (`BackupEngine.cs:11-44`): XML summary naming requirement ids, a `<list type="number">` of the load-bearing order, and "no step may move". Copy it for the restore order (ask, probe, `EnsureBackup`, journal, extract, verify, re-resolve, aside, move in, trash rename, delete trash, delete journal).

**Constructor and dependencies** (`BackupEngine.cs:45-83`): `sealed`, `internal` ctor taking `CatalogService`, `PathResolver`, `LayoutChecker`, `SaveFolders`, `ArchiveStore`, `IFileOperations`, `TimeProvider`; engine-owned `ArchiveVerifier`, `Hasher` built from `files`/`clock`. Restore also needs `IBackupEngine`, the `JournalStore`, `IPathCanonicalizer`. Registered in `EngineServices` ctor next to `Backup`.

**Entry point + cancellation + cleanup** (`BackupEngine.cs:90-104`):
```csharp
public Task<EnsureBackupResult> EnsureBackupAsync(EnsureBackupRequest request,
    IProgress<OperationProgress>? progress, CancellationToken cancellationToken)
{
    ArgumentNullException.ThrowIfNull(request);
    StagingAttempt attempt = new();
    ProgressThrottle throttle = new(progress, _clock, ProgressInterval, ProgressStepsPerPhase);
    return Cancellable.RunAsync<EnsureBackupResult>(
        token => CreateAsync(request, attempt, throttle, token),
        EnsureBackupResult.Cancelled,
        token => DeleteStagingAsync(attempt, token),
        cancellationToken);
}
```
Restore difference (RST-13, D14): token ignored from step 13 to the end; call `onSwapBegin()` before the move-aside; cleanup after that point runs under `CancellationToken.None`. A cancel before the swap deletes the journal and staging silently (RST-06).

**Resolve, then overlap check returns the canonical target** (`BackupEngine.cs:108-129`):
```csharp
Result<ResolvedGame> resolved = GameResolution.Resolve(request.Catalog, request.Game, _paths, _catalogs);
if (!resolved.IsSuccess) { return EnsureBackupResult.Failed(resolved.Error!); }
...
Result<string> disjoint = await _layout.RequireDisjointAsync(game.BackupRoot, game.LayoutGames, request.Game, ct).ConfigureAwait(false);
if (!disjoint.IsSuccess) { return EnsureBackupResult.Failed(disjoint.Error!); }
string saveFolder = disjoint.Value!;   // canonical, link-resolved: the ONLY path a mutating call may take (RST-04)
```
Note `RestoreRequest` currently has no catalog parameter while `EnsureBackupRequest` carries `CatalogLoad`; the plan must decide how the engine gets the loaded catalog (extend request or add a parameter) and record it. Keep two differently named fields (`SaveFolder` display vs `Target` canonical) and test that no `CallLog` path equals the link path.

**Error mapping at the boundary** (`BackupEngine.cs:130-138`):
```csharp
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, game.ArchiveFolder).WithDetail(ex.Message));
}
```
Detail is diagnostics only, never user text.

**Progress** (`BackupEngine.cs:154,221-222,243`): `throttle.Report(new OperationProgress(id, OperationPhase.Walking, 0, 0, false))` and `throttle.ReportPhaseEnd(...)`. Restore reports step 1 after the yes answer, step 2 before extraction, step 3 before the swap; a declined restore reports nothing (BHV-RESTORE-025). Phases `Extracting` and `Swapping` already exist in `Progress/OperationPhase.cs`.

**Verification error shape** (`BackupEngine.cs:230-241`): `OperationError.Of(ErrorCode.VerificationFailed, path).WithCause(verified.Error!.Code).WithDetail(...)`. Reuse for the BHV-RESTORE-017 backslash rule (cause `ArchiveCorrupt`, detail names the canonical `sub/file.dat` spelling).

**Gate use** for step 8: `EnsureBackupAsync(new EnsureBackupRequest(load, game, EnsureBackupOptions.ForRestoreSafetyCopy, operationId), ...)`, then `RestoreGate.MayContinue`.

**Restore-id** (D15): `Guid.NewGuid().ToString("N")` as in `ArchiveStore.NewStagingPath` (`ArchiveStore.cs:66`); never `OperationId` (per-process counter, restarts at 1 in `V2Driver`).

---

### `src/SavegameBunker.Core/Restore/RestorePlanJson.cs` (new; strict JSON, transform)

Analog: `src/SavegameBunker.Core/Backup/ManifestJson.cs` (exact; same fail-closed untrusted-bytes contract).

**DTO + source-generated strict context** (lines 13, 36-43):
```csharp
internal sealed record ManifestDto(string Format, int Version, string GameId, ...);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ManifestDto))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext;
```
Copy as `RestorePlanDto` / `RestorePlanJsonContext`. Journal members per D-07/research D9: `format` = `"savegamebunker-restore-journal"`, `version` = 1, `restoreId` (32 hex), `gameId`, `displayName` snapshot, `createdUtc` (from `TimeProvider`), `saveFolder`, `target`, `staging`, `old`, `trash`, `archivePath`, `archiveTakenAt`, `safetyArchivePath` or null, `backupRoot`, `liveExistedBefore`. 64 KiB cap like `Manifest.MaxBytes`.

**Parse contract** (lines 84-121): size check first, `catch (JsonException)` to `Refuse(...)`, `dto is null`, format check, version check, time parse, then per-field validation, each a failed `Result<T>` with `ErrorCode` + `Detail`, never an exception. Use a new `JournalInvalid(path)` code. Name check from RESEARCH "Code Examples": the three folder names must equal `target + marker + id` ordinally with the same parent; absolute paths only. Use `Serialize`/`Parse` static names, `FormatTime` with `"O"`, UTF-8 without BOM.

---

### `src/SavegameBunker.Core/Restore/JournalStore.cs` (new; store, CRUD + file-I/O)

Analog: `src/SavegameBunker.Core/Backup/ArchiveStore.cs` (listing, sweep, `NewStagingPath`, never throws for a file problem) combined with the staging-then-publish idiom of `FaultInjectionTests.RunTrivialAsync` and `BackupEngine` publish.

**Counted-call sequence for the journal** (all through `IFileOperations`): `CreateDirectoryAsync(journalsDir)`, `WriteDurableAsync(<id>.json.tmp, bytes)` (flushes, `PhysicalFileOperations.cs:83-91`), `PublishNewAsync(tmp, <id>.json)` (`:102-103`, `File.Move(overwrite:false)`), later `DeleteFileAsync(<id>.json)` (missing file counts as success, `:179-182`). A visible `.json` is complete; a lone `.json.tmp` is deleted silently (table row RT).

**Style to copy**: `ArchiveStore.List(...)` returns a record (`ArchiveListing(bool Readable, IReadOnlyList<...>)`, `ArchiveStore.cs:18`) so "cannot look" is distinguishable from "empty"; do the same (`JournalListing(bool Readable, plans, unparsable)`). Reads use `OpenSharedReadAsync` (`[NonMutating]`, uncounted). Journals folder = `Path.Combine(LocalDataRoot, "journals")`, supplied per D-11 (see EngineServices below).

---

### `RestoreFacts.cs` + `RestoreRecoveryTable.cs` (new; pure decision function)

Analog: `RestoreGate` (`EnsureBackupResult.cs:398-411`) for "one place decides, goes through Match"; `Backup/BackupNeed.cs` and `Backup/BulkRunRules.cs` for pure static decision classes already pinned by plain table tests (`BackupNeedTests.cs`).

**Pattern to copy** (RestoreGate, lines 398-411):
```csharp
public static class RestoreGate
{
    public static bool MayContinue(EnsureBackupResult safetyCopy)
    {
        ArgumentNullException.ThrowIfNull(safetyCopy);
        return safetyCopy.Match(created: _ => true, reused: _ => true, partialBackup: _ => false,
            nothingToProtect: _ => true, failed: _ => false, cancelled: _ => false);
    }
}
```
`Decide(RestorePlan, RestoreFacts) -> RecoveryDecision` is a static, no-IO switch over `(Live, Old, New, Trash)` tri-state presence (`Present/Absent/Unknown`) plus `LiveExistedBefore` and `SafetyArchiveState`. The engine's own in-process rollback calls the same function (research Pattern 1). Row set comes from RESEARCH "Recovery State Table" plus D-01 trash rows: R6 live+trash silent iff verified; live+old+trash and trash-alone are classified unknown and preserved; `PutBack` never allowed with `Trash = Present`. The plan must restate the table before any code (ROADMAP Process, D-12). Totality test per RESEARCH ("About 1,000 combinations").

---

### `src/SavegameBunker.Core/Restore/RestoreRecovery.cs` (new; service, public facade)

Analog: `Backup/ArchiveRelocator.cs` (public service on `EngineServices`, verifies with `ArchiveVerifier`, never overwrites, never throws) and its wiring at `EngineServices.cs:56`:
```csharp
Relocator = new ArchiveRelocator(fileOperations, clock, Archives, new ArchiveVerifier(fileOperations, clock));
```
Expose as `public RestoreRecovery Recovery { get; }` with XML doc line in the style of the other properties (lines 59-90). `AssessAsync` gathers facts (read APIs only; safety archive via `ArchiveVerifier.VerifyAsync`, classified into `SafetyArchiveState` using `ArchiveStore.IsRootReachable` at `ArchiveStore.cs:198`, never the catalog); `ExecuteAsync(plan, action, shownAssessment, ...)` re-gathers, compares `Facts` by value, returns `StateChanged` without mutating if different (D3).

---

### `ArchiveInspector.cs` (new; central-directory pass)

Analog: `Backup/ArchiveVerifier.cs` (exact). Use its `CheckMembership` (private static, `:151-190`; research says expose it `internal` rather than copy) and `ArchiveStore.ReadManifestAsync` (`ArchiveStore.cs:231-261`) for the open + `ZipArchive.CreateAsync` + manifest parse pattern:
```csharp
Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, path, ct).ConfigureAwait(false);
if (!opened.IsSuccess) { return Result.Fail<Manifest?>(opened.Error!); }
Stream stream = opened.Value!;
await using (stream.ConfigureAwait(false))
{
    ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
    ...
}
catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex)) { ... ErrorCode.ArchiveCorrupt ... }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Result.Fail<...>(ArchiveOpener.ToError(path, ex)); }
```
Entry names: `ArchiveEntryPath.Validate` + `WindowsPathComparer.Instance` (one validator, CONT-03). Explicit `UTF8Encoding(false)` for entry names (RESEARCH F10, `ArchiveVerifier.cs:34`). New rules: limits first (100,000 entries, 32 GiB declared), raw `FullName` != forward-slash `ZipName` refused (BHV-RESTORE-017), empty archive refused. Pitfall 1: pre-question pass aborts only on definitive archive verdicts; access denied/locked/offline do not abort before the question.

---

### `ExtractionVerifier.cs` (new)

Analog: `Backup/Diff.cs` + `Backup/Hasher.cs` + `BackupEngine.StatusEngine.CompareWithBaseline` usage of `Diff.Compare(manifest.ToSnapshot(root), live, DiffOptions.X).IsEqual` (`StatusEngine.cs:145`). Use `DiffOptions.ContentExact` plus the time check; hash through `Hasher` (`BackupEngine.cs` uses `new Hasher(files)`); legacy: per-entry stream hash vs file hash.

---

### `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs` (modify; seam)

Analog: itself. Three changes:

1. **Per-operation retry set (D-03)**. Current (lines 37-41, 339, 349-364):
```csharp
internal static readonly IReadOnlySet<int> TransientLockHResults = new HashSet<int>
{ unchecked((int)0x80070020), unchecked((int)0x80070021) };
private static bool IsTransientLock(IOException exception) => TransientLockHResults.Contains(exception.HResult);

private async Task RetryOnLockAsync(Action action, CancellationToken cancellationToken)
{
    for (int attempt = 1; ; attempt++)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try { await Task.Run(action, cancellationToken).ConfigureAwait(false); return; }
        catch (IOException ex) when (attempt < MaxAttempts && IsTransientLock(ex))
        { await Task.Delay(RetryDelay, _timeProvider, cancellationToken).ConfigureAwait(false); }
    }
}
```
Add a set parameter; only `MoveDirectoryAsync` (line 187-188) passes {0x05, 0x20, 0x21} (compare `HResult & 0xFFFF`); the other four call sites (:103, :118, :156, :192) keep the shared set. Update the stale remark at lines 34-36 ("RST-12 records the codes ..."). Existing retry tests to extend: `tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs` (~line 63, `FakeTimeProvider`).

2. **`DeleteTree` link test (IN-04)**. Current (lines 383-387) treats every `ReparsePoint` as a link. Replace with `ReparseRules.IsDirectoryLink(path, attributes)` (existing public static in `IO/ReparseRules.cs`) so a OneDrive placeholder folder is deleted as content while real links stay links; apply the same at the per-entry check (:398).

3. **Bounded extraction (D11)**. `ExtractionEntry(EntryPath, LastWriteUtc)` (`ArchiveContracts.cs:54`) gains an expected length; `ExtractOneAsync`/`CopyAsync` (`:568-581`) fails with `InvalidDataException` at `length + 1` bytes plus a 32 GiB running cap. Existing extractor structure to keep (lines 257-318): `ValidatePlan`, destination must not exist (`:261-264`), `ResolveInside(root, entry)` zip-slip defence, `File.SetLastWriteTimeUtc(target, plan LastWriteUtc)`. Tests that construct `ExtractionEntry` must be updated (assumption A4).

Keep the file as the single RS0030-exempt file; no new `Directory.*` / `ZipFile` mutation outside it (`build/BannedSymbols.Mutations.txt`).

---

### `src/SavegameBunker.Core/Outcomes/ErrorCode.cs` + `Strings.resx` + `Strings.Designer.cs` (modify)

Analog: existing members. Every new member needs `[ErrorParameters(...)]` with a doc line naming the argument, a resx `Error_<Member>` string with `{0}`..`{n-1}`, a `<comment>`, and a designer property (build does not run the generator; `ResxCoverageTests` checks the designer too).

**Enum member pattern** (`ErrorCode.cs:216-220, 261-262`):
```csharp
/// <summary>An archive that was listed or named is not on disk ... The first argument is the archive path.</summary>
[ErrorParameters("path")]
ArchiveNotFound,
```
**resx pattern** (`Strings.resx:159-162`):
```xml
<data name="Error_ArchiveNotFound" xml:space="preserve">
  <value>The backup "{0}" could not be found. It may have been moved or deleted.</value>
  <comment>ErrorCode.ArchiveNotFound; {0} is the archive path.</comment>
</data>
```
**designer pattern** (`Strings.Designer.cs:246-248`): `public static string Error_ArchiveNotFound { get { return ResourceManager.GetString("Error_ArchiveNotFound", resourceCulture); } }`. Append new members at the end of the enum (existing ordering is append-only; last is `GameNotInCatalog`). Candidate set (research D14): `ArchiveTooLarge`, `ArchiveNotInBackupFolder`, `SaveFolderInUse`, `SwapFailed`, `RestoreInterrupted`, `SaveFolderNoSibling`, `SaveFolderParentMissing`, `SaveFolderChanged`, `JournalInvalid`. Resx text is English; wording of any D-08 result with no UI-SPEC copy is Phase 7's job, but codes with parameters must exist now. App test: `tests/SavegameBunker.App.Tests/ResxCoverageTests.cs` (Windows only).

---

### `src/SavegameBunker.Core/EngineServices.cs` (modify; composition)

Analog: itself. D-11 asks `Create(...)` to take the journal folder. `AppLocations(ExeDirectory, LocalDataRoot)` already is "the per-user folder for journals, logs and settings" (doc line 15), so the smallest change that satisfies D-11 is to read `locations.LocalDataRoot` and append `journals` inside Core (research D9 says exactly this). If a separate parameter is chosen instead, the plan must justify it and update every caller: `AppComposition` (App), `V2Driver.cs:26-38`, `tests/SavegameBunker.Core.Tests/TestEngine.cs:25-37`, and any `EngineServices.Create` call in tests (`grep -rn "EngineServices.Create" src tests`).

**Existing wiring pattern to extend** (lines 31-57, 100-125): private ctor builds services in dependency order after `Layout`/`Archives`; public get-only properties with XML doc; `Create` does `ArgumentNullException.ThrowIfNull` per parameter then `new EngineServices(...)`. Add `public IRestoreEngine Restore { get; }` and `public RestoreRecovery Recovery { get; }`.

---

### `src/SavegameBunker.Core/Backup/StatusEngine.cs` (modify; D-04)

Analog: itself. Current flow: `FindBaselineAsync(listing.Archives, ct)` returns the first non-partial archive whose manifest is complete (`StatusEngine.cs:170-191`), then `CompareWithBaseline` (`:141-160`) reads equal via `Diff.Compare(..., DiffOptions.ManifestMetadata)` or `_provenEqual.IsProvenEqual`, else `Changed`.

**Excerpt to extend** (lines 145-149):
```csharp
bool equal = Diff.Compare(manifest.ToSnapshot(live.Root), live, DiffOptions.ManifestMetadata).IsEqual;
if (equal || _provenEqual.IsProvenEqual(game, baseline, live))
{
    return new StatusVerdict(StatusVerdictKind.UpToDate, newest.TakenAt, null);
}
```
D-04: on mismatch only, iterate the remaining complete v2 archives (newest first) with the same `_store.ReadManifestAsync` + `Diff.Compare` at the same level; on a match return `UpToDate` carrying a reference to the matched archive (needs a field on `StatusVerdict`/`StatusReport`; see `StatusVerdict.cs`, `StatusReport.cs`). Preserve: partial archives skipped, a manifest that cannot be read is skipped and never fails the check, `ct.ThrowIfCancellationRequested()` after each read (`:181`), and OD24 behaviour of `ProvenEqualCache` unchanged. Planner measures cost (one manifest read per archive, only on mismatch) and may cap with a stated reason. Update the class remark (verdict precedence step 7) and the acceptance mapping in `V2Driver.Status.cs:22-30` if the report shape changes. Tests: extend `tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs`.

---

### `tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs` (modify; add `RunAfter`)

Analog: itself. Follow the `CancelAfter` mode exactly: enum value + doc (lines 5-22), private ctor argument + `internal` property (lines 30-47), static factory with `ArgumentNullException.ThrowIfNull` (lines 76-80), and a `case` in `End` (lines 258-283):
```csharp
case FaultMode.CancelAfter:
    Volatile.Write(ref _triggered, true);
    _plan.Source!.Cancel();
    break;
```
New `FaultPlan.RunAfter(int callIndex, Action sideEffect)`: `End` sets `_triggered`, runs the action, stays alive. Use it after the move-aside call to create the live folder **with a file inside** (non-empty so `Directory.Move` onto it fails on Linux and Windows; PITFALLS P-04). The class remark says the member list is kept complete by `FileOperationsSeamTests`; no new seam member is added so this stays green. Do not add a guard for the wrapper (tooling freeze).

**Crash-sweep usage** (`FaultHarness.cs:28-57`; harness already supports any `FaultPlan`):
```csharp
int total = await FaultHarness.ForEachCallIndexAsync(
    planFor: n => { Reset(); return FaultPlan.CrashAfter(n); },
    runOnce: async wrapper => await RunRestoreAsync(wrapper),
    assertAfter: async (n, wrapper) => { await AssertSafeAsync(n); await AssertNextRunCleansUpAsync(n); },
    _real, maxCalls: 200);
```
Run it four times (`FailBefore`, `CrashAfter`, `Tear`, `CancelAfter`) as `BackupEngineFaultTests` does.

---

### `tests/SavegameBunker.Core.Tests/Restore/RestoreEngineFaultTests.cs`, `RestoreRecoveryFaultTests.cs` (new; crash tests)

Analog: `tests/SavegameBunker.Core.Tests/Backup/BackupEngineFaultTests.cs` (exact) and `Catalog/CatalogFaultTests.cs`.

**Skeleton to copy** (`BackupEngineFaultTests.cs:15-66`): `sealed class ... : IDisposable` owning a world (`BackupWorld`, defined in `Backup/BackupEngineTests.cs`; extend or reuse), a real `PhysicalFileOperations(_world.Clock)`, `private static CancellationToken Ct => TestContext.Current.CancellationToken;`, a synchronous `Reset()` because `planFor` is synchronous, a `DryRunAsync` asserting the exact call-member sequence (`Assert.Equal(["DeleteFileAsync", "CreateDirectoryAsync", ...], wrapper.CallLog.Select(call => call.Member))`) so a reordered swap fails, `AssertSafeAsync(n)` as the oracle, `[Fact] [Trait("Behavior", "BHV-...")]` per test. For restore the oracle is "after any stop, fresh engine + real file ops, `Recovery.AssessAsync` lands in a table row and `ExecuteAsync` restores either the old or the new complete set, never a mix" (RST-11). Include a test that the journal publish index precedes the first `ExtractArchiveAsync` (RESEARCH validation map, RST-06) and one that no `CallLog` path equals the link path.

**Fresh-process drill**: no in-repo analog (see "No Analog Found").

---

### `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs` (modify; flip `Pending.Op`)

Analog: `V2Driver.Backup.cs` (exact; same Match-to-driver-record mapping and `MapFailure` fail-closed switch).

**Current stub** (whole file, lines 7-14): `=> Pending.Op<Task<RestoreOutcome>>(Slice.Restore, nameof(RestoreAsync));`. Replace with a real body following `BackupAsync` (`V2Driver.Backup.cs:15-70`):
```csharp
var load = await OpenCatalogAsync(catalogPath);
if (load.Fatal is not null) { return Failed(BackupFailureCode.CatalogUnavailable, subject: null); }
var entry = load.Data.Games.Single(game => game.Id == gameId);
var engineRequest = new CoreBackup.EnsureBackupRequest(load, CoreDomain.GameId.Create(gameId)!, options,
    new CoreProgress.OperationId(Interlocked.Increment(ref _operations)));
var result = await _engine.Backup.EnsureBackupAsync(engineRequest, progress is null ? null : new PackedBytes(progress), ct);
return result.Match(created: ..., reused: ..., partialBackup: ..., nothingToProtect: ..., failed: failed => MapFailure(failed, entry.DisplayName), cancelled: _ => ...);
```
Rules to copy: `using CoreX = SavegameBunker.Core.X;` aliases (the Acceptance project also has a `RestoreOutcome`), a synchronous private `IProgress<>` adapter (a `Progress<T>` posts to the thread pool and arrives late, `V2Driver.Backup.cs:73-83`), and `MapFailure` ending in `_ => throw new InvalidOperationException($"The driver has no mapping for the ... failure {error.Code}.")` so an unmapped `ErrorCode` fails loudly. Driver contract (`IRestoreDriver.cs`): `RestoreFailureCode` (9 members incl. `SafetyBackupFailed`, `SafetyBackupIncomplete`, `ArchiveNotInBackupFolder`), `RestoreWarningKind.LeftoverFolder`/`SkippedPath`, `PromptInfo` (`SaveFolder`, `SafetyArchivePath` asserted null at ask time, RestoreContract.cs:175). The driver builds a `StoredArchive` from the path by listing the game's archive folder (`_engine.Archives.List`), or a record from the path alone when it is not listed (BHV-RESTORE-008/016), and lets the engine produce `ArchiveNotInBackupFolder`/`ArchiveNotFound`. Contracts never see Core types (class remark of `V2Driver.cs:8-15`).

**Allowance gate**: `scripts/skip-allowance.json` is `{ "pendingAllowedSlices": ["Restore"] }`; set to `[]` in the exit plan (empty array is supported; fixture `bad-pending-over-allowance/allowance.json`). Not in a legacy-deleting commit (D-10). `V1Driver` and the `_V1` classes are untouched.

Also modify `V2Driver.cs` constructor (lines 26-38): journal folder under a per-driver or shared temp root (D-11; Pitfall 2: GUID names so journals never collide).

---

### `tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs` / `PhysicalFileOperationsTests.cs` / probe test

Analogs: the files themselves (`FakeTimeProvider`-driven retry loop in `IO/PhysicalFileOperationsTests.cs` ~l.63-90).

Probe test `RestoreSwapHResultProbeTests` (D-03/D4): Windows-only; skip with the existing vocabulary in `scripts/test-vocabulary.psd1` (`platform: deny-acl`, `platform: symlink`, `platform: file-lock`, `platform: junction`). It is a test, not a guard (tooling freeze). Records type + `HResult` through `ITestOutputHelper` for: open FileStream in folder, child process cwd inside, ACL deny on parent, directory symlink as save folder, move-in onto recreated live (0x800700B7), delete aside with held file (0x80070020). Pin with `Assert.Equal` only after the windows-latest values are read from CI; the classifier task closes after that.

---

### Wiki pages (modify/new)

Analog: `docs/wiki/behaviors/restore-swap.md`. Frontmatter (`type`, `description`, `last_verified`, `status`, `applies_to`, `sources`) then one entry per behavior:
```markdown
### BHV-RESTORE-001 — A backup round-trips through restore
- **Test:** `RestoreContract.Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService@v1.0.2`
- **Why it matters:** [The save folder is never left half-written](../invariants/save-folder-never-half-written.md): ...
```
New Core-side behaviors (crash sweep, recovery table, trash rename, status vs non-newest archive) get `BHV-` ids in the matching behavior page in the same commit as the test (`[Trait("Behavior", "BHV-...")]` as in `BackupEngineFaultTests.cs`). Update `invariants/restore-ordering.md` for the trash rename (D-01), add a `log.md` entry, link new pages in `index.md`. Run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing. Docs in CLAUDE.md/SPEC.md "Restore order" get the "rename aside to trash, delete it" wording (D-01). Do not edit `legacy/`.

## Shared Patterns

### Never throw across the boundary; typed results with parameters
**Source:** `BackupEngine.cs:130-138`, `ArchiveStore.cs:231-261`, `Outcomes/OperationError.cs:34-44`
**Apply to:** `RestoreEngine`, `RestoreRecovery`, `JournalStore`, `ArchiveInspector`, `ExtractionVerifier`
```csharp
catch (OperationCanceledException) when (ct.IsCancellationRequested) { return Result.Cancelled<Manifest?>(); }
catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex)) { return Result.Fail<Manifest?>(OperationError.Of(ErrorCode.ArchiveCorrupt, path).WithDetail(ex.Message)); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Result.Fail<Manifest?>(ArchiveOpener.ToError(path, ex)); }
```
`OperationError.Of(code, args...)` + `.WithCause(...)` + `.WithDetail(...)` (diagnostics only, never prose).

### Cancellation and cleanup
**Source:** `Outcomes/Cancellable.cs` (`RunAsync(body, onCancelled, cleanup, token)`); cleanup runs under `CancellationToken.None`. Restore checks the token only at stage boundaries (class remark) and ignores it from the swap on.

### Disk mutations only through `IFileOperations`; time only through `TimeProvider`
**Source:** `IO/IFileOperations.cs` (12 `[Mutating]` members + `OpenSharedReadAsync`), `build/BannedSymbols.*.txt`. Restore needs no new seam member: aside/in/trash = `MoveDirectoryAsync`, cleanup = `DeleteDirectoryAsync`, extract = `ExtractArchiveAsync`, journal = `CreateDirectoryAsync` + `WriteDurableAsync` + `PublishNewAsync` + `DeleteFileAsync`. Wall clock: inject `TimeProvider` like `BackupEngine._clock`; `Guid.NewGuid()` is allowed.

### Class conventions
Sealed unless a reason, file-scoped namespaces, `internal` constructors on engine services, XML docs that explain why and cite requirement ids (BackupEngine class doc is the model).

### Path validation
**Source:** `Paths/ArchiveEntryPath.cs` (`Validate`, `ZipName`), `Paths/WindowsPathComparer.cs`. One validator; never a second one.

### Test conventions
`[Trait("Behavior", "BHV-...")]` on tests that back a wiki entry; `TestContext.Current.CancellationToken`; build engines through `TestEngine.Create` (which calls `EngineServices.Create`); `FakeTimeProvider` for retry loops; tests on Linux must be portable (no ACL/symlink without a `platform:` skip).

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `tests/SavegameBunker.Drill/` (console exe for the fresh-process drill, D17) | test host | process boundary | No existing console test host or `Process`-spawning test; `xunit.v3` assemblies cannot be re-entered as a worker. Planner uses RESEARCH D17 (ProjectReference with `ReferenceOutputAssembly="false"`, links the fault wrapper sources, `Environment.FailFast` at the planned index) and must run `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Architecture"` in the plan that adds it to see which architecture guards (`RepoPaths.V2ProjectFiles()`) it trips. Respect the tooling freeze: no new guard to cover it. |

## Out of scope (do not map)

- Any deletion or edit under `legacy/`, `tests/SavegameBunker.Acceptance.V1/`, `V1Driver`, `release.yml`, `test.yml -MinV1Results` (D-10; research section "Retirement of legacy/" is withdrawn).
- Bulk restore API (D-09), recovery prompt XAML and copy (Phase 7, D-12), UI-SPEC edits (list E).

## Metadata

**Analog search scope:** `src/SavegameBunker.Core/{Backup,IO,Restore,Outcomes,Progress,Layout,Paths}`, `src/SavegameBunker.App/Properties`, `tests/SavegameBunker.Core.Tests/{Backup,Faults,Catalog,IO}`, `tests/SavegameBunker.Acceptance/{V2,Driver}`, `docs/wiki/behaviors`
**Files read:** IRestoreEngine, EngineServices, BackupEngine (1-260), PhysicalFileOperations (1-440), StatusEngine, ManifestJson (1-150), ErrorCode (parts), OperationError, Cancellable, ArchiveVerifier (head), ArchiveStore (225-285), StoredArchive, LayoutChecker (60-100), EnsureBackupResult (380-415), FaultInjectingFileOperations, FaultHarness, FaultInjectionTests (head), BackupEngineFaultTests (1-120), CatalogFaultTests (head), V2Driver, V2Driver.Backup/Restore/Status, Pending, TestEngine, restore-swap.md (head), resx/designer excerpts
**Pattern extraction date:** 2026-12-12
