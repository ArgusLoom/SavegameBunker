# Phase 2: Skeleton and contracts - Pattern Map

**Mapped:** 2026-12-09
**Files analyzed:** 44 new/modified (grouped where one analog serves a family)
**Analogs found:** 31 / 44 (rest: no v1 analog, use RESEARCH.md patterns)

All analog paths below are git-tracked (verified with `git ls-files`). v1 source paths are given at their
pre-move location `src/SavegameBunker/...`; after plan 02-01 they live under `legacy/SavegameBunker/...`
and the excerpts stay valid (move is byte-identical). Cite v1 as `path@v1.0.2` in anything wiki-linted.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `legacy/Directory.Build.props`, `legacy/.editorconfig` | config | n/a | `Directory.Build.props` (root) | role-match |
| `Directory.Build.props` (root, stays non-strict) | config | n/a | itself (unchanged) | exact |
| `src/Directory.Build.props`, `tests/Directory.Build.props`, `tests/fixtures/api-bans/Directory.Build.props` | config | n/a | `Directory.Build.props` (root) + RESEARCH Pattern 1 | role-match |
| `src/.editorconfig`, `tests/.editorconfig` | config | n/a | none (repo has no `.editorconfig`) | none |
| `build/BannedSymbols.*.txt` | config | n/a | none | none |
| `src/SavegameBunker.Core/SavegameBunker.Core.csproj` | config | n/a | `tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj` (plain net10.0) | role-match |
| `src/SavegameBunker.App/SavegameBunker.App.csproj` | config | n/a | `legacy/SavegameBunker/SavegameBunker.csproj` | exact |
| `tests/SavegameBunker.Core.Tests/*.csproj`, `tests/SavegameBunker.App.Tests/*.csproj` | config | n/a | `tests/SavegameBunker.Acceptance/*.csproj` / `Acceptance.V1/*.csproj` | exact |
| `tests/SavegameBunker.Acceptance/*.csproj` (modified: ProjectReference Core, TimeProvider.Testing) | config | n/a | itself | exact |
| `tests/SavegameBunker.Acceptance.V1/*.csproj` (modified: repoint to `legacy/`) | config | n/a | itself | exact |
| `SavegameBunker.sln` (modified) | config | n/a | itself | exact |
| `Core/Paths/PathResolver.cs` (instance over `KnownFolderValues`) | service | transform | `src/SavegameBunker/Services/PathResolver.cs` | exact (leaf copy) |
| `Core/Paths/PathCompare.cs` / `WindowsPathComparer.cs` | utility | transform | `src/SavegameBunker/Services/PathCompare.cs` | role-match |
| `Core/Names/GameId.cs` | model (value type) | transform | `src/SavegameBunker/Services/IdSlug.cs` | exact (leaf copy) |
| `Core/Names/ArchiveName.cs`, `ArchiveEntryPath.cs` | model (value type) | transform | none in v1 code; fixtures `Fixtures/archives/v1/*.zip` give the name forms | none |
| `Core/Paths/KnownFolderValues.cs` (Core copy) | model | n/a | `tests/SavegameBunker.Acceptance/Driver/CommonRecords.cs:60-65` | exact |
| `App/Platform/KnownFolders.cs` (P/Invoke, produces `KnownFolderValues`) | service | request-response (OS call) | `src/SavegameBunker/Services/KnownFolders.cs` | exact (leaf copy) |
| `App/Platform/WindowsPathCanonicalizer.cs` | service | request-response (OS call) | `KnownFolders.cs` (P/Invoke shape only) | partial |
| `Core/Paths/IPathCanonicalizer.cs` + portable impl | service | transform | none | none |
| `Core/Outcomes/*` (typed outcomes, error codes, `Cancelled`) | model | request-response | `src/SavegameBunker/Models/OperationResult.cs` (the thing being replaced) | role-match |
| `Core/Outcomes/Cancellable.cs` | utility | request-response | none | none |
| `Core/Outcomes/OperationProgress.cs` | model | streaming | `tests/SavegameBunker.Acceptance/World/RecordingProgress.cs` (consumer side) | partial |
| `Core/Io/IFileOperations.cs`, `PhysicalFileOperations.cs` | service | file-I/O | `src/SavegameBunker/Services/BackupService.cs`/`RestoreService.cs` (mutations being centralised; not excerpted) | partial |
| `Core/Io/FileSystemFault.cs` (if kept) | utility | file-I/O | `src/SavegameBunker/Services/FileSystemFault.cs` | exact (leaf copy) |
| `Core.Tests/FaultInjectingFileOperations.cs` + harness | test infra | file-I/O | none | none |
| `Core/Contracts/*` (Snapshot, Diff, EnsureBackupResult, RestorePlan, facades) | model/contract | request-response | none | none |
| `Core/Queue/OperationQueue.cs` | service | event-driven | none (v1 `StatusSweepCoordinator`/`BulkBackupCoordinator` are UI-bound, the design being replaced) | none |
| `Core/Engine/EngineServices.cs` | service (factory) | request-response | `tests/SavegameBunker.Acceptance.V1/V1Driver.cs` ctor (wiring shape) | partial |
| `Acceptance/Driver/V2Driver*.cs` (partials per slice) | driver | request-response | `tests/SavegameBunker.Acceptance.V1/V1Driver*.cs` | exact |
| `Acceptance/Driver/Pending.cs` | utility | n/a | `PathsContract.cs:559-570` (`Assert.Skip` idiom) | role-match |
| `Acceptance/*Contract_V2.cs` | test | request-response | `tests/SavegameBunker.Acceptance.V1/PathsContract_V1.cs` | exact |
| `Acceptance/ContractCompletenessTests.cs` (generalised with suffix) | test | transform | `tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs` | exact |
| `Acceptance` self-test platform gates (3 Linux failures) | test | n/a | `Layouts/Capabilities.cs` | exact |
| `Core.Tests` architecture/ban guards/fixture builds | test | batch | none (reflection + csproj parse is new) | none |
| `Core.Tests` OperationQueue/value-type tests | test | unit | v1 `tests/SavegameBunker.Tests/IdSlugTests.cs`, `PathCompareTests.cs` (read from tag `v1.0.2` after deletion) | role-match |
| `scripts/check-test-skips.ps1` (modified) | script | batch | itself | exact |
| `scripts/test-vocabulary.psd1`, `scripts/skip-allowance.json` (modified) | config | n/a | themselves | exact |
| `scripts/fixtures/check-test-skips/<new-case>/` | test fixture | n/a | `good-pending-allowed-slice/`, `bad-pending-over-allowance/` | exact |
| `.github/workflows/test.yml` (modified: Linux job) | config | batch | itself | exact |
| `.github/workflows/release.yml` (modified: repoint paths) | config | batch | itself (lines 57, 80, 104 per RESEARCH) | exact |
| `CLAUDE.md`, `README.md` (modified) | docs | n/a | themselves | exact |

