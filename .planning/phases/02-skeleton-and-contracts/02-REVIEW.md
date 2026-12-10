---
phase: 02-skeleton-and-contracts
reviewed: 2026-12-10T00:00:00Z
depth: standard
files_reviewed: 205
files_reviewed_list:
  - .github/workflows/release.yml
  - .github/workflows/test.yml
  - build/BannedSymbols.CoreEnvironment.txt
  - build/BannedSymbols.Mutations.txt
  - build/BannedSymbols.Registry.txt
  - build/BannedSymbols.Time.txt
  - build/BannedSymbols.Ui.txt
  - build/ReadOnlyApis.txt
  - scripts/check-test-skips.ps1
  - scripts/fixtures/check-test-skips/bad-pending-in-v1-class/allowance.json
  - scripts/fixtures/check-test-skips/bad-pending-in-v1-class/case.psd1
  - scripts/fixtures/check-test-skips/bad-pending-over-allowance/allowance.json
  - scripts/fixtures/check-test-skips/bad-pending-over-allowance/case.psd1
  - scripts/fixtures/check-test-skips/bad-v2-below-minimum/case.psd1
  - scripts/fixtures/check-test-skips/good-v2-minimum/allowance.json
  - scripts/fixtures/check-test-skips/good-v2-minimum/case.psd1
  - scripts/skip-allowance.json
  - scripts/test-linux-leg.ps1
  - scripts/test-vocabulary.psd1
  - src/.editorconfig
  - src/Directory.Build.props
  - src/SavegameBunker.App/App.xaml
  - src/SavegameBunker.App/App.xaml.cs
  - src/SavegameBunker.App/Formatting/ElapsedFormat.cs
  - src/SavegameBunker.App/Formatting/RelativeTimeFormat.cs
  - src/SavegameBunker.App/Formatting/SizeFormat.cs
  - src/SavegameBunker.App/Icons/SavegameBunkerIcons.xaml
  - src/SavegameBunker.App/Infrastructure/AppComposition.cs
  - src/SavegameBunker.App/Infrastructure/KnownFolders.cs
  - src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs
  - src/SavegameBunker.App/Messages.cs
  - src/SavegameBunker.App/Platform/DriveHints.cs
  - src/SavegameBunker.App/Platform/HelpPath.cs
  - src/SavegameBunker.App/Properties/Strings.Designer.cs
  - src/SavegameBunker.App/SavegameBunker.App.csproj
  - src/SavegameBunker.App/StartupErrorBox.cs
  - src/SavegameBunker.App/Themes/Styles.xaml
  - src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs
  - src/SavegameBunker.App/Views/MainWindow.xaml
  - src/SavegameBunker.App/Views/MainWindow.xaml.cs
  - src/SavegameBunker.Core/Backup/Diff.cs
  - src/SavegameBunker.Core/Backup/EnsureBackupResult.cs
  - src/SavegameBunker.Core/Backup/IBackupEngine.cs
  - src/SavegameBunker.Core/Backup/Snapshot.cs
  - src/SavegameBunker.Core/Domain/ArchiveName.cs
  - src/SavegameBunker.Core/Domain/ArchiveNameComparer.cs
  - src/SavegameBunker.Core/Domain/GameId.cs
  - src/SavegameBunker.Core/EngineServices.cs
  - src/SavegameBunker.Core/IO/ArchiveContracts.cs
  - src/SavegameBunker.Core/IO/IFileOperations.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/IO/ReparseRules.cs
  - src/SavegameBunker.Core/KnownGames/KnownGame.cs
  - src/SavegameBunker.Core/KnownGames/KnownGamesCatalog.cs
  - src/SavegameBunker.Core/KnownGames/WikiUrl.cs
  - src/SavegameBunker.Core/KnownGames/known-games.json
  - src/SavegameBunker.Core/Operations/OperationContracts.cs
  - src/SavegameBunker.Core/Operations/OperationQueue.cs
  - src/SavegameBunker.Core/Outcomes/Cancellable.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Outcomes/ErrorParametersAttribute.cs
  - src/SavegameBunker.Core/Outcomes/GameOutcome.cs
  - src/SavegameBunker.Core/Outcomes/OperationError.cs
  - src/SavegameBunker.Core/Outcomes/Result.cs
  - src/SavegameBunker.Core/Paths/ArchiveEntryPath.cs
  - src/SavegameBunker.Core/Paths/IPathCanonicalizer.cs
  - src/SavegameBunker.Core/Paths/KnownFolderValues.cs
  - src/SavegameBunker.Core/Paths/PathResolver.cs
  - src/SavegameBunker.Core/Paths/PortablePathCanonicalizer.cs
  - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
  - src/SavegameBunker.Core/Progress/OperationId.cs
  - src/SavegameBunker.Core/Progress/OperationPhase.cs
  - src/SavegameBunker.Core/Progress/OperationProgress.cs
  - src/SavegameBunker.Core/Progress/ProgressThrottle.cs
  - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
  - src/SavegameBunker.Core/SavegameBunker.Core.csproj
  - tests/.editorconfig
  - tests/Directory.Build.props
  - tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs
  - tests/SavegameBunker.Acceptance.V1/SavegameBunker.Acceptance.V1.csproj
  - tests/SavegameBunker.Acceptance.V1/V1Driver.Paths.cs
  - tests/SavegameBunker.Acceptance.V1/V1Driver.cs
  - tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/CatalogContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs
  - tests/SavegameBunker.Acceptance/Driver/IPathsDriver.cs
  - tests/SavegameBunker.Acceptance/Infrastructure/ContractCompleteness.cs
  - tests/SavegameBunker.Acceptance/InfrastructureTests/ContractCompletenessV2Tests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs
  - tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs
  - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj
  - tests/SavegameBunker.Acceptance/V2/BackupContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/BackupLayoutContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/CatalogContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/PathsContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/Pending.cs
  - tests/SavegameBunker.Acceptance/V2/RestoreContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/RobustnessContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/ScanContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/StatusContract_V2.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Paths.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Scan.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
  - tests/SavegameBunker.App.Tests/AppArchitectureTests.cs
  - tests/SavegameBunker.App.Tests/AppCompositionTests.cs
  - tests/SavegameBunker.App.Tests/DriveHintsTests.cs
  - tests/SavegameBunker.App.Tests/ElapsedFormatTests.cs
  - tests/SavegameBunker.App.Tests/HelpPathTests.cs
  - tests/SavegameBunker.App.Tests/KnownFoldersTests.cs
  - tests/SavegameBunker.App.Tests/MessagesTests.cs
  - tests/SavegameBunker.App.Tests/RelativeTimeConverterTests.cs
  - tests/SavegameBunker.App.Tests/ResourceKeyTests.cs
  - tests/SavegameBunker.App.Tests/ResxCoverageTests.cs
  - tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj
  - tests/SavegameBunker.App.Tests/SizeFormatTests.cs
  - tests/SavegameBunker.App.Tests/UiBanListGuardTests.cs
  - tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/CompositionTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/ConventionTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/CorePortabilityTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/MsBuildProbe.cs
  - tests/SavegameBunker.Core.Tests/Architecture/ProjectReferenceTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/RepoPaths.cs
  - tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/StrictnessTests.cs
  - tests/SavegameBunker.Core.Tests/Contracts/EnsureBackupResultTests.cs
  - tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs
  - tests/SavegameBunker.Core.Tests/Contracts/SnapshotTests.cs
  - tests/SavegameBunker.Core.Tests/Domain/ArchiveNameTests.cs
  - tests/SavegameBunker.Core.Tests/Domain/GameIdTests.cs
  - tests/SavegameBunker.Core.Tests/Faults/FaultHarness.cs
  - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
  - tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/AppExemptFolderScanTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/BanEntry.cs
  - tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/BanListGuardTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/DocIdUniverse.cs
  - tests/SavegameBunker.Core.Tests/Guards/FixtureBuild.cs
  - tests/SavegameBunker.Core.Tests/Guards/PInvokeInventoryTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs
  - tests/SavegameBunker.Core.Tests/IO/FileOperationsSeamTests.cs
  - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
  - tests/SavegameBunker.Core.Tests/IO/ReparseRulesTests.cs
  - tests/SavegameBunker.Core.Tests/IO/TempFolder.cs
  - tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesCatalogTests.cs
  - tests/SavegameBunker.Core.Tests/KnownGames/WikiUrlTests.cs
  - tests/SavegameBunker.Core.Tests/Operations/EngineServicesTests.cs
  - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
  - tests/SavegameBunker.Core.Tests/Operations/RecordingObserver.cs
  - tests/SavegameBunker.Core.Tests/Outcomes/CancellationTests.cs
  - tests/SavegameBunker.Core.Tests/Outcomes/OutcomeShapeTests.cs
  - tests/SavegameBunker.Core.Tests/Outcomes/TimeProviderTests.cs
  - tests/SavegameBunker.Core.Tests/Paths/ArchiveEntryPathTests.cs
  - tests/SavegameBunker.Core.Tests/Paths/PortablePathCanonicalizerContractTests.cs
  - tests/SavegameBunker.Core.Tests/Paths/WindowsPathComparerTests.cs
  - tests/SavegameBunker.Core.Tests/Progress/ProgressTests.cs
  - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
  - tests/SavegameBunker.Core.Tests/TestEngine.cs
  - tests/Shared/PathCanonicalizerContract.cs
  - tests/fixtures/api-bans/.editorconfig
  - tests/fixtures/api-bans/AsyncZip/AsyncZip.cs
  - tests/fixtures/api-bans/AsyncZip/AsyncZip.csproj
  - tests/fixtures/api-bans/Compliant/Compliant.cs
  - tests/fixtures/api-bans/Compliant/Compliant.csproj
  - tests/fixtures/api-bans/CompliantApp/CompliantApp.cs
  - tests/fixtures/api-bans/CompliantApp/CompliantApp.csproj
  - tests/fixtures/api-bans/Constructor/Constructor.cs
  - tests/fixtures/api-bans/Constructor/Constructor.csproj
  - tests/fixtures/api-bans/CoreEnvironment/CoreEnvironment.cs
  - tests/fixtures/api-bans/CoreEnvironment/CoreEnvironment.csproj
  - tests/fixtures/api-bans/Directory.Build.props
  - tests/fixtures/api-bans/Directory.Build.targets
  - tests/fixtures/api-bans/ExemptControl/ExemptControl.csproj
  - tests/fixtures/api-bans/ExemptControl/PhysicalFileOperations.cs
  - tests/fixtures/api-bans/ExemptControl/Sibling.cs
  - tests/fixtures/api-bans/MemberWithParameters/MemberWithParameters.cs
  - tests/fixtures/api-bans/MemberWithParameters/MemberWithParameters.csproj
  - tests/fixtures/api-bans/MemberWithoutParameters/MemberWithoutParameters.cs
  - tests/fixtures/api-bans/MemberWithoutParameters/MemberWithoutParameters.csproj
  - tests/fixtures/api-bans/MessageBox/MessageBox.cs
  - tests/fixtures/api-bans/MessageBox/MessageBox.csproj
  - tests/fixtures/api-bans/MethodGroup/MethodGroup.cs
  - tests/fixtures/api-bans/MethodGroup/MethodGroup.csproj
  - tests/fixtures/api-bans/NamespaceBan/NamespaceBan.cs
  - tests/fixtures/api-bans/NamespaceBan/NamespaceBan.csproj
  - tests/fixtures/api-bans/PropertyGet/PropertyGet.cs
  - tests/fixtures/api-bans/PropertyGet/PropertyGet.csproj
  - tests/fixtures/api-bans/PropertySet/PropertySet.cs
  - tests/fixtures/api-bans/PropertySet/PropertySet.csproj
  - tests/fixtures/api-bans/Registry/Registry.cs
  - tests/fixtures/api-bans/Registry/Registry.csproj
  - tests/fixtures/api-bans/TimeDelay/TimeDelay.cs
  - tests/fixtures/api-bans/TimeDelay/TimeDelay.csproj
  - tests/fixtures/api-bans/TypeBan/TypeBan.cs
  - tests/fixtures/api-bans/TypeBan/TypeBan.csproj
