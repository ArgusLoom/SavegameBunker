---
phase: 02-skeleton-and-contracts
reviewed: 2026-12-10T00:00:00Z
depth: deep
files_reviewed: 24
files_reviewed_list:
  - build/BannedSymbols.CoreEnvironment.txt
  - build/BannedSymbols.Mutations.txt
  - build/BannedSymbols.Time.txt
  - scripts/check-test-skips.ps1
  - scripts/test-linux-leg.ps1
  - src/SavegameBunker.App/Formatting/SizeFormat.cs
  - src/SavegameBunker.App/Infrastructure/KnownFolders.cs
  - src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs
  - src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs
  - src/SavegameBunker.Core/IO/ArchiveContracts.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Operations/OperationQueue.cs
  - src/SavegameBunker.Core/Paths/PathResolver.cs
  - tests/SavegameBunker.App.Tests/KnownFoldersTests.cs
  - tests/SavegameBunker.App.Tests/RelativeTimeConverterTests.cs
  - tests/SavegameBunker.App.Tests/SizeFormatTests.cs
  - tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs
  - tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs
  - tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs
  - tests/SavegameBunker.Core.Tests/Guards/SourceScanTests.cs
  - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
  - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
  - tests/SavegameBunker.Core.Tests/Paths/PathResolverTests.cs
findings:
  critical: 0
  warning: 6
  info: 4
  total: 10
  necessity: 0
status: issues_found
---

# Phase 2: Code Review Report (re-review of the fixes)

**Reviewed:** 2026-12-10
**Depth:** deep
**Files Reviewed:** 24
**Status:** issues_found

## Summary

Scope: commits 27d8b15..HEAD (17 commits, plus the later SPEC commit 384b124) against the 19 findings in
`02-REVIEW.md`. I read each diff and the full current files, traced `OperationQueue` through
`TryStart`/`CancelCurrent`/`Complete`/`Slot`, and ran targeted checks. A scratch program confirmed that
`CancellationTokenSource.CancelAsync()` sets `IsCancellationRequested` before it returns, and that
`ZipArchive` keeps a literal backslash in an entry name on read. Test runs: Core.Tests filters for
OperationQueue, PathResolver, PhysicalFileOperations, SourceScan, BanExemption, ShippedPackage, all of
`Guards`, TimeProvider and Composition (141 tests, 0 failed, 1 skipped for symlink privilege); App.Tests
filters for the canonicalizer, SizeFormat, RelativeTime and KnownFolders (0 failed, 6 symlink skips).
`dotnet build SavegameBunker.sln -c Release` is clean, so the new ban entries break nothing in `src/`.

Verdict per finding: all 17 "fixed" findings do what they claim on the paths they target. CR-01 is closed for
every ordering except one race (WR-01 below). The new tests for CR-01, WR-01 (both), WR-02, WR-05, WR-06,
WR-07 and IN-06 fail without their fix (checked by reading each against the old code). Six defects remain:
four are in code the fixes introduced or touched, two are weaknesses in the new guard tests.

The two non-fixes hold up:
- **WR-04 (skipped):** justified. `WindowsPathComparer` folds to NFC, so `IsSameOrInside` would accept an NFD
  child under an NFC-spelled Known Folder and `ToTemplate` would emit `%DOCUMENTS%/Game`. `Resolve` then
  returns the NFC folder, which on NTFS is a different folder from the one the user picked. The private
  helpers are therefore not a divergence to remove. The new test pins this, but see IN-01.
