---
phase: 05-restore
plan: 06
subsystem: restore-swap
tags: [restore, recovery-table, leftovers, cancel, folder-observer, wiki]

requires:
  - phase: 05-restore
    provides: "05-01 recovery table, 05-04 RestoreEngine swap order, 05-05 archive inspection"
provides:
  - FolderObserver.Observe (File.GetAttributes presence, shared with startup recovery)
  - Swap failures mapped through RestoreRecoveryTable.Decide
  - LeftoverFinder.FindSiblings (report-only)
  - Cancel boundaries before the swap, ignored once onSwapBegin has run
  - wiki BHV-RESTORE-090 to 099 and 135 to 137
affects: [05-07 link-target swap, 05-09 startup recovery, 05-11 RST trace, phase-07 Finishing button]

actuals:
  tokens: 20751
  tasks: 3
  commits: 3
plan_head_before: bcfcfa5bc4ff5495108efb213a192268366dcbfc
plan_head_after: 6cca2defc2c179c7f0bbccea5f1288c228a70fc2

tech-stack:
  added: []
  patterns:
    - "A swap failure gathers FolderObserver presence for target, old, staging and trash and calls RestoreRecoveryTable.Decide; the engine does not pick a row"
    - "In-process, MidSwap (R3) always runs PutOldBack; every other prompted row, including R7, touches nothing"
    - "LiveExistedBefore false lands in silent CleanStaging (R8 if the target is still absent, R2 if the game created it) and never touches the target"
    - "LeftoverFinder reports this game's marker siblings and deletes nothing"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/FolderObserver.cs
    - src/SavegameBunker.Core/Restore/LeftoverFinder.cs
    - tests/SavegameBunker.Core.Tests/Restore/FolderObserverTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs
  modified:
    - src/SavegameBunker.Core/Restore/RestoreEngine.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreWorld.cs
    - docs/wiki/behaviors/restore-swap.md

key-decisions:
  - "R3's in-process action is always PutOldBack, including the 05-04 step 16a branch; a successful put-back of a late write stays Failed(SavesChangedDuringRestore), and a put-back step that fails is FailedPendingRecovery(SwapFailed)"
  - "A second injected failure (the put-back move, or the staging delete of CleanStaging) is a test seam that throws on that path, because FaultPlan has one call index"

patterns-established:
  - "FolderObserver is the only presence read; Directory.Exists is not used"
  - "FoundLeftovers is filled after the journal delete from LeftoverFinder, excluding the running restore's own three names"

requirements-completed: [RST-12, RST-10, RST-13, RST-06]

coverage:
  - id: D1
    description: "A move-in that fails because the game recreated the folder is row R7 through Decide: nothing is touched, the journal stays Valid"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs#A_move_in_that_fails_because_the_game_recreated_the_folder_ends_in_row_R7_and_touches_nothing"
        status: pass
    human_judgment: false
  - id: D2
    description: "Folder presence comes from File.GetAttributes: a directory is Present, a file or a missing parent is Unknown, only a missing child of a directory is Absent"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/FolderObserverTests.cs (BHV-RESTORE-099; deny-acl skips with platform: deny-acl off Windows, symlink skips with platform: symlink where it cannot be created)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Move-aside, move-in, extraction, verification cleanup, trash rename or delete, and a failed final journal delete each end in the row the table names, and the old saves are not deleted on a failure path"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs (BHV-RESTORE-091 to 093, 098, 135 to 137; the held-file row skips with platform: file-lock off Windows)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Siblings already beside the save folder are reported and never swept; another game's sibling is not named"
    requirement: "RST-10"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs#Siblings_already_beside_the_save_folder_are_reported_and_never_swept (the deny-list row skips with platform: deny-acl off Windows)"
        status: pass
    human_judgment: false
  - id: D5
    description: "Cancel at each boundary before the swap returns Cancelled and cleans up; a cancel after onSwapBegin is ignored; under OperationQueue the phase is Finishing and the token stays live"
    requirement: "RST-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs (BHV-RESTORE-095 to 097)"
        status: pass
    human_judgment: false

duration: 22min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 06: Swap failures, leftovers and cancel boundaries Summary

A failure inside a running restore now takes the same decision startup recovery would take on the same disk, leftovers beside the save folder are reported and never swept, and a cancel cannot land between the two moves.

## What was built

- `FolderObserver.Observe`: `File.GetAttributes`. A directory (including a directory symlink) is Present. A file at the path, an access denial, any other I/O error, or a missing parent is Unknown. Not-found is Absent only when the parent is a directory. `Directory.Exists` is not used. Plan 05-09 is meant to call the same method.
- `RestoreEngine` swap failures call `RestoreRecoveryTable.Decide` with `JournalCondition.Valid`, `plan.LiveExistedBefore`, the four presences, `SafetyArchiveState.NotChecked` and `AsideCoverage.NotChecked`. Row R3 (the aside check in step 16a, and a move-in that fails while the live folder is absent) runs PutOldBack in-process. Row R7 and every other prompted row touch nothing and return `FailedPendingRecovery(SwapFailed)`. `LiveExistedBefore` false is silent `CleanStaging` at R8 (target still absent) or R2 (the game created the target); the target is never touched. A failed move-aside is R2 and returns `Failed(SaveFolderInUse)` when the cleanup succeeds.
- Extraction and verification failures still go through the 05-04 cleanup. If deleting the staging folder fails, the journal stays and the result is `FailedPendingRecovery` with the original code. A failed final journal delete still returns `Restored` (row R1); the next restore of that target is `FailedPendingRecovery(RestoreInterrupted)` with no prompt. A throwing confirm propagates with nothing written. A throwing `onSwapBegin` deletes the staging folder and the journal under `CancellationToken.None` and is rethrown with `ExceptionDispatchInfo`.
- `LeftoverFinder.FindSiblings` lists the parent's directories whose name starts with this save folder's leaf plus one of the three markers (`WindowsPathComparer`), excludes the running restore's own three names, and returns an empty list when the parent cannot be listed. The engine passes the list as `FoundLeftovers` after the journal delete.
- The caller's token is checked after the question, the Walking report, the probe, the safety copy, the journal publish, extraction and verification. From `onSwapBegin` on, swap calls use `CancellationToken.None`. Under `OperationQueue`, `onSwapBegin` is `EnterFinishing`: `CancelCurrent` there leaves the phase `Finishing` with `CancelRequested` true and the token live. The disabled button is Phase 7.

