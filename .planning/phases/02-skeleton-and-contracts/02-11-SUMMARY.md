---
phase: 02-skeleton-and-contracts
plan: 11
subsystem: core-contracts
tags: [outcomes, discriminated-union, restore-gate, snapshot, diff, facades, resx]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "OperationError, ErrorParametersAttribute, ResxCoverageTests, OperationProgress (02-05); GameId, ArchiveName, WindowsPathComparer (02-07)"
provides:
  - "GameOutcome base (private protected constructor) shared by EnsureBackupResult and RestoreOutcome"
  - "EnsureBackupResult: factory-only union of Created, Reused, Partial, NothingToProtect, Failed, Cancelled, read through Match with one function per case"
  - "RestoreGate.MayContinue: the one restore-continuation rule (OD13, OD20)"
  - "EnsureBackupOptions presets ForBackupButton, ForBackupAnyway, ForRestoreSafetyCopy (no partial archive)"
  - "ErrorCode.AllUnreadable and ErrorCode.SaveFilesUnreadable with App texts"
  - "Snapshot with IsProvablyEmpty, Presence, FileEntry, UnreadablePath, UnreadableReason"
  - "DiffLevel, DiffOptions, DiffResult, ModifiedFile and the Diff.Compare contract (body throws until BAK-09)"
  - "IBackupEngine.EnsureBackupAsync; IRestoreEngine.RestoreAsync with RestoreRequest, RestorePrompt and the RestoreOutcome union"
affects: [phase-3, phase-4, phase-5, phase-7, 02-12]

plan_head_before: 4a67112716af8a3309270bab43f035ba6f1f4dd2
plan_head_after: 2d04b03b4368b31e55e5582f7a3a284d13fd8000

actuals:
  tokens: 18900
  tasks: 3
  commits: 4

tech-stack:
  added: []
  patterns:
    - "A closed outcome union is an abstract class with a private protected constructor, sealed top-level cases with internal constructors, static factories on the base and an abstract Match<T> with one Func per case"
    - "A parameter named like a language keyword on a virtual member fails CA1716, so the Partial case's Match parameter is partialBackup"
    - "Reflection scans prove themselves with sample shapes that must be flagged, so a scan that matches nothing cannot pass silently"

key-files:
  created:
    - src/SavegameBunker.Core/Outcomes/GameOutcome.cs
    - src/SavegameBunker.Core/Backup/EnsureBackupResult.cs
    - src/SavegameBunker.Core/Backup/Snapshot.cs
    - src/SavegameBunker.Core/Backup/Diff.cs
    - src/SavegameBunker.Core/Backup/IBackupEngine.cs
    - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
    - tests/SavegameBunker.Core.Tests/Contracts/EnsureBackupResultTests.cs
    - tests/SavegameBunker.Core.Tests/Contracts/SnapshotTests.cs
    - tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs
  modified:
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs

key-decisions:
  - "Match is the exhaustive form for outcome unions; a switch over a class hierarchy cannot be proven exhaustive (corrects ARCHITECTURE 5.2)"
  - "EnsureBackupResult.Partial refuses an empty unreadable list: a partial archive that skipped nothing would be a complete one"
  - "Snapshot.Create also refuses a Missing snapshot that carries empty directories, not only files or unreadable entries"
  - "RestoreAsync's confirm callback is the queue's confirmation (OperationContext.AwaitConfirmationAsync, plan 02-12); RestorePlan is deferred to phase 5 as an extension of RestoreRequest"

requirements-completed: [CONT-10]

coverage:
  - id: D1
    description: "A safety copy that is Partial, Failed (including AllUnreadable and SaveFilesUnreadable) or Cancelled stops the restore, and Created, Reused and NothingToProtect let it continue, decided in one gate through an exhaustive Match"
    requirement: CONT-10
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Contracts/EnsureBackupResultTests.cs (19 tests, gate truth table over all six cases); dotnet test tests/SavegameBunker.App.Tests --filter ResxCoverageTests: 8 passed"
        status: pass
    human_judgment: false
  - id: D2
    description: "Snapshot is a validated value whose IsProvablyEmpty is true only for a missing folder or a fully read folder with no file, never over unreadable data; Diff's signature and contract are fixed for BAK-09"
    requirement: CONT-10
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Contracts/SnapshotTests.cs (14 tests); red run showed 7 of 11 failing before the implementation"
        status: pass
    human_judgment: false
  - id: D3
    description: "The backup and restore facades are declared with factory-only, exhaustively matched outcomes; no outcome case is publicly constructible and IRestoreEngine has no delete member"
    requirement: CONT-10
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs (5 tests) with OutcomeShapeTests; dotnet build SavegameBunker.sln -c Release: 0 warnings, 0 errors"
        status: pass
    human_judgment: false
  - id: D4
    description: "The case lists, the gate rows and the partial-archive choice (A8, OD20) are the right contract for phases 4, 5 and 7"
    verification: []
    human_judgment: true
    rationale: "No test can say whether six cases and one preset-based partial switch are the right design; this plan is in the cross-AI review scope (ROADMAP) and the owner's review decides."

