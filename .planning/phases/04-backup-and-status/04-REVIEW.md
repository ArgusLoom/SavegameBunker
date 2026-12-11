---
phase: 04-backup-and-status
reviewed: 2026-12-11T00:00:00Z
depth: standard
files_reviewed: 39
files_reviewed_list:
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.Core/Backup/ArchiveOpener.cs
  - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
  - src/SavegameBunker.Core/Backup/ArchiveStore.cs
  - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
  - src/SavegameBunker.Core/Backup/ArchiveWriter.cs
  - src/SavegameBunker.Core/Backup/BackupEngine.cs
  - src/SavegameBunker.Core/Backup/BackupNeed.cs
  - src/SavegameBunker.Core/Backup/BulkRunRules.cs
  - src/SavegameBunker.Core/Backup/Diff.cs
  - src/SavegameBunker.Core/Backup/EnsureBackupResult.cs
  - src/SavegameBunker.Core/Backup/FreeSpace.cs
  - src/SavegameBunker.Core/Backup/GameResolution.cs
  - src/SavegameBunker.Core/Backup/Hasher.cs
  - src/SavegameBunker.Core/Backup/IBackupEngine.cs
  - src/SavegameBunker.Core/Backup/LegacyComparer.cs
  - src/SavegameBunker.Core/Backup/Manifest.cs
  - src/SavegameBunker.Core/Backup/ManifestJson.cs
  - src/SavegameBunker.Core/Backup/ProvenEqualCache.cs
  - src/SavegameBunker.Core/Backup/SaveFolders.cs
  - src/SavegameBunker.Core/Backup/SaveSetLimits.cs
  - src/SavegameBunker.Core/Backup/SnapshotWalker.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/Backup/StatusReport.cs
  - src/SavegameBunker.Core/Backup/StatusVerdict.cs
  - src/SavegameBunker.Core/Backup/StoredArchive.cs
  - src/SavegameBunker.Core/Backup/UnreadableClassifier.cs
  - src/SavegameBunker.Core/Domain/ArchiveInstant.cs
  - src/SavegameBunker.Core/EngineServices.cs
  - src/SavegameBunker.Core/IO/ArchiveContracts.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
  - src/SavegameBunker.Core/Progress/ProgressThrottle.cs
  - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Scan.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
findings:
  critical: 0
  warning: 7
  info: 8
  total: 15
  necessity: 1
status: issues_found
---

# Phase 4: Code Review Report

**Reviewed:** 2026-12-11
**Depth:** standard
**Files Reviewed:** 39
**Status:** issues_found

## Summary

The create path of `EnsureBackupAsync` holds up under adversarial reading. I traced these paths and found no way for an
incomplete archive to be published, or for a published archive to be replaced:

- Staging name and publish: the staging file is written, verified against its manifest and published with
  `File.Move(overwrite: false)`. The collision ladder only advances when the target exists.
- Cleanup: every non-publish exit (Failed, Unreadable, Cancelled, exception) deletes the staging file through
  `Cancellable.RunAsync`, and `attempt.StagingPath` is cleared only after the move succeeds.
- Result kind: the manifest is built from the packed bytes, and `Partial` versus `Created` follows
  `manifest.IsComplete`, which cannot disagree with the unreadable list.
- Reuse: it proves content equality by hashing every live file and then re-reads the archive payload. Every "no"
  falls through to writing a new archive.
- Verifier: exact membership, SHA-256 and bounded reads behave as documented.

No Critical findings. The Warnings are: wrong "newest archive" ordering under clock-zone changes, a missing lock retry
on the publish rename, a relocator that cannot cancel inside a copy and reports success for an unreachable source,
a status fallback that can say "up to date" after a manifest read failure, a contract break (throw on unknown game),
and an NFC/NFD name rule that drops a real file from backups.

No structural (fallow) findings were supplied.

## Warnings

