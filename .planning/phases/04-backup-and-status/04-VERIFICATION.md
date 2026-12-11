---
phase: 04-backup-and-status
verified: 2026-12-11T19:30:00Z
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
  - src/SavegameBunker.Core/Backup/Snapshot.cs
  - src/SavegameBunker.Core/Backup/SnapshotWalker.cs
  - src/SavegameBunker.Core/Backup/StagingAttempt.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/Backup/StatusReport.cs
  - src/SavegameBunker.Core/Backup/StatusVerdict.cs
  - src/SavegameBunker.Core/Backup/StoredArchive.cs
  - src/SavegameBunker.Core/Backup/UnreadableClassifier.cs
  - src/SavegameBunker.Core/IO/IFileOperations.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
  - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
covered_digest: "v4:sha256:37fc55cd8829f0bbc44f1e0c2a694a14458301f6b13cc64cf514a21aac52f250"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: human_needed
  previous_score: 5/5
  gaps_closed: []
  gaps_remaining: []
  regressions: []
human_verification:
  - test: "Owner confirms the 13 pending planner defaults: A1 (exact manifest time compare), A2 (compression stays Optimal), A3 (only 0x8007016A is CloudUnavailable), A4 (Zip64), A6 (legacy stamp zone rule), A7 (scan skips all-unreadable folders), A8 (not fully checked needs a backup), A11 (empty folders in Diff), D-P1 (progress throttle), D-R1 (reuse candidate is the newest complete v2 archive only), the BAK-07 reading, the relocator root check, the sweep-before-reuse order"
    expected: "Each is accepted, or changed in a follow-up. All are recorded in STATE.md and 04-10-SUMMARY.md and are reversible."
    why_human: "Product judgements the documents do not settle; the run was unattended."
  - test: "Manual check with a real OneDrive offline provider (04-VALIDATION.md): Backup and Status of a game whose files are online-only, with the sync client paused or offline"
    expected: "Status never downloads a file; Backup downloads and hashes with progress and cancel; an offline provider reads differently from a locked file (CloudUnavailable)."
    why_human: "Cloud placeholders cannot be created in the test environment (CfCreatePlaceholders returned 0x8007017C); the cloud-placeholder acceptance layout skips by design, and A3 is unconfirmed."
  - test: "Run the Core and Acceptance suites once on a Windows account with symlink privilege (Developer Mode) or rely on the Linux CI leg"
    expected: "The symlink and junction rows skipped on this host pass: SnapshotWalker symlinked file and folder skipped and never followed; ComputeSaveDataSize skips a symlinked file and a junction; a save folder containing only a symlinked file is refused as empty."
    why_human: "On this machine they skip with 'platform: symlink privilege not held'. The Linux leg ran them in 04-REVIEW-FIX.md, but this verifier did not."
  - test: "Owner confirms the two PlatformCapabilities entries (case-sensitive-fs, refused-file-name) in scripts/test-vocabulary.psd1"
    expected: "Accepted; they only let the skip gate recognise two NTFS host-check skips in SnapshotWalkerTests (and, for case-sensitive-fs, the WR-07 rows)."
    why_human: "Added by the orchestrator under the tooling freeze (b870a43); flagged for owner confirmation in 04-REVIEW-FIX.md."
---

# Phase 4: Backup and status Verification Report

**Phase Goal:** A backup writes a self-describing, verified, never-partial archive; status and skip-if-unchanged come from one comparison of two snapshots without opening a file where metadata suffices; every archive v1 could list and restore stays restorable.
**Verified:** 2026-12-11T19:30:00Z
**Status:** human_needed
**Re-verification:** Yes. The earlier report (written before the review-fix rounds) was stale. This run re-checks the code at HEAD 3a24625 after commits 22c1bb3..6287194.

No gap blocks the goal. Status is `human_needed` only because four owner or manual items remain (below). The earlier fifth item (the four skipped review warnings WR-01/05/06/07) is no longer needed: see "Review disposition".

## Goal Achievement