findings:
  critical: 1
  warning: 12
  info: 6
  total: 19
  necessity: 0
status: issues_found
---

# Phase 2: Code Review Report

**Reviewed:** 2026-12-10
**Depth:** standard
**Files Reviewed:** 205 (scope list above; see coverage note)
**Status:** issues_found

## Summary

Phase 2 builds the Core contracts, the real file seam, the operation queue, the path rules and the
App skeleton. Production code under `src/` was read in full (all 34 Core files and all App source
files), plus `build/` ban lists, `scripts/check-test-skips.ps1`, `scripts/test-linux-leg.ps1`, both
workflows, and the guard/architecture/fault/queue/IO tests that enforce the hard constraints.
Coverage note: the large frozen acceptance contracts (`Contracts/CatalogContract.cs`,
`RestoreContract.cs`, `RobustnessContract.cs`, `PathsContract.cs`), the `tests/fixtures/api-bans/*`
project bodies, `LayoutGeneratorSelfTests`/`TempRootSelfTests` and the remaining small Core/App test
files were sampled with targeted greps or not opened in full. `known-games.json` was checked with a
script: 1015 entries, ids unique and valid, templates use only the five documented variables, no
backslashes.

Stubs: `Diff.Compare` is the only `NotImplementedException` in `src/`. Nothing in `src/` calls it, so
no stub is reachable from startup. `App.OnStartup` builds the engine and shows an empty window only.

