---
phase: 04-backup-and-status
plan: 09
subsystem: backup-scan-relocation
tags: [known-games-scan, archive-relocator, v2-walker, fault-harness, bak-13, bak-15, a7]
status: complete

requires:
  - phase: 04-backup-and-status
    provides: SaveFolders and SnapshotWalker (04-03), ArchiveStore, ArchiveOpener and the manifest reader (04-04), ArchiveVerifier (04-05), the create path and the fault pattern (04-06), the status engine and the Status slice close (04-08)
provides:
  - KnownGamesScanner and EngineServices.Scanner: the known-games scan on the v2 walker, with SharedTemplates
  - ArchiveRelocator and EngineServices.Relocator: per-game copy through staging, verify, byte compare, publish without overwrite, idempotent
  - RelocationConflict and RelocationSameRoot error codes with placeholder texts
  - V2Driver.Scan and SharedTemplates on V2; the Scan slice has no pending member and "Scan" is gone from scripts/skip-allowance.json, which now allows only Restore
affects: [04-10 phase close, phase-05 restore (the only slice still pending), phase-07 "Find games" dialog and "change backup folder"]

actuals:
  tokens: 17900
  tasks: 3
  commits: 6
plan_head_before: 2f4d5622e161b9f426ab81ddd87df27f4c3b6724
plan_head_after: dd5279f6a54c0bb3794e70af8373a64529f7f00f

tech-stack:
  added: []
  patterns:
    - "A hit is decided from a metadata-only walk; the scan owns no file seam and opens nothing"
    - "A relocated archive is published only after verifier and whole-file SHA-256 against its original agree; an existing archive is compared, never replaced"
    - "Relocator problems are data in the report; only a root overlap, a blank root or a cancel is a result-level outcome"

key-files:
  created:
    - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
    - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveRelocatorTests.cs
    - tests/SavegameBunker.Core.Tests/Scan/KnownGamesScannerTests.cs
    - docs/wiki/behaviors/archive-relocation.md
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Scan.cs
    - scripts/skip-allowance.json
    - docs/wiki/behaviors/known-games-scan.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "A7 (owner assumption, recorded): a folder whose files are all unreadable, or that holds only unreadable subfolders, is not offered by the scan. A folder with one readable file next to an unreadable part is a hit for what was read. One condition in ScanAsync."
  - "The relocator compares the two roots as absolute paths with WindowsPathComparer.IsSameOrInside, not through links. A link that makes one root reach into the other is not resolved there; the content comparison keeps it harmless (identical is already present, different is a conflict, nothing is overwritten) and Phase 7's pre-check on resolved paths can refuse it by name."
  - "The relocator returns Result<RelocationReport>: a failed result for RelocationSameRoot and for a blank or unusable root, a cancelled result for a cancel, and every per-archive or per-game problem inside GameRelocation.Problems, so one bad archive never stops the others."
  - "RelocationConflict and RelocationSameRoot texts are placeholders; Phase 7 owns the wording."

requirements-completed: [BAK-13, BAK-15]

duration: 45 min
completed: 2026-12-11
---

# Phase 4 Plan 09: Known-games scan and archive relocator Summary

**The known-games scan runs on the v2 walker and opens no file, and `ArchiveRelocator` copies each game's archives to a new backup folder through staging, verifies every copy and compares it byte for byte with its original, never overwrites and is idempotent; Backup, Status and Scan now run on V2 with nothing pending but Restore.**

## Performance

- **Tasks:** 3 of 3 (tracer, relocator with its codes, allowance and wiki), 6 commits (tracer, RED, GREEN, refactor, one more test, close).
- **Requirements:** BAK-13 and BAK-15 are complete: only this plan declares them (04-10 declares neither).

## Accomplishments