### Observable Truths (ROADMAP success criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Archive has files at the root and `.savegamebunker/manifest.json` built from packed bytes; changed-while-read noted; 65,536-entry fixture passes; staging in destination, flush, rename without overwrite, no partial archive, no earlier archive replaced; stale staging swept; root `.savegamebunker/` never packed and named in a note | VERIFIED | `PhysicalFileOperations.CreateArchiveAsync` (lines 201-249): `FileMode.CreateNew` staging file, entries and manifest written by `payload.BuildManifest(packed, skipped)` from `PackedEntry`, ZipArchive disposed, then `FlushToDiskAsync`. `PublishNewAsync` is `File.Move(..., overwrite: false)` under `RetryOnLockAsync` (line 103). `BackupEngine.PublishAsync` runs name, `-1`..`-100`, then `RenameLimitReached`; the name is taken after write and verify (line 247). `BackupEngine.WriteAsync` calls `_store.SweepStagingAsync` first (line 152). After the WR-01 re-review fix the sweep deletes only `.<32 hex>.zip.tmp` (`ArchiveStore.IsEngineStagingName`, lines 134-138), so a foreign `*.zip.tmp` is never touched; `ArchiveStoreTests` BHV-BACKUP-343 asserts exact name, upper-case hex, seven near-miss names and a read-only foreign file all behave. Fault harness (`BackupEngineFaultTests`) and `LargeArchiveTests` (65,536 entries) pass in the full Core run. |
| 2 | Verifier reads every entry to the end and checks SHA-256 against the manifest (legacy: names and lengths); corrupt stream is `Corrupt`, not a crash; matching manifest over corrupt payload is never "already backed up" | VERIFIED | `ArchiveVerifier` unchanged in logic; IN-01 fix routes verifier and `ArchiveStore.ReadManifestAsync` through one `ArchiveOpener.IsDamagedZip` filter (ArchiveStore.cs line 257). `BackupEngine.TryReuseAsync` hashes live files, then runs `_verifier.VerifyAsync(candidate.FullPath)` and returns null on any failure (lines 322-331); `ReuseTests` cover the corrupt-payload case; all pass. The create path verifies the staging file before publish (lines 229-241), and the failure keeps the verifier's cause (`.WithCause`). |
| 3 | Unchanged game reports "Already backed up", no new archive, by full SHA-256 equality with the newest complete verified v2 archive (never legacy or `-partial`); "Back up anyway" forces a new archive but still verifies; online-only files hashed with progress and cancel | VERIFIED (cloud hydration: human item 2) | `TryReuseAsync`: candidate is `Archives[0]` only if `Kind == Complete`, parsed name, not a legacy safety copy (lines 284-288); metadata comparison can only prove "changed"; `Hasher.FillAsync` with the manifest hashes, `Diff` at `ContentExact`, then payload re-verify, then `_provenEqual.Remember`. `AllowReuse` gates only the reuse (line 182); the create path always verifies. With the WR-01 iteration-2 change `Archives[0]` is newest by file write time (UTC), so reuse and status agree on one "newest". Real OneDrive hydration is not exercisable here. |
| 4 | Unreadable files give a `-partial` archive named as such with the files listed; access denied is never empty; archives opened with shared access and bounded retry on sharing violations only; offline cloud provider reported differently from a locked file | VERIFIED | `BackupEngine.WriteAsync` lines 167-174: `Files.Count == 0` with unreadables gives `SaveFolderUnreadable` or `AllUnreadable`, never `NothingToProtect`; `IsProvablyEmpty` is checked before. Name uses `ArchiveKind.Partial` when `manifest.IsComplete` is false (line 247) and `EnsureBackupResult.Partial(archive, unreadable, notes)` carries the list. `TransientLockHResults` is only 0x80070020 and 0x80070021 (PhysicalFileOperations lines 37-41); `UnreadableClassifier` maps 0x8007016A to `CloudUnavailable`. Since the last report `PublishNewAsync` and `CopyNewAsync` got the same bounded retry, and an existing target is not transient, so the collision ladder still sees it at once. |
| 5 | Status from one `Diff` against the newest complete archive's manifest without opening any file; legacy keeps v1's mtime verdict until the first v2 backup; unreadable paths "not fully checked"; proven-equal remembered for the session; `BackupNeed` counts newest `-partial`; every v1 archive lists and restores via the legacy reader; scan on v2 walker; relocator per game, keeps originals, verifies each copy, never overwrites a different same-name archive, idempotent; Backup, Status and Scan pass on `V2Driver` with none pending or failed | VERIFIED (restore-side use of the legacy reader lands in Phase 5) | `StatusEngine.CheckAsync` (lines 74-139): `WalkAsync` (metadata only), `_store.List`, `live.Unreadable.Count > 0` gives `NotFullyChecked` (line 115), `FindBaselineAsync` skips partial archives and takes the first complete manifest, `CompareWithBaseline` is one `Diff.Compare(..., ManifestMetadata)` plus `_provenEqual.IsProvenEqual`; with no baseline `LegacyComparer` runs, except that after WR-05 an unreadable or incomplete-manifest archive gives `NotFullyChecked` instead of v1's rule. `GameResolution.Resolve` returns `GameNotInCatalog` instead of throwing (WR-06). `BackupNeed.cs` and `BulkRunRules.cs` exist; IN-06 made an empty or partly reached bulk run never claim "all". `ArchiveStore.List` lists every `*.zip` including renamed ones, and `ArchiveStoreTests` pin every v1 name form. `ArchiveRelocator`: staging copy via `ArchiveStore.NewStagingPath`, `_verifier.VerifyAsync`, hash compare of an existing target, no source delete, `BackupRootUnavailable` guard on a missing old root. `EngineServices` wires `Scanner` (`KnownGamesScanner` on the walker) and `Relocator`. `tests/SavegameBunker.Acceptance/V2` has exactly one `Pending.Op`, in `V2Driver.Restore.cs`; `scripts/skip-allowance.json` is `{"pendingAllowedSlices":["Restore"]}`. Backup, Status and Scan have none pending. |

