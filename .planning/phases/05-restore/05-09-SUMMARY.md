---
phase: 05-restore
plan: 09
subsystem: restore-recovery
tags: [restore, recovery, journals, leftovers, coverage, wiki]

requires:
  - phase: 05-restore
    provides: "05-01 recovery table, 05-02 journals, 05-04 ActiveRestores and archive checks, 05-06 FolderObserver and LeftoverFinder"
provides:
  - RestoreRecovery scan, assess and execute over journals and disk, no catalog
  - RecoveryOutcome closed union
  - LeftoverScanner startup report for cataloged games
  - EngineServices.Recovery and EngineServices.Leftovers
  - wiki BHV-RESTORE-110 to 119, 139 to 146 and 148
affects: [05-11 RST trace, phase-07 recovery cards and leftover list]

actuals:
  tokens: 33433
  tasks: 3
  commits: 3
plan_head_before: b07eca039dde5fdea1f71ea099cc2a14d7f2f93e
plan_head_after: b9f266e554036bfeb31475848321b617cb7507dc

tech-stack:
  added: []
  patterns:
    - "Startup recovery calls FolderObserver.Observe and RestoreRecoveryTable.Decide, the same presence rule and the same decision the running restore uses"
    - "An aside folder is deleted only when the safety archive is Verified and AsideCoverageCheck says Covered, recomputed immediately before that delete"
    - "LeftoverScanner depends on the catalog; RestoreRecovery does not"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/RestoreRecovery.cs
    - src/SavegameBunker.Core/Restore/RecoveryOutcome.cs
    - src/SavegameBunker.Core/Restore/LeftoverScanner.cs
    - tests/SavegameBunker.Core.Tests/Restore/RecoveryWorld.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/LeftoverScannerTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - docs/wiki/behaviors/restore-recovery.md
    - docs/wiki/index.md

key-decisions:
  - "RestoreRecovery takes SaveFolders so ExtractionVerifier and AsideCoverageCheck can walk a folder. The walker does not resolve a template, and the reflection pin still excludes CatalogService, CatalogLoad, PathResolver and IPathCanonicalizer"
  - "A delete that fails before the saves are back returns Failed and keeps the journal. A delete that fails after they are back returns Completed with LeftoverPath and the journal deleted"
  - "At R10 the aside re-check runs after the move-in with CancellationToken.None, and anything but Covered keeps the trash as the leftover of a completed action"

patterns-established:
  - "Execute re-reads folder presence and the safety archive length and last-write time, then Decide, before the first mutation"
  - "Scan omits and Execute refuses a restore id registered in the shared ActiveRestores"

requirements-completed: [RST-07, RST-09, RST-10]

coverage:
  - id: D1
    description: "EngineServices.Recovery scans a mid-swap journal, assesses it as MidSwap with a covered old folder, and FinishRestore leaves the staging files in the save folder with no sibling and no journal"
    requirement: "RST-07"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTests.cs#A_mid_swap_journal_is_scanned_assessed_and_finished_through_EngineServices_Recovery"
        status: pass
    human_judgment: false
  - id: D2
    description: "Silent rows, safety classification, KeepFolders, the re-read, the staging re-check, coverage, progress and cancel, and the aside re-check follow the 05-01 table. An aside folder is deleted only when Verified and Covered"
    requirement: "RST-09"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs (BHV-RESTORE-111 to 116, 119, 139 to 141, 143, 145, 146, 148; file-lock and deny-acl rows skip with platform: off Windows)"
        status: pass
    human_judgment: false
  - id: D3
    description: "LeftoverScanner lists marker siblings of cataloged save folders, drops folders a valid journal names, and touches nothing. A running restore is omitted from the scan and refused by execute"
    requirement: "RST-10"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/LeftoverScannerTests.cs and RestoreRecoveryRunningTests.cs (BHV-RESTORE-117, 118, 142, 144; the junction row skips with platform: junction off Windows)"
        status: pass
    human_judgment: false

duration: 31min
completed: 2026-12-16
status: complete
---

# Phase 5 Plan 09: Startup recovery and the leftover report Summary

Startup recovery reads the journal and the four folders, takes the 05-01 table's decision, and will not delete an aside folder unless the verified safety archive holds every file in it.

## What was built

- `RestoreRecovery` (`EngineServices.Recovery`): `ScanAsync` lists journals and omits an id registered in the shared `ActiveRestores`. `AssessAsync` calls `FolderObserver.Observe` for the target, old, staging and trash folders, verifies the safety archive with `ArchiveVerifier` only when `NeedsSafetyVerdict` is true, and hashes the aside folder with `AsideCoverageCheck` only when `NeedsCoverage` is true. An unreachable backup root is VolumeNotFound, a reachable root without the file is Missing, a lock or offline file is Unavailable, and a failed verification or a manifest of another game is Corrupt. `ExecuteAsync` re-reads presence and the safety archive's length and last-write time, calls `Decide` again, and returns `StateChanged` with no mutation when anything differs or the restore is still running. Every prompted decision's `KeepFolders` deletes only that journal file.
- Aside deletes: FinishRestore at R3 with Covered, CleanLeftover at R5 and R6, and PutOldBack at R10 recompute coverage immediately before the delete. Anything but Covered stops. At R3 with NotChecked, FinishRestore moves staging in, keeps the old folder and names it. At R10 the trash is deleted last, after the move-in. The token is checked until the first folder move. Extraction bytes are reported through `IProgress<long>`.
- `RecoveryOutcome`: Completed, StateChanged, Failed, Cancelled, factories and `Match`.
- `LeftoverScanner` (`EngineServices.Leftovers`): for each cataloged game, resolves the save folder, canonicalizes it, and calls `LeftoverFinder.FindSiblings` on the resolved target and, when it differs, on the cataloged path. A game that does not resolve is skipped. Paths a valid journal names are dropped. Nothing is created, moved or deleted. One `BoundedCanonicalizer` is shared with `LayoutChecker`.