- **Tracer (17132a6).** `KnownGamesScanner` (`SavegameBunker.Core.Scan`, `EngineServices.Scanner`) ports v1's order: shared templates named first (case-insensitive on the template text), ids gated by `GameId.IsValid`, templates resolved (a failure is no hit), games already in the catalog skipped and counted (id any case, or resolved path under `WindowsPathComparer` after a trailing separator is trimmed), then the remaining folders walked with `SaveFolders.WalkAsync` at a bound of four, hits sorted by display name. A hit needs at least one walked file (A7). `V2Driver.Scan` and `SharedTemplates` map to Core types and wait on the task (the member is synchronous and the test host has no SynchronizationContext). Re-verified end to end before expansion: 69 passed, 8 skipped (all `pending: slice=Restore`), 0 failed over `ScanContract_V2` and `RobustnessContract_V2`, BHV-SCAN-001 to 022 and BHV-ROBUST-016 included; `CompositionTests` still passes (`Create` keeps five parameters).
- **Relocator (c354a5d RED, 126ea80 GREEN, 3ad6f44 refactor, e60fc53 progress row).** `ArchiveRelocator` (`EngineServices.Relocator`) lists the source, creates the game's folder at the new root, sweeps stale `*.zip.tmp`, then per archive in listing order: name free means copy to `.{guid}.zip.tmp`, `ArchiveVerifier`, whole-file SHA-256 against the original, `PublishNewAsync`; name taken means the same hash comparison (identical is already present, different is a reported `RelocationConflict`). A target that appears between check and publish is compared on a second pass. Originals are never passed to a mutating call; a cancel deletes the staging file under `CancellationToken.None`. Overlapping roots (same, inside, around, case-insensitive, trailing separator) are refused with `RelocationSameRoot` before any call. Progress is bytes handled against the total of all listed archives, one final report.
- **Slice close and wiki (dd5279f).** `scripts/skip-allowance.json` is `{ "pendingAllowedSlices": ["Restore"] }`. `known-games-scan.md` gains a "v2 scanner" section and BHV-SCAN-101 to 105 with A7 stated as a recorded owner assumption; new `behaviors/archive-relocation.md` has one entry per relocator trait (BHV-BACKUP-320 to 332) and says Phase 7 wires it to the UI; `index.md` and `log.md` updated; `lint-wiki`: 0 errors, 0 warnings.

## Verification

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Core tests (Windows, whole project): 909 passed, 14 skipped, 0 failed (888 at 04-08; the gain is 16 relocator rows and 5 scanner rows). App tests: 130 passed, 8 skipped, 0 failed, `ResxCoverageTests` included (8 passed with the two new codes).
- `ArchiveRelocatorTests` + `KnownGamesScannerTests` on Windows: 21 passed. Linux leg (`scripts/test-linux-leg.ps1`, same filter, run before the progress row was added): 17 passed, 3 skipped, 0 failed; the skips are the `platform: deny-acl` scanner rows 101 to 103.
- **V2 figure:** full `_V2` run with the skip gate and the allowance `["Restore"]`: 307 passed, 51 skipped, 0 failed of 358 results; **V2 progress: 306 of 357 `_V2` results pass** (280 at 04-08; the gain is the Scan slice and the Scan rows in the Robustness contract, 26 results). All 51 skips are `pending: slice=Restore`.
- **Relocator crash-harness call count: 8** counted calls for one game with three archives and one stale staging file (create the game folder, delete the stale file, then copy and publish per archive). The crash, I/O-error and cancel rows (BHV-BACKUP-329 to 331) run a fault at each of the 8 and check the harness total against the unfaulted dry run.
- Acceptance criteria: every `ScanContract_V2` test and the BHV-ROBUST-016 rows pass on V2; same-root rows assert an empty fault-seam call log (zero mutating calls); `lint-wiki` passes and `archive-relocation.md` is indexed.

## TDD Gate Compliance

`workflow.tdd_mode` is not enabled; `gsd_run check tdd-red-evidence` cannot read TRX, so RED was assessed by hand.