**Score:** 5/5 truths verified (0 present-but-behavior-unverified)

Behavior-dependent truths (cancel cleanup, crash safety, no overwrite, ordering of staging, verify, name, publish; read-only flag kept on a failed delete) rest on named passing tests, not on presence: `BackupEngineFaultTests` (crash, IO error, cancel at every counted call), `PhysicalFileOperationsTests` including BHV-BACKUP-344 (a locked read-only file keeps its flag after the delete fails), `ArchiveStoreTests` BHV-BACKUP-343, `ReuseTests`, `ArchiveRelocatorTests`. No `coincidental-reliance` found.

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `Backup/BackupEngine.cs` | Create path and reuse | VERIFIED | 419 lines; step order matches the class remarks; wired by `EngineServices` and `V2Driver.Backup` |
| `Backup/ArchiveWriter.cs`, `IO/PhysicalFileOperations.cs` | Manifest from packed bytes, flush, publish | VERIFIED | Used by engine and relocator; WR-02 and WR-03 retry and chunked cancellable copy present |
| `Backup/ArchiveVerifier.cs`, `ArchiveOpener.cs` | Read-to-end SHA-256 verify, shared open | VERIFIED | Shared by create path, reuse, relocator and manifest reader |
| `Backup/ArchiveStore.cs` | Legacy reader, listing (newest by write time), exact-name sweep, retry open | VERIFIED | Used by engine, status engine, relocator |
| `Backup/StatusEngine.cs`, `Diff.cs`, `LegacyComparer.cs`, `BackupNeed.cs`, `BulkRunRules.cs`, `ProvenEqualCache.cs` | Status | VERIFIED | One `Diff`; session cache shared with the engine |
| `Backup/SnapshotWalker.cs`, `Hasher.cs`, `UnreadableClassifier.cs`, `SaveFolders.cs` | Walk, hash, classify | VERIFIED | |
| `Backup/ArchiveRelocator.cs`, `Scan/KnownGamesScanner.cs` | Relocator, scan | VERIFIED | |
| `Backup/Manifest.cs`, `ManifestJson.cs` | Strict manifest | VERIFIED | `ManifestTests` cover refusals |
| `Paths/WindowsPathComparer.cs` | One name-equality rule | VERIFIED | Ordinal ignore-case, no NFC fold (WR-07); recorded in `docs/DECISIONS.md` |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `BackupEngine` | `ArchiveWriter` -> `IFileOperations.CreateArchiveAsync` | `_writer.WriteStagingAsync` | WIRED | Disk writes only through the seam |
| `BackupEngine` | `ArchiveVerifier` before `PublishNewAsync` | `_verifier.VerifyAsync(written.StagingPath)` | WIRED | Name taken after verify |
| `BackupEngine.WriteAsync` | `ArchiveStore.SweepStagingAsync` | first call on the archive folder | WIRED | Exact-name match |
| `BackupEngine.TryReuseAsync` | `ProvenEqualCache` | `Remember(...)` after content and payload proof | WIRED | |
| `StatusEngine` | `ProvenEqualCache` | `IsProvenEqual` | WIRED | Row, summary and reminder read one result |
| `ArchiveRelocator` | `ArchiveVerifier` | verifies each staged copy | WIRED | |
| `ArchiveStore.List` order | reuse, status baseline, legacy rule | `Archives[0]` | WIRED | All three take position 0 |
| `EngineServices` | engines, scanner, relocator | `EngineServices.Create` | WIRED | Used by V2Driver, App composition and Core tests |