duration: 14min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 11: Outcome, Snapshot and facade contracts Summary

**EnsureBackupResult and RestoreOutcome are factory-only closed unions read through Match, RestoreGate is the single restore-continuation rule, Snapshot refuses to call unreadable data empty, and Diff, IBackupEngine and IRestoreEngine are fixed as contracts for phases 4, 5 and 7.**

## Performance

- **Duration:** about 14 min (approximate: the start time was not captured before the first read; end 10:40 UTC, 2026-12-10)
- **Tasks:** 3 (tracer, TDD task, facade task)
- **Files:** 12 changed in the four task commits (9 created, 3 modified)

## Accomplishments

- `GameOutcome` has a `private protected` constructor, so only Core can derive from it. `EnsureBackupResult` (six cases) and `RestoreOutcome` (five cases) are abstract classes with static factories, internal case constructors and an abstract `Match<T>` taking one function per case; the factories refuse a null archive or error and a `Partial` that skipped nothing.
- `RestoreGate.MayContinue` is implemented through `Match`: Created, Reused and NothingToProtect continue; Partial, Failed (including `AllUnreadable` and `SaveFilesUnreadable`) and Cancelled stop. A new case cannot be added without choosing a side.
- `EnsureBackupOptions` carries `AllowReuse` and `AllowPartial` with three named presets; `ForRestoreSafetyCopy` disallows a partial archive (OD20).
- `ErrorCode.AllUnreadable` (`saveFolder`) and `SaveFilesUnreadable` (`path`) have `[ErrorParameters]`, resx texts and designer properties, so `ResxCoverageTests` stays green.
- `Snapshot.Create` copies its lists and rejects a Missing snapshot that has files, empty directories or unreadable entries, and two files whose paths are equal under `WindowsPathComparer`. `IsProvablyEmpty` is `Presence == Missing || (no files && no unreadable)`.
- `Diff.cs` fixes `DiffLevel`, `DiffOptions` (`ContentExact`, `LegacyMetadata` with the 2-second tolerance), `ModifiedFile`, `DiffResult.IsEqual` and the documented `Diff.Compare` contract; its body throws `NotImplementedException("Diff.Compare is implemented by BAK-09 in phase 4")`.
- `IBackupEngine.EnsureBackupAsync` and `IRestoreEngine.RestoreAsync(request, confirm, progress, ct)` are declared. The `RestoreAsync` doc states that the queue body passes a delegate that routes through `OperationContext.AwaitConfirmationAsync` (plan 02-12) and that `RestorePlan` arrives in phase 5 as an extension of `RestoreRequest` (review 02-11). `IRestoreEngine` has exactly one member.
- Tests: Core.Tests grew from 399 to 437 passing (38 new: 19 EnsureBackupResult, 14 Snapshot and Diff contract, 5 OutcomeFactory). The full solution passes: Acceptance 148, App.Tests 110, Acceptance.V1 348, Core.Tests 437, 0 failures, 0 build warnings. `lint-wiki.ps1`: 0 errors, 0 warnings.

## Task Commits

1. **Task 1: GameOutcome, EnsureBackupResult with Match, RestoreGate, the two codes and their texts (tracer)** - `6c88569` (feat)
2. **Task 2 RED: Snapshot emptiness and validation cases** - `1c5d45b` (test; 7 of 11 failed against the skeleton)
3. **Task 2 GREEN: Snapshot validation, IsProvablyEmpty, Diff contract** - `f457fff` (feat)
4. **Task 3: facades, RestoreOutcome union, factory-only guard** - `2d04b03` (feat)

Tracer gate (Task 1): auto mode is off and `<verify>` is automated-only, so both verify commands (the filtered Core test run and `ResxCoverageTests`) passed end to end before Task 2; tracer verified end-to-end, expanding.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] CA1716 on a parameter named `partial`**
- **Found during:** Task 1 build
- **Issue:** `Match<T>` had a parameter `partial`, a reserved word in other languages; on a virtual member the analyzer fails the build under warnings-as-errors.
- **Fix:** the parameter is `partialBackup` on every override and in `RestoreGate` and the tests; the other five names are unchanged.
- **Files modified:** `src/SavegameBunker.Core/Backup/EnsureBackupResult.cs`, `tests/SavegameBunker.Core.Tests/Contracts/EnsureBackupResultTests.cs`
- **Committed in:** `6c88569`

