# Stack Research

**Domain:** Windows desktop backup/restore tool, milestone v2.0 (Core + App split, structurally enforced safety)
**Researched:** 2026-12-08
**Confidence:** HIGH for everything marked "measured" (executed on Windows 11 and in `mcr.microsoft.com/dotnet/sdk:10.0` on Linux, SDK 10.0.404); MEDIUM for documentation-only claims

Scope: only what the NEW v2.0 capabilities need. The shipped stack (.NET 10 LTS, WPF, WPF-UI 4.3.0,
CommunityToolkit.Mvvm 8.4.2) is unchanged and was re-verified to build under the strict settings below.

## Bottom line

**The shipping app gains zero packages.** Everything v2.0 needs at runtime is in the .NET 10 BCL:
`TimeProvider`, `System.Text.Json`, `System.IO.Compression`, `System.Security.Cryptography`
(`IncrementalHash`), `Mutex`, and classic `[DllImport]` to kernel32. The hard constraint
(exactly two shipped packages, no DI/logging/serialization/auto-update library) holds without
bending it.

| Addition | Kind | Version | Where |
|----------|------|---------|-------|
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | build-only (`PrivateAssets=all`) | 5.6.0 | Core and App only (not tests, not `legacy/`) |
| `xunit.v3.mtp-off` | test-only | 4.0.4 | replaces `xunit` 2.9.3 in new test projects |
| `xunit.runner.visualstudio` | test-only | 4.0.2 | bump from 4.0.1 |
| `Microsoft.NET.Test.Sdk` | test-only | 18.12.0 | unchanged |
| `Microsoft.Extensions.TimeProvider.Testing` | test-only | 10.11.1 | test projects that touch time |

Versions read from the NuGet flat-container index on 2026-12-08. `Microsoft.Extensions.TimeProvider.Testing`
also has 11.0.1; 10.11.1 is the newest on the 10.x line and has a `net10.0` dependency group with no
dependencies (the 11.0.1 package also lists `net10.0`, so either works; stay on 10.x to match the LTS).

## Recommended Stack

### Core Technologies (all in-box, no package)

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| `TimeProvider` | BCL (.NET 8+) | Every clock read, debounce, delay, timer (B4) | Abstract class in the BCL; `Task.Delay(TimeSpan, TimeProvider, ct)`, `CreateTimer`, `GetTimestamp` all take it. Core stays Linux-testable. Measured: `FakeTimeProvider.Advance` fires timers and completes `Task.Delay` synchronously, so debounce tests need no polling. |
| `System.Text.Json` | in shared framework | `manifest.json`, restore journal (`RestorePlan`), `settings.json` | Already used for the catalog. .NET 10 adds `JsonSerializerOptions.Strict` (measured: unmapped members disallowed, duplicate properties disallowed, nullable annotations respected, case-sensitive, no comments, no trailing commas). The source generator is in-box too (compiled with no package reference). |
| `System.IO.Compression` | in shared framework | Archive write/read/verify | See finding 5: .NET 10 also has async ZIP APIs; entry times are DOS times and must not be trusted. |
| `System.Security.Cryptography.IncrementalHash` / `SHA256.HashDataAsync` | in shared framework | Persisted SHA-256 (C3), skip-if-unchanged (C4) | `IncrementalHash` gives per-chunk progress, cancellation and MB/s; hash while copying into the ZIP entry. `Convert.ToHexStringLower` (measured available) for manifest hex. |
| `System.Threading.Mutex` | in shared framework | Single instance (F5, OD14) | Measured: second open of the same name returns `createdNew=false` on Windows and Linux. Lives in App (`App.OnStartup`) to keep the composition root the only place that decides to exit. |
| `kernel32!CreateFileW` + `GetFinalPathNameByHandleW` via `[DllImport]` | OS | Canonical paths for the overlap rule (F1) and link target (D5) | .NET's own link APIs cannot do this (finding 7). Lives in App behind a small Core interface, per the existing `KnownFolders` precedent. |
| `.resx` + `ResourceManager` | in-box | App-owned UI strings (B3) | Core has no strings, so no resx in Core. See finding 10 for the two traps. |

### Build-only analyzers

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | 5.6.0 | RS0030 API bans (A3) | Core and App. `developmentDependency=true`, MIT. Add with `PrivateAssets="all"` so it can never flow into a package and an architecture test can exclude it from the "two shipped packages" count. |

### Supporting / test-only libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `xunit.v3.mtp-off` | 4.0.4 | Test framework with classic VSTest `dotnet test` | All new test projects (Core.Tests, Acceptance, App.Tests). Gives `Assert.Skip`, `[Fact(SkipUnless=..., Skip=...)]`, `TestContext.Current.CancellationToken`. |
| `xunit.runner.visualstudio` | 4.0.2 | VSTest adapter | Required with `mtp-off`. |
| `Microsoft.NET.Test.Sdk` | 18.12.0 | Test host | Required with `mtp-off`. |
| `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | `FakeTimeProvider` | Test projects only. Acceptable under the constraint: test-only, MIT, no transitive dependencies on `net10.0`, never referenced from a shipping project. |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| `AnalysisLevel` `10.0-all` + `TreatWarningsAsErrors` | Strict build (A3) | Prefer `10.0-all` over `latest-all`; see finding 2. |
| `.editorconfig` | Severity and per-file exemptions | `root = true`; section globs verified (finding 1). |
| Nested `dotnet build` fixture tests | Proof that every ban fails a build | Verified working inside `dotnet test` on Windows and Linux (finding 1). |
| `ContinuousIntegrationBuild` (conditional on `GITHUB_ACTIONS`) | Reproducible release (G1) | Finding 8. |

## Verified findings (answers to the research questions)

### 1. BannedApiAnalyzers 5.6.0 (measured)

Setup that works on SDK 10.0.404, `net10.0` and `net10.0-windows`:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="5.6.0" PrivateAssets="all" />
  <AdditionalFiles Include="BannedSymbols.txt" />
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)build/BannedSymbols.Shared.txt" />
</ItemGroup>
```