## Pattern Assignments

### `Core/Names/GameId.cs` (value type, transform) - copy rule from `IdSlug`

**Analog:** `src/SavegameBunker/Services/IdSlug.cs` (82 lines)

Keep the reserved-name set and the character rule; move validation into a constructor/`TryCreate` so an
invalid id cannot exist (B1). Add `COM0`/`LPT0` per RESEARCH A6. Keep `Derive` (lines 52-81) as a static on
the type; V2Driver `DeriveId` calls it.

**Core rule** (lines 16-44):
```csharp
private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.Ordinal)
{
    "con", "prn", "aux", "nul",
    "com1", ... "com9",
    "lpt1", ... "lpt9",
};

public static bool IsSafe(string id)
{
    if (id.Length == 0) return false;
    foreach (var c in id)
    {
        var ok = c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '-';
        if (!ok) return false;
    }
    return !ReservedDeviceNames.Contains(id);
}
```
Adapt: `public static class` becomes `sealed record struct`/`sealed class` with factory; v2 rules per R1: comments
trimmed to the why; `public` contract type in Core (RESEARCH Pattern 3).

---

### `Core/Paths/PathResolver.cs` (service, transform) - instance over `KnownFolderValues`

**Analog:** `src/SavegameBunker/Services/PathResolver.cs` (175 lines)

Must change (R1): the five `Environment.GetFolderPath`/`KnownFolders.SavedGames` calls become reads of the
injected `KnownFolderValues` (lines 61, 69, 80-82 in `TryResolve`; 145-149 in `ToTemplate`). The `out`
parameters and prose error strings go away: return a typed result with a failure code and subject (the V2Driver
maps it to `PathResolution(Ok, Path, PathFailureKind?, Subject)`).

