---
phase: 04-backup-and-status
reviewed: 2026-12-11T00:00:00Z
depth: deep
files_reviewed: 44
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
  - src/SavegameBunker.Core/Backup/StagingAttempt.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/Backup/StatusReport.cs
  - src/SavegameBunker.Core/Backup/StatusVerdict.cs
  - src/SavegameBunker.Core/Backup/StoredArchive.cs
  - src/SavegameBunker.Core/Backup/UnreadableClassifier.cs
  - src/SavegameBunker.Core/Domain/ArchiveInstant.cs
  - src/SavegameBunker.Core/EngineServices.cs
  - src/SavegameBunker.Core/IO/ArchiveContracts.cs
  - src/SavegameBunker.Core/IO/IFileOperations.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Outcomes/OperationError.cs
  - src/SavegameBunker.Core/Paths/ArchiveEntryPath.cs
  - src/SavegameBunker.Core/Paths/PathResolver.cs
  - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
  - src/SavegameBunker.Core/Progress/ProgressThrottle.cs
  - src/SavegameBunker.Core/SavegameBunker.Core.csproj
  - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
  - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
findings:
  critical: 0
  warning: 2
  info: 9
  total: 11
  necessity: 0
status: issues_found
---

# Phase 04: Code Review Report

**Reviewed:** 2026-12-11T00:00:00Z
**Depth:** deep
**Files Reviewed:** 44
**Status:** issues_found

## Summary

Deep, cross-file pass over the backup, status, archive and relocation slices. Context files read beyond the list: `Cancellable.cs`, `Result.cs`, `ArchiveName.cs`, `Snapshot.cs`, `ReparseRules.cs`, `LayoutChecker.cs` (the `RequireDisjointAsync` part). Two runtime facts were checked by running a throwaway probe project (net10.0, W. Europe zone) in the scratchpad, not by reading alone. They are marked "verified by probe" below.

Traced and found sound:

- **Staging cleanup on every exit.**
  - A successful `Cancellable.RunAsync` body still runs its cleanup under `CancellationToken.None` (`Cancellable.cs:70-71`). This is why the `Failed` returns at `BackupEngine.cs:179`, `:226`, `:238` and `:365` delete the staging file.
  - A cancel, a non-IO exception, a verification failure and a rename-limit failure all end in `DeleteStagingAsync`.
  - `attempt.StagingPath` is nulled synchronously after `PublishNewAsync`, so a published archive is never deleted by cleanup.
  - The writer's own `keep` flag and the engine's `attempt` cannot both delete or both skip.
- **No partial promotion.** The publish is `File.Move(overwrite:false)` of a verified staging file. A taken name moves to the next name. A same-name conflict in the relocator is compared by hash and never overwritten.
- **Zip-slip.** `ArchiveEntryPath.Validate` refuses rooted names, drive prefixes, `.`, `..`, empty segments, invalid characters, `:`, device names, trailing dot or space and lone surrogates. `ResolveInside` is a second check in the extractor. Both separators split segments. No bypass found.
- **Manifest parsing of hostile input.**
  - The size bound is applied to the stream, not the header.
  - Unknown, missing and null members are refused by the source-generated options.
  - Duplicate paths are refused under `WindowsPathComparer`.
  - The hash is 64 lowercase hex, the length is non-negative, the time round-trips as "O", and the reason is a closed set.
  - A null `sha256` cannot reach `IsLowerHex64`, because `RespectNullableAnnotations` rejects it first.
  - `manifest.Files.Sum(...)` cannot overflow on the reuse path, because the metadata diff at `BackupEngine.cs:300` has already forced equality with live lengths.
- **Status "up to date".** `UpToDate` needs one of two things. The first is a complete v2 manifest whose file lengths, exact times and empty folders equal the live walk, with no unreadable path. The second is a content proof for that exact live key. Any unreadable archive, or any v2 archive without a complete manifest, ends in `NotFullyChecked` and never reaches the legacy mtime rule. `live.Files.Max` at `StatusEngine.cs:157` is guarded, because `IsProvablyEmpty` is false and `Unreadable` is empty there.
- **Time source.** No `DateTime.Now`/`UtcNow` in the reviewed Core files. Every delay goes through `TimeProvider`.
- **Resource coverage.** Every `ErrorCode` has an `Error_*` key in `Strings.resx` (38 codes, 38 keys).
- **Overflow.** No unchecked arithmetic on sizes. `long` everywhere, and `Sum` over lengths is bounded as above.