The restore order is not implemented yet (phase 5), so it cannot be checked. One queue defect
(CR-01) can undermine the "no cancel after the point of no return" guarantee that the restore order
depends on, and it should be fixed before phase 5 builds on it.

No path traversal, injection or hardcoded-secret problem was found. `ArchiveEntryPath`, `GameId`,
`ResolveInside` and `DeleteTree` (never follows links) hold up under inspection. The remaining
findings are in the queue's cancel path, path template edge cases, formatting boundaries, and
several guard tests and scripts that can be bypassed or that are destructive or environment-dependent.

## Critical Issues

### CR-01: A cancel request still cancels the body's token in the Finishing phase

**File:** `src/SavegameBunker.Core/Operations/OperationQueue.cs:156-172` (contract in `OperationContracts.cs:50-54,191-197`)
**Issue:** `QueuePhase.Finishing` and `OperationContext.EnterFinishing` are documented as the point
past which "a cancel request is recorded but does not stop it". `CancelCurrent` does not look at the
phase. It publishes `CancelRequested = true` and then calls `slot.Cancel()`, which cancels the very
`CancellationToken` the body was handed (`slot.Token`). A restore body that passes that token to
`MoveDirectoryAsync` / `DeleteDirectoryAsync` after `EnterFinishing()` has its swap aborted between
"move live aside" and "move staging in", leaving no live save folder. That is the exact state the
safety-backup-first ordering exists to prevent. The test
`EnterFinishing_sets_the_phase_and_a_later_cancel_is_recorded_without_leaving_it`
(`OperationQueueTests.cs:593-616`) asserts only the state sequence, never that the token stays
uncancelled, so the gap is untested. `RetryOnLockAsync` and `ExtractArchiveAsync` both honour the
token, so the abort would be real.
**Fix:** Make the queue enforce what the contract says. Do not cancel the token once the phase is
Finishing, and add a test that asserts the token stays live.
```csharp
lock (_gate)
{
    if (_running is not { } running || _current.CancelRequested) return;
    slot = running;
    Publish(_current with { CancelRequested = true });
    cancelToken = _current.Phase != QueuePhase.Finishing;   // read under the lock
}
if (cancelToken) slot.Cancel();
```
Apply the same check to the pre-emption path (a sweep never enters Finishing, so only `CancelCurrent`
needs it). Alternatively give the body a second token that `EnterFinishing` detaches, and document it.

