# Phase 1: Knowledge capture - Pattern Map

**Mapped:** 2026-12-08
**Files analyzed:** 41 new or modified (groups counted once)
**Analogs found:** 33 / 41 (8 have no analog or only an external one)

All in-repo analog paths below are git-tracked (checked against `git ls-files`). The one external analog (`C:/Dev/Keystone/scripts/lint-wiki.ps1` and its workflow) lives in a different repository and is to be copied, not referenced.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `.gitattributes` (edit) | config | n/a | `.gitattributes` itself | exact |
| `.gitignore` (edit: `.obsidian/`) | config | n/a | `.gitignore` (existing comment-block style) | exact |
| `src/SavegameBunker/SavegameBunker.csproj` (edit, one IVT line) | config | n/a | same file, line 93 | exact |
| `SavegameBunker.sln` (edit, Wave 0 only) | config | n/a | existing `SavegameBunker.Tests` project entry | exact |
| `tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj` | config | n/a | `tests/SavegameBunker.Tests/SavegameBunker.Tests.csproj` | role-match (xunit v3 deltas) |
| `tests/SavegameBunker.Acceptance.V1/SavegameBunker.Acceptance.V1.csproj` | config | n/a | `tests/SavegameBunker.Tests/SavegameBunker.Tests.csproj` | exact + deltas |
| `Acceptance/Driver/IEngineDriver.cs` + slice interfaces + records | model/interface | request-response | `src/SavegameBunker/Models/OperationResult.cs`, `RestorePrompt.cs`; `Services/IDialogService.cs` | role-match |
| `Acceptance/World/TempRoot.cs`, `WorldBuilder.cs` | utility | file-I/O | `tests/SavegameBunker.Tests/TempDir.cs`, `TestGames.cs` | exact |
| `Acceptance/World/ZipBuilder.cs` | utility | file-I/O | none in repo (RESEARCH "Don't Hand-Roll") | no analog |
| `Acceptance/Layouts/Capabilities.cs`, `Layouts.cs` (generators) | utility | file-I/O | `tests/SavegameBunker.Tests/TestFileSystem.cs` | exact (bool to reason-string change) |
| `Acceptance/Layouts/CloudPlaceholder.cs` | utility | file-I/O | none (P/Invoke spike, LOW confidence) | no analog |
| `Acceptance/LayoutSelfTests/*.cs` | test | file-I/O | `tests/SavegameBunker.Tests/DirectoryWalkTests.cs` | role-match |
| `Acceptance/Contracts/DecisionSkipBase.cs` (trait-driven skip) | test base | event-driven | `tests/SavegameBunker.Tests/MainViewModelTestBase.cs` | role-match |
| `Acceptance/Contracts/<Slice>Contract.cs` (6 files) | test | request-response | `BackupServiceTests.cs`, `RestoreServiceTests.cs`, `GameCatalogTests.cs`, `PathResolverTests.cs`, `BackupComparerTests.cs`, `SaveStatusScannerTests.cs`, `KnownGamesScannerTests.cs` | role-match (xunit v2 to v3, concrete to abstract) |
| `Acceptance/Fixtures/**` + `fixtures.sha256` + `FixtureIntegrityTests.cs` | fixture/test | file-I/O | none | no analog |
| `Acceptance.V1/V1Driver.cs` + `V1Driver.<Slice>.cs` partials | service (adapter) | request-response | `src/SavegameBunker/Services/{BackupService,RestoreService,GameCatalog,PathResolver}.cs` (the code it wraps) | role-match |
| `Acceptance.V1/V1MessageMap.cs` | utility | transform | `src/SavegameBunker/Services/Strings.cs` (key resolution) | partial |
| `Acceptance.V1/*_V1.cs` (one per contract) | test | request-response | none (cross-assembly spike shape in RESEARCH Pattern 1) | no analog |
| `Acceptance.V1/V1MessageMapTests.cs`, `ContractCompletenessTests.cs` | test | transform | `tests/SavegameBunker.Tests/StringsTests.cs`, `ServiceContractTests.cs` | role-match |
| `scripts/lint-wiki.ps1` | utility (script) | batch | `C:/Dev/Keystone/scripts/lint-wiki.ps1` (external) | exact (external) |
| `scripts/check-test-skips.ps1` | utility (script) | batch | `scripts/verify_help_pack_hrefs.py` (CI gate script style) + RESEARCH TRX snippet | partial |
| `scripts/inventory-v1-tests.ps1` | utility (script) | batch | RESEARCH extractor snippet | no analog in repo |
| `scripts/test-scripts.ps1`, `scripts/fixtures/**`, `scripts/skip-allowance.json` | test/config | batch | none | no analog |
| `.github/workflows/wiki-lint.yml` | config (CI) | event-driven | `.github/workflows/test.yml` + `C:/Dev/Keystone/.github/workflows/wiki-lint.yml` | role-match |
| `.github/workflows/test.yml` (edit) | config (CI) | event-driven | itself | exact |
| `docs/wiki/{index,log,about}.md` + area dirs | docs | n/a | `.planning/WIKI-SCHEMA.md` (sections 3-6) | exact (spec) |
| `CLAUDE.md` "The Wiki" section (edit) | docs | n/a | `CLAUDE.md` existing section style | exact |