Behaviour, each point observed by building a fixture:

- **A shared list plus a per-project list works.** The analyzer picks AdditionalFiles by file *name*:
  `BannedSymbols.txt` and `BannedSymbols.*.txt`, from any directory. A file named anything else
  (measured: `common-bans.txt`) is silently ignored, so a misnamed file looks like "no bans".
- **An entry with no parameter list matches nothing when the method has parameters.**
  `M:System.IO.Directory.Delete` did NOT flag `Directory.Delete("a")`. Every overload needs its own
  full doc-comment ID: `M:System.IO.Directory.Delete(System.String)` and
  `M:System.IO.Directory.Delete(System.String,System.Boolean)`. This is the "both overloads" case in A3.
- **An entry that resolves to nothing is silently ignored** (typo, wrong parameter type, garbage
  line: no diagnostic). Duplicates are RS0031 errors.
- **.NET 10 added overloads, and the compiler picks them.** `File.WriteAllBytes("a", [])` bound to the
  new `ReadOnlySpan<byte>` overload. Overloads that exist on .NET 10 and must be listed (generated by
  reflection, 108 entries for `Directory`/`File`/`ZipFile`/`FileStream`): `File.AppendAllBytes*`,
  `File.WriteAll*(ReadOnlySpan<char>)`, `File.AppendAllText(ReadOnlySpan<char>)`, `File.SetAttributes(SafeFileHandle,...)`,
  `File.SetLastWriteTime*(SafeFileHandle,...)`, and the whole `ZipFile.*Async` family
  (`OpenAsync`, `CreateFromDirectoryAsync`, `ExtractToDirectoryAsync`).
- **Method groups and delegates are caught** (`Action<string> g = Directory.Delete;` flagged).
- **Property bans work** (`P:System.DateTime.Now`). **Type and namespace bans work** and fire at the
  use site (`N:System.Windows.Threading` flagged `Dispatcher.CurrentDispatcher` in a view model); a bare
  `using` directive is not flagged. Not caught: anything not listed, `Process.Start("cmd /c del")`,
  reflection, P/Invoke.
- **Argument values cannot be banned.** `ZipFile.Open(path, ZipArchiveMode.Create)` can only be banned
  by banning `ZipFile.Open` (both overloads plus `OpenAsync`). Reading stays possible through
  `ZipFile.OpenRead`. The structural trick that closes the rest: ban every way to obtain a *writable
  stream* (`FileStream(string, ...)` constructors, `File.Create`, `File.Open*`, `File.OpenHandle`,
  `File.OpenWrite`, `File.CreateText`, `File.AppendText`) and `ZipArchive` cannot be written anywhere
  except to a stream that `IFileOperations` handed out. Consequence for the contract: shared-read
  access to live save files (`FileShare.ReadWrite | Delete`) uses `File.Open(path, FileMode.Open,
  FileAccess.Read, share)`, which is on that ban list, so the seam (or a sibling read-only seam) must
  offer an `OpenRead(path, share)`. Decide this in phase 2.
- **Per-file exemption works through `.editorconfig`**, not through the analyzer. Both
  `[PhysicalFileOperations.cs]` and `[{Views,Infrastructure}/**.cs]` globs worked, so views can be
  exempt from `System.Windows.Threading`/`System.Windows.Data` bans while view models in the same
  assembly are not. Set `dotnet_diagnostic.RS0030.severity = error` globally so the ban is an error
  even when someone drops `TreatWarningsAsErrors` for a project.
- **Generated code is analysed by default.** CommunityToolkit.Mvvm and WPF markup output did not trip
  any ban; if one ever does, `dotnet_banned_api_analyzer.exclude_generated_code = true` in a
  `.globalconfig` (documented, not tried).

**Proving a rule with a failing build (measured, passes on Windows and Linux):** an xUnit test starts
`dotnet build Fixtures/Violating/Violating.csproj --nologo -v:q` as a child process and asserts exit code
`!= 0`, `error RS0030` and the banned symbol text in the output, then builds `Fixtures/Compliant`
and asserts exit code `0` (the control proves the failure came from the ban, not from a broken
fixture). Rules: put fixtures **outside** the test project's directory (otherwise the test project's
default `Compile` glob compiles the violation into itself); keep them out of the `.sln`; give the
fixture the same `BannedSymbols` files and `.editorconfig` as the real project, but not the
exemption section. One violating line per rule, and assert `File.cs(line` plus the symbol, so removing
one entry from the list fails the test. Both fixture builds together cost roughly 3 to 4 seconds with a
warm NuGet cache.

**Three package-free guards worth adding** (silent-failure modes found above):
1. *Entries resolve:* generate doc-comment IDs by reflection for the banned types and assert every
   non-comment line of every `BannedSymbols*.txt` is in the generated set. Catches typos.
2. *Default-deny completeness:* enumerate all public methods/constructors of `File`, `Directory`,
   `FileInfo`, `DirectoryInfo`, `FileSystemInfo`, `ZipFile`, `ZipFileExtensions`, `FileStream`; each must be
   either in an explicit read-only allowlist or in the ban list. A future SDK that adds an overload
   then fails the test instead of slipping through. (The ID generator used for the measurement was
   about 10 lines.)