### Data-Flow Trace (Level 4)

Core engine only; no rendered UI in this phase (views arrive in Phase 7). Verdicts and results are computed from real walks, manifests and archive reads (`walk.Snapshot`, `manifest.Files`, `ArchiveStore.List`); no static returns on the data paths read.

### Behavioral Spot-Checks

Run by this verifier at HEAD 3a24625 on the Windows dev host:

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Core suite (Backup, Faults, IO, Paths) | `dotnet test tests/SavegameBunker.Core.Tests -c Release` | Passed 937, Skipped 14, Failed 0 (951 total) | PASS |
| V2 acceptance contracts | `dotnet test tests/SavegameBunker.Acceptance -c Release --no-build` | Passed 369, Skipped 54, Failed 0 (423 total) | PASS |
| Whole solution (orchestrator evidence, same HEAD; not re-run by the verifier) | `dotnet test SavegameBunker.sln` | App.Tests 130/8/0; Acceptance.V1 348/25/0 | PASS (relied on) |
| Only Restore is pending | `grep Pending.Op tests/SavegameBunker.Acceptance/V2` and `scripts/skip-allowance.json` | one hit, `Slice.Restore`; allowance `["Restore"]` | PASS |

The 14 Core and 54 Acceptance skips are platform skips (symlink privilege, cloud placeholder, Windows ACL and similar host checks) and Phase 5 Restore rows; none is a Backup, Status or Scan slice gap.

### Probe Execution

SKIPPED. The phase declares no `probe-*.sh` scripts.

### Requirements Coverage

Every ID in the phase list (BAK-01 to BAK-15) appears in at least one PLAN `requirements:` field (04-01 to 04-10), and REQUIREMENTS.md maps all 15 to Phase 4. No orphans. REQUIREMENTS.md now shows all 15 checked and `Complete` (the BAK-03 bookkeeping item from the earlier report is closed).

| Requirement | Source Plan | Status | Evidence |
|-------------|-------------|--------|----------|
| BAK-01 | 04-02, 04-05, 04-10 | SATISFIED | `Manifest`, `ManifestJson`, writer; manifest at `.savegamebunker/manifest.json` |
| BAK-02 | 04-05 | SATISFIED | manifest from `PackedEntry`; `changedWhileRead` |
| BAK-03 | 04-06 | SATISFIED | staging, dispose, flush, `File.Move(overwrite:false)`, exact-name sweep, crash harness |
| BAK-04 | 04-05, 04-10 | SATISFIED | `ArchiveVerifier` |
| BAK-05 | 04-03, 04-06 | SATISFIED | Walker skip plus `LeftOutFolder` note |
| BAK-06 | 04-07, 04-10 | SATISFIED (cloud hydration: human item 2) | `TryReuseAsync` |
| BAK-07 | 04-07 | SATISFIED (reading pending owner confirmation, human item 1) | `AllowReuse` false skips reuse only |
| BAK-08 | 04-03, 04-06, 04-10 | SATISFIED | Partial naming, `AllUnreadable`, `SaveFolderUnreadable` |
| BAK-09 | 04-01, 04-03, 04-08, 04-10 | SATISFIED | `StatusEngine` |
| BAK-10 | 04-07, 04-08, 04-10 | SATISFIED | `ProvenEqualCache` |
| BAK-11 | 04-04 | SATISFIED | `ArchiveStore` legacy listing and reader; restore itself is Phase 5 |
| BAK-12 | 04-03, 04-04 | SATISFIED | `ArchiveOpener`, `RetryOnLockAsync`, `UnreadableClassifier` |
| BAK-13 | 04-09 | SATISFIED | `KnownGamesScanner` on the v2 walker |
| BAK-14 | 04-01, 04-08 | SATISFIED | `BackupNeed`, `BulkRunRules` |
| BAK-15 | 04-09 | SATISFIED | `ArchiveRelocator` |

