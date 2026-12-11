---
phase: 04-backup-and-status
reviewed: 2026-12-11T00:00:00Z
depth: standard
files_reviewed: 26
files_reviewed_list:
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.Core/Backup/ArchiveOpener.cs
  - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
  - src/SavegameBunker.Core/Backup/ArchiveStore.cs
  - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
  - src/SavegameBunker.Core/Backup/ArchiveWriter.cs
  - src/SavegameBunker.Core/Backup/BackupEngine.cs
  - src/SavegameBunker.Core/Backup/BulkRunRules.cs
  - src/SavegameBunker.Core/Backup/Diff.cs
  - src/SavegameBunker.Core/Backup/GameResolution.cs
  - src/SavegameBunker.Core/Backup/Hasher.cs
  - src/SavegameBunker.Core/Backup/IBackupEngine.cs
  - src/SavegameBunker.Core/Backup/ProvenEqualCache.cs
  - src/SavegameBunker.Core/Backup/SaveFolders.cs
  - src/SavegameBunker.Core/Backup/StagingAttempt.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/IO/IFileOperations.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Outcomes/OperationError.cs
  - src/SavegameBunker.Core/Paths/ArchiveEntryPath.cs
  - src/SavegameBunker.Core/Paths/PathResolver.cs
  - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
  - tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
findings:
  critical: 0
  warning: 2
  info: 5
  total: 7
  necessity: 0
status: issues_found
---

# Phase 4: Code Review Report

**Reviewed:** 2026-12-11
**Depth:** standard (re-review, iteration 2, diff base `c0b16ba`)
**Files Reviewed:** 26
**Status:** issues_found

## Summary

All fifteen findings of the first review are resolved in the code. I traced each fix through its callers and found no
regression that breaks the documented behaviour. No Critical findings. The two Warnings are both side effects of the
IN-07 fix (read-only clearing in `DeleteFileAsync`): it widens what the staging sweep can destroy, and it can strip a
protective flag from a file it then fails to delete. The Info items are residual risks of the WR-01, WR-04, WR-05 and
WR-03 designs, not defects.

What I checked beyond "does the fix exist":

- **WR-07 (`WindowsPathComparer`, ordinal ignore-case, no NFC).** All 25 call sites were read (walker `seen` set,
  `Snapshot`, `Diff`, `Hasher`, `ProvenEqualCache`, `ManifestJson`, `ArchiveVerifier`, `ArchiveStore` reserved-folder
  tests, `PhysicalFileOperations` validate/extract/`ResolveInside`, `LayoutChecker`, `ArchiveRelocator` overlap check,
  `KnownGamesScanner`). `Equals`, `GetHashCode` and `Compare` all go through `StringComparer.OrdinalIgnoreCase`, so they
  agree. `Canonical` (upper-case invariant) is what it was before apart from the dropped fold, and `ProvenEqualCache`
  uses it only for its own key. The untrusted-archive checks are not weakened: traversal and reserved device names live
  in `ArchiveEntryPath` (not comparer-dependent), the reserved `.savegamebunker` folder is ASCII (no normalization form
  maps a non-ASCII name onto it), and `ResolveInside` still compares resolved full paths with `IsSameOrInside`. The
  only behaviour change is the intended one: a hostile archive carrying both `é` forms is now accepted and extracts as
  two files, which is what NTFS does. `LayoutChecker` now treats an NFC and an NFD spelling of a folder as two folders,
  also what NTFS does.
- **WR-01 (newest first by last-write UTC).** The consumers of listing order are `BackupEngine.TryReuseAsync`
  (`Archives[0]`), `StatusEngine` (`newest`, `FindBaselineAsync`, `LegacyComparer`) and the relocator (iterates all,
  order-independent). All take position 0 or iterate, so they follow the new order. The comparator is a lexicographic
  total order (write time, shown time, name comparer, path), so `List.Sort` is safe. A published archive keeps the
  write time of its staging file (`File.Move`), and the relocator carries the source time over, so neither creates an
  order inversion.
- **WR-05 / WR-06.** `FindBaselineAsync` only raises `V2WithoutBaseline` when a non-partial archive is unreadable or has
  a non-complete manifest; a cancel throws before the flag matters. `Resolve` adds the game to `layoutGames` before the
  `entry` check, so `LayoutChecker.RequireDisjointAsync` cannot throw for a game that `Resolve` accepted. The new
  `ErrorCode` is appended at the end of the enum (no renumbering) and has its resx key and designer property.
