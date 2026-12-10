---
phase: 03-catalog
reviewed: 2026-12-10T00:00:00Z
depth: standard
files_reviewed: 28
files_reviewed_list:
  - src/SavegameBunker.App/App.xaml.cs
  - src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs
  - src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.App/StartupErrorBox.cs
  - src/SavegameBunker.Core/Catalog/CatalogData.cs
  - src/SavegameBunker.Core/Catalog/CatalogFile.cs
  - src/SavegameBunker.Core/Catalog/CatalogLoad.cs
  - src/SavegameBunker.Core/Catalog/CatalogSaveResult.cs
  - src/SavegameBunker.Core/Catalog/CatalogService.cs
  - src/SavegameBunker.Core/Catalog/CatalogSession.cs
  - src/SavegameBunker.Core/EngineServices.cs
  - src/SavegameBunker.Core/Layout/BoundedCanonicalizer.cs
  - src/SavegameBunker.Core/Layout/LayoutChecker.cs
  - src/SavegameBunker.Core/Layout/LayoutVerdict.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Paths.cs
  - tests/SavegameBunker.App.Tests/LayoutWindowsFixtureTests.cs
  - tests/SavegameBunker.App.Tests/SingleInstanceGuardTests.cs
  - tests/SavegameBunker.Core.Tests/Catalog/CatalogFaultTests.cs
  - tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs
  - tests/SavegameBunker.Core.Tests/Catalog/CatalogWorld.cs
  - tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs
  - tests/SavegameBunker.Core.Tests/Catalog/OpenCatalogMarkerTests.cs
  - tests/SavegameBunker.Core.Tests/Catalog/ScriptedCanonicalizer.cs
  - tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs
  - tests/SavegameBunker.Core.Tests/TestEngine.cs
findings:
  critical: 1
  warning: 5
  info: 6
  total: 12
  necessity: 1
status: issues_found
---

# Phase 3: Code Review Report

**Reviewed:** 2026-12-10
**Depth:** standard
**Files Reviewed:** 28
**Status:** issues_found

## Summary

The writer rules D-01 to D-07, the layout checker, the bounded canonicalizer and the single-instance
guard are mostly sound, and the tests are discriminating. The review found one data-loss path on the
phase's headline promise (never lose a hand edit): the D-01 byte comparison and the actual write are
separated by a slow, awaited overlap check, and the safety copy is cut from the stale in-memory baseline
instead of from the bytes that are really on disk. The other findings are a writer that trusts its
caller's data, a cancellation path that throws after the file is already written, a once-per-session
safety copy that does not cover a hand edit adopted by a reload, an overlap check that skips games whose
archive folder newly overlaps them, and one redundant static root.

No structural findings (fallow) were provided. No external reviewer evidence was provided. The
`Global\` mutex squatting risk (T-03-06, OD25) is owner-accepted and is not reported.

## Critical Issues

### CR-01: A hand edit made between the D-01 compare and the write is overwritten, and the .bak does not hold it

**File:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs:113-185`
**Issue:** `SaveCoreAsync` compares the disk with `_baseline` at line 113, then runs the read-only
check, then `FindOverlapAsync` (line 152), and only then writes the safety copy and the catalog (lines
162-177). `FindOverlapAsync` resolves every game's save folder and every archive folder through
`BoundedCanonicalizer`, each bounded at 3 s (`LayoutChecker.ResolveTimeLimit`) per volume. On a slow or
dead share the check alone takes seconds, so the "file is byte-identical to what the session loaded"
guarantee of D-01 is established seconds before the file is replaced. If the user saves a hand edit in
that window, `File.Replace` at line 228 overwrites it. The safety copy does not rescue it either:
line 165 writes `baseline` (the stale in-memory bytes), not the bytes now on disk, so the edit exists
nowhere. This is the exact lost-hand-edit outcome the phase exists to prevent, and the fault tests
(BHV-CATALOG-052/053) do not cover it because they inject I/O faults, not a concurrent writer.
**Fix:** Move the overlap check ahead of the compare, or compare again immediately before the first
mutation, and cut the `.bak` from the bytes just compared:
```csharp
// after the overlap check, immediately before the safety copy
var (recheck, recheckError) = await CompareWithDiskAsync(resolved, baseline, cancellationToken).ConfigureAwait(false);
if (recheck == DiskState.ReadFailed)
{
    return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, recheckError), edit);
}

if (recheck == DiskState.Changed)
{
    await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
    return CatalogSaveResult.Refused(OperationError.Of(ErrorCode.CatalogChangedExternally, Path), edit);
}
```
The residual window (temp write plus replace) is then milliseconds instead of seconds. Add a test that
holds the canonicalizer (as BHV-CATALOG-055 does with `ScriptedCanonicalizer`), edits the file while the
overlap check is blocked, and asserts the save is refused and the external bytes survive.