- **WR-03 (deferred, now skipped):** justified and no longer open. Commit 384b124 records the owner's decision
  in SPEC.md (`backupRoot` field) and flips the disposition row to `skipped`. The SPEC text is accurate
  (`/backups` and `E:backups` resolve against the process's current drive or folder).

## Warnings

### WR-01: A cancel that races `EnterFinishing` can still cancel the body's token

**File:** `src/SavegameBunker.Core/Operations/OperationQueue.cs:158-180`
**Issue:** The CR-01 fix reads `_current.Phase` under `_gate` but calls `slot.Cancel()` after the lock is
released (lines 174-177). Interleaving: `CancelCurrent` locks, sees `Running`, sets `cancelToken = true`, publishes
`CancelRequested`, unlocks. The body then calls `EnterFinishing()` (takes `_gate`, phase becomes `Finishing`) and
starts `MoveDirectoryAsync(token)`. Only then does `CancelCurrent` run `slot.Cancel()`, so the token that the
body was told is safe is cancelled inside the Finishing phase. This is the exact outcome CR-01 was about
(swap aborted between "move live aside" and "move staging in"). The window is a few instructions wide, but
it needs no unusual input: the user clicks Cancel at the moment a restore reaches its point of no return. The
new test `A_cancel_after_EnterFinishing_leaves_the_body_token_uncancelled` only covers the sequential order.
**Fix:** The reason the cancel had to leave the lock was synchronous callbacks. `CancelAsync` removed that
reason, so decide and signal in the same critical section. Lock order `_gate` then `Slot._lock` is already
what `Complete` uses, and `CancelAsync` runs no user code inline, so there is no new deadlock path.
```csharp
lock (_gate)
{
    if (_running is not { } running || _current.CancelRequested) return;
    Publish(_current with { CancelRequested = true });
    if (_current.Phase != QueuePhase.Finishing) running.Cancel();   // same critical section as EnterFinishing's ChangeState
}
Deliver();
```
Add a test that interleaves the two (for example a body that calls `EnterFinishing` from inside a token
registration is not possible, so drive it with a hook or a stress loop of CancelCurrent against EnterFinishing
and assert the token is never cancelled once `Phase == Finishing` was observed).

### WR-02: `ZipName` no longer writes the trailing slash for an empty-directory entry given without one

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:165,444-445`
**Issue:** Before the fix, every `EmptyDirectories` item was written as `<segments>/`. Now `ZipName` appends `/`
only when `entry.IsDirectory`, which is true only if the caller's string already ended in a separator.
`ValidatePayload` (line 383-387) does not require `IsDirectory` for `EmptyDirectories`, and nothing in the
contract says the names must carry a trailing slash. Core's own `Snapshot.EmptyDirectories` holds names such
as `"a"` (`SnapshotTests.cs:87`); phase 4 will turn them into `ArchiveEntryPath` with `Validate("a")`, which has
`IsDirectory == false`. The archive then contains a zero-length FILE entry `a` instead of a directory entry
`a/`. Restore still works (it creates directories from the plan, not from the ZIP entries), but any other tool
extracts a file where a folder was, and the archive no longer records the folder as a folder. The new test uses
`Entry("empty\\")`, so it cannot see this.
**Fix:** Force the directory form where the caller says "directory":
```csharp
private static string ZipName(ArchiveEntryPath entry, bool directory = false) =>
    string.Join('/', entry.Segments) + (directory || entry.IsDirectory ? "/" : "");
// CreateArchiveAsync: archive.CreateEntry(ZipName(directory, directory: true), ...)
```
Add a test with `[Entry("empty")]` in `EmptyDirectories` that expects `empty/` in the archive.

### WR-03: `SourceScan.Scan` still drops code lines: a `/*` inside a string literal opens a block comment

**File:** `tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs:52-90`
**Issue:** `Scan` sets `hasCode = true` on the first code character but keeps walking the line. The `/*` test at
line 79 runs at every position, so a literal such as `"**/*.json"`, `"src/*"` or `"/*"` sets `inBlock = true`.
Every following line is then dropped until some later `*/`, so real code, including a banned call, is hidden
from `AppExemptFolderScanTests` (the only enforcement in the RS0030-exempt App folders), `BanExemptionTests`
and `PInvokeInventoryTests`. The comment at line 52 and the doc comment on `CodeLines` say the filter "may
report too much but never drops code"; that is false for this input. It is the same class of bug as the
original WR-10, moved from `/*`-leading lines to literals. `SourceScanTests` has no literal case. A verbatim
or raw string whose continuation line starts with `/*` or `//` has the same effect.
**Fix:** Once a line has code, stop looking for `/*` unless it is outside a string. The smallest correct
change is a small state machine that tracks `"`...`"` (with `\"`), `@"..."` and `'x'`, or, more cheaply, make
the filter conservative: treat a `/*` as a block opener only when no code has been seen on the line before it
(`!hasCode`), and for a `/*` after code, require that the line also contains `*/` after it or keep
`inBlock` false. Add self-tests: `var g = "**/*.cs";` followed by `File.Delete(p);` must keep line 2.

### WR-04: The long-path test passes without the fix on a machine that allows long paths

**File:** `tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs:18-34`
**Issue:** `A_path_longer_than_MAX_PATH_resolves_instead_of_being_refused` only fails without
`ToExtendedLength` when `CreateFileW` is subject to MAX_PATH in the test process. Here the registry value
`LongPathsEnabled` is 1 and `testhost.exe` carries a `longPathAware` manifest (string present in the binary),
so an unprefixed `CreateFileW` of a 300+ character path very likely succeeds and the test is green with or
without the fix. A developer machine or CI image that differs from the shipped App (which has no
`longPathAware` manifest, see `SavegameBunker.App.csproj`) would not reveal a regression. I could not run the
test against the pre-fix code without editing source, so this is by inspection of the environment.
**Fix:** Make the test independent of the host: call the P/Invoke through a seam that is given the unprefixed
path, or assert on the string passed to `CreateFileW` (extract `ToExtendedLength` as `internal static` and
unit-test it: `C:\x` becomes `\\?\C:\x`, `\\srv\sh\x` becomes `\\?\UNC\srv\sh\x`, `\\?\C:\x` is unchanged).
That also gives the UNC form a test (see IN-03).

### WR-05: `PathResolver` still cannot round-trip a path with two percent signs, and one input regressed

**File:** `src/SavegameBunker.Core/Paths/PathResolver.cs:30-34,70-95,125-148`
**Issue:** The WR-02 fix decides "unresolved" on the template, which solves a percent sign inside a *substituted*
folder. The same review finding also named the mirror problem, and it is not addressed: `ToTemplate` writes the
remainder verbatim, so `C:\Users\p\100%\50%` becomes `%USERPROFILE%/100%/50%`, and `Resolve` reads `%/50%` as a
variable and fails with `PathUnresolvedVariable`. A plain absolute path such as `D:/a%b/c%d` (no known root)
fails the same way. The regex `%[^%]+%` accepts `/`, `\` and spaces inside a token. The single-pass rewrite also
changed one case: `100% saves/%DOCUMENTS%` used to resolve (Documents and Saved Games were substituted
first, leaving one lone `%`) and now fails, because `% saves/%` is taken as a token. The new tests cover
neither input. BHV-PATHS-021 (round trip) is not met for these paths.
**Fix:** A path separator cannot be part of a variable name, so exclude it from the token: `new("%[^%/\\\\]+%")`.
That keeps `%TEMP%`, `%NOPE%` and `%ProgramFiles(x86)%` reported as unresolved, and makes `%/50%` and
`% saves/%` literal. Add `ToTemplate` then `Resolve` round-trip cases for `100%/50%` and for `100% saves/%DOCUMENTS%`.

### WR-06: The ban-exemption config scan ignores the repository root and has no positive control

**File:** `tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs:117-131,196-205` (`ConfigFiles`)
**Issue:** `ConfigFiles()` enumerates `.editorconfig` and `*.globalconfig` only below `src/` and `tests/`. An
`.editorconfig` or `.globalconfig` in the repository root (which the compiler applies to every project below
it) containing `dotnet_analyzer_diagnostic.severity = none` is never read, so the new
`No_config_lowers_analyzer_diagnostics_globally_or_by_category` passes with the exact bypass it was written to
catch. Neither this test nor `Analyzers_run_in_every_src_project` has a self-test that feeds a bad input and
expects a failure, so a change that makes the parser skip the key (case, spacing, a key before any section)
would stay green. `Analyzers_run_in_every_src_project` also passes when `GetProperties` returns an empty map.
**Fix:** Add the repo root to `ConfigFiles()` (and any `.globalconfig` next to `Directory.Build.props`). Add
one self-test per guard that runs `ParseLines` on an in-memory `dotnet_analyzer_diagnostic.severity = none` and
`dotnet_analyzer_diagnostic.category-ApiDesign.severity = silent`, and asserts the predicate flags both.

## Info

### IN-01: The NFC/NFD test depends on how the source file is encoded

**File:** `tests/SavegameBunker.Core.Tests/Paths/PathResolverTests.cs:74-80`
**Issue:** Line 74 holds `Documénts` with a precomposed `é` (C3 A9) and lines 75 and 80 hold a decomposed one
(`e` + U+0301). I verified the bytes, so the test is correct today, but an editor, formatter or `git` EOL/normalising
tool that normalises the file turns both into the same string and the test then fails for an unrelated reason
(it expects `%USERPROFILE%/...` and would get `%DOCUMENTS%/Game`).
**Fix:** Spell them with escapes: `"Docum\u00E9nts"` and `"Docume\u0301nts"`.

### IN-02: `SizeFormat` still prints negative values, and the unit test compares resource text

**File:** `src/SavegameBunker.App/Formatting/SizeFormat.cs:21-40`
**Issue:** The first review asked for negatives to be clamped; the fix addresses only the boundary. `Describe(-512)`
returns `-0.5 KB`. The unit switch compares localised resource strings (`template != Strings.Size_Gigabytes`,
`template == Strings.Size_Kilobytes`); two units that share a text in a translation would pick the wrong
branch. Neither is reachable today (sizes are non-negative, one English resx).
**Fix:** `bytes = Math.Max(0, bytes);` and carry a small `enum Unit` through the switch instead of comparing strings.

### IN-03: The extended-length form for UNC and device paths has no test

**File:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs:160-168`
**Issue:** `\\server\share\x` becomes `\\?\UNC\server\share\x`, which is the right form, but nothing exercises it
and I could not exercise it here: `CreateFileW` returned error 67 for `\\localhost\C$` in both the plain and
the prefixed form, so the admin share is not reachable on this machine. A bare share root (`\\server\share`) maps
to `\\?\UNC\server\share` with no trailing separator; whether that opens on every SMB stack is unverified. A
failure would be `Attempt.Failed`, which refuses the path (fail closed), so this is a usability risk, not a
safety one. `subst`, 8.3 and junction inputs go through `GetFinalPathNameByHandleW` and are unaffected by the
prefix; the existing contract tests cover junctions and the skips are for symlink privilege only.
**Fix:** Unit-test `ToExtendedLength` as proposed in WR-04, and add a manual UNC check to the phase 2 UAT list.

### IN-04: Manifest keys may still differ from the ZIP names

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:442-445,468` and `ArchiveContracts.cs` (`PackedEntry`)
**Issue:** The original WR-05 fix suggestion asked that the same string be the ZIP name, the manifest key and the
lookup key. `PackedEntry` still carries the `ArchiveEntryPath`, whose `Value` is the caller's spelling
(`dir\b.bin`), while the ZIP holds `dir/b.bin`. When phase 4 writes the manifest from `PackedEntry.EntryPath.Value`
the two spellings disagree again. Nothing in phase 2 writes a manifest, so this is a latent trap.
**Fix:** Expose the ZIP form on `ArchiveEntryPath` (for example `ZipName`) and document that manifest keys use
it, or normalise `Value` to `/` in `Validate`.

---

_Reviewed: 2026-12-10_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: deep_

## Disposition

Recorded here rather than in `02-REVIEW-DISPOSITION.md`: these IDs reuse the first review's, and that
ledger drops an earlier decision when an ID is reused.

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | fixed | 608e758: cancel decided and signalled under `_gate`; 300-round race test |
| WR-02 | warning | fixed | 1492b57: EmptyDirectories always written as `name/`; test with a plain name |
| WR-03 | warning | fixed | be68979: scanner skips regular, verbatim, raw and char literals; 7 new self-tests |
| WR-04 | warning | fixed | 2cba466: `ToExtendedLength` unit-tested on the string, machine-independent |
| WR-05 | warning | fixed | 9307e04: token pattern excludes `/` and `\`; round-trip and literal tests; BHV-PATHS-009 note |
| WR-06 | warning | fixed | 82490b5: root configs scanned; positive controls; probe must return both properties |
| IN-01 | info | fixed | 9307e04: NFC/NFD spelled with `\u` escapes |
| IN-02 | info | fixed | 55c6caa: unit chosen by index; negatives left unclamped (byte totals cannot be negative) |
| IN-03 | info | fixed | 2cba466: UNC and share-root forms unit-tested; live UNC open stays a manual UAT item |
| IN-04 | info | fixed | 1492b57: `ArchiveEntryPath.ZipName`; `PackedEntry` documents manifest keys use it |