3. *Exemptions are an allowlist:* parse every `.editorconfig`, collect sections that set
   `RS0030.severity` to `none`, and assert they equal the one permitted file.

Not listed in the milestone's A3 text but needed to make "mutations only through `IFileOperations`"
true: `FileInfo`/`DirectoryInfo` mutators (`Delete`, `MoveTo`, `CopyTo`, `Create`, `Replace`,
`LastWriteTime*` setters), `Directory.CreateDirectory`, `Directory.SetLastWriteTime*`,
`File.Copy`, `File.SetAttributes`, `File.CreateSymbolicLink`/`Directory.CreateSymbolicLink`,
`ZipFileExtensions.ExtractTo*`/`CreateEntryFromFile*`. They did not trip anything in the fixture because they
were not listed; that is the point of guard 2.

Also ban for B4: `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.Now`,
`DateTimeOffset.UtcNow`, all `Task.Delay` overloads without a `TimeProvider`, `Stopwatch.GetTimestamp`/`StartNew`.
**`ZipArchive.CreateEntry` reads the wall clock itself** (default entry time is `DateTimeOffset.Now`,
measured), so the writer must always set `LastWriteTime` explicitly or the archive bytes depend on the
real clock regardless of the ban.

### 2. `AnalysisLevel` and `TreatWarningsAsErrors` on .NET 10

Measured: `AnalysisLevel=latest-all` and `10.0-all` both build, with `TreatWarningsAsErrors=true`, on
Windows and Linux (SDK 10.0.404). Per Learn, `latest` follows the SDK, and "set `AnalysisLevel` to a
specific value to lock the warnings to that set"; `<version>-<mode>` such as `10.0-all` is valid
(measured accepted). `All` mode excludes CA1017, CA1045, CA1005, CA1014, CA1060, CA1021 and the
metrics rules CA1501/1502/1505/1506/1509.

**Recommendation:** use `10.0-all`, not `latest-all`. Reason: `global.json` pins `10.0.400` with
`rollForward: latestFeature`, and an SDK 11 is installed on the dev machine; with `latest-all` plus
`TreatWarningsAsErrors`, every new SDK feature band can add rules and break a build nobody touched.
`10.0-all` gives the same rule set today and moves only when a person edits it. This is a one-token
deviation from A3's wording, not from any owner decision.

Noise measured with this stack (WPF-UI + CommunityToolkit.Mvvm 8.4.2 `[ObservableProperty] partial`
properties + `[RelayCommand]`; the generators themselves produced no diagnostics). Expect a curated
suppression list in `.editorconfig`, to be finalised against the real code in phase 2:

| Rule | Hit by | Suggested handling |
|------|--------|--------------------|
| CA1515 | every public type in the WinExe | `none` in App (types can be `internal`; App is not a library) |
| CA2007 | every `await` | `none` in App; keep for Core only if wanted |
| CA1822 | `[RelayCommand]` methods not touching instance state | `none` or make static |
| CA1849 | `ZipFile.Open`, `File.ReadAllText` in async methods | keep: this is the nudge to the async ZIP APIs (finding 5) |
| CA5392 | every `[DllImport]` | add `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` |
| CA1838 | `StringBuilder` in P/Invoke | use `[Out] char[]` |
| CA1824 | any assembly with a `.resx` | `<NeutralLanguage>en</NeutralLanguage>` |
| CS1591 | public members of a resx designer class | existing `NoWarn` already has it |
| CA1707, CA1515, CA2007, CA1724 | test projects (`Tests` class vs `X.Tests` namespace) | suppress in `tests/.editorconfig` |

`SYSLIB1054` (use `LibraryImport`) was NOT raised under `all`; keep classic `[DllImport]` like
`KnownFolders` does today. Do not enable `EnforceCodeStyleInBuild` in v2.0 (IDE rules are a separate
noise budget and not part of any safety promise).

### 3. `TimeProvider` and `FakeTimeProvider`

`Microsoft.Extensions.TimeProvider.Testing` is a Microsoft package (MIT), `net10.0` group has no
dependencies, and it is referenced only from test projects, so it sits inside the existing
"test-only packages are the exception" rule. Recommend rewording that sentence in CLAUDE.md from
"Test-only packages (xUnit)" to "test-only packages (xUnit, TimeProvider.Testing)" in phase 2.

Measured (Windows and Linux): `new FakeTimeProvider(start)`, `CreateTimer(...)` then
`Advance(TimeSpan)` fires the callback exactly at the due time and not before (999 ms: 0 fires,
+1 ms: 1 fire, `GetUtcNow()` advanced by the same amount); `Task.Delay(TimeSpan, fakeProvider, token)` completes on
`Advance`. A hand-rolled replacement is possible (`TimeProvider` is abstract) but would have to
reimplement `ITimer` semantics and `Task.Delay` integration; not worth it.

Integration notes: a `TimeProvider` timer callback runs on a thread-pool thread, so view-model
debounce must still marshal through the small UI-thread interface from E3; `DispatcherTimer` stays banned
in view models. Core takes `TimeProvider` as a constructor argument; `TimeProvider.System` is passed
only from `App.OnStartup`.

### 4. `System.Text.Json` for manifest, journal, settings (in-box)

No package. Two option sets, because the two kinds of file have opposite needs:

- **Machine-written, fail-closed (manifest, journal):** `JsonSerializerOptions.Strict` (or
  `[JsonSourceGenerationOptions(JsonSerializerDefaults.Strict)]` on a source-generated context).
  Measured rejections: unknown member, duplicate property, missing required constructor parameter,
  `null` for a non-nullable parameter, comments, trailing commas, wrong property-name case. This
  is exactly "an archive that carries the reserved path but has a malformed or unsupported
  manifest fails closed". Because `Strict` also rejects unknown members, read the `version` field
  first (a tiny lenient probe with `JsonDocument`) and only then strict-parse the matching
  version type; otherwise a future 2.1 manifest reports "malformed" instead of "unsupported version".
- **Hand-edited (catalog, `settings.json`):** lenient (`JsonCommentHandling.Skip`, `AllowTrailingCommas`,
  unmapped members ignored), as v1 does today.

Details measured: `DateTimeOffset` serialises as `2026-12-07T10:00:01.5+00:00` (full 100 ns precision,
offset form, not `Z`); keep it and never truncate, because status compares manifest times with NTFS
times. Default encoder escapes non-ASCII (`\u00E4`), which is valid JSON and round-trips; a relaxed
encoder is only for readability. Source-generated contexts compile with no package, are reflection-free
and make the manifest schema a visible, reviewable type; recommended for the manifest and journal, optional elsewhere.

Trap for F2 ("re-read and change only its own entries"): the `JsonNode` DOM drops comments on
re-serialisation. If `settings.json` is documented as comment-free, use `JsonObject` to preserve unknown
entries; if comments must survive, patch text instead. Decide in phase 7 and say so in SPEC.

### 5. ZIP: entry times, names, async (measured on Windows CET and Linux UTC)

- **Entry time is a DOS time:** 2-second resolution, floors to an even second (`10:00:01.999` stored as
  `10:00:00`), and .NET writes no extra field (local header extra-field length 0), so there is no NTFS
  high-resolution time. This confirms C1: the manifest, not the ZIP entry, is the truth, and the
  2-second tolerance applies only to legacy archives.
- **The round trip is timezone-dependent.** Setting `LastWriteTime` to `10:00:01 +00:00` and reading it back
  gave `10:00:00 +01:00` on a CET machine (that is 09:00 UTC, one hour off) and `10:00:00 +00:00` on UTC Linux. The setter keeps
  the wall-clock digits; the getter attaches the machine's local offset. Consequences: (a) never compare ZIP
  entry times with anything; (b) to make Explorer show the right time on manual restore, pass the *local*
  time of the source file; (c) any test that asserts ZIP times behaves differently on `ubuntu-latest`
  (UTC) and on a developer machine, so assert on the manifest instead.
- **Range:** the setter throws `ArgumentOutOfRangeException` for times before 1980-01-01 or after
  2107-12-31 (measured with 1975 and 2110). Real save files with epoch or zeroed times exist; clamp
  before setting, and rely on the manifest for the real value.
- **UTF-8 names:** a name with non-ASCII characters automatically sets general-purpose flag bit 11
  (`0x0800`, measured) and reads back intact. Third-party tools that write non-flagged OEM names were not
  tested; v1 archives all come from .NET, so the legacy reader needs no encoding handling for them.
- **`ZipArchive` accepts what the manifest check must reject:** `Save.dat` and `save.dat` side by side,
  two entries both named `dup.txt`, NFC and NFD spellings of one name (the NFD entry reads back as
  decomposed `e` + U+0301), and directory entries ending in `/`. Reading and extracting without the
  manifest's unique-destination check (C1) would let one entry overwrite another on Windows.
- **.NET 10 added async ZIP APIs** (checked by reflection): `ZipArchive.CreateAsync`,
  `ZipArchiveEntry.OpenAsync`, `ZipFile.OpenAsync/OpenReadAsync/CreateFromDirectoryAsync/ExtractToDirectoryAsync`,
  `ZipFileExtensions.CreateEntryFromFileAsync/ExtractToFileAsync/ExtractToDirectoryAsync`.
  The CLAUDE.md sentence "`ZipFile.CreateFromDirectory` has no async overload, so `Task.Run` is the honest
  wrapper" is stale on .NET 10, and CA1849 under `10.0-all` will keep pointing at it. The walk is custom
  anyway (junction safety), so the relevant APIs are `ZipArchive.CreateAsync` and `OpenAsync` with
  cancellation tokens at entry granularity (D4). Decide in phase 4; the behaviour of these APIs was
  confirmed to exist, not exercised.

### 6. SHA-256 streaming

`IncrementalHash.CreateHash(HashAlgorithmName.SHA256)` with a 256 KiB buffer and
`FileOptions.SequentialScan` produced the same digest as `SHA256.HashDataAsync(stream)` (measured, 64 MiB
test file, about 65 ms vs 145 ms including warm-up; indicative only). Use:
- `IncrementalHash` where the code already loops (hash while copying into the ZIP entry, hash while verifying,
  cancellation check and MB/s accounting per chunk, `GetHashAndReset()` per file);
- `SHA256.HashDataAsync(stream, ct)` for one-off hashing with no progress need.

Render with `Convert.ToHexStringLower` (exists on .NET 10, measured). Do not use `HashAlgorithm.ComputeHash(Stream)`: no cancellation.

### 7. Canonical paths: `GetFinalPathNameByHandle` vs `FileSystemInfo.LinkTarget`/`ResolveLinkTarget` (measured, Windows 11)

