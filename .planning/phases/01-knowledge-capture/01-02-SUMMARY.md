---
phase: 01-knowledge-capture
plan: 02
subsystem: testing
tags: [xunit, acceptance-suite, driver-interfaces, v1-adapter, reflection-guard]

requires:
  - phase: 01-knowledge-capture
    provides: "01-01 tracer part 1: IPathsDriver, IEngineDriver tracer version, V1Driver core, AcceptanceContract"
  - phase: 01-knowledge-capture
    provides: "01-22 skip gate with the closed vocabulary (decision: prefix produced here)"
provides:
  - "Five slice interfaces (Catalog, Backup, Status, Scan, Restore) with engine-neutral records, all in the test project"
  - "Composite IEngineDriver with Kind, Folders and NextBackupMomentAsync"
  - "V1Driver.LoadGameAsync and V1GameContext shared by the slice partials, plus five slice partial files that throw NotImplementedException naming the owning plan"
  - "DecisionSkipReason.For, used by AcceptanceContract.InitializeAsync"
  - "V1MessageMap.Map, MessageRule<TCode> and UnmappedV1MessageException (fail-closed known-message engine, KNOW-05)"
  - "ContractCompletenessTests: every contract has exactly one _V1 subclass and a test"
affects: [01-08, 01-09, 01-10, 01-11, 01-13, 01-14, 01-15, 01-16, 01-20]

actuals:
  tokens: 10200
  tasks: 3
  commits: 4
plan_head_before: 4f683fc4d51a3dec4789f54d23acae3fde8c0dff
plan_head_after: 0c99939812bd0017976141a3327f3a3043511426

tech-stack:
  added: []
  patterns:
    - "Interface-first: neutral slice interfaces and records fixed before the parallel port plans"
    - "Slice partial files of V1Driver, one per port plan, so parallel plans never edit the same file"
    - "Fail-closed message map: empty, unknown, case-variant and ambiguous v1 text all throw"
    - "Completeness guard is a pure FindProblems function tested with internal sample types, plus one run over the real assemblies"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/Driver/CommonRecords.cs
    - tests/SavegameBunker.Acceptance/Driver/ICatalogDriver.cs
    - tests/SavegameBunker.Acceptance/Driver/IBackupDriver.cs
    - tests/SavegameBunker.Acceptance/Driver/IStatusDriver.cs
    - tests/SavegameBunker.Acceptance/Driver/IScanDriver.cs
    - tests/SavegameBunker.Acceptance/Driver/IRestoreDriver.cs
    - tests/SavegameBunker.Acceptance/Infrastructure/DecisionSkipReason.cs
    - tests/SavegameBunker.Acceptance/InfrastructureTests/DecisionSkipReasonTests.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Catalog.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Backup.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Status.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Scan.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Restore.cs
    - tests/SavegameBunker.Acceptance.V1/V1MessageMap.cs
    - tests/SavegameBunker.Acceptance.V1/V1MessageMapTests.cs
    - tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs
  modified:
    - tests/SavegameBunker.Acceptance/Driver/IEngineDriver.cs
    - tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.cs

key-decisions:
  - "The completeness guard's rule logic is a pure internal FindProblems(contracts, candidates) so the three failure shapes are tested with internal sample types xUnit never discovers; the real contracts are checked by one more test"
  - "V1MessageMap patterns are wrapped in \\A(?:...)\\z with CultureInvariant and Singleline, no IgnoreCase; rules matching the same text twice throw with MatchCount 2"
  - "V1Driver.Folders is built once at construction from the same sources v1 reads (Documents is null when the shell returns an empty string)"

requirements-completed: [KNOW-03, KNOW-04, KNOW-05]

coverage:
  - id: D1
    description: "IEngineDriver composes the six slice interfaces plus Kind, Folders and NextBackupMomentAsync; V1Driver implements it and the tracer test still passes"
    requirement: "KNOW-04"
    verification:
      - kind: integration
        ref: "dotnet build tests/SavegameBunker.Acceptance.V1 -c Release -warnaserror (0 warnings); dotnet test tests/SavegameBunker.Acceptance.V1 -c Release (16 passed incl. PathsContract_V1)"
        status: pass
    human_judgment: false
  - id: D2
    description: "RestoreAsync takes a confirmation callback; BackupOutcome and RestoreOutcome carry warning lists and RestoreOutcome carries the prompts, so a declined operation and a no-op never look alike"
    requirement: "KNOW-03"
    verification:
      - kind: other
        ref: "grep 'Func<PromptInfo, bool> confirm' IRestoreDriver.cs = 1; grep 'IReadOnlyList<BackupWarning> Warnings' IBackupDriver.cs = 1; dotnet build tests/SavegameBunker.Acceptance -c Release -warnaserror"
        status: pass
    human_judgment: false
  - id: D3
    description: "ContractCompletenessTests fails for a contract with no, two or a misnamed _V1 subclass or no test method"
    requirement: "KNOW-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs#A_contract_without_a_v1_subclass_is_reported, A_contract_with_two_subclasses_is_reported, A_contract_without_a_test_method_is_reported"
        status: pass
    human_judgment: false
  - id: D4
    description: "DecisionSkipReason.For gives decision:OD13,OD15 for either order, sorts by number, de-duplicates and rejects an empty list"
    requirement: "KNOW-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Acceptance/InfrastructureTests/DecisionSkipReasonTests.cs (6 passed)"
        status: pass
    human_judgment: false
  - id: D5
    description: "V1MessageMap.Map throws UnmappedV1MessageException for null, empty, unknown, case-variant, partial-pattern and doubly matched text"
    requirement: "KNOW-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Acceptance.V1/V1MessageMapTests.cs (9 tests passed)"
        status: pass
    human_judgment: false