## Warnings

### WR-01: `Slot.Cancel` can throw out of `TryStart`/`CancelCurrent` and runs callbacks under a lock

**File:** `src/SavegameBunker.Core/Operations/OperationQueue.cs:145,170,411-420`
**Issue:** `CancellationTokenSource.Cancel()` runs registered callbacks synchronously and rethrows
their exceptions as `AggregateException`. `Slot.Cancel` calls it while holding the slot lock, and the
callers (`TryStart` line 145, `CancelCurrent` line 170) call it after `Publish` but before `Deliver()`.
(1) A throwing callback propagates to the UI thread, breaks the documented "never throws" contract,
skips `Deliver()` so the observer is not told about the `CancelRequested` state, and in the pre-emption
case never returns the `StartResult` for a user operation that is already queued. (2) A callback that
calls back into the queue (for example `ChangeState` takes `_gate`) while another thread is inside
`Complete` (holds `_gate`, waits in `Slot.Dispose` for the slot lock) is a lock-order deadlock.
**Fix:** Cancel outside the slot lock and swallow callback exceptions, and always deliver.
```csharp
public void Cancel()
{
    CancellationTokenSource? source;
    lock (_lock) { source = _disposed ? null : _source; }
    try { source?.Cancel(); } catch (AggregateException) { }
    catch (ObjectDisposedException) { }
}
```
Wrap the call sites so `Deliver()` runs in a `finally`.

