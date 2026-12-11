---
phase: 04-backup-and-status
verified: 2026-12-11T15:00:00Z
status: human_needed
score: 5/5 must-haves verified
covered_files:
  - .planning/phases/04-backup-and-status/04-01-PLAN.md
  - .planning/phases/04-backup-and-status/04-01-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-02-PLAN.md
  - .planning/phases/04-backup-and-status/04-02-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-03-PLAN.md
  - .planning/phases/04-backup-and-status/04-03-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-04-PLAN.md
  - .planning/phases/04-backup-and-status/04-04-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-05-PLAN.md
  - .planning/phases/04-backup-and-status/04-05-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-06-PLAN.md
  - .planning/phases/04-backup-and-status/04-06-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-07-PLAN.md
  - .planning/phases/04-backup-and-status/04-07-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-08-PLAN.md
  - .planning/phases/04-backup-and-status/04-08-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-09-PLAN.md
  - .planning/phases/04-backup-and-status/04-09-SUMMARY.md
  - .planning/phases/04-backup-and-status/04-10-PLAN.md
  - .planning/phases/04-backup-and-status/04-10-SUMMARY.md
  - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
  - src/SavegameBunker.Core/Backup/ArchiveStore.cs
  - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
  - src/SavegameBunker.Core/Backup/ArchiveWriter.cs
  - src/SavegameBunker.Core/Backup/BackupEngine.cs
  - src/SavegameBunker.Core/Backup/Diff.cs
  - src/SavegameBunker.Core/Backup/ManifestJson.cs
  - src/SavegameBunker.Core/Backup/SnapshotWalker.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
covered_digest: "v4:sha256:3193a4e9b518e0b872d88abe67948e5c86b5c3b6cd267cf1375fd1aa9b174ab3"
behavior_unverified: 0
overrides_applied: 0
human_verification:
  - test: "Owner confirms the 13 pending planner defaults: A1 (exact manifest time compare), A2 (compression stays Optimal), A3 (only 0x8007016A is CloudUnavailable), A4 (Zip64), A6 (legacy stamp zone rule), A7 (scan skips all-unreadable folders), A8 (not fully checked needs a backup), A11 (empty folders in Diff), D-P1 (progress throttle), D-R1 (reuse candidate is the newest complete v2 archive only), the BAK-07 reading, the relocator root check, the sweep-before-reuse order"
    expected: "Each is accepted, or changed in a follow-up. All are recorded in STATE.md and 04-10-SUMMARY.md and are reversible."
    why_human: "Product judgements the documents do not settle; the run was unattended."
  - test: "Review the four skipped code-review warnings: WR-01 (newest archive ordered by local wall-clock stamp: DST fold or zone change can pick an older archive), WR-05 (status falls back to v1's mtime rule when a v2 manifest cannot be read and can answer up to date), WR-06 (EnsureBackupAsync and StatusEngine.CheckAsync throw ArgumentException for a game missing from the catalog, against the IBackupEngine doc), WR-07 (names differing only in NFC/NFD lose one file from every backup; the game is then -partial)"
    expected: "Owner picks the ordering key (WR-01), the verdict on a failed manifest read (WR-05), throw versus failed result (WR-06) and the normalization rule (WR-07), per the recommendations in 04-REVIEW-FIX.md."
    why_human: "Each fix changes a product rule or contradicts a written document (ARCH-07, IBackupEngine doc, plan 04-03 line 137)."
  - test: "Manual check with a real OneDrive offline provider (04-VALIDATION.md): Backup and Status of a game whose files are online-only, with the sync client paused or offline"
    expected: "Status never downloads a file; Backup downloads and hashes with progress and cancel; an offline provider reads differently from a locked file (CloudUnavailable)."
    why_human: "Cloud placeholders cannot be created in the test environment (CfCreatePlaceholders returned 0x8007017C); the cloud-placeholder acceptance layout skips by design, and A3 is unconfirmed."
  - test: "Run the Core and Acceptance suites once on a Windows account with symlink privilege (Developer Mode) or rely on the Linux CI leg"
    expected: "The symlink and junction rows skipped here pass: SnapshotWalker symlinked file and folder skipped and never followed; ComputeSaveDataSize skips a symlinked file and a junction; a save folder containing only a symlinked file is refused as empty."
    why_human: "On this machine they skip with 'platform: symlink privilege not held'. The Linux leg ran them in 04-REVIEW-FIX.md, but this verifier did not."
  - test: "Owner confirms the two new PlatformCapabilities entries (case-sensitive-fs, refused-file-name) in scripts/test-vocabulary.psd1"
    expected: "Accepted; they only let the skip gate recognise two NTFS host-check skips in SnapshotWalkerTests."
    why_human: "Added by the orchestrator under the tooling freeze; flagged for owner confirmation in 04-REVIEW-FIX.md."