## Pattern Assignments

### `.gitattributes` (edit, FIRST commit of the phase)

**Analog:** `.gitattributes` (all 8 lines)
```
* text=auto

*.cs      text diff=csharp
*.csproj  text
*.sln     text eol=crlf
*.xaml    text
*.json    text
*.md      text
*.manifest text
```
Append only: `*.zip binary` and `tests/SavegameBunker.Acceptance/Fixtures/** -text`. Keep the column-aligned style. `*.json text` precedes the fixture rule, so the more specific `Fixtures/** -text` line must come AFTER it (last matching pattern wins). Commit nothing under `Fixtures/` before this lands.

### `src/SavegameBunker/SavegameBunker.csproj` (edit, the only v1 edit)

**Analog:** same file, lines 90-95
```xml
  <ItemGroup>
    <!-- KnownFolders is internal; the test project asserts %SAVEDGAMES% resolves against its
         real value (no mocking — same approach the %DOCUMENTS% tests already use). -->
    <InternalsVisibleTo Include="SavegameBunker.Tests" />
  </ItemGroup>
```
Add one line `<InternalsVisibleTo Include="SavegameBunker.Acceptance.V1" />` directly below line 93. Touch nothing else (CLAUDE.md surgical changes). Do not add a PackageReference (two-package hard constraint).

### `tests/SavegameBunker.Acceptance.V1/*.csproj` (config)

**Analog:** `tests/SavegameBunker.Tests/SavegameBunker.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
    <IsPackable>false</IsPackable>
    <RootNamespace>SavegameBunker.Tests</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\SavegameBunker\SavegameBunker.csproj" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
</Project>
```
Deltas for `Acceptance.V1`: add `<OutputType>Exe</OutputType>`; replace the `xunit` ref with `xunit.v3.mtp-off` 4.0.4; runner 4.0.2; add a second `ProjectReference` to `..\SavegameBunker.Acceptance\SavegameBunker.Acceptance.csproj`; `RootNamespace` `SavegameBunker.Acceptance.V1`; keep `Using Include="Xunit"`.
Deltas for `Acceptance`: same but `net10.0`, no `UseWPF`, no ProjectReference to the app (the compiler then forbids v1 types in contracts). `Directory.Build.props` (`EnableWindowsTargeting`) applies automatically; do not duplicate it.

### `SavegameBunker.sln` (edit, Wave 0 serial only)

**Analog:** the `SavegameBunker.Tests` entry (line 10-11) and the `tests` solution folder `{0AB3BF05-...}`. Add two `Project("{FAE04EC0-...}")` entries plus matching `ProjectConfigurationPlatforms` and `NestedProjects` rows. The file is CRLF (`.sln text eol=crlf`) and starts with a BOM; preserve both. Use `dotnet sln add` instead of hand editing if possible.

### `Acceptance/World/TempRoot.cs` and `WorldBuilder.cs` (utility, file-I/O)