### Anti-Patterns Found

None blocking. No `TBD`, `FIXME`, `XXX`, `TODO`, `HACK` or `NotImplementedException` in `src/SavegameBunker.Core`. No static or stub returns on the data paths read.

### Review disposition

- First review: all findings are resolved. WR-02, WR-03, WR-04 fixed in iteration 1; WR-01, WR-05, WR-06, WR-07 decided by the owner and fixed in iteration 2 (commits 22c1bb3, 23aa75d, 0492153, 127cfdf); IN-01 to IN-08 fixed in iteration 3.
- Re-review (`04-REVIEW.md`, diff base c0b16ba): WR-01 (exact staging-name sweep, 123edc4) and WR-02 (failed delete restores the read-only flag, 6287194) are fixed, and this verifier confirmed both in the code and by their tests (BHV-BACKUP-343, BHV-BACKUP-344).
- IN-01 to IN-05 of the re-review are open as info and none breaks a success criterion:
  - IN-01: newest-first by write time depends on timestamps surviving a copy (a conscious owner trade-off).
  - IN-02: the relocator copy is not flushed to disk before verify and publish. The verifier reads from the file cache, so after a power loss a relocated archive could be truncated while the caller was told it may abandon the old root. Worth fixing in Phase 7 or earlier; the old root is kept by the engine.
  - IN-03: a relocated archive loses hidden and system attributes.
  - IN-04: a root that was never created reads as `BackupRootUnavailable`, so the Phase 7 caller must treat that code as "ask whether to continue without copying", not as a hard stop.
  - IN-05: a stray unreadable `.zip` keeps a v1-only game on "not fully checked"; Phase 7 should word that verdict so it points at the archive folder.
- `04-REVIEW-DISPOSITION.md` is current for the re-review (2 fixed, 5 open).

### Human Verification Required

See the `human_verification` frontmatter list.

1. The 13 pending planner defaults (owner acceptance).
2. The manual offline-OneDrive check (Status never downloads; Backup downloads with progress and cancel; offline provider reads as `CloudUnavailable`).
3. The symlink and junction rows skipped on this host (run on a host with the privilege, or rely on the Linux CI leg).
4. The two `PlatformCapabilities` vocabulary entries.

**Dropped since the earlier report:** the item "owner review of the skipped warnings WR-01/05/06/07" is no longer needed. The owner delegated and accepted those decisions in review fix iteration 2 (c45b3f7); all four are fixed with tests (BHV-BACKUP-334, BHV-STATUS-140, BHV-BACKUP-335/BHV-STATUS-141, BHV-BACKUP-336) and recorded in `SPEC.md` and `docs/DECISIONS.md`. `04-UAT.md` test 2 can be closed as superseded; tests 1, 3, 4 and 5 there stay pending (UAT test 5 is item 4 here).

### Gaps Summary

No goal-blocking gaps. The phase delivers a self-describing, verified, never-partial archive path, one shared comparison for status and reuse, and a legacy reader, scan and relocator, all exercised by passing tests at HEAD 3a24625. The three review-fix rounds and the re-review fixes did not regress any success criterion: the changed code (newest-by-write-time order, no legacy fallback over unreadable v2 archives, missing game as a result, ordinal name rule, retried publish, chunked cancellable copy, exact-name staging sweep, flag-keeping delete) was read and each has a named passing test. Only Restore (Phase 5) is pending on `V2Driver`.

---

_Verified: 2026-12-11T19:30:00Z_
_Verifier: Claude (gsd-verifier)_