---

# Phase 4: Backup and status Verification Report

**Phase Goal:** A backup writes a self-describing, verified, never-partial archive; status and skip-if-unchanged come from one comparison of two snapshots without opening a file where metadata suffices; every archive v1 could list and restore stays restorable.
**Verified:** 2026-12-11
**Status:** human_needed
**Re-verification:** No, initial verification

No gaps block the goal. Status is `human_needed` because the human verification list above is non-empty: pending owner assumptions, four skipped review warnings, one manual OneDrive check and the host-skipped symlink rows. One bookkeeping item is recorded under Requirements Coverage (BAK-03 checkbox).

## Goal Achievement

### Observable Truths (ROADMAP success criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Archive opens in Explorer with files at the root and `.savegamebunker/manifest.json` built from packed bytes; changed-while-read noted; 65,536-entry fixture passes; staging in destination, flush, rename without overwrite, no partial archive, no earlier archive replaced; stale staging swept; root `.savegamebunker/` never packed and named in a note | VERIFIED | `ArchiveWriter.BuildManifest` takes length and hash from `PackedEntry` and lists `changedWhileRead` when length or mtime moved (`ArchiveWriterTests` lines 56, 101 assert it). `PhysicalFileOperations.CreateArchiveAsync` uses `FileMode.CreateNew` staging `.<guid>.zip.tmp`, disposes the ZipArchive, then `FlushToDiskAsync` (`Flush(flushToDisk: true)`). `PublishNewAsync` is `File.Move(..., overwrite:false)` under `RetryOnLockAsync`; `BackupEngine.PublishAsync` runs the `-1`..`-100` ladder, then `RenameLimitReached`. `ArchiveStore.SweepStagingAsync` runs at the start of `WriteAsync`. `SnapshotWalker` skips only the top-level `.savegamebunker` and adds `BackupNoteKind.LeftOutFolder`; `BackupEngineTests:213` asserts the note. `LargeArchiveTests.A_save_set_of_65536_files_...` asserts 65,536 entries and a Zip64 end record. `BackupEngineFaultTests` run crash, IO-error and cancel at every counted call. Core `Backup` and `Faults` namespaces: 321 passed, 4 skipped, 0 failed, run by the verifier. |
| 2 | Verifier reads every entry to the end and checks SHA-256 against the manifest (legacy: names and lengths); corrupt stream is `Corrupt`, not a crash; matching manifest over corrupt payload is never "already backed up" | VERIFIED | `ArchiveVerifier.VerifyEntriesAsync`: manifest parsed fail-closed first, exact membership both ways, each entry read bounded by the declared length with `IncrementalHash` SHA-256, no reliance on CRC; `InvalidDataException`/`EndOfStreamException`/`NotSupportedException` map to `ArchiveCorrupt`. `BackupEngine.TryReuseAsync` hashes live files, then re-verifies the candidate payload and returns null on any failure; `ReuseTests.A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept` covers it. |
| 3 | Unchanged game reports "Already backed up", no new archive, by full SHA-256 equality with the newest complete verified v2 archive (never legacy or `-partial`); "Back up anyway" forces a new archive but still verifies; online-only files hashed with progress and cancel | VERIFIED (cloud part: see human item 3) | `TryReuseAsync`: candidate is `Archives[0]` only if `Kind == Complete`, parsed name, not a legacy safety copy (D-R1); metadata can only prove "changed"; `Hasher.FillAsync` against the manifest hashes, `Diff` at `ContentExact`, then `VerifyAsync`. Gated by `Options.AllowReuse`; the create path always runs `_verifier.VerifyAsync` before publish, so the force path still verifies. Backup slice passes on `V2Driver` with 0 pending (Acceptance run by the verifier: 361 passed, 54 skipped, 0 failed). Real OneDrive hydration is not exercised here. |
| 4 | Unreadable files give a `-partial` archive named as such with the files listed; access denied is never empty; archives open with shared access and bounded retry on sharing violations only; offline cloud provider reported differently from a locked file | VERIFIED | `BackupEngine.WriteAsync`: `Files.Count == 0` with unreadable entries gives `SaveFolderUnreadable` or `AllUnreadable`, never `NothingToProtect`; `IsProvablyEmpty` requires `Unreadable.Count == 0`. Name is `ArchiveKind.Partial` when `manifest.IsComplete` is false, and `EnsureBackupResult.Partial(archive, unreadable, ...)` carries the list. `OpenSharedReadStream` uses `FileShare.ReadWrite \| Delete`; `RetryOnLockAsync` retries a fixed transient HResult set only. `UnreadableClassifier` maps 0x8007016A to `CloudUnavailable`. |
| 5 | Status from one `Diff` against the newest complete archive's manifest without opening any file; legacy keeps v1's mtime verdict until the first v2 backup; unreadable paths "not fully checked"; proven-equal remembered for the session; `BackupNeed` counts newest `-partial`; every v1 archive lists and restores via the legacy reader; scan on v2 walker; relocator per game, keeps originals, verifies each copy, never overwrites a different same-name archive, idempotent; Backup, Status and Scan slices pass on `V2Driver` with none pending or failed | VERIFIED (restore-side use of the legacy reader lands in Phase 5) | `StatusEngine.CheckAsync`: walk without opening files, `FindBaselineAsync` skips partial and legacy, `Diff.Compare(..., ManifestMetadata)`, `ProvenEqualCache.IsProvenEqual`, `Unreadable.Count > 0` gives `NotFullyChecked`, no baseline gives `LegacyComparer`. `BackupNeed.cs`/`BulkRunRules.cs` exist with `BackupNeedTests`. `ArchiveStoreTests` lists every v1 name form (`-pre-restore`, `-partial`, renamed `.zip`). `ArchiveRelocator`: per-game loop, `CopyNewAsync` to staging, `_verifier.VerifyAsync(staging)`, hash compare of an existing target, no source delete (the only deletes are of staging), `RelocationSameRoot`, WR-04 `BackupRootUnavailable` guard. `KnownGamesScanner` uses the walker. Acceptance V2: only `slice=Restore op=RestoreAsync` is pending (`Pending.Op` is called once, in `V2Driver.Restore.cs`); all other skips are platform skips (symlink privilege, cloud placeholder). |

