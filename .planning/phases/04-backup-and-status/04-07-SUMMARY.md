---
phase: 04-backup-and-status
plan: 07
subsystem: backup-status
tags: [ensure-backup, reuse, sha-256, proven-equal-cache, bak-06, bak-07, bak-10, od8, od18, od24]
status: complete

requires:
  - phase: 04-backup-and-status
    provides: Diff and Hasher (04-01, 04-03), ArchiveStore and manifest reader (04-04), ArchiveVerifier (04-05), the EnsureBackup create path (04-06)
provides:
  - BackupEngine reuse decision (TryReuseAsync): Reused only on full SHA-256 equality with the newest complete v2 archive, after a payload re-verification
  - ProvenEqualCache and EngineServices.ProvenEqual (session memory of content-proven reuse, OD24)
  - V2Driver.BackupAsync for AllowReuse true; the Backup slice has no pending member and "Backup" is gone from scripts/skip-allowance.json
affects: [04-08 StatusEngine (reads ProvenEqual), 04-10 phase close, phase-05 restore safety copy (often Reused), phase-07 "Already backed up" text and the "Back up anyway" row entry]

actuals:
  tokens: 12700
  tasks: 3
  commits: 4
plan_head_before: cef28816842bf30d3f0e53f3d1ab48b428008d31
plan_head_after: aa49fef415931d881cb3339cb4a33e91857e84f2

tech-stack:
  added: []
  patterns:
    - "Reuse is a chain of seven checks that can each only answer no; every no falls through to the create path"
    - "Metadata proves only 'changed'; 'unchanged' needs the Content level (OD18), then a payload re-read before Reused"
    - "The session cache remembers only a finished Reused, after the payload read-back"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/ProvenEqualCache.cs
    - tests/SavegameBunker.Core.Tests/Backup/ReuseTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ProvenEqualCacheTests.cs
  modified:
    - src/SavegameBunker.Core/Backup/BackupEngine.cs
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Paths/WindowsPathComparer.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
    - tests/SavegameBunker.Core.Tests/Backup/BackupEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
    - scripts/skip-allowance.json
    - docs/wiki/behaviors/backup-engine.md
    - docs/wiki/behaviors/backup-archive.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "D-R1 (reversible, for the owner): the reuse candidate is the newest archive in the listing, and only if it is a complete v2 archive with a parsed name. A newer -partial, legacy, -pre-restore, renamed or broken-manifest archive always leads to a new complete archive, so status never keeps saying 'last backup partial'. Searching back for the newest complete v2 archive is a one-condition change in TryReuseAsync (the candidate line)."
  - "BAK-07 assumption (owner to confirm): 'Back up anyway' is EnsureBackupOptions.ForBackupAnyway (AllowReuse false). It skips only the reuse decision and still verifies the new archive before publishing; the row-menu entry and its text are Phase 7."
  - "Live hashing runs before the archive's payload re-verification because it is the cheaper abort: a changed save is found by reading the saves, and only an unchanged game pays for reading the archive."
  - "ProvenEqualCache holds one proof per game and archive; a later proof for the same archive replaces the earlier one, so it cannot grow with every touched file."

requirements-completed: [BAK-07]

duration: 14 min
completed: 2026-12-11
---

# Phase 4 Plan 07: Reuse decision and session cache Summary

**`EnsureBackup` returns `Reused` for an unchanged game only when every live file's SHA-256 equals the newest complete v2 archive's manifest and that archive's payload reads back clean; the proof is remembered for the session in `ProvenEqualCache`, and the Backup slice is closed on V2.**

## Performance

- **Tasks:** 3 of 3 (tracer, reuse rows with the cache, allowance and wiki), 4 commits
- **Requirements:** BAK-07 only this plan declares it, so it is marked complete. BAK-06 and BAK-10 stay Pending: 04-10 declares BAK-06 and BAK-10, and 04-08 declares BAK-10, and they close with the last declaring plan.

