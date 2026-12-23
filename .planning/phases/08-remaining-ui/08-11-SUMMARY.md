---
phase: 08-remaining-ui
plan: 11
subsystem: ui
tags: [delete, backup, operation-queue, close-flow]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: the shell, its engine seam and the close flow as of 08-10
provides:
  - "OperationKind.Delete, waited for by the close flow like a catalog write (BHV-UI-287)"
  - "IShellEngine.DeleteArchiveAsync: deletes only an archive the listing of the game holds now"
  - "FakeEngine.DeleteResult and Deleted; HoldingEngine forwards"
affects: [08-12]

requirements: [APP-13]
requirements-completed: []
plan_head_before: fb088363b2eba60d93b44aee9e64b28c24b3d773
plan_head_after: c2c44b6699e72e2c7f2edfc82d7ed3f00da90ba7
commits: 2
actuals:
  tokens: 3300
  tasks: 1
  commits: 2

key-files:
  created:
    - tests/SavegameBunker.App.Tests/ViewModels/DeleteBackupFlowTests.cs
  modified:
    - src/SavegameBunker.Core/Operations/OperationContracts.cs
    - src/SavegameBunker.App/ViewModels/CloseFlow.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CloseFlowTests.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - tests/SavegameBunker.App.Tests/Harness/HoldingEngine.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "A path given to DeleteArchiveAsync is compared as text with the listed paths (case ignored) and never resolved, and ArchiveStore gets the listed path"
  - "An archive folder that cannot be listed is ArchiveUnreadable and an unresolvable backup folder keeps its own error, so neither is reported as a missing backup"

coverage:
  - id: D1
    description: "Only a listed archive of a game of the catalog is deleted; every other path is refused and the file stays"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "DeleteBackupFlowTests (BHV-UI-287), real engine over a temp folder"
        status: pass
    human_judgment: false
  - id: D2
    description: "Closing the window during a Delete waits for it"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "CloseFlowTests.Every_kind_and_phase_has_exactly_one_answer_and_it_is_the_one_of_the_spec (Delete rows)"
        status: pass
    human_judgment: false
---

# Phase 8 Plan 11: The Delete operation and a delete that only takes a listed backup

Deleting a backup is now its own queue operation that closing the window waits for, and the App's one delete call removes only an archive the listing of that game holds.

## Performance

- Tasks: 1 of 1. Commits: 2. About 10 minutes.

## Commits

| Hash | Subject |
|------|---------|
| 999da6e | test(08-11): failing tests for the Delete operation and a delete that only takes a listed backup |
| c2c44b6 | feat(08-11): delete only a listed backup of a game, and wait for a Delete when closing |

## TDD Gate Compliance

- Red (999da6e): the build passed and 17 tests failed on assertions (16 in `DeleteBackupFlowTests`, the Delete running row of `CloseFlowTests`). The stub of `DeleteArchiveAsync` answered success and deleted nothing.
- Green (c2c44b6): no test changed.

## What is refused

`DeleteArchiveAsync` deletes nothing when the game is not in the catalog (`ArchiveNotFound`), the backup folder cannot be worked out (the resolver's error), the archive folder cannot be listed (`ArchiveUnreadable`) or the path is not listed (`ArchiveNotFound`). Tested paths that are not listed: another game's archive, `..` into another game's folder, beside the backup folder, beside or below the game folders, a file that is not a zip, the game folder, a relative path, blank, and forward slashes.

A listed path in another case is accepted. **Forward slashes are refused:** `WindowsPathComparer` ignores case only and does not treat the two separators as one, so the dispatch note that called this the same file does not hold. The caller has to pass `StoredArchive.FullPath` from the listing, as the plan of 08-12 does.

## Switches and tables over OperationKind

| Place | Delete case | Why |
|-------|-------------|-----|
| `CloseFlow.Decide` | added | waits, asks nothing |
| `CloseFlow.Question` | none | never reached for a Delete |
| `CloseFlow.Decide`, final step | none | the notice has the words of a restore; only `RestoreActions` calls `EnterFinishing`, so a Delete does not get there |
| `CloseFlowTests.Expected` | added | written-out table |
| `CommandGate` (start and cancel), `CommandGateTests` | none | a Delete is any non-sweep kind |
| `QueueBridge` log lines | none | the line carries the kind's own name, level Info |
| `VerdictBandViewModel` running band and `RunProgress` | none | no band for a Delete; the verdict stays. A shown result of a bulk run ends, as after any operation |
| `RowListViewModel.ApplyOperation` | none | no activity text on a row |
| Status bar, progress | none | they do not read the kind, and a delete reports no progress |

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Plan filter, App: Passed 170, Failed 0. Plan filter, Core: Passed 85, Failed 0.
- Full App suite in two halves: views 199 passed; rest 1032 passed, 8 skipped, 0 failed. The skips are in `WindowsPathCanonicalizerContractTests` and `LayoutWindowsFixtureTests`, which this plan does not touch.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "OperationKind.Delete"`: 1 in `CloseFlow.cs`, 1 in `CloseFlowTests.cs`.
- Not run: the rest of the Core tests and the two acceptance suites.
- No real-app check, as the plan says: nothing in the window changes.

## Deviations from Plan

**1. Two refusals have their own error.** The plan says the call returns `ArchiveNotFound` when the path is not listed. An unreadable archive folder and an unresolvable backup folder return `ArchiveUnreadable` and the resolver's error instead, because "not found" would claim something nobody looked at.

`FakeEngine.Deleted` records every delete that was asked for, also one that `DeleteResult` fails.

## Open

- The refusal while a restore journal of the game is open (D-02) is not in this call. Owner: 08-12.
- A game folder under the backup root that is itself a link is listed through the link, and a delete removes the listed file behind it. Not tested.

## Known Stubs

None.

## Self-Check: PASSED

999da6e and c2c44b6 are ancestors of HEAD; `DeleteBackupFlowTests.cs` exists.