- **Task 1 (tracer):** production code first, proven end to end by the existing acceptance contracts.
- **Task 2 RED (c354a5d):** a stub `ArchiveRelocator` that returns an empty report, so the rows compile and fail on their planned assertions (an empty game list, a missing target file, the success where a refusal is expected, an empty call log). 15 relocator rows failed and none for a compile, load or fixture reason; the byte-compare row's precondition (a copy with one trailing byte still verifies) held. The 5 scanner rows were green at RED: the scanner already existed from the tracer, so they pin built behaviour (the plan lists them in Task 2); the three deny-ACL rows are the only ones that exercise A7.
- **GREEN (126ea80):** all 15 relocator rows passed on the first run, the three fault rows over every counted call included. No mutation proof was run for them: the fault rows bite by construction (any unverified publish or any change to an original fails the oracle) and the stub RED showed the rows assert real outcomes.
- **REFACTOR (3ad6f44):** the progress count moved into a small private `Tally`; no behaviour change. The progress row (e60fc53) was added after it because the plan names a progress parameter that no row exercised.

## Deviations from Plan

### Plan interpretations

**1. `CopyNewAsync` has no progress parameter.** The plan's interface facts name `CopyNewAsync(source, target, progress, ct)`; the real seam member is `CopyNewAsync(source, target, ct)`. The relocator reports progress per archive instead, from the sizes in the listing.

**2. Result shape.** The plan says "`RelocationReport` or a Failed result for the root check"; this is `Result<RelocationReport>`, which also carries the cancelled case through `Cancellable.RunAsync`. A blank or unusable root is `BackupRootUnavailable`, an existing code, so no third code was added.

**3. Roots compared as absolute paths.** See key-decisions; the plan says "resolved paths" and the relocator has no canonicalizer in its four-argument constructor.

**4. One extra row set beyond the plan's behaviour list.** BHV-BACKUP-325 (a name prefix is not "inside"), 328 (a copy that still verifies but differs), 330 (an I/O error at each call), 331 (a cancel at each call) and 332 (progress) are not in the plan's list; each pins a rule the code states. BHV-SCAN-103 to 105 (a mixed folder, a whole-tree count, zero opens) likewise. None adds a guard, lint or gate.

**5. A relocator fault wrapper in the test file.** The torn-copy and byte-compare rows use a small `IFileOperations` decorator in the test class that damages the copy and goes on, because `FaultPlan.Tear` kills the wrapper and a dead wrapper cannot show the staging cleanup. The wrapper is test code only.

**Total deviations:** 0 auto-fixed, 5 interpretations. No architectural change.

## Decisions for the owner

- **A7.** A folder whose files are all unreadable (an access-denied save folder) is not offered by the scan; the user can add the game by hand. The opposite rule (offer it, since something is there) is one condition in `KnownGamesScanner.ScanAsync`. Not yet confirmed.
- **Link-aware root check.** The relocator does not resolve links when it compares the roots (see key-decisions). If Phase 7 wants the refusal by name for a junctioned folder, it calls the layout pre-check on resolved paths first.
- **Placeholder texts.** `Error_RelocationConflict` and `Error_RelocationSameRoot` are working wording for Phase 7 to replace.

## Known Stubs

None.

## Threat Flags

None. The scan reads metadata only and the relocator writes only new files under a root the user chose; T-04-28 to T-04-31 are mitigated by the rows named in the wiki page (conflict row, torn-copy and byte-compare rows, same-root rows, zero-opens row).

## Self-Check: PASSED

- Files created and modified: all FOUND (`KnownGamesScanner.cs`, `ArchiveRelocator.cs`, `ArchiveRelocatorTests.cs`, `KnownGamesScannerTests.cs`, `archive-relocation.md`, `EngineServices.cs`, `V2Driver.Scan.cs`, `skip-allowance.json`).
- Commits: 17132a6, c354a5d, 126ea80, 3ad6f44, e60fc53, dd5279f all reachable from HEAD; `git rev-list --count 2f4d562..HEAD` is 6.
- `V2Driver.Scan.cs` holds 0 `Pending.Op`; `scripts/skip-allowance.json` holds no `"Scan"`.