## Accomplishments

- **Tracer (21a226a).** `BackupEngine` step 6 runs `TryReuseAsync` when `AllowReuse` is true and the walk saw nothing unreadable. Order: newest archive of the listing (D-R1), its manifest (a null, a failure or `IsComplete` false is a no), a metadata check (`TimeSpan.MaxValue` tolerance, so paths, lengths and empty folders only) that proves "changed" with no live file read, `Hasher.FillAsync` over every live file with the manifest hashes as the expected map (stops at the first mismatch, reports Hashing progress through the throttle), a `ContentExact` compare, then `ArchiveVerifier.VerifyAsync` on the candidate. Every no continues to the create path; the candidate is never deleted. `V2Driver.BackupAsync` lost its pending branch and maps `AllowReuse` to `ForBackupButton`. The tracer was re-verified end to end before expansion: BHV-BACKUP-034 passes on V2, 105 of 123 results in the Backup, Layout and Robustness contracts pass, the rest skip as pending Status, Scan or Restore, the skip gate passes, and the driver holds no `Pending.Op`.
- **Rows and cache (41f8571 RED, fd709b6 GREEN).** `ReuseTests` BHV-BACKUP-300 to 311 and `ProvenEqualCacheTests` 312 to 315 (37 rows). `ProvenEqualCache` is keyed by (game, archive path + size + moment) and holds the live set as ordinal-sorted lines of normalised path, length and last write ticks, plus the empty folders. Paths are normalised through a new internal `WindowsPathComparer.Canonical` (NFC, upper case), which is what `Equals` compares, so a case-only or NFC/NFD respelling hits. `BackupEngine` calls `Remember` only at the end of a Reused result.
- **Slice close and wiki (aa49fef).** `scripts/skip-allowance.json` is `["Status", "Scan", "Restore"]`. Wiki: BHV-BACKUP-300 to 315 on `backup-engine.md`, a v2 mechanism note on BHV-BACKUP-034, `index.md`, `log.md` (D-R1). `lint-wiki`: 0 errors, 0 warnings.