**Analog:** `tests/SavegameBunker.Tests/TempDir.cs` (full file read)
```csharp
internal sealed class TempDir : IDisposable
{
    public string DirectoryPath { get; }
    public TempDir()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), "SavegameBunkerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
    }
    public void Dispose()
    {
        try
        {
            TestFileSystem.RemoveDenyRules(DirectoryPath);
            TestFileSystem.RemoveJunctions(DirectoryPath);
            Directory.Delete(DirectoryPath, recursive: true);
        }
        catch (IOException) { /* A leftover temp directory must not fail the test run. */ }
        catch (UnauthorizedAccessException) { /* same */ }
    }
}
```
Keep: sealed, `IDisposable`, cleanup order deny-rules, junctions, then recursive delete, swallow IO/UnauthorizedAccess. Change per RESEARCH: short root `sbk-<guid8>` (path length), prefix guard before any delete, clear read-only bits, retry deletes three times, start-of-run sweeper for `sbk-*` older than one day.
Also copy the doc-comment style (why-oriented). `TestGames.cs` (tracked) is the analog for building a `Game` with a save file; the Acceptance version must build catalog JSON on disk instead (driver addresses by `catalogPath` + `gameId`, no `Game` type).

### `Acceptance/Layouts/Capabilities.cs` and generators (utility, file-I/O)

**Analog:** `tests/SavegameBunker.Tests/TestFileSystem.cs`

**Deny ACL** (lines 21-55) — copy the body, change the return contract:
```csharp
var identity = WindowsIdentity.GetCurrent().User;
var info = new DirectoryInfo(path);
var security = info.GetAccessControl();
security.AddAccessRule(new FileSystemAccessRule(
    identity, FileSystemRights.ListDirectory | FileSystemRights.Read,
    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
    PropagationFlags.None, AccessControlType.Deny));
info.SetAccessControl(security);
// Confirm the ACL actually blocks enumeration on this machine before trusting it.
try { Directory.EnumerateFiles(path).ToList(); return false; }
catch (UnauthorizedAccessException) { return true; }
```
**Junction** (lines ~95-115): `ProcessStartInfo("cmd.exe", $"/c mklink /J \"{linkPath}\" \"{targetPath}\"")` with `UseShellExecute=false`, redirected output, `CreateNoWindow`; success = `ExitCode == 0 && Directory.Exists(linkPath)`.
**File symlink**: `File.CreateSymbolicLink(linkPath, targetPath); return File.Exists(linkPath);`
**Cleanup helpers to carry over**: `RemoveDenyRules` (level by level, skips reparse points, catches `IOException`/`UnauthorizedAccessException`) and `RemoveJunctions`.

Required change (RESEARCH Pattern 5, Pitfall 3): v1 returns `bool` and 32 call sites do `if (!TestFileSystem.TryDenyAccess(saveDir)) return;` (e.g. `BackupServiceTests.cs:435-436`). The new API returns `string? ` reason (null = available) and only `Assert.Skip` consumes it:
```csharp
if (Layouts.DenyRead(saveDir) is { } why) Assert.Skip(why);   // "platform: deny ACE not enforced"
```
Symlink probe catches `IOException` with HResult `0x80070522` and returns `"platform: symlink privilege not held"`. Mark with `[SupportedOSPlatform("windows")]` and guard with `OperatingSystem.IsWindows()` so the net10.0 project still builds and the Linux path yields a `platform:` skip. Do not port the `bool Try*` signatures at all (ban them in the new projects).

### `Acceptance/LayoutSelfTests/*.cs` (test, file-I/O)

**Analog:** `tests/SavegameBunker.Tests/DirectoryWalkTests.cs` (small, real-filesystem, one fixture per test). Use xunit v3 attribute shape, `using var world = World.Create();`, and `Assert.Skip(reason)` when a probe returns a reason. Pass `TestContext.Current.CancellationToken` where xUnit1051 asks (RESEARCH Pitfall 10).

### `Acceptance/Contracts/DecisionSkipBase.cs` and `*Contract.cs` (test)

