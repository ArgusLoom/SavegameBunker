---
phase: 04-backup-and-status
plan: 08
subsystem: backup-status
tags: [status-engine, diff, manifest, legacy-rule, proven-equal-cache, bak-09, bak-10, bak-14, od24]
status: complete

requires:
  - phase: 04-backup-and-status
    provides: Diff, LegacyComparer, BackupNeed, SaveSetLimits (04-01), SnapshotWalker and SaveFolders (04-03), ArchiveStore and the manifest reader (04-04), ProvenEqualCache and the reuse decision (04-07)
provides:
  - StatusEngine and EngineServices.Status: one metadata-only walk, the baseline choice, Diff or the legacy rule, the session cache and one verdict per game
  - StatusReport, SaveSummary, SaveFolderState: the Phase 7 row model input
  - V2Driver.GetStatusAsync on V2; the Status slice has no pending member and "Status" is gone from scripts/skip-allowance.json
affects: [04-10 phase close, phase-05 restore (status after restore), phase-07 rows, bulk "back up all changed" and the startup reminder]

actuals:
  tokens: 14500
  tasks: 3
  commits: 3
plan_head_before: 3cab023f4c580cf7d41f6cf234a7ae6000f1ca85
plan_head_after: b1e791ccbdecd874c2c9d5f4381222679ff557be

tech-stack:
  added: []
  patterns:
    - "One verdict function per game; every consumer reads StatusReport, none re-derives it"
    - "Baseline = first non-partial archive in listing order with a complete manifest; an unreadable archive is skipped, never fatal"
    - "Metadata proves only 'changed' and 'equal at this instant'; the Backup button still decides by content"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/StatusEngine.cs
    - src/SavegameBunker.Core/Backup/StatusReport.cs
    - tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
    - scripts/skip-allowance.json
    - docs/wiki/behaviors/status-diff.md
    - docs/wiki/concepts/wall-clock-comparison.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "D-S1 (reversible, for the owner): an archive folder that exists but cannot be listed reads BackupFolderNotAvailable, not NeverBackedUp and not NotFullyChecked. 'Cannot look' is not 'none yet' (BHV-BACKUP-033), and a backup into that folder would fail anyway. The cost is that BackupNeed is false for such a game, so a bulk run skips it. One condition in CheckAsync."
  - "Elapsed for Changed is measured on the absolute time line, from the baseline's Instant to the newest live write, and only when positive. The plan said 'TakenAt'; Instant is the same moment without a daylight-saving or clock-change error."
  - "The archive listing is read before the empty-folder rule, so a no-save-data game still carries its newest archive's time (as LegacyComparer does)."
  - "A cancel throws OperationCanceledException, as the walk beneath it does; StatusReport has no cancelled shape."

requirements-completed: [BAK-14]

duration: 31 min
completed: 2026-12-11
---

# Phase 4 Plan 08: StatusEngine Summary

**`StatusEngine.CheckAsync` returns one verdict per game from a metadata-only walk: the newest complete v2 manifest compared at exact time, v1's mtime rule until the first v2 backup, the session's content proof, `LastBackupPartial` and `NotFullyChecked`; `GetStatusAsync` runs on V2 and the Status slice is closed.**

## Performance

- **Tasks:** 3 of 3 (tracer, precedence rows, allowance and wiki), 3 commits
- **Requirements:** BAK-14 is complete: only 04-01 and this plan declare it. BAK-09 and BAK-10 stay Pending, because 04-10 still declares both (BAK-09 also 04-01 and 04-03; BAK-10 also 04-07).

## Accomplishments

- **Tracer (2ff47b1).** `StatusEngine` implements the precedence from the plan rule by rule: path error (NoSaveData), unreachable root, missing or provably empty folder, no archive (NeverBackedUp), any unreadable live path (NotFullyChecked), baseline choice, then Diff at `DiffOptions.ManifestMetadata` or `LegacyComparer`. `StatusReport`, `SaveSummary` and `SaveFolderState` carry the save side (counts, newest write in local time, oversized flag, unreadable paths, notes) and the verdict. `EngineServices.Status` wires it; `V2Driver.GetStatusAsync` maps the report to `StatusOutcome` and the Status driver holds no `Pending.Op`. Re-verified end to end before expansion: 92 of 104 results in the Status and Robustness contracts pass; the 12 skips are all `pending: slice=Scan` or `slice=Restore`; BHV-ROBUST-014 and BHV-STATUS-019 to 031 pass, including the deny-ACL and junction rows.
- **Precedence rows (12f8fd9).** `StatusEngineTests` BHV-STATUS-120 to 138, 23 rows over real backups: v2 baseline and exact time, the Backup-press proof, the Metadata-level limit, a complete v2 beating a newer legacy archive, the legacy rule and the restored-archive hint, newest partial, a corrupt or broken-manifest archive, unreadable subfolder, root and archive folder, empty and missing folders, unreachable root, and the zero-opens and no-mutation rows.
- **Slice close and wiki (b1e791c).** `scripts/skip-allowance.json` is `["Scan", "Restore"]`. `status-diff.md` gains the precedence list and BHV-STATUS-120 to 138; `wall-clock-comparison.md` gains a "v2" section (applies_to stays `both`); `index.md` and `log.md` updated; `lint-wiki`: 0 errors, 0 warnings.