### WR-02: A `%` character in a Known Folder value turns a valid template into "unresolved variable"

**File:** `src/SavegameBunker.Core/Paths/PathResolver.cs:64-83`
**Issue:** `%DOCUMENTS%` and `%SAVEDGAMES%` are substituted first, then the unresolved-token scan
`VariableToken.Match(expanded)` runs over the whole result, including the substituted folder text.
If a Known Folder path contains two percent signs (for example `D:\50% off\100% saves\Documents`) or
one percent sign plus one in the rest of the template, `%[^%]+%` matches inside it and the method
fails with `PathUnresolvedVariable` and a nonsense token. The comment at lines 30-32 shows the author
meant literal percent signs in folder names to be safe. `ToTemplate` has the mirror problem: it can
emit `%USERPROFILE%/100%/50%`, which `Resolve` then rejects, so the round trip is not closed.
**Fix:** Decide "unresolved" from the template before substitution, in one pass.
```csharp
bool unresolved = false; string? token = null;
var expanded = VariableToken.Replace(template, m => m.Value.ToUpperInvariant() switch
{
    "%DOCUMENTS%" when !string.IsNullOrEmpty(_folders.Documents) => _folders.Documents,
    "%SAVEDGAMES%" when !string.IsNullOrEmpty(_folders.SavedGames) => _folders.SavedGames,
    "%APPDATA%" => _folders.AppData,
    "%LOCALAPPDATA%" => _folders.LocalAppData,
    "%USERPROFILE%" => _folders.UserProfile,
    _ => (token ??= m.Value, unresolved = true).Item1,
});
if (unresolved) return Result.Fail<string>(OperationError.Of(ErrorCode.PathUnresolvedVariable, token!));
```

### WR-03: Rooted but not fully qualified templates resolve against the process's current directory