| Case | `LinkTarget` / `ResolveLinkTarget` | `GetFinalPathNameByHandle` |
|------|------------------------------------|----------------------------|
| Plain folder | `null` | final path (with `\\?\` prefix) |
| Junction | target (works for junctions) | target |
| Junction to junction | `ResolveLinkTarget(true)` follows chain | final target |
| **Link in the middle of a path** (`junc\Sub`) | **`null`** (only the last component is inspected) | resolves through the link |
| **Different case** (`REALFOLDER...`) | `null` | on-disk spelling |
| **8.3 short name** | `null` | long name |
| **`subst` drive** (`Q:\Sub`) | `null` | real path under the real volume |
| Non-existent path | n/a | open fails (error 2); must resolve nearest existing ancestor and re-append the rest |
| Directory symlink | could not test: `mklink /D` was refused for a non-elevated user without Developer Mode | n/a |

Verdict: **F1 needs the P/Invoke**; `ResolveLinkTarget` answers only "is this exact folder a link and where
does it point", which is the narrow D5 question, and even there GFPNBH gives one consistent answer. Use
`CreateFileW(path, 0, share 7, null, OPEN_EXISTING 3, FILE_FLAG_BACKUP_SEMANTICS 0x02000000)` (access `0` is
enough; the backup-semantics flag is mandatory for directories; do not pass `OPEN_REPARSE_POINT`) then
`GetFinalPathNameByHandleW(handle, buf, len, 0)`; strip `\\?\`, map `\\?\UNC\` to `\\`, retry when the
return value is `>= buffer length`. Compiles clean under `10.0-all` with
`[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` and a `char[]` buffer.

Placement: implementation in App (Windows API), behind a one-method Core interface (for example
`IFinalPathResolver.TryResolve(string existingPath)`); Core owns the nearest-existing-ancestor walk and the
case-insensitive comparison, and Core tests use a fake. The real implementation is tested in the
Windows-only App tests with a junction generator (junctions need no privilege and worked). **The
symlink fixtures (W3) must skip with a reason when `mklink /D` is denied**; `windows-latest` runners are
elevated, a developer machine usually is not.

### 8. `Deterministic` and `ContinuousIntegrationBuild` (measured with a WPF-UI + Toolkit + XAML project)

`Deterministic` is already `true` by default in SDK projects. `ContinuousIntegrationBuild` must be set
only on CI, and it is what makes output independent of the checkout path:

```xml
<PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true'">
  <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
</PropertyGroup>
```

Results (same commit, two clones in different directories, Release):
- with the flag: `Wpf.dll` byte-identical, and the self-contained single-file `win-x64` publish (about
  146 MB) byte-identical (SHA-256 equal), so WPF's BAML compile is deterministic;
- without the flag: the two DLLs differ (paths leak into the PDB data);
- same directory, built twice: identical either way.

Two limits to state in SPEC/README rather than promise away:
- **Line endings change the DLL.** Same commit checked out LF versus CRLF produced different bytes (source
  checksums sit in the PE debug directory). The repo's `.gitattributes` is `* text=auto`, so a Windows
  checkout is CRLF and `ubuntu-latest` is LF. Add `eol=lf` for `*.cs`, `*.xaml`, `*.resx`, `*.csproj`,
  `*.props` if G1 is to mean anything across machines.
- **Windows and Linux builds of the same LF tree still differed** (a few small regions, including about 430 bytes
  in the resources area; the generated `AssemblyInfo.cs` also differs by line endings on Windows). The release job builds on
  `ubuntu-latest`, so "reproducible" means "rebuild on the same CI image", not "rebuild on your PC".
  Treat as MEDIUM: one sample project, cause not isolated.

### 9. xUnit v2 versus v3 on `ubuntu-latest` (measured on Windows and in the Linux SDK container)

- Latest on NuGet: `xunit` 2.9.3 is the last v2 release; `xunit.v3` is at 4.0.4. Verified `dotnet test` on a
  `net10.0` v3 project on Windows and Linux (6 passed, 1 skipped, plus the nested fixture build).
- **The default `xunit.v3` package (MTP v2) breaks classic `dotnet test` on the .NET 10 SDK:** build error
  "Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later"
  until `global.json` gets `"test": { "runner": "Microsoft.Testing.Platform" }`, and then the command
  shapes change (`dotnet test --project X`, `--solution`). Per the xunit docs, 4.0.0 made MTP v2 the default.
- **`xunit.v3.mtp-off` avoids that:** works with `Microsoft.NET.Test.Sdk` + `xunit.runner.visualstudio`,
  `dotnet test <sln>` unchanged (measured: one solution containing a v2 project, a v3 `mtp-off` project and a
  multi-targeted acceptance project ran under a single `dotnet test mixed.sln`). That matters because
  phase 1 runs the old v2 `tests/SavegameBunker.Tests` and the new acceptance suite together, and CLAUDE.md,
  `test.yml` and `release.yml` all use `dotnet test <sln>`.

**Recommendation: v3 via `xunit.v3.mtp-off` for every new test project; leave v1's v2 project alone until it is
deleted in phase 2; revisit MTP in v2.1.** Reasons tied to the plan, not fashion:
`Assert.Skip(reason)` and `[Fact(SkipUnless = nameof(X), Skip = "...")]` are built in (v2 needs the third-party
SkippableFact package), and the plan needs them for the "pending" bucket (§2.2: `V2Driver` reports "not implemented", the
infrastructure turns it into a skip with a reason) and for OS-specific fixtures (W3);
`TestContext.Current.CancellationToken` matches D4 and the xunit analyzer (xUnit1051) will push call sites there;
v2 is frozen. Costs: test projects become `OutputType=Exe`, and `async void` tests fail fast.

Linux CI shape (measured in `mcr.microsoft.com/dotnet/sdk:10.0`, Debian-based, not the exact runner image):
run explicit projects, never the whole solution, because `App.Tests` is `net10.0-windows` and compiles
on Linux (`EnableWindowsTargeting`) but cannot run:

```bash
dotnet test tests/SavegameBunker.Core.Tests -c Release
dotnet test tests/SavegameBunker.Acceptance -c Release -f net10.0
```

**The acceptance project has to multi-target.** `V1Driver` needs the legacy WPF app (`net10.0-windows`), but a
`net10.0` project cannot reference a `net10.0-windows` project, and `V2Driver` must run on Linux. Measured working shape:

```xml
<TargetFrameworks>net10.0;net10.0-windows</TargetFrameworks>
...
<ItemGroup Condition="'$(TargetFramework)' == 'net10.0-windows'">
  <ProjectReference Include="../../legacy/SavegameBunker/SavegameBunker.csproj" />
  <Compile Include="V1Driver/**/*.cs" />   <!-- and exclude it from the net10.0 build -->
</ItemGroup>
<PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows'">
  <DefineConstants>$(DefineConstants);V1_DRIVER</DefineConstants>
</PropertyGroup>
```

On Windows `dotnet test` runs both TFMs (both executed in the experiment); on Linux pass `-f net10.0`. Define your own
`V1_DRIVER` constant instead of relying on SDK-generated OS symbols (not verified).

### 10. `.resx` in the WPF App, Core without strings (measured, including a runtime XAML check)

Core has no `.resx` and returns error *codes* plus parameters (B2). App owns `Properties/Strings.resx`.
Two traps, both hit:

1. **MSBuild-generated strongly typed class (`StronglyTypedFileName` metadata) works for C# but breaks XAML.**
   The class compiled and `Strings.Hello` worked from a view model, but a `{x:Static p:Strings.Hello}` in
   XAML failed the WPF markup-compile pass with CS0234 (the temporary assembly does not see the generated
   file).
2. **The class must be `public` for XAML.** With a checked-in `Strings.Designer.cs` and an `internal` class, the
   build passed and the window crashed at runtime: `StaticExtension value "Wpf.Properties.Strings.Hello"
   cannot be resolved to an enumeration, static field or static property`. With a public class the same window loaded
   (self-test exit code 0).

Therefore: check in `Strings.Designer.cs` with `Generator = PublicResXFileCodeGenerator` and `LastGenOutput`
metadata (the form Visual Studio and Rider regenerate), add `<NeutralLanguage>en</NeutralLanguage>` (CA1824 under
`all`, and it also stops satellite probing at startup), keep `CS1591` in `NoWarn`. Adding a German file later
is `Strings.de.resx` and nothing else (OD6).

Package-free guard worth having: a test that every error-code enum member has a `Strings` entry and (via the
`.resx` XML) that no entry is unused, so "no service returns preformatted text" cannot rot into missing messages.

### 11. Single instance (F5)

```csharp
// in App.OnStartup, before anything else; keep the field for the process lifetime
_instanceMutex = new Mutex(initiallyOwned: true, @"Local\SavegameBunker.SingleInstance", out bool first);
if (!first) { /* tell the user, then Shutdown() */ }
```

- `Local\` is per logon session, so another Windows user, or the same user in another session, is unaffected;
  that is what "per-user" needs here. `Global\` plus a SID is only for cross-session exclusion.
- Use the `createdNew` pattern, not `WaitOne`. Measured: a mutex whose owning thread ends without releasing
  raises `AbandonedMutexException` on the next `WaitOne`. With `createdNew` and a handle held until exit there is nothing
  to abandon; the OS closes the handle when the process dies.
- Mutex ownership is thread-affine: do not `ReleaseMutex` from another thread; simply never release it explicitly.
- If the first instance runs elevated, opening the name from a normal process throws
  `UnauthorizedAccessException`; treat that as "already running".
- **Conflict to resolve in phase 3:** A3 bans `MessageBox` everywhere, and the "already running" notice happens
  before any window or `DialogService` exists. Options: one named exemption (the second-instance notice file, listed in the
  allowlist test), a tiny plain `Window`, or signalling the first instance to activate its window (no dialog needed). Recommend
  the exempt file: smallest, and the allowlist test keeps it honest.

### 12. Architecture tests by reflection, no package

All checks run in `Core.Tests` (Linux-capable) unless noted, locating the repo by walking up from
`AppContext.BaseDirectory` to `global.json`:

1. *Core references no Windows UI:* `typeof(CoreMarker).Assembly.GetReferencedAssemblies()` contains none of
   `PresentationFramework`, `PresentationCore`, `WindowsBase`, `System.Windows*` (measured green on both OSes).
   Compiler metadata lists only assemblies actually used, so also assert on text: parse `Core.csproj` for a
   `TargetFramework` without `-windows`, no `UseWPF`, and no `ProjectReference` to App.
2. *Nothing references `legacy/`:* parse every `*.csproj` with `System.Xml.Linq`; no `ProjectReference` path
   resolves under `legacy/` except the acceptance project's TFM-conditioned reference.
3. *Two shipped packages:* parse `src/**/*.csproj` and `Directory.Build.*`; the set of `PackageReference`s
   without `PrivateAssets="all"` must equal `{WPF-UI, CommunityToolkit.Mvvm}`.
4. *Ban-list integrity* (finding 1, guards 1 to 3) and *string coverage* (finding 10).
5. *Conventions:* every non-abstract, non-static class in Core is `sealed` (CLAUDE.md convention).
6. *App assembly checks* (for example "no view model type references `System.Windows.Threading`") belong in
   the Windows-only App tests; the ban analyzer already covers the same rule at compile time, so keep these few.

## Installation

```xml
<!-- src/SavegameBunker.Core and src/SavegameBunker.App (build-only, never shipped) -->
<PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="5.6.0" PrivateAssets="all" />

<!-- every new test project -->
<PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
<PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
<!-- only where time is faked -->
<PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.11.1" />
```

Build properties (strict projects only; `legacy/` and fixtures get their own `Directory.Build.props`
that does not import these):

```xml
<PropertyGroup>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <AnalysisLevel>10.0-all</AnalysisLevel>
  <NeutralLanguage>en</NeutralLanguage>   <!-- App only; CA1824 -->
</PropertyGroup>
<PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true'">
  <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
</PropertyGroup>
```

`.editorconfig` (repo root, `root = true`):

```ini
[*.cs]
dotnet_diagnostic.RS0030.severity = error
[src/SavegameBunker.Core/Io/PhysicalFileOperations.cs]
dotnet_diagnostic.RS0030.severity = none
[src/SavegameBunker.App/{Views,Infrastructure}/**.cs]
dotnet_diagnostic.RS0030.severity = none
```

`Directory.Build.props` lookup stops at the first file found walking up; if `legacy/` or `tests/Fixtures`
gets its own, chain it explicitly with `GetPathOfFileAbove` or the strict rules silently vanish (or apply to
legacy, which the plan excludes).

Dependabot (`.github/dependabot.yml`, ecosystem `nuget`, directory `/`, one group `*`) already covers new
packages; no change needed.

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| `10.0-all` | `latest-all` | If the owner prefers to absorb new rules with every SDK bump and CI always uses the pinned SDK; accept that a feature-band update can fail the build. |
| `xunit.v3.mtp-off` (VSTest) | `xunit.v3` default + MTP runner in `global.json` | v2.1, once no VSTest project (v1's xunit v2 tests) remains and CI commands can move to `--project`/`--solution`. |
| `xunit.v3.mtp-off` | stay on `xunit` 2.9.3 + `Xunit.SkippableFact` | Only if the owner wants zero test-framework change; it adds a different third-party package to get dynamic skip and keeps a frozen framework. |
| `FakeTimeProvider` package | hand-rolled `TimeProvider` subclass | Never worth it; timers and `Task.Delay` interplay are the hard part. |
| Reflection + csproj-parsing architecture tests | `NetArchTest.Rules` / `ArchUnitNET` | If rules ever need call-graph analysis; today every rule is assembly-, project- or file-level, and the analyzer does the method-level work. |
| Nested-`dotnet build` fixture tests | Roslyn `CompilationWithAnalyzers` in-process | If build time matters; costs `Microsoft.CodeAnalysis` test packages and does not exercise the real csproj/.editorconfig wiring, which is what the plan wants proven. |
| App-level `GetFinalPathNameByHandle` P/Invoke | .NET `ResolveLinkTarget` | Only for "is this folder itself a link" questions; fails the middle-of-path, case, 8.3 and `subst` cases. |
| Source-generated `System.Text.Json` context for manifest/journal | Reflection-based serializer | Fine for catalog/settings where leniency matters more than a typed schema. |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| `M:System.IO.Directory.Delete` (no parameter list) in `BannedSymbols.txt` | Matches nothing when the method has parameters (measured) | One entry per overload, generated from reflection |
| `latest-all` with `TreatWarningsAsErrors` on a floating SDK | New rules arrive with the SDK, not with a commit | `10.0-all` |
| Default `xunit.v3` package with classic `dotnet test` on .NET 10 | Hard build error from Microsoft.Testing.Platform | `xunit.v3.mtp-off` |
| `StronglyTypedFileName` MSBuild resx generation | Invisible to the WPF markup-compile pass | Checked-in `PublicResXFileCodeGenerator` designer |
| `internal` resx class used from `{x:Static}` | Compiles, crashes at window load | `public` class |
| `ZipArchiveEntry.LastWriteTime` as evidence of anything | DOS time, 2 s, timezone-shifted, range-limited, defaults to "now" | Manifest times (UTC, 100 ns) |
| `FileSystemInfo.LinkTarget` for overlap checks | Blind to links mid-path, case, 8.3, `subst` | `GetFinalPathNameByHandle` |
| `WaitOne` on the single-instance mutex | Abandoned-mutex exceptions, thread affinity | `createdNew` pattern, handle held to exit |
| A DI container, logging library, serialization library, auto-update package | Hard constraint | Hand-written composition root, file log, `System.Text.Json` |
| `Microsoft.Extensions.*` hosting/logging "just for TimeProvider" | `TimeProvider` is in the BCL; only the *testing* package is needed, test-side | BCL `TimeProvider` |
| Mutation testing, SBOM, winget tooling | Moved to v2.1 by OD10 | Nothing in v2.0 |
| `EnforceCodeStyleInBuild` | Separate noise budget, no safety value | Leave off |

## Stack Patterns by Variant

**If a ban must allow exactly one implementation file:**
- Per-file `.editorconfig` section with `RS0030.severity = none`, plus the allowlist test.
- Because the analyzer has no "allowed callers" concept, and a separate project for the seam would contradict the two-project decision (OD11).

**If a rule must separate view models from views in one assembly:**
- Namespace/type bans (`N:System.Windows.Threading`, `N:System.Windows.Data`, `T:System.Windows.MessageBox`)
  with `.editorconfig` globs exempting `Views/` and `Infrastructure/`.
- Because both live in the App assembly (verified: exempt folder passes, view-model usage fails).

**If code runs on both OSes (Core tests on `ubuntu-latest`):**
- Test Windows path semantics with an explicit Windows-style comparer, never `Path` behaviour; skip
  Windows-only generators with `Assert.SkipUnless(OperatingSystem.IsWindows(), reason)`; avoid assertions on
  ZIP times or the machine timezone.

**If MTP is wanted later (v2.1):**
- Switch packages to `xunit.v3`, add `"test": { "runner": "Microsoft.Testing.Platform" }` to `global.json`,
  change CI to `dotnet test --solution` / `--project`; v2/VSTest projects must be gone first.

## Version Compatibility

| Package A | Compatible With | Notes |
|-----------|-----------------|-------|
| `BannedApiAnalyzers` 5.6.0 | SDK 10.0.404, `net10.0`, `net10.0-windows`, `AnalysisLevel` `10.0-all` | Built and run on Windows and Linux |
| `xunit.v3.mtp-off` 4.0.4 | `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.12.0 | Coexists with `xunit` 2.9.3 projects in one `dotnet test <sln>` (measured) |
| `xunit.v3` 4.0.4 (default, MTP v2) | needs `global.json` MTP runner on .NET 10 SDK | Otherwise build error |
| `TimeProvider.Testing` 10.11.1 | `net10.0` (no dependencies), usable from xunit v3 | 11.0.1 also lists `net10.0` |
| WPF-UI 4.3.0 + CommunityToolkit.Mvvm 8.4.2 | `10.0-all` + `TreatWarningsAsErrors` | Built clean after the suppression list above; `[ObservableProperty] public partial` properties generate without diagnostics |
| SDK 10.0.4xx (`global.json`, `latestFeature`) | SDK 11.0.100 is also installed locally | The pin, not the installed list, decides; `10.0-all` insulates from it |

## Open items for the roadmap (decide in the named phase)

- Phase 2: `IFileOperations` read-side (`OpenRead(path, share)`) because the writable-stream bans also catch
  shared-read opens; final ban list generated from reflection and guarded by the default-deny test; reword the CLAUDE.md
  rules (shipped-package wording for OD3, test-only wording for TimeProvider.Testing, the stale `Task.Run`/ZIP-async sentence); pick `10.0-all`.
- Phase 2: acceptance project multi-targets `net10.0;net10.0-windows`; `V1_DRIVER` constant; CI Linux job names projects, not the sln.
- Phase 3: second-instance notice versus the "MessageBox banned everywhere" rule.
- Phase 4: sync vs async ZIP APIs for entry-level cancellation (exist on .NET 10, not exercised here).
- Phase 7: `settings.json` comment policy (DOM drops comments); resx designer file and `NeutralLanguage`.
- Phase 9: reproducibility claim wording (same-image rebuild, LF enforcement, Windows vs Linux differ).

## Sources

- NuGet flat-container index (`api.nuget.org/v3-flatcontainer`), read 2026-12-08: `Microsoft.CodeAnalysis.BannedApiAnalyzers` 5.6.0 (MIT, developmentDependency), `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 / 11.0.1 (nuspec dependency groups), `xunit` 2.9.3 (last v2), `xunit.v3` 4.0.4, `xunit.v3.mtp-off` / `mtp-v2` 4.0.4, `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.12.0. Confidence HIGH (primary registry).
- Executed experiments (Windows 11, SDK 10.0.404; Linux via `mcr.microsoft.com/dotnet/sdk:10.0`, SDK 10.0.404): ban-list fixture builds, `.editorconfig` exemptions, WPF scratch project with WPF-UI 4.3.0 + CommunityToolkit.Mvvm 8.4.2 under `latest-all`/`10.0-all`, resx runtime check, ZIP/hash/mutex observations, junction/`subst`/8.3/case comparison, deterministic-build comparisons across clones, xunit v3 `mtp-off` vs default, mixed v2/v3 solution, multi-targeted acceptance project, nested fixture builds inside `dotnet test`. Confidence HIGH (run, not read).
- Roslyn BannedApiAnalyzers help (doc-comment ID syntax table, `AdditionalFiles`, `exclude_generated_code`): https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md (MEDIUM; behaviour re-verified by execution).
- Code analysis overview, `AnalysisMode`/`AnalysisLevel`, treat-warnings-as-errors: https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview (updated 2026-12-02; MEDIUM, cross-checked by execution).
- MSBuild properties (`AnalysisLevel` values incl. `10.0-all`, `ContinuousIntegrationBuild`, `CodeAnalysisTreatWarningsAsErrors`): https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props (MEDIUM; first 100,000 characters read).
- xunit.v3 migration guide: https://xunit.net/docs/getting-started/v3/migration ; MTP and `mtp-off` packages, `global.json` runner setting, version notes: https://xunit.net/docs/getting-started/v3/microsoft-testing-platform (MEDIUM, cross-checked: default-package failure and `mtp-off` success both reproduced).
- Microsoft Testing Platform migration guidance for .NET 10 SDK: https://learn.microsoft.com/dotnet/core/testing/migrating-vstest-microsoft-testing-platform (LOW to MEDIUM; search-result summary, consistent with the reproduced error).
- Confidence tiers assigned with `gsd-tools query classify-confidence`: web fetch/search providers classify LOW unverified, MEDIUM when cross-checked; first-hand execution is recorded as HIGH above.

---
*Stack research for: SavegameBunker v2.0 Architecture rebuild*
*Researched: 2026-12-08*