**Analog for structure:** `tests/SavegameBunker.Tests/MainViewModelTestBase.cs` (shared base with per-test setup/teardown). **Analog for test bodies:** the v1 service tests. Concrete excerpt to port from `RestoreServiceTests.cs:~128-145` (the pattern: build game, backup, restore, assert on files):
```csharp
var game = TestGames.WithSaveFile(_dir);
var backupRoot = Path.Combine(_dir, "backups");
var backupResult = _backupService.Backup(game, backupRoot);
Assert.True(backupResult.Success, backupResult.Message);
var archive = Assert.Single(Directory.GetFiles(BackupDirFor(backupRoot, game), "*.zip"));
...
var result = _service.Restore(game, backupRoot, archive, _ => true);
```
Becomes (driver speaks outcomes, not `OperationResult`, no `Game`):
```csharp
var outcome = await driver.BackupAsync(world.CatalogPath, "game-a", new BackupRequest());
Assert.Equal(OutcomeKind.Created, outcome.Kind);
```
Rules for every port: abstract class with `protected abstract IEngineDriver CreateDriver();` and `protected abstract bool IsLegacy { get; }`; traits `[Trait("Behavior","BHV-<AREA>-<NNN>")]` and `[Trait("Slice","<Slice>")]`; set-based assertions (no entry order, byte size, `-N` numbering); `NextBackupMomentAsync()` instead of `Thread.Sleep`/`Task.Delay`; no `using SavegameBunker.*`.

**Trait-driven skip** (RESEARCH Pattern 2, executed spike) goes in the shared base:
```csharp
public ValueTask InitializeAsync()
{
    var traits = TestContext.Current.TestCase?.Traits;
    if (IsLegacy && traits is not null && traits.TryGetValue("Decision", out var ids) && ids.Count > 0)
        Assert.Skip("decision:" + ids.First());   // IReadOnlyCollection<string>, no indexer
    return ValueTask.CompletedTask;
}
```
**Reason vocabulary** is closed: `pending: slice=<Slice> op=<Operation>`, `decision:OD<n>`, `platform: <capability> <detail>`.

**Triage inputs (analog files per contract):** Backup: `BackupServiceTests.cs` (79). Restore: `RestoreServiceTests.cs` (37). Catalog: `GameCatalogTests.cs` (31). Paths: `PathResolverTests.cs` (26), `IdSlugTests.cs`, `PathCompareTests.cs`. Status: `BackupComparerTests.cs`, `SaveStatusScannerTests.cs`, `BulkRunRulesTests.cs` (`NeedsBackup_*` only). Scan: `KnownGamesScannerTests.cs`. Decision-tagged candidates and line numbers are listed in 01-RESEARCH.md "Tests changed by decisions"; the 32 silent-return sites are `grep -n "TryDenyAccess\|TryCreateJunction\|TryCreateFileSymlink" tests/SavegameBunker.Tests/*.cs`.

### `Acceptance/Driver/*.cs` (interfaces and neutral records)

**Analog (record style):** `src/SavegameBunker/Models/OperationResult.cs`
```csharp
public sealed record OperationResult(bool Success, string Message, bool Cancelled = false, bool HasWarning = false)
{
    public static OperationResult Ok(string message) => new(true, message);
    ...
}
```
and `Models/RestorePrompt.cs:13` `public sealed record RestorePrompt(string SaveDir, string? SafetyBackupPath);`. Copy: sealed positional records, defaults for optional flags, XML `<param>` docs explaining why. **Analog (interface style):** `src/SavegameBunker/Services/IDialogService.cs` (small interface, doc per member). Signatures themselves come from 01-RESEARCH.md "IEngineDriver" (already derived); do not reference any `SavegameBunker.Models` type.

### `Acceptance.V1/V1Driver.<Slice>.cs` (adapter, request-response)

**Analog:** the engine services being wrapped. Instantiate directly as the app does (CLAUDE.md: stateless services, instantiated as fields):
- `src/SavegameBunker/Services/BackupService.cs:50,70` `Backup(Game, string, IProgress<long>?)` and the suffix overload with `out string? archivePath`; `:396-419` `ListBackups`/`TryListBackups`; `:480` `DeleteArchive`; `:382` `IsBackupRootReachable`.
- `src/SavegameBunker/Services/RestoreService.cs:~58` `Restore(Game, string backupRoot, string archivePath, Func<RestorePrompt,bool> confirm, IProgress<int>? progress)`; constructor `RestoreService(BackupService backup)`.
- `GameCatalog.LoadAsync/SaveAsync`, `PathResolver.TryResolve`, `IdSlug`, `PathCompare` (internal, hence IVT), `BackupComparer.Compare`, `SaveStatusScanner.Scan`, `KnownGamesScanner.Scan`, `BulkRunRules.NeedsBackup` (`ViewModels/BulkRunRules.cs:30-32`).