**File:** `src/SavegameBunker.Core/Paths/PathResolver.cs:89-92`
**Issue:** `Path.IsPathRooted` is true for `\backups` and `C:backups` on Windows. Both then go to
`Path.GetFullPath`, which resolves them against the process's current drive and per-drive working
directory. A hand-edited `backupRoot` of `/backups` (forward slashes are explicitly encouraged) becomes
`<cwd drive>:\backups` and ignores `baseDirectory`. `C:backups` depends on whatever cwd the process
inherited. The project's rule is that a relative `backupRoot` resolves next to the catalog file and that
nothing depends on the environment (ARCH-07). The doc says it follows v1, but v1's behaviour is
environment-dependent here.
**Fix:** Treat only `Path.IsPathFullyQualified(expanded)` as absolute. Route other rooted forms to
`PathNotAbsolute` (or combine them with `baseDirectory` deliberately and document it), and add a Windows-only contract case.

### WR-04: Private `Normalize`/`IsSameOrInside` duplicate `WindowsPathComparer` and skip NFC folding

**File:** `src/SavegameBunker.Core/Paths/PathResolver.cs:165-181` (stale comment at 166-167)
**Issue:** The comment says "Plan 02-07 replaces these two helpers with the shared Windows path
comparer". `WindowsPathComparer.IsSameOrInside` exists now (`WindowsPathComparer.cs:72`), but
`PathResolver` still carries its own copy using plain `OrdinalIgnoreCase`. `ToTemplate` therefore
does not recognise an NFD spelling of a path under an NFC-spelled Known Folder, while every other
comparison in Core does. This is the "diverging copies" problem the comparer's own doc says v1 had.
**Fix:** Delete the two private helpers and call `WindowsPathComparer.IsSameOrInside(target, value)`
in `ToTemplate`; keep the length ordering on the normalised folder value.