### WR-01: "Newest archive" is ordered by local wall-clock stamps, so a zone change or DST fold picks the wrong archive

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:399-405`
**Issue:** `CompareOldestFirst` orders by `a.TakenAt`, the local wall-clock stamp from the file name.
`StoredArchive.Instant` exists, and its doc comment (`ArchiveInstant.cs:3-6`) says it is there to order archives
on one line, but the listing never uses it.

Two consequences:
- Repeated hour at DST end: a backup at 01:20 (second pass) sorts as older than one at 01:30 (first pass).
- Travel west within a day: back up at 20:00 in one zone, fly west, back up at 15:00 local. The second archive sorts
  as older until the local clock passes 20:00.

Everything keyed on `Archives[0]` is then wrong: `TryReuseAsync` (D-R1 candidate), `StatusEngine` newest and baseline,
and `LegacyComparer`. The visible symptom is a stale baseline. After a fresh Backup, status keeps saying "changed". Each
Backup press compares live against the stale archive, fails reuse and writes yet another archive.

`Instant` cannot fix the DST fold either, because it resolves an ambiguous stamp to the earlier instant. The reliable
absolute value is the file's last-write time, since archives are published by a move of a file written moments earlier.

**Fix:** Order parsed names by the file's `LastWriteUtc`, or at least by `Instant` and then last-write time.
Keep the name stamp for display only.
```csharp
// in CompareOldestFirst, before the TakenAt comparison
int byInstant = a.Instant.CompareTo(b.Instant);   // or compare Listed.LastWriteUtc carried on StoredArchive
```
If the name stamp must stay primary for v1 parity, use last-write time as the tie-break and when the two stamps lie
within one day of each other.

### WR-02: `PublishNewAsync` has no sharing-violation retry, so a transient lock fails a finished, verified backup

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:98-99`, used at `src/SavegameBunker.Core/Backup/BackupEngine.cs:361` and `ArchiveRelocator.cs:287`
**Issue:** The class advertises a lock-tolerant move (`MaxAttempts` doc, line 22) and `RetryOnLockAsync` wraps delete and
directory move. `PublishNewAsync` and `CopyNewAsync` call `File.Move` and `File.Copy` directly with no retry.
`ArchiveOpener` documents that "a sync client or a virus scanner often holds a just-written archive for a moment" (BAK-12), and
the verifier reads the staging file immediately before the rename. A sharing violation on the rename gives
`IOException`, and `File.Exists(target)` is false, so it falls to the second catch and returns `WriteFailed`.
The whole pack and verify is thrown away and the user must redo it.

**Fix:** Route the move through the same helper, keeping the "target exists" IOException unretried (its HResult is not in the transient set):
```csharp
public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken ct) =>
    RetryOnLockAsync(() => File.Move(sourcePath, targetPath, overwrite: false), ct);
```
Apply the same to `CopyNewAsync`.

### WR-03: The relocator cannot cancel inside a copy; the documented behaviour is false

**File:** `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs:96`, `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:102-103`
**Issue:** The doc says `ct` "Cancels between two archives and inside a copy". `CopyNewAsync` is
`Task.Run(() => File.Copy(...), cancellationToken)`. The token is only observed before the delegate starts, so a cancel
during a multi-gigabyte `File.Copy` waits for the whole copy, then the verification (which does take the token) sees it.
Phase 7's "change backup folder" will show a cancel button that does nothing for minutes on a large archive.

**Fix:** Implement the copy as a chunked loop over `OpenSharedReadAsync` and a `FileMode.CreateNew` stream with the token checked per buffer (as
`CopyAsync` in the same file already does for ZIP entries). Otherwise correct the doc comment and say that cancellation
takes effect between archives and between steps.

### WR-04: Relocation reports success when the source root is missing or offline

**File:** `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs:148` and `176-179`, `src/SavegameBunker.Core/Backup/ArchiveStore.cs:85-88`
**Issue:** `ArchiveStore.List` returns `Readable = true` and no archives for a folder that does not exist, which includes an old backup drive that
is unplugged or a share that is offline. `RelocateGameAsync` treats `Archives.Count == 0` as "nothing to copy" and returns an empty problem
list. `RunAsync` then returns `Ok` with every game at 0 copied, 0 present, no problems. The `RelocateAsync` doc and `ErrorCode.BackupRootUnavailable` say that a root that is "unusable" fails.
Only a blank root is checked. A caller that switches the catalog to the new root on `Ok` abandons all archives
on the old drive without any signal.

**Fix:** Before the listing loop, check the source root with `_store.IsRootReachable(fromRoot)` and return
`Result.Fail(OperationError.Of(ErrorCode.BackupRootUnavailable, fromRoot))` when it is false. Leave the per-game "no archives" case as it is.

### WR-05: Status falls back to v1's mtime rule when a v2 manifest cannot be read, and that rule can answer "up to date"

**File:** `src/SavegameBunker.Core/Backup/StatusEngine.cs:119-128` (doc `14-16`, `29-30`)
**Issue:** `baseline is null` is documented as "until the first v2 backup", but it is also true when every complete v2 archive's
manifest failed to read (locked by a sync client, corrupt, or cloud-offline). Then `LegacyComparer` runs over all listed archives.
It answers `UpToDate` whenever the newest complete archive's name stamp is not older than the newest save mtime.