Mapping order (RESEARCH Pattern 6): exceptions are test failures, never mapped; then `Cancelled`; then `Success` + `HasWarning` + archive suffix (`BackupService.PartialSuffix = "-partial"`, `:40`) + internal overload's skipped paths; then filesystem state; only unstructured failures go through `V1MessageMap`. Match the project convention: sealed classes, file-scoped namespace, XML docs. `partial class V1Driver` split per slice so worktrees do not collide.

### `Acceptance.V1/V1MessageMap.cs` (utility, transform)

**Analog:** `src/SavegameBunker/Services/Strings.cs` — resolve message keys through v1's own `Strings.Get`/`Strings.Format("str_...")` instead of copying literals (see test excerpt `Strings.Format("str_restore_safetyBackupIncomplete", game.DisplayName, "").TrimEnd()` at `RestoreServiceTests.cs`). Known non-`Strings` prose sources: `PathResolver.cs:47,93,111,117` and `GameCatalog.Validate`. Throw `UnmappedV1MessageException` for any unknown text. Tag each row with the v1 source line at `@v1.0.2` for the wiki mapping page.

### `Acceptance.V1/V1MessageMapTests.cs`, `ContractCompletenessTests.cs` (test)

**Analog:** `tests/SavegameBunker.Tests/StringsTests.cs` (lookups against real resources) and `ServiceContractTests.cs` (reflection over public surface). Completeness: enumerate `public abstract` classes in the Acceptance assembly, assert a non-abstract subclass exists in the V1 assembly and executed count equals contract count.

### `scripts/lint-wiki.ps1` (script, batch)

**Analog (copy and extend):** `C:/Dev/Keystone/scripts/lint-wiki.ps1` (external repo, 90 lines)

Param/finding pattern:
```powershell
param(
    [string]$WikiPath = (Join-Path $PSScriptRoot '..' 'docs' 'wiki'),
    [int]$MaxAgeDays = 180
)
$ErrorActionPreference = 'Stop'
function Write-Finding([string]$Level, [string]$File, [string]$Message) {
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::$Level file=$File::$Message" }
    else { Write-Host "$($Level.ToUpper()): ${File}: $Message" }
}
```
Flat frontmatter parser (extend with `- item` list handling for `sources`, `verified_by`):
```powershell
if ($lines.Count -gt 0 -and $lines[0] -eq '---') {
    $end = [Array]::IndexOf($lines, '---', 1)
    foreach ($l in $lines[1..($end - 1)]) {
        if ($l -match '^([a-z_]+):\s*(.*)$') { $fields[$Matches[1]] = $Matches[2].Trim().Trim('"') }
    }
}
```
Code-fence-aware wikilink check and the closing contract: `Write-Host "Wiki lint: $errors error(s), $warnings warning(s)."; if ($errors -gt 0) { exit 1 }`. Keep `log.md` exempt from frontmatter. Extensions per WIKI-SCHEMA section 7 and RESEARCH: relative-link resolution, duplicate `BHV-` IDs, `Test:` to `Trait("Behavior")` both ways (scan `tests/**/*.cs` as text), `Ported from` and `unmapped-v1-tests.md` against the extractor (incl. `Class.*` + `count` rows), fail with a clear message when `git rev-parse v1.0.2` fails. Never `Invoke-Expression` wiki content. Required frontmatter keys here are `type`, `description`, `last_verified` plus the new schema keys; the three schema warnings become errors at phase exit.

### `scripts/check-test-skips.ps1` (script, batch)