**Keep verbatim (logic):** variable regex and the "only five documented variables" rule, lines 27-30 and 74-95:
```csharp
private static readonly Regex VariableToken = new("%[^%]+%", RegexOptions.Compiled);
// only %APPDATA% %LOCALAPPDATA% %USERPROFILE% (+ pseudo-vars) are expanded -- NOT ExpandEnvironmentVariables
var unresolved = VariableToken.Match(expanded);
if (unresolved.Success) { /* typed failure: UnresolvedVariable, subject = unresolved.Value */ }
```
**Failure kinds to preserve** (mirror the V1 message table at `V1Driver.Paths.cs:17-30`): `Empty` (line 47),
`UnresolvedVariable` (93), `NotAbsolute` (111), `Unusable` (117, wraps the caught exception).

**Substitute-only-when-resolvable pattern** (lines 60-72): a null/empty folder leaves the token so the
leftover-% guard reports `unresolved variable %DOCUMENTS%`. Keep this behaviour with `KnownFolderValues.Documents is null`.

**ToTemplate "longest root wins"** (lines 143-173): keep the candidates array shape, fed from `KnownFolderValues`.

**Windows-literal caveat:** this logic uses host `Path` (lines 97-107). Per RESEARCH Pitfall 1 the Paths tests
with backslash/drive/UNC literals skip on Linux with `platform: windows-paths`; do not add a Windows-semantics
model in Core.

---

### `Core/Paths/WindowsPathComparer.cs` / path containment (utility, transform)

**Analog:** `src/SavegameBunker/Services/PathCompare.cs` (50 lines), `IsSameOrInside` + `Normalize` (lines 28-49).