- **WR-02 / WR-03 (`PublishNewAsync`, `CopyNewAsync`).** An existing target is `ERROR_ALREADY_EXISTS`/`FILE_EXISTS`, not
  in `TransientLockHResults`, so the collision ladder and the `TargetAppeared` path still see it at once. The copy opens
  the source under the retry, then streams with the token checked per buffer; on cancel the streams are disposed by
  `await using` and `Cancellable.RunAsync` deletes `attempt.StagingPath` with `CancellationToken.None`. The write time
  is set after the target stream is closed and before the read-only flag is applied, in the right order. `File.GetAttributes`
  on the source runs before `GetLastWriteTimeUtc`, so a vanished source throws instead of copying the 1601 default.
- **Other users of the retried `PublishNewAsync` / `DeleteFileAsync`.** `CatalogService` (open-catalog marker, temp
  file) and `CatalogSession` (seed temp file) only publish or delete files the engine created itself; the retry costs
  at most 4 x 200 ms on a lock and does not change their failure mapping.

No structural (fallow) findings were supplied.

## Resolved from iteration 1

- **WR-01** newest archive by last-write UTC: fixed (`ArchiveStore.cs:411-440`); see IN-01 for the residual trade-off.
- **WR-02** sharing-violation retry on publish: fixed (`PhysicalFileOperations.cs:102-103`).
- **WR-03** cancel inside a relocator copy: fixed (chunked copy, `PhysicalFileOperations.cs:114-134`); see IN-02 and IN-03.
- **WR-04** relocation from a missing or offline root: fixed (`ArchiveRelocator.cs:141-145`); see IN-04.
- **WR-05** no legacy mtime fallback over an unreadable v2 archive: fixed (`StatusEngine.cs:121-134`, `BaselineSearch`); see IN-05.
- **WR-06** missing game is a result, not a throw: fixed (`GameResolution.cs:66-69`, status and size paths).
- **WR-07** NFC/NFD no longer drops a real file: fixed (`WindowsPathComparer.cs`); callers verified above.
- **IN-01** one damaged-ZIP filter: fixed (`ArchiveOpener.IsDamagedZip`, used by verifier and manifest reader).
- **IN-02** `DeleteAsync` refuses non-`.zip` paths: fixed (`ArchiveStore.cs:275-279`).
- **IN-03** one staging suffix and one `StagingAttempt`: fixed; writer, relocator and sweep share `ArchiveStore.StagingSuffix`.
- **IN-04** `Hasher.FillAsync(only)` removed: fixed.
- **IN-05** verification failure names the folder and keeps `Cause`: fixed (`BackupEngine.cs:236-239`).
- **IN-06** bulk run claims all only when every target is covered: fixed for restore and for an empty backup target list.
- **IN-07** read-only staging files: fixed, but with the side effects in WR-01 and WR-02 below.
- **IN-08** acceptance driver vocabulary: fixed (`NotFullyChecked`, `CatalogUnavailable`, both mappers round-trip tested).

## Warnings

### WR-01: The staging sweep deletes any `*.zip.tmp` in the game folder, and now also read-only ones

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:150-165`, `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:154-173`
**Issue:** `SweepStagingAsync` enumerates `*` + `.zip.tmp` and deletes every match. The engine's own staging files are
`.<32 hex>.zip.tmp` (`NewStagingPath`), but the sweep does not check that shape, so a foreign file in
`<backupRoot>/<id>/` named like `something.zip.tmp` (another archiver's work file, a user's own temp file) is deleted at
the start of every backup and every relocation into that folder. Before the IN-07 fix a read-only foreign file survived
by accident, because `File.Delete` failed and the sweep swallowed the `UnauthorizedAccessException`. Since
`DeleteFileAsync` now clears the flag first, even a file the user deliberately marked read-only is removed. The backup
root is a folder the user chose, so it can already hold other content (the project's own rule: "whatever folder the
user chose").
**Fix:** Delete only what the engine names. Match the exact shape in the sweep predicate:
```csharp
// in SweepStagingAsync, next to the EndsWith check
.Where(path => IsEngineStagingName(Path.GetFileName(path)))

private static bool IsEngineStagingName(string fileName) =>
    fileName.Length == 1 + 32 + StagingSuffix.Length
    && fileName[0] == '.'
    && fileName.EndsWith(StagingSuffix, StringComparison.OrdinalIgnoreCase)
    && fileName.AsSpan(1, 32).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