## Warnings

### WR-01: SaveAsync writes whatever the caller passes; invalid or duplicate entries make the file self-damaged

**File:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs:87-185` (data flows to `CatalogFile.Serialize`, `CatalogFile.cs:90-100`)
**Issue:** `SaveAsync` checks only for null. `CatalogData` is a public record, and `Serialize` writes every
game as given. An id that fails `GameId.IsValid` (uppercase, a reserved name such as `con`, empty), a duplicate id, or a blank
display name or save folder is written to the file. The next load then drops that entry
(`UnsafeId`, `DuplicateId`, `MissingDisplayName`), `Current.Problems` becomes non-empty, and D-06 refuses
every later save until the user repairs the file by hand. In addition, `LayoutGamesOf` (line 443) silently
skips games with an invalid id, so those games bypass the CAT-03 overlap check at save time. Core is "the
one catalog writer", so it should not depend on every present and future caller validating first.
**Fix:** Validate in `SaveCoreAsync` before the first mutation and refuse with a code that names the
problem (a new `ErrorCode`, or reuse an existing one), reusing the rules `CatalogFile.Validate` already
applies:
```csharp
var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var g in data.Games)
{
    if (!GameId.IsValid(g.Id) || string.IsNullOrWhiteSpace(g.DisplayName)
        || string.IsNullOrWhiteSpace(g.SaveDirTemplate) || !seen.Add(g.Id))
    {
        return CatalogSaveResult.Refused(/* invalid-entry error */, edit);
    }
}
```

### WR-02: Cancellation after the file is written throws out of SaveAsync, and a cancelled write leaves its temp behind

**File:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs:183` and `:237-241`
**Issue:** Line 183 passes `cancellationToken` to `SetLoadedAsync` after the catalog has already been
replaced on disk. `SetLoadedAsync` awaits `CheckSomeAsync`, whose `WaitAsync(..., cancellationToken)`
throws `OperationCanceledException`. The caller then sees a cancelled save although the file changed, and
`_baseline` is still the old bytes, so the next save reports `CatalogChangedExternally` for the app's own
write. The XML doc says the token "cancels the save before its first write", so the post-write calls must not observe it.
Separately, `WriteThroughTempAsync` catches only `IOException` and `UnauthorizedAccessException`; a
cancellation during `WriteDurableAsync` or `ReplaceFileAsync` propagates and the `.<name>.<guid>.tmp` file
is never deleted (`RecordOpenCatalogAsync` handles this case correctly at `CatalogService.cs:128-131`).
Last, `LoadCoreAsync` clears `_baseline` and `ResolvedPath` at its start (lines 253-254) but leaves
`Current` untouched, so a cancelled reload leaves a non-fatal `Current` next to a null baseline; every later
save is refused with a detail-less `CatalogUnreadable` until a reload.
**Fix:** Use `CancellationToken.None` for the post-write `SetLoadedAsync`, delete the temp in an
`OperationCanceledException` handler in `WriteThroughTempAsync` (then rethrow), and in `LoadCoreAsync`
catch cancellation to restore the previous state or call `SetFatal`.