### WR-05: ZIP entry names are written inconsistently (verbatim value vs `/`-joined segments)

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:165,452`
**Issue:** Empty-directory entries are written as `string.Join('/', directory.Segments) + "/"`, but
file entries use `entry.EntryPath.Value`, the name "as given". `ArchiveEntryPath` accepts both `/`
and `\` as separators, so a payload entry `dir\file.txt` is written into the archive with a literal
backslash. ZIP (APPNOTE 4.4.17) requires `/`. Readers differ in how they treat a backslash name, and
the manifest and `ExtractArchive` lookup then depend on the same non-canonical spelling. Duplicate
detection already compares the `/`-joined form, so `a\b` and `a/b` are treated as one entry but
spelled two ways.
**Fix:** Write `string.Join('/', entry.EntryPath.Segments)` for files too, and use that same string
as the manifest key and as the lookup key in `ExtractArchiveAsync`.

### WR-06: `SizeFormat` rounds up to "1024.0 KB" / "1024.0 MB" at a unit boundary

**File:** `src/SavegameBunker.App/Formatting/SizeFormat.cs:24-32`
**Issue:** The unit is chosen from the raw byte count, then the value is rounded to one decimal.
1,048,575 bytes is 1023.999 KB, which rounds to `1024.0 KB` instead of `1.0 MB`. The same holds at
the MB to GB edge (`1024.0 MB`). Negative input prints `-0.5 KB`. `SizeFormatTests` has no boundary case.
**Fix:** Compute the rounded value, and if it is `>= 1024` in the chosen unit, promote to the next
unit. Clamp negatives to 0. Add `[InlineData(1_048_575, "1.0 MB")]`.

### WR-07: `RelativeTimeConverter` ignores `DateTimeKind`

**File:** `src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs:28-31`
**Issue:** The converter subtracts `then` from `Clock.GetLocalNow().DateTime` without looking at
`then.Kind`. Core exposes UTC timestamps (`FileEntry.LastWriteUtc`, a `DateTime` with Kind Utc), while
`ArchiveName.TakenAt` is local-unspecified. Binding a UTC value shows "just now" or a negative span
(rendered as an absolute date) off by the machine's UTC offset. The test fixes `Now` as Unspecified and
the fake zone as UTC, so it cannot catch this.
**Fix:** `then.Kind == DateTimeKind.Utc ? then.ToLocalTime() : then` before calling `Describe`
(or compare in UTC against `GetUtcNow()` for UTC inputs), and add a test with a Utc value under a non-UTC fake zone.

### WR-08: `test-linux-leg.ps1` empties an arbitrary `-ResultsDir` with `Remove-Item -Recurse -Force`

**File:** `scripts/test-linux-leg.ps1:58-63`
**Issue:** Any existing directory passed as `-ResultsDir` is wiped, with no check that it is a results
folder. `-ResultsDir .` (a natural mistake when typing `-ResultsDir` with no value or a relative path)
deletes the working tree, including `.git`. The header says the folder "must not hold anything worth
keeping" but nothing enforces it.
**Fix:** Refuse when the resolved path is the repo root, an ancestor of it, a drive root or the user
profile, and when it is non-empty and contains no `*.trx`. For example, throw if
`$repo.StartsWith($results, OrdinalIgnoreCase)`, and only delete `*.trx` files instead of everything.

### WR-09: The "exactly two shipped packages" test exempts any package with `PrivateAssets=all`

**File:** `tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs:106`
**Issue:** The hard constraint allows build-only analyzers as the one exception, but the guard skips
every item whose `PrivateAssets` is `all`. For a library package, `PrivateAssets=all` only stops the
dependency flowing to consumers. In an executable the assembly is still copied to the output. A third
runtime library added with `PrivateAssets="all"` would pass this test.
**Fix:** Exempt only the analyzer by name instead of by metadata, for example
`.Where(item => !(item.Identity == "Microsoft.CodeAnalysis.BannedApiAnalyzers" && string.Equals(item.Get("PrivateAssets"), "all", StringComparison.OrdinalIgnoreCase)))`,
so any other package counts as shipped whatever its `PrivateAssets`.

### WR-10: `SourceScan.CodeLines` drops any line that starts with `/*`, which hides code from the only guard in the RS0030-exempt folders

**File:** `tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs:44-58`
**Issue:** A line such as `/* x */ File.Delete(path);` starts with `/*` and is discarded whole, and
the line on which a block comment ends is discarded too, even when code follows `*/`. In
`App/Views` and `App/Infrastructure` RS0030 is off for every list (`src/.editorconfig:17-21`), so
`AppExemptFolderScanTests` is the only enforcement there and it can be bypassed without any obfuscation
beyond a leading comment. The same `CodeLines` feeds `BanExemptionTests` and `PInvokeInventoryTests`.
**Fix:** Strip comment spans instead of dropping lines: remove `/* ... */` segments (and the tail of an
open block), keep any code on the line, and add a self-test line like `/* c */ File.Delete(p);` that must be reported.

### WR-11: `BanExemptionTests` recognises only the literal `RS0030` key, not category-wide or analyzer-off switches

**File:** `tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs:13,46-47,335-341`
**Issue:** The guard flags `dotnet_diagnostic.RS0030.severity` and the text `RS0030` in build files.
These also switch the ban off without naming it: `dotnet_analyzer_diagnostic.severity = none`,
`dotnet_analyzer_diagnostic.category-ApiDesign.severity = none` in any `.editorconfig`/`.globalconfig`,
`<RunAnalyzers>false</RunAnalyzers>` / `<RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>` in
a csproj or props file, or removing the `AdditionalFiles` lines. `StrictnessTests` checks only
`TreatWarningsAsErrors` and `AnalysisLevel`. The suite claims "a ban that one stray editorconfig
section can silence is not a ban".
**Fix:** Extend the config scan to any key starting with `dotnet_analyzer_diagnostic.` or `dotnet_diagnostic.`
whose value is not `error`/`warning`, fail on `RunAnalyzers*`=false, and assert via `MsBuildProbe.GetItems`
that each src project's `AdditionalFiles` contains the expected ban list files.

### WR-12: `KnownFoldersTests` asserts that the Saved Games directory exists

**File:** `tests/SavegameBunker.App.Tests/KnownFoldersTests.cs:46`
**Issue:** `SHGetKnownFolderPath(..., flags 0, ...)` returns the folder path whether or not the
directory exists. A fresh profile or a CI image without a `Saved Games` folder returns a path to a missing
directory and the test fails, although `KnownFolders.ReadSavedGames` is behaving correctly. The test
depends on the machine it runs on.
**Fix:** Drop the `Directory.Exists` assertion (keep non-empty and rooted), or call the P/Invoke with
`KF_FLAG_DONT_VERIFY` expectations explicit and skip with a `platform: known-folder` reason when missing.

## Info

### IN-01: `ReadSavedGames` does not free the shell string when the call fails

**File:** `src/SavegameBunker.App/Infrastructure/KnownFolders.cs:36-38`
**Issue:** The `SHGetKnownFolderPath` documentation says the caller must call `CoTaskMemFree` "whether
the function succeeds or not". The early return on `hr != 0` skips it when `path` is non-zero. The leak
is tiny and happens once per call.
**Fix:** Move the `try/finally` above the HRESULT check: free `path` if it is not `IntPtr.Zero`, then return null on failure.

### IN-02: `WindowsPathCanonicalizer` refuses paths over MAX_PATH

**File:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs:126-133`
**Issue:** `CreateFileW` gets the plain path. Without a `\\?\` prefix or a long-path-aware manifest, a
path over 260 characters fails with `ERROR_FILENAME_EXCED_RANGE` (206), which maps to `Attempt.Failed`
and the caller refuses. That is fail-closed and safe, but a legitimate deep backup root is refused with no message.
**Fix:** Prefix with `\\?\` (or `\\?\UNC\`) before the call, or document the limit in the user-facing refusal.

### IN-03: Ban lists leave a few mutation and clock APIs open

**File:** `build/BannedSymbols.Mutations.txt`, `build/BannedSymbols.Time.txt`
**Issue:** Not listed: `MemoryMappedFile.CreateFromFile` (can create or extend a file by path),
`File.SetAccessControl`/`FileSystemAclExtensions.SetAccessControl`, `System.Diagnostics.Process.Start`
(can run `cmd /c del`), `System.Threading.PeriodicTimer`, `Task.Wait(TimeSpan)`/`Task.Wait(int)` and
`SemaphoreSlim.Wait(TimeSpan)` (real-clock waits). `ReadOnlyApis.txt` says the default-deny set is
closed, so these are outside it by omission, not by review.
**Fix:** Add them to the lists (Process only for Core; App needs it for `OpenInEditor`/`OpenHttps`), or record the decision in the list header.

### IN-04: `WaitUntilAsync` in the queue tests spins forever

**File:** `tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs:714-720`
**Issue:** `while (!condition()) await Task.Yield();` has no timeout or token. A regression that
leaves `CancelRequested` false hangs the whole test host at 100% of a core until the CI job timeout
(30 minutes). In practice `TryStart` publishes the state before it returns, so the wait is also unnecessary here.
**Fix:** Remove the wait (the state is already visible), or bound it with a deadline and `Assert.Fail`.

### IN-05: CLAUDE.md shows `test-linux-leg.ps1` without its mandatory parameter

**File:** `scripts/test-linux-leg.ps1:35` (CLAUDE.md "Commands" section)
**Issue:** `-ResultsDir` is `Mandatory`, but CLAUDE.md invokes `pwsh -NoProfile -File scripts/test-linux-leg.ps1`
with no arguments. Under `-File` that prompts (or fails non-interactively).
**Fix:** Give `$ResultsDir` a default such as `TestResults/linux` (which is also git-ignored territory), or fix the documented command.

### IN-06: The skip gate echoes the test name unsanitised

**File:** `scripts/check-test-skips.ps1:57-60`
**Issue:** The skip reason has CR/LF collapsed, but `$Test` (the TRX `testName`, which includes theory
arguments) is written raw. A test display name with a newline followed by `::error::` or
`::set-output` would start a workflow command line.
**Fix:** Apply the same `-replace '[\r\n]+', ' '` to `$Test` in `Write-Violation`.

---

_Reviewed: 2026-12-10_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