**Analog:** TRX extraction snippet in 01-RESEARCH.md "Code Examples" (verified); script-header/usage style from `scripts/verify_help_pack_hrefs.py` (module docstring stating what is verified and what fails). Copy:
```powershell
[xml]$t = Get-Content $trx
$ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }
Select-Xml -Xml $t -Namespace $ns -XPath "//t:UnitTestResult[@outcome='NotExecuted']" |
  ForEach-Object { [pscustomobject]@{ Test = $_.Node.testName; Reason = $_.Node.Output.ErrorInfo.Message } }
```
Fail rules: reason not matching `^(pending|decision|platform):`; `pending:` count above `scripts/skip-allowance.json` (`{ "pendingAllowedSlices": [] }`); `decision:` on a class not ending `_V1`; zero total results; write per-class-suffix counts to `$GITHUB_STEP_SUMMARY`. Same `Write-Finding` and exit-code contract as the lint. Keep the allowed decision IDs (OD1, OD8, OD12, OD13, OD15, OD17, OD20) in ONE constant shared with the lint.

### `.github/workflows/wiki-lint.yml` (CI, new)

**Analog:** `.github/workflows/test.yml` (SHA pinning, permissions, header comment) + `C:/Dev/Keystone/.github/workflows/wiki-lint.yml` (job shape). Copy from test.yml:
```yaml
permissions:
  contents: read
jobs:
  test:
    runs-on: windows-latest
    steps:
      - name: Checkout
        uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
```
Use `runs-on: ubuntu-latest`, the same pinned checkout SHA with `with: fetch-depth: 0` (tag must be present), `shell: pwsh`, run `./scripts/lint-wiki.ps1` then `./scripts/test-scripts.ps1`. Triggers: `push` branches `[dev/refactoring, main]` and `pull_request`, with `paths:` as in Keystone plus `tests/**`, `scripts/**`. Start with a comment header like test.yml's explaining why. Pass values via `env:`, no `${{ }}` in `run:`.

### `.github/workflows/test.yml` (edit)

**Analog:** itself. Current triggers (lines 12-16): `pull_request: branches: [main]`, `workflow_call`, `workflow_dispatch`. Add `push: branches: [dev/refactoring]`. Current Test step: `run: dotnet test SavegameBunker.sln -c Release --no-build`. Change to add `--logger "trx" --results-directory TestResults`, then add:
```yaml
      - name: Pending-skip gate
        shell: pwsh
        run: ./scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json
```
Update the NuGet cache key `hashFiles('src/SavegameBunker/SavegameBunker.csproj', 'tests/**/*.csproj', ...)` needs no change (glob already covers new projects). Update the header comment (it states "Plain pushes to main do not trigger it" and lists triggers). `release.yml` calls this via `workflow_call`: guard the gate step so a `main` hotfix without the acceptance projects does not fail (e.g. `if: hashFiles('scripts/check-test-skips.ps1') != ''`). Optional diagnostic step printing `whoami /groups`.

### `docs/wiki/**` and `CLAUDE.md` "The Wiki" section

**Analog:** `.planning/WIKI-SCHEMA.md` sections 3-6 (layout, frontmatter block, behavior entry templates, `## [YYYY-MM-DD] <op> | <subject>` log format). Copy the frontmatter YAML block and both BHV entry templates verbatim into pages. For CLAUDE.md, match the existing `##` heading plus bold-lead bullet style of "Hard constraints" and "Conventions that differ from defaults"; move the rules in, then delete `.planning/WIKI-SCHEMA.md` only at Wave 3. English only; wiki may cite `.planning/` only as a historical source.

## Shared Patterns

### Project code conventions (all new C#)
**Source:** `CLAUDE.md` Conventions + `tests/SavegameBunker.Tests/TempDir.cs`
Classes `sealed` unless reason; file-scoped namespaces; XML doc comments explaining why; `Nullable` enabled; warning-free at default analysis (Phase 2 applies `TreatWarningsAsErrors`).

### Capability probe returns a reason, never a silent pass
**Source:** `tests/SavegameBunker.Tests/TestFileSystem.cs` (probe bodies), replacing its `bool` contract
**Apply to:** every layout generator, every contract test using ACL/junction/symlink/placeholder. `if (Layouts.X(...) is { } why) Assert.Skip(why);`