After a restore, file times come from the manifest, so the live set is older than the safety copy and the legacy rule says "up to date" for content that differs
from the newest archive. The class remarks promise that "every doubt ends in Changed or NotFullyChecked", and this path breaks that promise.
Status is a hint, but BackupNeed gates the bulk run and the startup reminder, so a transient lock hides a needed backup.

**Fix:** Run the legacy rule only when no listed archive carries the reserved folder. In `FindBaselineAsync`, track whether
any archive read returned a failure or a v2 manifest that is not complete, and when `baseline` is null and that flag
is set, return `Changed` (or a dedicated "not fully checked" verdict) instead of calling `LegacyComparer`.

### WR-06: `EnsureBackupAsync` and `StatusEngine.CheckAsync` throw for a game missing from the catalog, against the stated contract

**File:** `src/SavegameBunker.Core/Backup/GameResolution.cs:64-67`, reached from `BackupEngine.cs:114` and `StatusEngine.cs:78`; contract at `IBackupEngine.cs:14-16`
**Issue:** `IBackupEngine` says the call "never throws across the boundary; every failure ... comes back as a case of the result". `GameResolution.Resolve`
throws `ArgumentException` for an id not in `request.Catalog`, and it runs inside `CreateAsync` before the try/catch. The same throw is in
`StatusEngine.CheckAsync`. The project rule is that handlers behind `AsyncRelayCommand` must not throw, since an exception escaping the task surfaces on the UI thread.
A stale id held by a row, after the catalog is reloaded or the entry is dropped as damaged, reaches this.

**Fix:** In both callers, map "not in catalog" to a result instead of an exception: `GameResolution.Resolve` returns a failed `Result` with a new
or existing `ErrorCode` (for example a catalog-entry-missing code), `EnsureBackup` returns `Failed(...)`, and status returns the `NoSaveData` + `PathError`
report. Keep the throw only for genuinely impossible internal states.

### WR-07: The NFC/NFD name rule silently drops a real file from every backup

**File:** `src/SavegameBunker.Core/Backup/SnapshotWalker.cs:60-62, 122-127`; rule in `src/SavegameBunker.Core/Paths/WindowsPathComparer.cs:5-9`
**Issue:** The walker adds each relative path to a `seen` set under `WindowsPathComparer`, which folds to NFC. If a save folder holds two files whose names differ only in
normalization form (`é` and `e` + U+0301), the second is reported as unreadable with reason `Other` and is not archived.
The comparer doc says this is "how NTFS treats" the pair, but NTFS stores UTF-16 names and folds case only. Two such names are distinct files and both
extract fine. The effect is permanent: the game is always `-partial`, status is permanently `NotFullyChecked`, and the restore safety copy
(`AllowPartial: false`) refuses with `SaveFilesUnreadable`, so a restore of that game can never start. This is rare (names produced by tooling that mixes forms).

**Fix:** Collide only on what the target file system collides on. Use case-insensitive ordinal comparison without NFC folding for the `seen` set, keep the NFC rule in the
archive-name checks (`ArchiveVerifier`, `ManifestJson`) where a Windows-authored archive from another file system is untrusted, and record the decision in `docs/DECISIONS.md`.
If the project keeps ARCH-07 as it is, at least report this case as a distinct reason rather than "unreadable".

## Info

### IN-01: Manifest read and verifier map truncation differently

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:225-236` versus `src/SavegameBunker.Core/Backup/ArchiveVerifier.cs:69-77`
**Issue:** The verifier catches `InvalidDataException`, `EndOfStreamException` and `NotSupportedException` as `ArchiveCorrupt`. `ReadManifestAsync` catches only
`InvalidDataException`, so an `EndOfStreamException` (an `IOException`) falls to `ArchiveOpener.ToError` and becomes `ArchiveUnreadable` ("could not be opened"),
and a `NotSupportedException` escapes the "never throws for a file problem" doc. I could not show that .NET raises either type for the manifest entry in read mode, so this is a consistency risk, not a proven bug.
**Fix:** Share one catch filter between the two methods.

### IN-02: `ArchiveStore.DeleteAsync` deletes any existing file path it is given

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:253-266`
**Issue:** The only checks are blank and `File.Exists`. A path that is not a `.zip`, or that is outside the game's archive folder, is deleted. T-04-13 accepts this
because the UI passes a listing path, but the method is public on `EngineServices.Archives`.
**Fix:** Cheap guard: require `Path.GetExtension(archivePath)` to be `.zip` (ordinal ignore case) and return `ArchiveNotFound` otherwise.