```
Add a sweep row with a read-only `foreign.zip.tmp` that must survive.

### WR-02: `DeleteFileAsync` leaves a read-only file with its flag stripped when the delete then fails

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:160-166`, reached from `ArchiveStore.cs:284`
**Issue:** The member clears `ReadOnly` and then calls `File.Delete`. If the delete fails (a sharing violation that
outlasts the 5 attempts, access denied by an ACL), the exception propagates but the flag stays cleared. For a
user-confirmed archive delete (`ArchiveStore.DeleteAsync`) that is the case "the file is kept", and the user's
read-only protection of that archive is gone with no signal. The retry loop makes it likelier, because the first attempt
clears the flag and the next four only retry the delete. The fixer chose to bypass read-only for `DeleteAsync` on
purpose (documented), but the partial failure is not part of that decision.
**Fix:** Restore the flag when the delete does not happen:
```csharp
FileAttributes attributes = File.GetAttributes(path);
bool cleared = attributes.HasFlag(FileAttributes.ReadOnly) && !attributes.HasFlag(FileAttributes.Directory);
if (cleared) { File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly); }
try { File.Delete(path); }
catch when (cleared)
{
    // The file is still there: put the user's flag back before the retry or the caller sees the failure.
    File.SetAttributes(path, attributes);
    throw;
}
```
(`catch when (cleared)` must not swallow `FileNotFoundException`; keep the existing outer catch for the missing case.)

## Info

### IN-01: Newest-first by write time is only as good as the timestamps that survive a copy

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:411-440`
**Issue:** The write time is now the primary key and the name stamp only breaks exact ties. A backup folder that is
moved by a tool that does not keep modification times (some sync clients on download, an extract of a zip of the
backup folder, a plain `cp -r` through WSL) gets write times in copy order, which can contradict the names. The visible
symptom is the one WR-01 of iteration 1 described: a stale `Archives[0]`, so reuse never matches and status stays
"changed". It was a conscious owner trade-off (v1 trusted the name), and Explorer, robocopy and `Copy-Item` keep the
time, so this is judgment, not a defect.
**Fix:** If it matters later, fall back to the name stamp when the archives of one folder share a write time within a
few seconds of one another (the signature of a bulk copy), or surface the order to the user. No change needed now.

### IN-02: The relocator copy is not flushed to disk before it is verified and published

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:121-126`
**Issue:** `CreateArchiveAsync` calls `FlushToDiskAsync` before the archive is verified. The new chunked `CopyNewAsync`
does not (and neither did `File.Copy`). The verifier then reads the copy from the file cache, so a power loss shortly
after a relocation can leave a published archive that is truncated on disk after it was reported as verified, and the
caller is told it may now abandon the old root.
**Fix:** `await FlushToDiskAsync(target, cancellationToken)` inside the `await using (target)` block after `CopyAsync`.

### IN-03: `CopyNewAsync` keeps only the read-only attribute, but the listing includes hidden and system archives

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:128-133`, `src/SavegameBunker.Core/Backup/ArchiveStore.cs:42-47`
**Issue:** `ListEverything` sets `AttributesToSkip = 0`, so hidden and system archives are listed and relocated, and
`File.Copy` used to carry their attributes. The new copy restores last-write time and read-only only (the fix report
says so), so a hidden archive arrives visible. Cosmetic, and nothing reads those flags.
**Fix:** Copy the whole attribute set except `Directory`/`ReparsePoint` (`File.SetAttributes(targetPath, attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive))`), or document the loss in the `IFileOperations` comment.

### IN-04: A root that was never created reads the same as an offline one, so a first-time root change fails

**File:** `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs:141-145`
**Issue:** The new check fails with `BackupRootUnavailable` when `Directory.Exists(fromRoot)` is false. The root is only
created by the first backup (`BackupEngine.cs:193`), so a user who set a root, made no backup yet and now changes the
root gets a failure, indistinguishable from an unplugged drive (both carry only `fromRoot`). The Phase 7 caller must
therefore treat this code as "ask whether to continue without copying", not as a hard stop, or the user cannot switch.
**Fix:** Say so in the `RelocateAsync` doc and in the Phase 7 plan, or return a distinct code for "does not exist"
versus "exists but cannot be listed".

### IN-05: A stray unreadable `.zip` keeps a v1-only game on "not fully checked"

**File:** `src/SavegameBunker.Core/Backup/StatusEngine.cs:181-187`
**Issue:** With no v2 baseline, any non-partial archive whose manifest read fails (corrupt, zero-byte, locked, a
half-synced placeholder) sets `V2WithoutBaseline`, so the legacy mtime rule never runs. A user whose folder holds only v1
archives plus one stray or damaged `*.zip` stays on `NotFullyChecked` until the file is removed. This is the accepted
side effect named in the fix report (an unreadable archive cannot be proven legacy), and the verdict is conservative,
so it is not a defect; it only means the permanent "not fully checked" row needs wording that points at the archive
folder (the `StatusReport` already carries `newest`).
**Fix:** None needed in Core. Phase 7 should word the verdict so the user knows to look at the archive folder.

---

_Reviewed: 2026-12-11_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