```csharp
internal static string Normalize(string path)
{
    var full = Path.GetFullPath(path);
    return Path.EndsInDirectorySeparator(full) && full.Length == Path.GetPathRoot(full)?.Length
        ? full
        : Path.TrimEndingDirectorySeparator(full);
}
internal static bool IsSameOrInside(string candidate, string parent)
{
    var child = Normalize(candidate);
    var root = Normalize(parent);
    var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
    return child.Equals(root, StringComparison.OrdinalIgnoreCase)
        || child.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}
```
Keep the drive-root rule (trailing separator kept on `E:\`) and the "never append a second separator" rule. The new
`WindowsPathComparer` (NFC then OrdinalIgnoreCase, CONT-03) is not in v1; add the ICU canary and
`InvariantGlobalization=false` per RESEARCH Pitfall 5. Existing tests to port: `tests/SavegameBunker.Tests/PathCompareTests.cs`
(deleted by this phase; read via `git show v1.0.2:tests/SavegameBunker.Tests/PathCompareTests.cs`).

---

### `App/Platform/KnownFolders.cs` (service, OS request-response)

**Analog:** `src/SavegameBunker/Services/KnownFolders.cs` (56 lines): copy nearly whole.

**P/Invoke + free pattern** (lines 21-55):
```csharp
private static readonly Guid FolderId_SavedGames = new("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
[DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr pv);
...
var hr = SHGetKnownFolderPath(FolderId_SavedGames, 0, IntPtr.Zero, out var ptr);
if (hr != 0 || ptr == IntPtr.Zero) return null;
try { return Marshal.PtrToStringUni(ptr); } finally { CoTaskMemFree(ptr); }  // caller must free
```
Adapt: add a factory building `KnownFolderValues` (the build pattern is at `V1Driver.cs:30-35` with `NullIfEmpty` for
Documents). The `(file, entry point)` pair `SHGetKnownFolderPath` must be listed in the P/Invoke inventory allowlist
(RESEARCH Pattern 10 item 4). Entry points `CoTaskMemFree` must be listed too (the research list omits it; add it).

---

### `Core/Paths/KnownFolderValues.cs`

**Analog:** `tests/SavegameBunker.Acceptance/Driver/CommonRecords.cs:60-65` (already defined in the Acceptance
project, namespace `SavegameBunker.Acceptance.Driver`):
```csharp
public sealed record KnownFolderValues(string? Documents, string? SavedGames, string AppData, string LocalAppData, string UserProfile);
```
**Planner warning:** `IEngineDriver.Folders` (IEngineDriver.cs:36) and V1Driver use this Acceptance-owned type, and
Acceptance will now reference Core. Decide once: either Core defines its own `KnownFolderValues` and V2Driver maps
to the Acceptance one (keeps the "no engine type leaks into a contract" rule, `IEngineDriver.cs:22-25`), or the Acceptance
record is removed. Recommend the first (two records, one map line in `V2Driver`).

---

### `Acceptance/Driver/V2Driver.cs` + `V2Driver.<Slice>.cs` (driver, request-response)

**Analog:** `tests/SavegameBunker.Acceptance.V1/V1Driver.cs` + `V1Driver.Paths.cs` (partial per slice so plans never edit the same file).

**Skeleton** (V1Driver.cs:12-24):
```csharp
public sealed partial class V1Driver : IEngineDriver
{
    public V1Driver() { ... }
    public DriverKind Kind => DriverKind.V1;
    public KnownFolderValues Folders { get; } = new(...);
    public async Task NextBackupMomentAsync() { ... }
}
```
V2: `DriverKind.V2`; `Folders` is a fixed fake set (temp-root based) passed to `EngineServices.Create`;
`NextBackupMomentAsync` advances `FakeTimeProvider` (replaces V1's `Task.Delay` wait at lines 42-50 which is banned in v2).

**Paths slice** (V1Driver.Paths.cs:32-49): one-line delegations, to mirror via `EngineServices.Paths` (RESEARCH A13):
```csharp
public PathResolution Resolve(string? template, string? baseDir) { ... }
public string ToTemplate(string absolutePath) => PathResolver.ToTemplate(absolutePath);
public bool IsSafeId(string id) => IdSlug.IsSafe(id);
public string DeriveId(string displayName) => IdSlug.Derive(displayName);
public bool IsSameOrInside(string candidate, string parent) => PathCompare.IsSameOrInside(candidate, parent);
```
V2 does not need `MessageRule`/`V1MessageMap` (typed codes map straight to `PathFailureKind`). All other slices
(`ICatalogDriver`, `IBackupDriver`, `IStatusDriver`, `IScanDriver`, `IRestoreDriver`) return `Pending.Op<T>(Slice.X, "op")`.
Operation names must match `\w+`.

---

### `Acceptance/Driver/Pending.cs` (utility)

**Analog (idiom):** `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs:559-566`:
```csharp
if (documents is null)
    Assert.Skip("platform: known-folder Documents does not resolve on this machine");
```
Use the RESEARCH Code Example `Pending.Op<T>(Slice, op)` with reason exactly `pending: slice={slice} op={op}`
(gate regex `^pending: slice=(\w+) op=\w+$`, `scripts/check-test-skips.ps1:178` / extract line 59). Does not exist yet.

---

### `Acceptance/PathsContract_V2.cs` and one `<Contract>_V2` per contract (test)

**Analog:** `tests/SavegameBunker.Acceptance.V1/PathsContract_V1.cs` (12 lines, whole file):
```csharp
public sealed class PathsContract_V1 : PathsContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();
    protected override bool IsLegacy => true;
}
```
V2: `IsLegacy => false` (decision-tagged tests then assert v2 behaviour, `AcceptanceContract.cs:19-25`). Class name
suffix `_V2` is load-bearing for the gate. Needs one per contract (Paths, Catalog, Backup, BackupLayout, Restore,
Robustness, Scan, Status); eight files.

---

### `Acceptance/ContractCompletenessTests.cs` (generalised `FindProblems`)

**Analog:** `tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs` lines 19-54. Replace hardcoded `"_V1"`
(lines 29, 35, 37) with a `suffix` parameter and move the implementation to the Acceptance assembly (RESEARCH
Code Examples). Carry over the self-tests at lines 56+ (`A_contract_without_a_v1_subclass_is_reported`, ...). Both
`_V1` and `_V2` guards call the shared implementation.

---

### `Core.Tests` / `App.Tests` / `Core` / `App` csproj files (config)

**Analog for test projects:** `tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj` (28 lines). Copy the
three package refs and the `Using Include="Xunit"` item; add `Microsoft.Extensions.TimeProvider.Testing` 10.11.1
where time is faked.
```xml
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
<PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
<PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
<ItemGroup><Using Include="Xunit" /></ItemGroup>
```
`OutputType` is `Exe` (xunit.v3). Drop `Nullable`/`ImplicitUsings` lines once they live in `src/` and `tests/`
`Directory.Build.props`. Windows variants copy `tests/SavegameBunker.Acceptance.V1/...csproj` (net10.0-windows, `UseWPF`).

**Analog for App:** `src/SavegameBunker/SavegameBunker.csproj` lines 1-40 (WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2
are the only shipping packages; keep `Version`, `ApplicationManifest`, `GenerateDocumentationFile`, `NoWarn` comment
style; the `PublishSingleFile` conditional PropertyGroup at lines 29-37 is copied unchanged in phase 9, not now).
**Analog for Core:** plain net10.0 from the Acceptance csproj (no `OutputType`).

**Acceptance.V1 repoint** (Acceptance.V1.csproj line 20): `..\..\src\SavegameBunker\SavegameBunker.csproj` becomes
`..\..\legacy\SavegameBunker\SavegameBunker.csproj`. Acceptance gains `<ProjectReference Include="..\..\src\SavegameBunker.Core\...">`.

---

### `legacy/Directory.Build.props` and the strict props files (config)

**Analog:** root `Directory.Build.props` (11 lines): the repo's only props file; stays as written (non-strict,
`EnableWindowsTargeting` only). Chain new files to it with the RESEARCH Pattern 1 `GetPathOfFileAbove` import. Verify
the expression with `dotnet msbuild <csproj> -getProperty:TreatWarningsAsErrors` (RESEARCH A5).
Root `.editorconfig`: none exists; do not create one with analyzer severities.

---

### `scripts/check-test-skips.ps1` (modified)

**Analog:** itself. Insert points:

- `$isV1` classification (extract line 17): add `$isV2 = $class.EndsWith('_V2', [StringComparison]::Ordinal)`, count `$countsV2`.
- `pending` branch (extract lines 58-66; real file ~line 177-185): add the `elseif (-not $isV2)` rule mirroring the decision rule shape at extract lines 40-41:
```powershell
} elseif (-not $isV1) {
    $rule = "decision skip is allowed only in a class ending _V1 (class '$class')"
```
- Floor check (extract lines 82-85): add a `-MinV2Results` parameter and the same message form as the V1 branch; Linux job passes only `-MinV2Results`.
- Summary table (lines 88-90): add an `_V2` row.
- Violation output via `Write-Violation $name $rule; $errors++`.

**Self-test fixtures:** copy the directory layout of `scripts/fixtures/check-test-skips/good-pending-allowed-slice/`
(`case.psd1`, `allowance.json`, `results/sample.trx`) and `bad-pending-over-allowance/`. New cases: `bad-pending-in-v1-class`,
`bad-v2-below-minimum`, `good-v2-minimum`. They run through `scripts/test-scripts.ps1`.

**Vocabulary:** `scripts/test-vocabulary.psd1:8` add `'windows-paths'` to `PlatformCapabilities`.
**Allowance:** `scripts/skip-allowance.json` currently `{ "pendingAllowedSlices": [] }`; set to `["Catalog","Backup","Status","Scan","Restore"]`.

---

### `Acceptance/Layouts/Capabilities.cs` use for the 3 Linux-failing self-tests

**Analog:** `tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs` lines 13-38: probes return `null` or a `platform: <cap> <detail>` reason; call-site idiom:
`if (Capabilities.X(dir) is { } why) Assert.Skip(why);`. Apply to `LayoutGeneratorSelfTests` and `TempRootSelfTests` (files in `LayoutSelfTests/`) for `file-lock` / `deny-acl`; for Windows-literal Paths tests use a new `windows-paths` capability returning a reason on non-Windows.

---

### `.github/workflows/test.yml` (modified) - add Linux job, repoint cache key

**Analog:** itself. Keep job id `test` for Windows (RESEARCH A9). Line 51 cache key: replace
`src/SavegameBunker/SavegameBunker.csproj` with `src/**/*.csproj`. Line 16: triggers `branches: [dev/refactoring, main]` (A4).
Reuse the pinned action SHAs from lines 40, 43, 48 verbatim. Gate step pattern (lines 71-81): `hashFiles` guard + required-on-dev
check; the Windows gate command becomes `-MinV1Results 1 -MinV2Results 1`. Linux job runs named projects, never the sln:
`dotnet test tests/SavegameBunker.Core.Tests` and `dotnet test tests/SavegameBunker.Acceptance` with `--logger trx --results-directory TestResults`
then `./scripts/check-test-skips.ps1 ... -MinV2Results 1`. Build step: `dotnet build SavegameBunker.sln -c Release` stays on Windows.
`release.yml` lines 57, 80, 104 reference `src/SavegameBunker/SavegameBunker.csproj` and move to the App csproj/legacy per the release decision (phase 9); in phase 2 repoint to `legacy/SavegameBunker/SavegameBunker.csproj` so tags still ship v1.

---

### `Core/Outcomes/*` (typed outcomes, error codes)

**Analog (what it replaces):** `src/SavegameBunker/Models/OperationResult.cs` lines 17-22:
```csharp
public sealed record OperationResult(bool Success, string Message, bool Cancelled = false, bool HasWarning = false)
{
    public static OperationResult Ok(string message) => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
    public static OperationResult Cancel(string message) => new(false, message, Cancelled: true);
}
```
Keep: sealed record, static factory methods, first-class `Cancelled` distinct from failure (doc lines 7-11: "declining
changes nothing"). Drop: `string Message` (B2: error code plus parameters; text only in App `.resx`) and boolean flags.
`FileSystemFault.cs` (`ex is IOException or UnauthorizedAccessException`, line 17) is a reusable leaf for the engine's catch-and-skip sites.

---

### `Core/Contracts/*`, `Core/Queue/OperationQueue.cs`, `Core/Io/*`, `Core.Tests` fault harness and guards: no analog

Use RESEARCH Patterns 4-11 (seam table, decorator modes with dead state, `Cancellable.Run`, contract sketches, single-slot queue, guard tests, nested-build fixtures). Style rules to copy from the v1 code base: sealed classes, file-scoped namespaces, XML doc comments explaining why.
For `EngineServices.Create` the only structural analog is the `V1Driver` constructor (V1Driver.cs:15-22), which wires a service and passes it to a dependent one (`new RestoreService(_backup)`).
For `OperationQueue` tests use `RecordingProgress<T>` (`tests/SavegameBunker.Acceptance/World/RecordingProgress.cs`, 28 lines; Core.Tests must link or reference it, since Core.Tests cannot reference Acceptance unless chosen; RESEARCH says "move or link it, do not rewrite it").

## Shared Patterns

### Seal, namespace and doc comments
**Source:** every v1 file above. `public sealed class`/`record`, file-scoped `namespace X;`, XML doc on public types explaining why (e.g. `IdSlug.cs:3-7`, `KnownFolders.cs:5-18`).
**Apply to:** all new Core/App/test types; a guard test asserts Core classes are sealed.

### Platform-skip vocabulary
**Source:** `scripts/test-vocabulary.psd1:4-8` and `PathsContract.cs:559-566`. Reasons are `pending:`, `decision:`, `platform: <capability> <detail>`; capability must be in `PlatformCapabilities`.
**Apply to:** Windows-literal Paths tests, the 3 Linux-failing self-tests, `Pending.Op`.

### Partial driver per slice
**Source:** `V1Driver*.cs` (one partial per slice). **Apply to:** `V2Driver*.cs`, so slice plans never edit the same file.

### P/Invoke inventory
**Source:** `KnownFolders.cs:23-31`. Every `[DllImport]` (file, entry point) pair appears in the allowlist test. Currently planned: `SHGetKnownFolderPath`, `CoTaskMemFree`, `CreateFileW`, `GetFinalPathNameByHandleW`, `MessageBoxW`.

### Error contract
**Source:** CLAUDE.md "Error contract" + `OperationResult.cs`. Services never throw across their boundary; v2 returns typed outcomes, `CancellationToken` through every member, `Cancelled` as first-class outcome.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `.editorconfig` files, `build/BannedSymbols.*.txt` | config | n/a | repo has none; use RESEARCH "Ban entries" and ".editorconfig severities" examples |
| `Core.Tests` architecture, ban guards, nested-`dotnet build` fixtures | test | batch | no reflection or csproj-parsing tests exist; RESEARCH Patterns 10-11 |
| `IFileOperations`, `PhysicalFileOperations`, `FaultInjectingFileOperations` | service/test infra | file-I/O | v1 mutates inline in `BackupService`/`RestoreService`; no seam exists |
| `IPathCanonicalizer` (portable and Windows) | service | transform | v1 has no canonicalizer; STACK finding 7 |
| `ArchiveName`, `ArchiveEntryPath` | model | transform | no v1 type; use name forms in `Fixtures/README.md` and `archives/v1/*.zip`, crafted `archives/crafted/*.zip` |
| `Cancellable`, `OperationProgress` | utility/model | streaming | none |
| `Snapshot`, `Diff`, `EnsureBackupResult`, `RestorePlan`, facades | contracts | request-response | none |
| `OperationQueue` | service | event-driven | v1 coordinators are UI-bound and are the design being replaced |

## Metadata

**Analog search scope:** `src/SavegameBunker/Services`, `Models`; `tests/SavegameBunker.Acceptance`, `.Acceptance.V1`; `scripts/`; `.github/workflows/`; root props, sln, global.json.
**Files scanned:** about 40 read or grepped (tracked-file list reviewed in full for src, tests, scripts, .github).
**Pattern extraction date:** 2026-12-09