No critical issues. Two warnings are robustness defects reachable from files the app does not write itself. Nine info items follow.

## Known open (from `04-REVIEW-DISPOSITION.md`, not re-reported)

Prior IN-01 (write-time ordering), IN-02 (relocator copy not flushed), IN-03 (`CopyNewAsync` keeps only read-only), IN-04 (never-created root reads as offline), IN-05 (stray unreadable `.zip` keeps a v1-only game on "not fully checked"). The two prior warnings (staging sweep scope, `DeleteFileAsync` flag restore) are fixed and the fixes are complete: the sweep matches exactly `.<32 hex>.zip.tmp`, and the flag is restored before the retry.

## Warnings

### WR-01: One archive name near the date limits makes the whole game folder "unreadable"

**File:** `src/SavegameBunker.Core/Domain/ArchiveInstant.cs:23-32`, `src/SavegameBunker.Core/Backup/ArchiveStore.cs:119-127` and `:405-412`
**Issue:** `ArchiveName.Parse` accepts any real date from year 0001 to 9999 (`ArchiveName.cs:91-99`, `TryParseExact` with `DateTimeStyles.None`). `ArchiveInstant.FromLocalStamp` then calls `new DateTimeOffset(stamp, offset)`. That constructor throws `ArgumentOutOfRangeException` when `stamp - offset` leaves the DateTime range.
- Verified by probe: `0001-01-01_000000` throws in a UTC+1 zone.
- By the same arithmetic, `9999-12-31_235959` throws in any zone west of UTC. That case was not run.

The exception happens inside the `listing.Select(ToArchive)` projection. `List` catches `ArgumentException` (`ArchiveStore.cs:123`) and answers `new ArchiveListing(false, [])`. One hand-named or foreign file `0001-01-01_000000.zip` in a game's archive folder therefore has these effects:
- `StatusEngine.cs:104-107` reports `BackupFolderNotAvailable` for the game. `BackupNeed.Of` is false for that kind, so the bulk run and the startup reminder skip the game for good.
- `ArchiveRelocator.cs:170-174` reports the game's whole folder as `ArchiveUnreadable`, so none of its archives move.
- `TryReuseAsync` returns null every time.

The status text says the folder is unavailable when the folder is fine. The broad `ArgumentException` catch also hides any future bug in `ToArchive` as "cannot look".
**Fix:** Make the instant total, and keep the listing catch to real I/O faults.
```csharp
// ArchiveInstant.FromLocalStamp: fall back to a zero offset when the offset would push the UTC time out of range.
TimeSpan offset = zone.IsAmbiguousTime(stamp)
    ? zone.GetAmbiguousTimeOffsets(stamp).Max()
    : zone.GetUtcOffset(stamp);
long utcTicks = stamp.Ticks - offset.Ticks;
return utcTicks is < 0 or > DateTime.MaxValue.Ticks
    ? new DateTimeOffset(stamp, TimeSpan.Zero)
    : new DateTimeOffset(stamp, offset);
```
Alternatively restrict `ArchiveName.Parse` to a plausible year range, and drop `ArgumentException` from the catch at `ArchiveStore.cs:123` (`ArgumentException` from `Path.Combine` cannot occur with a non-blank root).

### WR-02: A manifest time before 1601 passes parse and verification, then throws from extraction

**File:** `src/SavegameBunker.Core/Backup/ManifestJson.cs:235-248`, `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:308`
**Issue:** `TryParseTime` accepts any UTC time that round-trips as "O", which includes year 0001 to 1600. `ArchiveVerifier` never looks at the time, so such an archive verifies. `ExtractArchiveAsync` then calls `File.SetLastWriteTimeUtc(target, planned.LastWriteUtc)` (line 308).
- Verified by probe: that call throws `ArgumentOutOfRangeException` for the years 1 and 1600, and succeeds for 1601 and 9999.