## Verification

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Core tests (Windows, whole project): 865 passed, 14 skipped, 0 failed. Acceptance suite (Windows, whole): 319 passed, 96 skipped, 0 failed. App tests: 130 passed, 8 skipped, 0 failed.
- **V2 figure:** full `_V2` run with the skip gate and the allowance `["Status", "Scan", "Restore"]`: 265 passed, 93 skipped, 0 failed of 358 results; **V2 progress: 264 of 357 `_V2` results pass** (215 at 04-06; the gain is the Backup slice's reuse-dependent tests, which were pending before).
- Linux leg (`scripts/test-linux-leg.ps1`, Core filter `ReuseTests|ProvenEqualCacheTests`): 36 passed, 1 skipped, 0 failed. The skip is the `platform:` Windows lock row (BHV-BACKUP-306).
- Acceptance criteria: BHV-BACKUP-034 passes on V2 (second Default backup is Reused with the same path, one archive exists); the zero-opens rows assert an exact live-open count of 0 (five cases); the corrupt-payload row proves both halves of acceptance case 1 (not Reused, archive kept byte-identical); the full `_V2` run passes the gate with Backup removed from the allowance.

## TDD Gate Compliance

`workflow.tdd_mode` is not enabled; `gsd_run check tdd-red-evidence` cannot read TRX, so RED was assessed by hand.

- **Task 1 (tracer)** is production code first, proven end to end by the existing acceptance contracts, as in 04-06.
- **Task 2 RED (41f8571):** compile scaffolding only (a `ProvenEqualCache` that remembers nothing, `EngineServices.ProvenEqual`, an opened-for-read log on the fault seam). 6 of 37 rows failed on their planned assertions: four cache rows (`IsProvenEqual` false where a remembered proof was expected, `Count` 0 where 1 was expected) and two engine rows (the touch row and the "only a reuse remembers" row, both on the cache assertion). The other 31 rows were green because the tracer already held the decision, so they were shown to bite by mutation instead: with the engine restored byte-for-byte after each, skipping the payload verification fails the corrupt-payload row; skipping live hashing fails 3 rows (same-length edit, touched file, locked file); searching back for an older complete archive fails the partial and renamed cases; remembering before verification fails the corrupt-payload row and the cache row; ignoring `AllowReuse` fails both "Back up anyway" rows; dropping the metadata check fails all 5 structural rows; dropping the expected map (no early exit) fails the first-mismatch row.
- **GREEN (fd709b6):** the real `ProvenEqualCache`, `Canonical`, and `Remember` in the engine. **REFACTOR:** none.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Test seams needed by the new rows**
- **Found during:** Task 2
- **Issue:** The rows count live-file opens and need a verification fault on a second backup. `FaultInjectingFileOperations` had no read log, and `CorruptingFileOperations` was private to `BackupEngineTests`.
- **Fix:** Added `OpenedForRead` (a lock-guarded path log; reads still take no fault index) to `FaultInjectingFileOperations`, and made `CorruptingFileOperations` `internal` instead of copying a 14-member decorator.
- **Files modified:** `tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs`, `tests/SavegameBunker.Core.Tests/Backup/BackupEngineTests.cs`
- **Commit:** 41f8571

### Plan interpretations

**2. `WindowsPathComparer.Canonical` is added but `Equals` does not call it.** The plan said to add a normaliser "and use it in both places". `Equals`, `GetHashCode` and `Compare` already share the private NFC fold and compare with `OrdinalIgnoreCase`; routing them through a new upper-casing key would have changed code that is not broken. `Canonical` is the same fold plus `ToUpperInvariant`, which is what `OrdinalIgnoreCase` compares; rows BHV-BACKUP-314 prove case-only and NFC/NFD respellings hit.

**3. The BHV range ends at 315, not 319.** Rows needed 300 to 315; 316 to 319 stay free.

**4. Archive moment in the cache key is `Instant.UtcTicks`** (the plan said "Instant ticks"), so two offsets of one moment are one key. `ProvenEqualCache.Count` is internal and exists only for the "only a reuse remembers" rows.

**5. A reuse ends with a Verifying phase end and no `IsFinal` report.** The Publishing report stays the only final one (BHV-BACKUP-299); nothing is published on a reuse.

**Total deviations:** 1 Rule 3 test-seam addition, 4 interpretations. No architectural change.

## Decisions for the owner

- **D-R1.** See key-decisions. The cost of the chosen rule is one extra archive after a `-partial`; the cost of the alternative is a status that keeps reading "partial" and a bulk run that loops. Reversible in one condition.
- **BAK-07 assumption.** "Back up anyway" is `ForBackupAnyway`: it skips the reuse decision only, never verification. Not otherwise specified in the requirements.
- **Sweep on the reuse path.** The stale `*.zip.tmp` sweep (create-path step 4) runs before the reuse decision, so a "nothing changed" backup can still delete a stale staging file of this game. It writes no archive; moving the sweep after the decision would leave stale files until the next create.

## Known Stubs

None.

## Threat Flags

None. The reuse path adds no network, auth or schema surface; T-04-22 and T-04-23 are mitigated by the rows named above.

## Self-Check: PASSED

- Files created and modified: all FOUND (`ProvenEqualCache.cs`, `ReuseTests.cs`, `ProvenEqualCacheTests.cs`, `BackupEngine.cs`, `EngineServices.cs`, `V2Driver.Backup.cs`, `skip-allowance.json`, `backup-engine.md`).
- Commits: 21a226a, 41f8571, fd709b6, aa49fef all reachable from HEAD; `git rev-list --count cef2881..HEAD` is 4.
- `V2Driver.Backup.cs` holds 0 `Pending.Op`; `scripts/skip-allowance.json` holds no `"Backup"`.