### WR-03: The safety copy is once per session, so a hand edit adopted by a D-02 reload is not protected

**File:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs:33-35`, `:162-174`
**Issue:** `_safetyCopyMade` is never reset, "not even by a reload". Sequence: the session saves once
(`.bak` = the pre-session file), the user then hand-edits the catalog (adds comments or entries), the
next app save is refused with `CatalogChangedExternally` and the session reloads the edited file, the
user repeats the action, and the save rewrites the file without comments. The `.bak` still holds the
pre-session bytes, so the comments of the mid-session edit are gone for good. This follows D-03's literal
text ("the file as it was before this session changed it"), but it contradicts the phase goal that a hand
edit is never lost, and `Error_CatalogChangedExternally` invites exactly this flow.
**Fix:** Take a new safety copy when the bytes about to be replaced are not the bytes this session last wrote,
for example track `_lastWritten` and set `_safetyCopyMade = false` in `LoadCoreAsync` whenever the loaded
bytes differ from it. If the owner keeps D-03 as written, record this limitation in SPEC.md and DECISIONS.md.

### WR-04: A save does not re-check unchanged games against a newly added archive folder

**File:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs:419-433`
**Issue:** `FindOverlapAsync` checks only games whose id is new or whose save folder template changed (or
all of them when the root template changed). Every game's archive folder `<root>/<id>` is on the backup
side (F1: it can be a link anywhere), so adding game `foo` introduces a new backup-side folder. If
`<root>/foo` is a junction to an unchanged game's save folder, that game's verdict becomes Overlap, but it
is not in `toCheck`, so the save succeeds and the overlap shows up only at the next load or at the first
action. CAT-03 says the layout is refused before any file is touched.
**Fix:** When a save adds an id (a game absent from `previous.Games`), check all games, not only the
added ones, or check every game whenever `games.Count` grew:
```csharp
var idsAdded = games.Any(g => !previousFolders.ContainsKey(g.Game.Id));
var toCheck = games.Where(g => rootChanged || idsAdded || /* existing changed test */ ...)
```
Keep "an overlap that already existed does not block an unrelated save" by filtering the results to the
games the save added or changed, or to games whose previous load verdict was not already Overlap.

### WR-05: Generality without instantiation, a static root that App already provides

**File:** `src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs:17-20`, `:60`, `:71-74`
**Category:** necessity
**Issue:** The private static `_root` guards against the `Mutex` wrapper being finalized while the caller
dropped the guard. In the product that state cannot occur: `App` keeps the guard in its `_guard` field from
`OnStartup` until `OnExit` (`App.xaml.cs:53`, `:95-96`), and the `App` object is rooted for the whole run by
`Application.Current`. The static is also a single slot: a second successful `TryAcquire` overwrites it and
silently drops the first guard's root, so it does not provide the "reachable for the whole process lifetime"
the comment promises for more than one guard. The only reason it matters is test BHV-INSTANCE-003, which pins
the behaviour of a caller that drops the guard, a caller the app does not have.
**Fix:** Remove `_root` and BHV-INSTANCE-003, and keep `_guard` as the one owner (`GC.KeepAlive(_guard)` in
`OnExit` is enough if explicitness is wanted). If the owner prefers the belt-and-braces root, say so in the
comment and keep it as a one-element convention, not as a protection claim.

## Info

### IN-01: WindowsIdentity is not disposed

**File:** `src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs:27-29`
**Issue:** `WindowsIdentity.GetCurrent()` returns an object that owns a token handle. It is never disposed
(the same in `SingleInstanceGuardTests.cs:74`), so one handle waits for the finalizer.
**Fix:** `using var identity = WindowsIdentity.GetCurrent();` then read `identity.User?.Value`.

### IN-02: Fire-and-forget marker write can finish after the exit clear, and OnExit lets non-timeout errors skip the guard dispose