**Score:** 5/5 truths verified (0 present-but-behavior-unverified)

Behavior-dependent truths (cancel cleanup, crash safety, no overwrite, ordering of staging, verify, name, publish) are backed by named passing tests: `BackupEngineFaultTests` (crash, IO error and cancel at every counted call), `PhysicalFileOperationsTests` (publish retry, cancel inside copy), `ReuseTests`, `ArchiveRelocatorTests`.

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `Backup/BackupEngine.cs` | Create path and reuse | VERIFIED | 423 lines, order as documented, wired through `EngineServices` and `V2Driver.Backup` |
| `Backup/ArchiveWriter.cs`, `IO/PhysicalFileOperations.cs` | Manifest from packed bytes, flush, publish | VERIFIED | Substantive and used by engine and relocator |
| `Backup/ArchiveVerifier.cs` | Read-to-end SHA-256 verify | VERIFIED | Used by engine create path, reuse and relocator |
| `Backup/ArchiveStore.cs` | Legacy reader, listing, sweep, retry open | VERIFIED | Used by engine, status engine, relocator |
| `Backup/StatusEngine.cs`, `Diff.cs`, `LegacyComparer.cs`, `BackupNeed.cs`, `ProvenEqualCache.cs` | Status | VERIFIED | One `Diff`, session cache shared with the engine |
| `Backup/SnapshotWalker.cs`, `Hasher.cs`, `UnreadableClassifier.cs` | Walk, hash, classify | VERIFIED | |
| `Backup/ArchiveRelocator.cs`, `Scan/KnownGamesScanner.cs` | Relocator, scan | VERIFIED | |
| `Backup/Manifest.cs`, `ManifestJson.cs` | Strict manifest | VERIFIED | `ManifestTests` cover refusals |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `BackupEngine` | `ArchiveWriter` -> `IFileOperations.CreateArchiveAsync` | `_writer.WriteStagingAsync` | WIRED | Disk writes only through the seam |
| `BackupEngine` | `ArchiveVerifier` before `PublishNewAsync` | `_verifier.VerifyAsync(written.StagingPath)` | WIRED | Name taken after verify |
| `BackupEngine.TryReuseAsync` | `ProvenEqualCache` | `Remember(...)` after content and payload proof | WIRED | |
| `StatusEngine` | `ProvenEqualCache` | `IsProvenEqual` | WIRED | Row, summary and reminder read one result |
| `ArchiveRelocator` | `ArchiveVerifier` | verifies each staged copy | WIRED | |
| `EngineServices` | engines | `EngineServices.Create` | WIRED | Used by V2Driver, App composition and Core tests |

### Data-Flow Trace (Level 4)

Core engine only; no rendered UI in this phase (views arrive in Phase 7). Verdicts and results are computed from real walks, manifests and archive reads; no static returns found.

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Core Backup and Faults namespaces | `dotnet test tests/SavegameBunker.Core.Tests -c Release --no-build --filter "FullyQualifiedName~SavegameBunker.Core.Tests.Backup\|FullyQualifiedName~Faults"` | 321 passed, 4 skipped (NTFS host checks, symlink privilege), 0 failed | PASS |
| Acceptance (V2 contracts) | `dotnet test tests/SavegameBunker.Acceptance -c Release --no-build` | 361 passed, 54 skipped, 0 failed; the only pending skips are slice=Restore, the rest are platform skips | PASS |
| Full solution, skip gate (orchestrator evidence, not re-run) | `check-test-skips.ps1` | 1854 results, 1753 passed, 101 skipped, 0 failed; V2 progress 306 of 357 | PASS (relied on) |