`ArgumentOutOfRangeException` is not in the exception set `IFileOperations` documents (`IFileOperations.cs:39-41`: IO, UnauthorizedAccess, InvalidData, OperationCanceled) and not in any service's catch filter. A hand-edited or foreign manifest, or one written by a tool on a host with odd mtimes, passes "verified" and then lets an unmapped exception escape the seam. The escape happens after extraction began into the staging folder, so Phase 5's restore either leaks an exception through its boundary or needs a catch-all it does not have today. No data is lost, because the swap has not happened.
**Fix:** Reject what the filesystem cannot hold at the parse boundary.
```csharp
private static readonly DateTime FileTimeFloor = new(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc);

// in TryParseTime, after the Kind and round-trip checks
&& utc >= FileTimeFloor
```
Optionally also clamp in `ExtractArchiveAsync` as a second line of defence, since the extractor is the one place that cannot trust its plan.

## Info

### IN-01: `changedWhileRead` is written and never read

**File:** `src/SavegameBunker.Core/Backup/ArchiveWriter.cs:160-163`, `src/SavegameBunker.Core/Backup/Manifest.cs:86`, `src/SavegameBunker.Core/Backup/BackupEngine.cs:247-255`
**Issue:** A repo-wide search finds no reader of `Manifest.ChangedWhileRead` outside serialisation and the parser. A backup whose files changed under the pack is still `Created`, with no note, and `RestoreGate.MayContinue` (`EnsureBackupResult.cs:401-411`) treats it as full protection. The wiki says the archive "says it may be inconsistent" (`backup-engine.md:128`), but nobody listens. A game writing its save during the safety copy gets a torn copy reported as a clean one.
**Fix:** Add a `BackupNoteKind.ChangedWhileRead` note (the notes list already exists on `Created`/`Partial`), built from `manifest.ChangedWhileRead`, so Phase 7 can word it. Or record in `04-CONTEXT`/`DECISIONS` that the field is for diagnostics only.

### IN-02: The verifier matches entries case-insensitively, the extractor case-sensitively

**File:** `src/SavegameBunker.Core/Backup/ArchiveVerifier.cs:91-119`, `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:276-293`
**Issue:** `VerifyEntriesAsync` pairs a ZIP entry with a manifest file under `WindowsPathComparer` (entry `A.txt`, manifest `a.txt` passes, hash checked). `ExtractArchiveAsync` looks the planned name up with `StringComparer.Ordinal` and throws `InvalidDataException` ("no single entry named 'a.txt'"). This writer always spells both the same, so only a foreign or edited archive hits it. Such an archive is reported "verified" and then cannot be restored.
**Fix:** In `CheckMembership` also require the exact spelling (`entry.FullName` equals the manifest path ordinally, after backslash normalisation). Keep the case-insensitive set only for the duplicate check.

### IN-03: A game with one permanently unreadable file gets a new `-partial` archive on every run

**File:** `src/SavegameBunker.Core/Backup/BackupEngine.cs:182`, `src/SavegameBunker.Core/Backup/BackupNeed.cs:17-20`, `src/SavegameBunker.Core/Backup/StatusEngine.cs:115-118`
**Issue:** Reuse is off whenever `snapshot.Unreadable.Count > 0`. Status stays `NotFullyChecked` while a path is unreadable, and `BackupNeed.Of` counts that kind. So a file the account can never read (an ACL-denied file, say) means each Backup press and each "back up what changed" run writes another identical `-partial` archive. Nothing prunes them in this phase, and the startup reminder never clears.
**Fix:** Decide the intended rule and record it. One option is to let reuse compare against the newest partial archive when the unreadable set and every readable file are unchanged. Another is to leave the behaviour and state it in `docs/DECISIONS.md` so Phase 7's reminder text does not promise "up to date".