**2. [Rule 3 - Blocking] CA1812 and CA1852 on the guard's sample shapes**
- **Found during:** Task 3 build
- **Issue:** the sample classes that prove the reflection scans find a violation (a public constructor, an unsealed case) were reported as never instantiated and as sealable.
- **Fix:** the test constructs the samples through `GC.KeepAlive`, and `SampleCaseB` has a sealed subtype, so no suppression was added.
- **Files modified:** `tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs`
- **Committed in:** `2d04b03`

### Plan interpretations

- `Snapshot.cs` was first committed in Task 1 with only `UnreadableReason` and `UnreadablePath`, as the plan says. For the Task 2 red step the skeleton (types plus a Create without validation and an `IsProvablyEmpty` that is always false) was committed with the failing tests, so the build stayed green while the tests failed.
- `Partial` refuses an empty unreadable list and `Snapshot.Create` refuses empty directories on a Missing snapshot. Both are small validity rules beyond the plan's list, in line with "a fake engine cannot fabricate an invalid case".
- Three extra Diff-contract facts sit in `SnapshotTests.cs` (the plan names no Diff test file): `DiffResult.IsEqual`, the two presets, and the BAK-09 `NotImplementedException`.
- `.planning/WINDOWS.md` does not exist, so the ledger entry for the `Diff.Compare` stub below was skipped (best effort by contract).
- The `.git/gsd-plan-head-before-02-11` ledger held a stale value (`987b131`) and was overwritten with the real pre-plan HEAD `4a67112` before the first commit.
- The Task 3 `Match` check treats "concrete cases" as the concrete types deriving from the union anywhere in Core, so a case added in another file is covered without editing the test.

---

**Total deviations:** 2 auto-fixed (both Rule 3) plus 6 interpretations. **Impact on plan:** none on scope or behaviour; every must-have truth is covered by a passing test.

## Issues Encountered

- Git prints LF-to-CRLF warnings for the new files; they follow `.gitattributes` and are not content changes.
- Untracked `.planning/phases/06-design/*` belongs to another workstream and was left alone.

## Known Stubs

- `src/SavegameBunker.Core/Backup/Diff.cs` (`Diff.Compare`): the body throws `NotImplementedException`. Intentional: the plan fixes the contract in phase 2 and BAK-09 implements it in phase 4. Nothing calls it yet.

## Threat Flags

None. T-02-32 (outcome spoofing) is mitigated by the `private protected` base constructors, internal case constructors and `OutcomeFactoryTests`; T-02-33 (restore gate) by the single `RestoreGate` over the exhaustive `Match`, tested over all six cases; no package was added (T-02-SC).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- CONT-10 is complete: this was the only plan declaring it.
- Plan 02-12 creates `OperationContext.AwaitConfirmationAsync` and the queue observer that reports `GameOutcome`; the `RestoreAsync` doc names that method in prose only, so no `cref` waits on it.
- Phase 4 implements `IBackupEngine` and `Diff.Compare` (BAK-09) and decides `Failed(AllUnreadable)` versus a partial archive from `Snapshot`; phase 5 implements `IRestoreEngine` and extends `RestoreRequest` with the plan.
- Open for the cross-AI review (scope in STATE.md): the six-case list, the gate rows and the `AllowPartial` field against a method per caller (A8).

## Self-Check: PASSED

- Files: all 9 created and 3 modified paths exist on disk and appear in the commits.
- Commits: `6c88569`, `1c5d45b`, `f457fff` and `2d04b03` are ancestors of HEAD; `git rev-list --count 4a67112..HEAD` printed 4 before this SUMMARY.
- Acceptance criteria re-run: `Match<T>` 7 lines in `EnsureBackupResult.cs`; the two error keys 2 lines in `Strings.resx`; `IsProvablyEmpty` 2 lines in `Snapshot.cs`; `BAK-09` 3 lines in `Diff.cs`; the confirm delegate type 1 line in `IRestoreEngine.cs`; `EnsureBackupAsync` 1 line in `IBackupEngine.cs`.
- Plan verification re-run: solution build 0 warnings and 0 errors; EnsureBackupResult, Snapshot, OutcomeFactory and OutcomeShape tests green; ResxCoverageTests 8 passed; full solution test run green.