## Execution record

Task 1 (tracer), task 2 (every action) and task 3 (leftovers and a running restore) landed together: `646ddd0`. Wiki: `b9f266e`.

Host (this machine, Linux, .NET 10), `dotnet test tests/SavegameBunker.Core.Tests -c Release` with the plan filter `RestoreRecoveryTests|LeftoverScannerTests|OutcomeFactoryTests|CompositionTests`: Failed 0, Passed 41, Skipped 6, Total 47. The six skips are `platform: file-lock` (locked safety archive, uncovered-over-unreadable, unreadable re-check, unreadable old folder kept by FinishRestore), `platform: deny-acl` (a parent that cannot be read) and `platform: junction` (a v1 leftover beside a junction). `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s). `grep -c "public RestoreRecovery Recovery"` and `grep -c "public LeftoverScanner Leftovers"` on `EngineServices.cs` are each 1. `grep -c NeedsCoverage` on `RestoreRecovery.cs` is 2. The reflection test `RestoreRecovery_constructor_and_fields_include_no_catalog_type` passed. lint-wiki: 0 errors, 0 warnings, after installing git inside the PowerShell image, mounting the main repository so the worktree gitdir resolves, and setting `safe.directory` (the image has no git, and it runs as root).

`scripts/test-linux-leg.ps1` was not used. Plan 05-06 already found that the script asks the host daemon to mount the path it computed inside the container, so the nested SDK container sees an empty tree. The host `dotnet test` above is the Linux Core run. App and `net10.0-windows` tests were not run. The deny-acl, file-lock and junction rows were not run here.

## Deviations from Plan

**1. [Process] The three tasks share the production commit**
- Tasks 2 and 3 are `tdd="true"`. The facade is one class, and splitting Execute across commits would leave rows throwing. Tests, the facade and the scanner are `646ddd0`. The wiki entries are the following commit, because a Behavior trait's id has to be in the wiki before lint, and lint was run on the tree that contains both.

**2. [Rule 3 - Blocking] SaveFolders is a constructor parameter**
- `ExtractionVerifier` and `AsideCoverageCheck` walk a folder through `SaveFolders`. Building those inside recovery without it would require a `CatalogService`. `WalkAsync` does not resolve a template. The reflection pin (BHV-RESTORE-115) passed: no CatalogService, CatalogLoad, PathResolver or IPathCanonicalizer on the constructor or the fields.

**3. [Interpretation] A preparatory delete that fails keeps the journal**
- Deleting a partial staging folder before extracting the safety archive is not the cleanup that happens after the saves are back. If that delete throws, Execute returns Failed and the journal stays, so the next assessment can try again. A trash or staging delete that fails after the saves are in place returns Completed with LeftoverPath and the journal deleted, which is what the R6 and R10 rows assert.

## Known Stubs

None. The Phase 7 queue rule (recovery as a queued Recovery operation) stays the deferred item the plan already recorded. It is not a stub in this plan.

## Threat Flags

None. T-05-24 (re-read, then the aside re-check by content before a delete; the residual window starts when a file has been hashed), T-05-25 (silent CleanLeftover only for R5/R6 with Verified and Covered), T-05-26 (step paths come from the strict reader's names), T-05-48 (coverage by content before any aside delete), T-05-49 (ActiveRestores: scan skips, execute refuses) and T-05-50 (another game's manifest is Corrupt) are implemented and tested on this host except the Windows file-lock and deny-acl rows, which skip with `platform:`. T-05-SC: no package added.

## Notes for later plans

- 05-07, 05-10 and 05-11 were not started. STATE.md and ROADMAP.md were not edited. Nothing was pushed.
- The Windows rows (file-lock, deny-acl, junction) run on windows-latest; they skip here.
- `scripts/skip-allowance.json` was not changed. `legacy/` was not touched.
- `scripts/test-linux-leg.ps1` still cannot run this worktree from inside the PowerShell image. The host `dotnet test` is the Linux Core run.

## Self-Check: PASSED

- `src/SavegameBunker.Core/Restore/RestoreRecovery.cs` exists
- `src/SavegameBunker.Core/Restore/RecoveryOutcome.cs` exists
- `src/SavegameBunker.Core/Restore/LeftoverScanner.cs` exists
- `tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTests.cs` exists
- `tests/SavegameBunker.Core.Tests/Restore/LeftoverScannerTests.cs` exists
- `docs/wiki/behaviors/restore-recovery.md` holds BHV-RESTORE-110 to 119, 139 to 146 and 148
- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors
- Plan filter: Failed 0, Passed 41, Skipped 6