### IN-03: Duplicated staging suffix literal and duplicated `Attempt` class

**File:** `src/SavegameBunker.Core/Backup/ArchiveWriter.cs:79`, `ArchiveStore.cs:32`, `ArchiveRelocator.cs:42`; `BackupEngine.cs:91-94` and `ArchiveRelocator.cs:69-72`
**Issue:** The writer builds the staging name with a literal `".zip.tmp"`, while the store and the relocator each keep a private `StagingSuffix` for the sweep. If one drifts, the
sweep silently stops matching and leftovers accumulate. The two private `Attempt` classes are identical.
**Fix:** One `internal const string StagingSuffix` (for example on `ArchiveStore`) used by all three, and one shared `StagingAttempt` type.

### IN-04: Necessity: generality without instantiation, `Hasher.FillAsync(only)`

**File:** `src/SavegameBunker.Core/Backup/Hasher.cs:34-47, 56-60`
**Category:** necessity
**Issue:** The `only` filter (and its `WindowsPathComparer` set) is never used in production: the single call site passes `only: null` (`BackupEngine.cs:314`). It is
presumably pre-built for Phase 5 restore; I could not prove that from the repository, so this is judgment, not a proven lapse.
**Fix:** Add it with the first caller that needs it, or note the intended Phase 5 caller in the doc comment.

### IN-05: Verification failure shows the staging file's GUID name and drops the cause

**File:** `src/SavegameBunker.Core/Backup/BackupEngine.cs:240-244`
**Issue:** `VerificationFailed` carries `Path.GetFileName(written.StagingPath)`, a name like `.3f2a....zip.tmp` that the user never saw, and the original error code
(`ArchiveLocked`, `ArchiveCorrupt`, and so on) is only a string in `Detail`. A lock held by a scanner on the new file reads as "did not pass its check".
**Fix:** Pass the archive folder as the argument, and keep the verifier's `ErrorCode` in a structured field (or map `ArchiveLocked` to `WriteFailed` with the detail) so the UI can word it.

### IN-06: `BulkRunRules` can claim "all succeeded" for a run that did not cover all targets

**File:** `src/SavegameBunker.Core/Backup/BulkRunRules.cs:68-70, 93-100`
**Issue:** `BackupOutcome` with an empty `targets` returns `AllSucceeded(0, 0)`. `RestoreOutcome` ignores `restored` once nothing failed or was declined,
so 2 restored of 3 targets with no failure (a mid-run cancel) returns `AllSucceeded(3, 3)`, although the type's own doc says the run "never claims all" over games it skipped. This is v1 behaviour ported as it was.
**Fix:** In the success branch require `restored == targets.Count` (and non-empty targets for backup); otherwise return `PartialSkipped` or `Cancelled`.

### IN-07: A read-only source archive leaves undeletable staging files in the new folder

**File:** `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs:304-308, 353-357`; `src/SavegameBunker.Core/Backup/ArchiveStore.cs:153-156`
**Issue:** `File.Copy` carries the read-only attribute to the staging file. On a failed verification, a conflict or a `TargetAppeared` race, `DeleteFileAsync`
throws `UnauthorizedAccessException`, which `DeleteStagingAsync` swallows and then clears `attempt.StagingPath`. The next sweep fails the same way and swallows it too, so the
`.zip.tmp` stays forever with no signal. Users do mark backups read-only.
**Fix:** After the copy, clear the read-only attribute on the staging file (an `IFileOperations` member), or have `DeleteFileAsync` clear it before deleting, as `DeleteTree` already does.

### IN-08: Acceptance driver collapses distinct outcomes

**File:** `tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs:94-95`, `V2Driver.Backup.cs:26-29`
**Issue:** `NotFullyChecked` maps to `SavesChangedSinceBackup`, so a regression that returns `Changed` for unreadable saves passes any contract that does not also assert the unreadable list
(the comment above the mapping says the vocabulary lacks the kind, yet `GetStatusAsync` produces it). A fatal catalog load maps to `BackupRootUnavailable`, which hides a different failure.
**Fix:** Add a `ComparisonKind.NotFullyChecked` member to the driver vocabulary (V1 never returns it), and map a catalog fatal to its own failure code or fail the test.

---

_Reviewed: 2026-12-11_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