## Verification

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Core tests (Windows, whole project): 888 passed, 14 skipped, 0 failed (865 at 04-07; +23 rows).
- `StatusEngineTests` on Windows: 23 passed. Linux leg (`scripts/test-linux-leg.ps1`, filter `StatusEngineTests`): 20 passed, 3 skipped, 0 failed; the skips are the `platform: deny-acl` rows.
- **V2 figure:** full `_V2` run with the skip gate and the allowance `["Scan", "Restore"]`: 281 passed, 77 skipped, 0 failed of 358 results; **V2 progress: 280 of 357 `_V2` results pass** (264 at 04-07; the gain is the Status slice, 16 results).
- Acceptance criteria: every StatusContract_V2 test passes (none skips for a platform reason on this machine); BHV-ROBUST-014 rows pass; the no-open row asserts an exact `0` for save-folder opens and `0` mutating calls; lint-wiki passes.

## TDD Gate Compliance

`workflow.tdd_mode` is not enabled; `gsd_run check tdd-red-evidence` cannot read TRX, so RED was assessed by hand.

- **Task 1 (tracer)** is production code first, proven end to end by the existing acceptance contracts, as plan 04-06 and 04-07 did.
- **Task 2 RED (12f8fd9):** the engine already held the whole precedence from the tracer, so all 22 first rows were green on their first run (an unexpected green in the strict sense). They were shown to bite by mutation instead, with the engine restored from git after each: exact-time tolerance of 2 s fails BHV-STATUS-121; dropping the cache check fails 122; reading only the newest archive as baseline fails 5 rows (124, 127 second row, 129 twice and one more); removing the unreadable gate fails 134 and 135; dropping the partial verdict fails 127; swapping rules 2 and 3 fails 130. One mutation survived (treating an unlistable archive folder as listable): that gap was real, so BHV-STATUS-138 was added and then failed under the same mutation. The zero-opens row has no mutation: the engine owns no file seam to open a save file through, so it pins the contract against a future change, not against a present bug.
- **GREEN / REFACTOR:** none needed after the tracer.

## Verdict precedence as implemented

1. Template does not expand: `PathError`, `NoSaveData`.
2. Backup root unset or unreachable: `BackupFolderNotAvailable` (save side filled).
3. Archive folder cannot be listed and the save folder is not provably empty: `BackupFolderNotAvailable` (D-S1). Provably empty (missing, or read completely with no file): `NoSaveData` with `NoSaves`; a root that cannot be listed is `NoSaves` with skipped `.` and goes on.
4. No archive: `NeverBackedUp`.
5. Any unreadable live path: `NotFullyChecked`.
6. Baseline: first archive in listing order that is not partial-named and whose `ReadManifestAsync` gives a complete manifest. None: `LegacyComparer` over every listed archive with the restored hint.
7. Baseline found: Diff at `ManifestMetadata`; equal or `ProvenEqualCache.IsProvenEqual` is `UpToDate`; else newest listed archive partial is `LastBackupPartial`; else `Changed` with Elapsed from the baseline instant.

BHV IDs: BHV-STATUS-120 to 138 (BHV-STATUS-019 to 031 and BHV-ROBUST-014 run through the driver).

## Deviations from Plan

### Plan interpretations

**1. Archive folder that cannot be listed (D-S1).** The plan's precedence does not cover `ArchiveListing.Readable == false`. It reads `BackupFolderNotAvailable`; see key-decisions.

**2. Elapsed on the absolute time line.** See key-decisions.

**3. Listing before the empty-folder rule.** Rule 3 of the plan does not say whether a no-save-data game carries `NewestTakenAt`; reading the listing first (a folder read, nothing created) lets it, as `LegacyComparer` does.

**4. BHV range ends at 138.** Rows needed 120 to 138; 139 stays free.

**5. RED was a mutation proof, not a failing run.** See TDD Gate Compliance.

**Total deviations:** 0 auto-fixed, 5 interpretations. No architectural change.

## Decisions for the owner

- **D-S1.** An unlistable archive folder reads "backup folder not available". Alternative: `NotFullyChecked`, which would put such a game into a bulk run that cannot succeed. Reversible in one condition.
- **Cost of the legacy path.** A game with only v1 archives has every archive's manifest read (central directory only) on each status check, because the engine must learn that none is v2. This is cheap for a handful of archives and could add up in a sweep over a game with hundreds of old archives. Phase 7's sweep can cache the "no v2 archive" fact per listing if it matters; nothing is built for it now.

## Known Stubs

None.

## Threat Flags

None. Status adds no network, auth or write surface. T-04-25 (false "up to date"), T-04-26 (one bad archive) and T-04-27 (hydration by a status sweep) are mitigated by the rows named above.

## Self-Check: PASSED

- Files created and modified: all FOUND (`StatusEngine.cs`, `StatusReport.cs`, `StatusEngineTests.cs`, `EngineServices.cs`, `V2Driver.Status.cs`, `skip-allowance.json`, `status-diff.md`).
- Commits: 2ff47b1, 12f8fd9, b1e791c all reachable from HEAD; `git rev-list --count 3cab023..HEAD` is 3.
- `V2Driver.Status.cs` holds 0 `Pending.Op`; `scripts/skip-allowance.json` holds no `"Status"`.