## Execution record

Task 1 (tracer): `2b01fbd`. FolderObserver, the Decide path, and the R7 row.
Task 2: `9566e65`. The other failure rows, LeftoverFinder, throwing callbacks.
Task 3: `6cca2de`. Cancel boundaries and the queue phase.

Host (this machine, Linux, .NET 10), `dotnet test tests/SavegameBunker.Core.Tests -c Release` with the plan filter `RestoreFailureTests|FolderObserverTests|RestoreJournalOrderTests|RestoreCancelTests|OperationQueueTests`: Failed 0, Passed 73, Skipped 4, Total 77. The four skips are `platform: deny-acl` (FolderObserver child of a denied folder; a sibling with read denied), `platform: file-lock` (held file on the move-aside; the pre-existing 05-04 row that cannot read the old folder back). `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s). `grep -c RestoreRecoveryTable.Decide` on `RestoreEngine.cs` is 2. `grep -v` of comment lines then `Directory.Exists` is 0. lint-wiki: 0 errors, 0 warnings, after installing git inside the PowerShell image and setting `safe.directory` (the image has no git, and it runs as root).

`scripts/test-linux-leg.ps1` from inside that image was blocked. The script asks the host daemon to mount the path it computed inside the container (`/work`). The daemon then runs the SDK container against an empty tree, and `dotnet test` exits with MSB1009 (project file does not exist). The host `dotnet test` above is the Linux Core run. App and `net10.0-windows` tests were not run. The deny-acl and held-file rows were not run here.

## Deviations from Plan

**1. [Process] TDD rows share a commit with the implementation**
- Tasks 2 and 3 are `tdd="true"`. The wiki lint refuses a Behavior trait whose id is not in the wiki, and it refuses a Test line whose method does not carry the trait, so each task's tests, engine change and wiki entries are one commit. Same as 05-05.

**2. [Rule 3 - Blocking] Wiki entries landed with the first test that uses their id**
- 090 and 099 went in with Task 1, 091 to 094, 098 and 135 to 137 with Task 2, 095 to 097 with Task 3. The plan lists 090 to 099 and 135 to 137 together.

**3. [Interpretation] A second failure is not a second FaultPlan index**
- `FaultPlan.FailBefore` fails one counted call. The rows that fail the move-in and then the put-back, or the move-in and then the staging delete, wrap the real seam in a test double that throws `IOException` when the source is the old folder or the path is the staging folder. The engine still sees an ordinary I/O failure and decides from the folders.

**4. [Interpretation] A failed step of PutOldBack is SwapFailed, including after step 16a**
- A successful step 16a put-back stays `Failed(SavesChangedDuringRestore)` with the changed path as detail, and the call log after the aside is still move back, delete staging, delete journal. If one of those steps throws, the result is `FailedPendingRecovery(SwapFailed)`, which is what 05-04 already returned. The late-write tests still pass.

## Known Stubs

None. The Phase 7 wording of the Finishing phase (the disabled cancel button and its reason) is the flagged RST-13 assumption in the plan, not a stub in this plan.

## Threat Flags

None. T-05-16 (R3 puts the old folder back, R7 touches nothing, the old folder is never deleted on a failure path), T-05-17 (leftovers reported, never swept, another game's siblings never named), T-05-44 (access denied, a file at the path and a missing parent are Unknown) and T-05-45 (a failed final journal delete is Restored and row R1) are implemented and tested on this host except the Windows deny-acl rows, which skip with `platform:`. T-05-18 is accepted by the plan (a cancel during the swap waits). T-05-SC: no package added.

## Notes for later plans

- 05-09 must call `FolderObserver.Observe` for the four folders. Do not add a second presence rule.
- 05-07 and 05-09 were not started. Nothing was pushed.
- The Windows rows (deny-acl on FolderObserver and on a sibling, a held file with `FileShare.ReadWrite | FileShare.Delete`) run on windows-latest; they skip here.
- `scripts/skip-allowance.json` was not changed (that is 05-11).

## Self-Check: PASSED

- `src/SavegameBunker.Core/Restore/FolderObserver.cs` exists
- `src/SavegameBunker.Core/Restore/LeftoverFinder.cs` exists
- `tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs` exists
- `tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs` exists
- `docs/wiki/behaviors/restore-swap.md` holds BHV-RESTORE-090 to 099 and 135 to 137