### Real-filesystem fixture lifecycle
**Source:** `tests/SavegameBunker.Tests/TempDir.cs`
**Apply to:** `TempRoot`, `World`, all contracts and layout self-tests. Unique root per test, cleanup resets ACLs and unlinks junctions before deleting, guard against deleting outside the root.

### Async settle polling (when a V1 path involves `Progress<T>`)
**Source:** `tests/SavegameBunker.Tests/TestWait.cs`
```csharp
public static async Task WaitForAsync(Func<bool> condition, int timeoutMs = DefaultTimeoutMs)
{
    var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (!condition() && DateTime.UtcNow < deadline)
        await Task.Delay(5);
    Assert.True(condition(), "Timed out waiting for the expected view model state.");
}
```
**Apply to:** only where a driver must observe late `Progress<T>`; prefer a synchronous `IProgress<T>` double in contracts (CLAUDE.md: host has no `SynchronizationContext`). Keep the named budgets (`DefaultTimeoutMs`, `RealIoTimeoutMs`, `NegativeProofDelayMs`).

### Script finding output and exit codes
**Source:** `C:/Dev/Keystone/scripts/lint-wiki.ps1` `Write-Finding` (GitHub `::error file=::` annotations vs local `ERROR:`), summary line, `exit 1` on errors.
**Apply to:** `lint-wiki.ps1`, `check-test-skips.ps1`, `test-scripts.ps1`.

### CI workflow hygiene
**Source:** `.github/workflows/test.yml` lines 18-30
SHA-pinned actions with version comment, `permissions: contents: read`, header comment stating purpose and triggers, `actions/setup-dotnet` with `global-json-file: global.json`.
**Apply to:** `wiki-lint.yml` and the `test.yml` edit.

### Hard constraints that bind fixtures and probes
**Source:** `CLAUDE.md` Hard constraints
Never read `InstallLocation`/`UninstallString` or touch the registry; forward slashes valid in every catalog path (fixtures should use them); absent vs malformed catalog are different; backup destination on the save data's own volume is honoured (the volume-rule test `Backup_accepts_a_destination_on_the_save_data_own_volume` stays decision-free); no new package in `src/SavegameBunker`.

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `Acceptance/World/ZipBuilder.cs` | utility | file-I/O | No generator for static archives exists; use `System.IO.Compression.ZipArchive` (NFC/NFD, case-pair, hostile names) |
| `Acceptance/Layouts/CloudPlaceholder.cs` | utility | file-I/O | Cloud Files spike failed (`0x8007017C`); time-box one hour, shipped fallback is a probe returning `platform: Cloud Files placeholder could not be created on this machine` |
| `Acceptance/Fixtures/**`, `fixtures.sha256`, `FixtureIntegrityTests.cs` | fixture/test | file-I/O | No fixture corpus or hash check exists; hash every static fixture against the checked-in file |
| `Acceptance.V1/*_V1.cs` | test | request-response | Pattern only exists in the executed spike: `public sealed class X_V1 : XContract` overriding `CreateDriver()` and `IsLegacy => true` |
| `scripts/inventory-v1-tests.ps1` | script | batch | Use the extractor snippet in 01-RESEARCH.md (676 keys); cross-check against TRX `className.name` |
| `scripts/test-scripts.ps1`, `scripts/fixtures/**`, `scripts/skip-allowance.json` | test/config | batch | No script self-tests exist; plain pwsh runner executing lint and gate against good/bad fixture folders and synthetic TRX, bad cases must exit 1 |
| `docs/wiki/behaviors/v1-baseline.md` (recorded results) | docs | batch | Generated from a run at a `git worktree add <path> v1.0.2`; no precedent |

## Metadata

**Analog search scope:** `tests/SavegameBunker.Tests/`, `src/SavegameBunker/{Services,Models,ViewModels}`, `.github/workflows/`, repo-root config files, `scripts/`, `.planning/WIKI-SCHEMA.md`, `C:/Dev/Keystone/` (lint and workflow only).
**Files scanned:** about 25 read in part or full; tracked-file list checked via `git ls-files` for every in-repo analog path.
**Pattern extraction date:** 2026-12-08