### Probe Execution

SKIPPED. The phase declares no `probe-*.sh` scripts.

### Requirements Coverage

Every ID in the phase list appears in at least one PLAN `requirements:` field (04-01 to 04-10), and REQUIREMENTS.md maps all 15 to Phase 4. No orphans.

| Requirement | Source Plan | Status | Evidence |
|-------------|-------------|--------|----------|
| BAK-01 | 04-02, 04-05, 04-10 | SATISFIED | `Manifest`, `ManifestJson`, writer; manifest at `.savegamebunker/manifest.json` |
| BAK-02 | 04-05 | SATISFIED | manifest from `PackedEntry`; `changedWhileRead` |
| BAK-03 | 04-06 | SATISFIED in code; REQUIREMENTS.md still shows `[ ]` and "Pending" | Staging, dispose, flush, `File.Move(overwrite:false)`, sweep, crash harness. Plan 04-06 deferred the checkbox "to the last declaring plan", and no later plan declares BAK-03, so it was never closed. Bookkeeping only: tick BAK-03 and set the traceability row to Complete. |
| BAK-04 | 04-05, 04-10 | SATISFIED | `ArchiveVerifier` |
| BAK-05 | 04-03, 04-06 | SATISFIED | Walker skip plus `LeftOutFolder` note |
| BAK-06 | 04-07, 04-10 | SATISFIED (cloud hydration: human item 3) | `TryReuseAsync` |
| BAK-07 | 04-07 | SATISFIED (reading pending owner confirmation) | `AllowReuse` false skips reuse only |
| BAK-08 | 04-03, 04-06, 04-10 | SATISFIED | Partial naming, `AllUnreadable`, `SaveFolderUnreadable` |
| BAK-09 | 04-01, 04-03, 04-08, 04-10 | SATISFIED | `StatusEngine` |
| BAK-10 | 04-07, 04-08, 04-10 | SATISFIED | `ProvenEqualCache` |
| BAK-11 | 04-04 | SATISFIED | `ArchiveStore` legacy listing and reader; restore itself is Phase 5 |
| BAK-12 | 04-03, 04-04 | SATISFIED | `ArchiveOpener`, `RetryOnLockAsync`, `UnreadableClassifier` |
| BAK-13 | 04-09 | SATISFIED | `KnownGamesScanner` on the v2 walker |
| BAK-14 | 04-01, 04-08 | SATISFIED | `BackupNeed`, `BulkRunRules` |
| BAK-15 | 04-09 | SATISFIED | `ArchiveRelocator` |

### Anti-Patterns Found

None. No `TBD`, `FIXME`, `XXX`, `TODO`, `HACK` or `NotImplementedException` in `src/SavegameBunker.Core` or in the Backup tests and V2 acceptance files. No static or stub returns on the data paths read.

Review dispositions: `04-REVIEW-DISPOSITION.md` is stale. It lists WR-02 and WR-03 as `open`, but `04-REVIEW-FIX.md` and commit 4d99dba show them fixed, and the code agrees (`PublishNewAsync` runs through `RetryOnLockAsync`; `CopyNewAsync` is chunked and cancellable). WR-04 is fixed in code (`IsRootReachable` guard in `ArchiveRelocator`). WR-01, WR-05, WR-06 and WR-07 are real, remain in the code, and are listed under human verification, not as gaps: each is an edge condition (DST fold, transient manifest read failure, stale row id, normalization-only name collision) that does not break a success criterion, and each needs an owner decision. IN-01 to IN-08 are informational.

### Human Verification Required

See the `human_verification` frontmatter list: (1) the 13 pending planner defaults, (2) WR-01, WR-05, WR-06 and WR-07, (3) the manual offline-OneDrive check, (4) the symlink-privilege rows skipped on this host, (5) the two `PlatformCapabilities` vocabulary entries.

### Gaps Summary

No goal-blocking gaps. The phase delivers a self-describing, verified, never-partial archive path, one shared comparison for status and reuse, and a legacy reader, scan and relocator, all exercised by passing tests; Backup, Status and Scan have zero pending slices on `V2Driver`, and only Restore (Phase 5) is pending. Follow-ups that are not gaps: tick BAK-03 in REQUIREMENTS.md, and refresh `04-REVIEW-DISPOSITION.md` so WR-02 and WR-03 read `fixed`.

---

_Verified: 2026-12-11_
_Verifier: Claude (gsd-verifier)_