### IN-04: `DeleteTree` removes every reparse-flagged entry as a link, but `ReparseRules` says cloud folders are content

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:383-387` and `:398-401`, `src/SavegameBunker.Core/IO/ReparseRules.cs:7-14`
**Issue:** The walker uses `ReparseRules`, which keeps OneDrive Files On-Demand folders as ordinary content and archives them. `DeleteTree` decides on the attribute alone and calls `DeleteLink`, which on Windows is `Directory.Delete(path, recursive:false)` for a directory. For a cloud placeholder folder that holds children, `RemoveDirectory` fails ("directory not empty"). The `ReparseRules` remark says restore's delete "still removed it", which holds for files but not for a populated folder. Not executed here (no OneDrive KFM machine in this session). `DeleteDirectoryAsync` has no caller yet, so this lands in Phase 5.
**Fix:** In `DeleteTree`, use the same test as the walker (`ResolveLinkTarget(...) is not null`) before treating a reparse point as a link; otherwise recurse. Add the case to the Phase 5 UAT list for a OneDrive-redirected Documents folder.

### IN-05: `BackupRootUnavailable` can name the catalog file or an empty string as "the backup folder"

**File:** `src/SavegameBunker.Core/Backup/BackupEngine.cs:115-121`, `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs:124-127`
**Issue:** When the catalog has no backup root, `BackupEngine` passes `request.Catalog.Path` as the argument, so the message reads `The backup folder "C:\...\games.json" is not available right now.` The `ErrorCode` doc says the argument is "the backup root as resolved". `ArchiveRelocator` passes the blank root itself, so the message reads `The backup folder "" ...`.
**Fix:** Add a distinct code for "no backup folder configured" (no argument), or pass the template text and let the App word the empty case. At minimum correct the `BackupRootUnavailable` doc to match.

### IN-06: `LegacyComparer` can return a negative `Elapsed`

**File:** `src/SavegameBunker.Core/Backup/LegacyComparer.cs:62-65`
**Issue:** `newest - restoredAt` is negative when the restored archive's stamp is later than position 0 of the listing. That can happen because the listing orders by file write time before name stamp (the known ordering issue), so a copied archive with a fresh write time sorts first. `StatusEngine.CompareWithBaseline` guards this (`elapsed > TimeSpan.Zero ? elapsed : null`, line 159); the legacy path does not.
**Fix:** `TimeSpan span = newest - restoredAt; return new StatusVerdict(Changed, newest, span > TimeSpan.Zero ? span : null);`

### IN-07: Free space is reported for the drive root, not for a mounted-folder volume

**File:** `src/SavegameBunker.Core/Backup/FreeSpace.cs:32-38`
**Issue:** `Path.GetPathRoot` returns `C:\` for `C:\Mounts\Backup`, so a backup folder on a volume mounted into an NTFS folder shows the free space of `C:`. The value is display-only, so no data is at risk, but the advisory can be wrong in either direction.
**Fix:** Resolve the volume mount point (via the canonicalizer or `GetVolumePathName`), or document that mounted folders show the host drive.

### IN-08: Duplicated constants and helpers invite drift

**File:** `ArchiveStore.cs:38`, `ArchiveVerifier.cs:38`, `ArchiveRelocator.cs:42`, `Hasher.cs:26`, `PhysicalFileOperations.cs:43`; `ArchiveStore.cs:41`, `ArchiveVerifier.cs:41`, `PhysicalFileOperations.cs:53`; `BackupEngine.cs:403-418` and `ArchiveRelocator.cs:341-358`
**Issue:** The 81920 buffer size is declared five times. The UTF-8 no-BOM entry-name encoding is declared three times, with the same RESEARCH F10 comment each time, and the encoding rule must agree between writer and readers. `StagingAttempt`'s own doc says it is "shared by the backup engine and the relocator, which clean up the same way", yet each has its own copy of `DeleteStagingAsync` (the relocator's also sets the path to null on failure, the engine's does not), and `ArchiveWriter` has a third inline variant.
**Fix:** One internal `ZipNames.Utf8` and one `IoBuffer.Size`; move the delete into `StagingAttempt` (`Task DeleteAsync(IFileOperations, CancellationToken)`).

### IN-09: Three smaller gaps in the "never throws" funnel and the clock rule

**File:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs:540`, `:519`; `src/SavegameBunker.Core/Paths/ArchiveEntryPath.cs:26`
**Issue:**
- **Long entry names.** `ArchiveEntryPath` sets no length limit (documented). `ZipArchive.CreateEntry` throws `ArgumentException` for a name over 65,535 bytes (verified by probe: 70,000 chars throws). That is reachable only with a very deep CJK path, but `PackAsync` does not map it and `EnsureBackupAsync` catches IO and UnauthorizedAccess only. The call would throw instead of returning `WriteFailed`.
- **Zone for ZIP times.** `ToZipTime` uses `DateTime.ToLocalTime()`, the process zone, while archive names use `TimeProvider.LocalTimeZone`. Harmless in production because DOS times are never trusted, but the one place Core reads a zone outside the injected clock.
**Fix:** Treat an over-long name as `ArchiveEntryEmpty`-style refusal in the walker (add a 65,535-byte UTF-8 cap to `IsArchivable`), so the name lands in `Unreadable` instead of throwing. Use the injected zone, or comment why the process zone is correct there.

---

_Reviewed: 2026-12-11T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: deep_