duration: 15min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 02: Driver surface, message map and completeness guard Summary

**Six engine-neutral slice interfaces and the composite IEngineDriver fixed in the test project, a V1Driver core with per-slice partial stubs, a fail-closed v1 message map, a deterministic decision skip reason and a completeness guard so no contract runs nowhere**

## Performance

- **Duration:** about 15 min (start time not captured; estimated from clock)
- **Completed:** 2026-12-08T08:25Z
- **Tasks:** 3
- **Files modified:** 19 (16 created, 3 modified)

## Accomplishments

- The whole neutral driver surface the wave 4-5 port plans build against now compiles warning-free: `ICatalogDriver`, `IBackupDriver`, `IStatusDriver`, `IScanDriver`, `IRestoreDriver`, `CommonRecords` and the composite `IEngineDriver`. No driver file names a v1 type (grep over `Driver/` reports 0 for every file), and no v1 type exists in the Acceptance project.
- `V1Driver` implements the full `IEngineDriver`. `Folders`, `NextBackupMomentAsync` and `LoadGameAsync` are real; the five slice partials throw `NotImplementedException` naming plans 01-09, 01-10, 01-11, 01-14 and 01-15. `PathsContract_V1` still passes.
- `V1MessageMap` is a fail-closed engine (KNOW-05): empty, null, unknown, case-variant, partially matching and ambiguous text all throw `UnmappedV1MessageException`, which carries the text and the match count.
- `DecisionSkipReason.For` replaces the inline logic in `AcceptanceContract`; ids sort by number (OD8 before OD13), duplicates collapse, empty input throws.
- `ContractCompletenessTests` checks the real assemblies and its own rule with internal sample types; it currently finds one contract (`PathsContract`) with one `PathsContract_V1`.

## Task Commits

1. **Task 1: Slice interfaces and neutral records** - `9ee3a64` (feat)
2. **Task 2: Composite IEngineDriver and the V1Driver core with slice stubs** - `e771abc` (feat)
3. **Task 3 RED: failing tests for skip reason, message map and completeness** - `3e3aeaf` (test)
4. **Task 3 GREEN: implementations and AcceptanceContract wiring** - `0c99939` (feat)

**Plan metadata:** committed separately (docs: complete plan)

## Files Created/Modified

- `tests/SavegameBunker.Acceptance/Driver/*.cs` - the six slice files and `IEngineDriver`
- `tests/SavegameBunker.Acceptance/Infrastructure/DecisionSkipReason.cs`, `InfrastructureTests/DecisionSkipReasonTests.cs`
- `tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs` - now calls `DecisionSkipReason.For`
- `tests/SavegameBunker.Acceptance.V1/V1Driver.cs` and `V1Driver.{Catalog,Backup,Status,Scan,Restore}.cs`
- `tests/SavegameBunker.Acceptance.V1/V1MessageMap.cs`, `V1MessageMapTests.cs`, `ContractCompletenessTests.cs`

## Decisions Made

- The completeness rule is a pure `FindProblems(contracts, candidates)` so each failure shape is exercised with internal sample types (internal so xUnit never discovers or runs them), and one extra test runs it over the real assemblies.
- A contract's only subclass must also be named `<Contract>_V1`, not only be unique; a differently named single subclass is reported.
- `V1MessageMap` wraps patterns as `\A(?:...)\z` so a pattern matching only part of a message does not count.

## Deviations from Plan

None - plan executed exactly as written.

TDD for Task 3 used throwing stubs in the real files for the RED commit so the test project kept compiling; the RED run showed 12 and 6 real failures before GREEN.

## Issues Encountered

- Git prints "LF will be replaced by CRLF" warnings on add; informational only.
- A formatter hook rewrote `ContractCompletenessTests.cs` after the first write; the file was re-read before the next edit.

## Known Stubs

The five `V1Driver.<Slice>.cs` members throw `NotImplementedException` by design. Each message names the plan that replaces it (Catalog 01-09, Backup 01-10, Scan 01-11, Restore 01-14, Status 01-15); no contract calls them before then, and the plan's goal (fix the driver surface) does not depend on them. They are not recorded in `.planning/WINDOWS.md` because the owning plans are scheduled in this same phase.

## Threat Flags

None. T-01-04 (mapping repudiation) is mitigated by the fail-closed `V1MessageMap` and its tests; T-01-05 (silent no-run contract) by `ContractCompletenessTests`. No new network, auth or file-access surface.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Port plans 01-09, 01-10, 01-11, 01-14 and 01-15 can implement a slice by editing only its own interface file, its own `V1Driver.<Slice>.cs` and its own contract plus `<Contract>_V1`; `ContractCompletenessTests` will fail until each contract has its `_V1` subclass.
- Rules for `V1MessageMap` belong in each slice partial; the engine is done.

## Self-Check: PASSED

- All 16 created files exist on disk; commits `9ee3a64`, `e771abc`, `3e3aeaf` and `0c99939` are ancestors of HEAD.
- Acceptance criteria re-run: `Func<PromptInfo, bool> confirm` 1, `IReadOnlyList<BackupWarning> Warnings` 1, v1 namespace grep 0 in all driver files, `IRestoreDriver` in `IEngineDriver.cs` 1, `LoadGameAsync` in `V1Driver.cs` 1, `class UnmappedV1MessageException` 1, `DecisionSkipReason.For` in `AcceptanceContract.cs` 1.
- Plan verification re-run: `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` 16 passed, 0 failed; `dotnet test tests/SavegameBunker.Acceptance --filter DecisionSkipReasonTests` 6 passed.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*