**File:** `src/SavegameBunker.App/App.xaml.cs:57` and `:83-96`
**Issue:** `RecordOpenCatalogAsync` is not awaited. A user who closes the window within milliseconds can see
`ClearOpenCatalogMarkerAsync` run before the write lands, leaving a stale marker after a clean exit (the next
start rewrites it, so the effect is a wrong path in one later notice at most). In `OnExit` only
`TimeoutException` is caught; an exception that `ClearOpenCatalogMarkerAsync` does not swallow (it handles
only `IOException`, `UnauthorizedAccessException` and cancellation) escapes before `_guard.Dispose()`.
**Fix:** Keep the record task in a field and await it (bounded) before the clear; wrap the clear in
`try { ... } finally { _guard.Dispose(); _guard = null; }` and catch `Exception` for the best-effort clear.

### IN-03: The "every path went through GetFullPath" invariant is false for \\?\ inputs

**File:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs:216-227`
**Issue:** The comment on `ToExtendedLength` says turning off Win32 normalisation is safe because every path
has been through `Path.GetFullPath`. For a path that already starts with `\\?\`, `GetFullPath` does not
normalise, so `\\?\C:\a\..\b` reaches `CreateFileW` with a literal `..`. The open fails as "missing", the walk
appends the segments, and the later `IsSameOrInside` normalises the `..` lexically instead of through the
link. A user who types an extended-length template can therefore get an overlap judged on the wrong folder.
It needs a deliberate `\\?\` spelling, so it is Info.
**Fix:** In `Canonicalize`, return null for a `\\?\` or `\\.\` input that contains a `.` or `..` segment, or
strip the prefix and normalise before resolving.

### IN-04: Loopback detection knows only localhost, loopback addresses and the NetBIOS machine name

**File:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs:112-117`
**Issue:** If a handle opened through a share on this machine reports its final path as UNC under another
alias (the DNS name, a LAN address), `IsLoopbackUnc` is false and the result is returned as a UNC string that
never compares equal to the same folder's drive path. That yields Disjoint for a real overlap, which is
fail-open and conflicts with the rule that a mapped share cannot hide an overlap. The spike could not observe
which form Windows returns, so this is a judgment call.
**Fix:** Treat a UNC result whose host resolves to a local address (`Dns.GetHostAddresses` against the local
interfaces) as loopback, or return null (Unknown) for any UNC final path under an admin share (`X$`).

### IN-05: ResolveCatalogPath calls Path.GetFullPath unguarded

**File:** `src/SavegameBunker.Core/Catalog/CatalogService.cs:61-67`
**Issue:** `CatalogDirectory` (line 199) and `CatalogSession.LoadCoreAsync` guard the same call against
`ArgumentException`, `NotSupportedException` and `PathTooLongException`, but `ResolveCatalogPath` does not.
A bad first command-line argument reaches `App.OnStartup` before the guard, and the generic catch shows
"could not start" instead of reporting the problem as a fatal load in the window, which is the stated startup
contract (no fatal path).
**Fix:** Catch those three exceptions in `ResolveCatalogPath` and return the unresolved string, so the session
reports `CatalogUnreadable` through the normal route.

### IN-06: BHV-CATALOG-059 asserts wall-clock and process-wide allocation limits

**File:** `tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs:117-125`
**Issue:** `timer.Elapsed < 1 s` and `GC.GetTotalAllocatedBytes` (process-wide) are measured while xUnit runs
other test classes in parallel on the same process. A loaded CI machine or a parallel test that allocates
more than 64 MiB makes the test fail without a regression. The behaviour it protects (no read of a 1 GiB
file) is already shown by the malformed result.
**Fix:** Drop the time assertion and keep the allocation bound loose, or measure with a counting
`IFileOperations`/a file handle check instead of the global allocator; alternatively mark the class
`[Collection]` so it does not run in parallel.

---

_Reviewed: 2026-12-10_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
