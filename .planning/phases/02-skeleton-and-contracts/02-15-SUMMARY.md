---
phase: 02-skeleton-and-contracts
plan: 15
subsystem: testing
tags: [dotnet, xunit-v3, acceptance-suite, linux-leg, skip-gate, platform-capabilities]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "plan 02-01 tracer: V2Driver, Pending.Op, PathsContract_V2, the _V2 skip-gate rules, scripts/test-linux-leg.ps1, the windows-paths vocabulary entry"
provides:
  - "Seven <Contract>_V2 classes, so all eight acceptance contracts run against V2Driver"
  - "Infrastructure/ContractCompleteness: one FindProblems(contracts, candidates, suffix) and ContractsOf shared by the _V1 and _V2 guards"
  - "ContractCompletenessV2Tests proving one _V2 subclass per contract"
  - "Capabilities.WindowsOnly and Capabilities.WindowsPaths skip reasons"
  - "A Linux leg of the whole Acceptance project with zero failed results"
affects: [02-13, 02-07, phase-3, phase-4, phase-5]

actuals:
  tokens: 5900
  tasks: 2
  commits: 2
plan_head_before: 02682b331832ed3cc1413595fd388c238f2d7a46
plan_head_after: 07ed5bf97884265ed8679c2862d034c3ca2994ef

tech-stack:
  added: []
  patterns:
    - "A completeness guard is one method with the engine suffix as a parameter; each engine project only supplies the candidate set"
    - "Capabilities.WindowsOnly(capability, detail) is the first statement of a test whose subject exists only on Windows; the skip runs before any arrange step"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/V2/CatalogContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/BackupContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/BackupLayoutContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/StatusContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/ScanContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/RestoreContract_V2.cs
    - tests/SavegameBunker.Acceptance/V2/RobustnessContract_V2.cs
    - tests/SavegameBunker.Acceptance/Infrastructure/ContractCompleteness.cs
    - tests/SavegameBunker.Acceptance/InfrastructureTests/ContractCompletenessV2Tests.cs
  modified:
    - tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs
    - tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs
    - tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs
    - tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs
    - tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs

key-decisions:
  - "Only Paths tests that fail on Linux get windows-paths; tests whose backslash literal is incidental and whose assertion holds on any host stay live (BHV-PATHS-005, 007, 008, 009, 010)"
  - "The drive-letter and UNC theories BHV-PATHS-027 and 028 are not pre-skipped: they are pending today, and plan 02-07's portable Windows path comparer may make them pass on Linux"

requirements-completed: [ARCH-06, CONT-12]

coverage:
  - id: D1
    description: "All eight acceptance contracts run against V2Driver on Windows with zero failed results; unbuilt operations are pending skips the gate accepts"
    requirement: CONT-12
    verification:
      - kind: integration
        ref: "dotnet test tests/SavegameBunker.Acceptance -c Release (Windows: 87 passed, 328 skipped, 0 failed) plus scripts/check-test-skips.ps1 -MinV1Results 1 -MinV2Results 1"
        status: pass
    human_judgment: false
  - id: D2
    description: "One shared FindProblems proves exactly one _V1 and one _V2 subclass per contract"
    requirement: CONT-12
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Acceptance/InfrastructureTests/ContractCompletenessV2Tests.cs#Every_real_contract_has_exactly_one_v2_subclass_and_a_test; tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs (7 tests, Windows: V1 348 passed, 0 failed)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The full Acceptance project runs in the Linux SDK container with zero failed results; windows-paths skips cover only the Windows-literal Paths tests and the three Windows-only self-tests carry deny-acl / file-lock skips"
    requirement: ARCH-06
    verification:
      - kind: integration
        ref: "pwsh scripts/test-linux-leg.ps1 -ResultsDir TestResults/02-15-linux -Projects tests/SavegameBunker.Acceptance (68 passed, 347 skipped, 0 failed, gate green)"
        status: pass
      - kind: other
        ref: "grep -c 'platform: windows-paths' TestResults/02-15-win/acc.trx prints 0 (Windows skips none)"
        status: pass
    human_judgment: false

duration: 5 min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 15: Every contract runs against V2, green on Linux Summary

**Seven new `_V2` classes, one `FindProblems(contracts, candidates, suffix)` shared by the `_V1` and `_V2` completeness guards, and `Capabilities.WindowsPaths`/`WindowsOnly` skips that take the whole Acceptance project to 0 failed results on Linux (68 passed, 347 skipped) and on Windows (87 passed, 328 skipped).**

## Performance

- **Duration:** about 5 min (2026-12-10T05:01:39Z to about 05:07Z)
- **Tasks:** 2 (tracer + auto)
- **Files:** 9 created, 5 modified

## Accomplishments

- All eight contracts have exactly one `<Contract>_V2` subclass; each is `public sealed`, `IsLegacy => false`, `CreateDriver() => new V2Driver()`. No driver member needed a fix: every unbuilt operation already called `Pending.Op`.
- `ContractCompleteness.FindProblems` replaces the copy inside `ContractCompletenessTests`. The V1 guard keeps all seven tests and every assertion text, and passes `"_V1"`; `ContractCompletenessV2Tests` passes `"_V2"` over the Acceptance assembly.
- Linux leg, first run: 14 failures (11 Paths results from 9 tests, plus the 3 Phase-1 self-tests, as RESEARCH predicted). After classification: 0 failed, gate green.
- Windows: no result skips with `windows-paths`, none fails; `lint-wiki` reports 0 errors.

## Task Commits

1. **Task 1 (tracer): seven _V2 classes and the shared guard** - `29333a6` (test)
2. **Task 2: Linux classification** - `07ed5bf` (test)

Tracer gate: the Task 1 verify chain was re-run end to end after the commit's content was final (Windows 87 passed / 0 failed, V1 348 passed / 0 failed, gate green with both floors) before Task 2 started.

## Windows-literal Paths tests that skip on non-Windows

Each carries `if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);` as its first statement, before the driver is created. The literal that makes it Windows-only:

| Behavior | Test | Literal |
|----------|------|---------|
| BHV-PATHS-001 | `Forward_and_back_slashes_resolve_identically` | template `%APPDATA%\EldenRing\saves` compared with the `/` form; `\` is no separator on Linux |
| BHV-PATHS-002 | `Resolves_documents_pseudo_variable` | template `%DOCUMENTS%\The Witcher 3`, expectation joined with the host separator |
| BHV-PATHS-003 | `Resolves_savedgames_pseudo_variable` | template `%SAVEDGAMES%\MyGame` |
| BHV-PATHS-004 | `Forward_and_back_slashes_resolve_identically_for_savedgames` | template `%SAVEDGAMES%\MyGame` compared with the `/` form |
| BHV-PATHS-006 | `Resolves_standard_environment_variables` | template `%APPDATA%\StardewValley\Saves` |
| BHV-PATHS-012 | `Absolute_template_ignores_the_base_directory` | `E:/SavegameBunkerBackups`, base `C:\somewhere\else`, expectation `E:\SavegameBunkerBackups` |
| BHV-PATHS-019 | `ToTemplate_path_outside_every_known_root_returns_an_absolute_path_with_forward_slashes` | `D:\SomeGame\saves` |
| BHV-PATHS-020 | `ToTemplate_keeps_a_drive_root_a_root` | `E:\` and `E:/` |
| BHV-PATHS-029 | `Normalize_keeps_a_drive_root_and_trims_any_other_trailing_separator` (3 cases) | `E:\`, `E:\Saves\`, `E:/Saves` |

The three self-tests: `A_generator_that_changes_a_folder_by_path_refuses_one_outside_a_temp_root` (`WindowsOnly("deny-acl", ...)`, it threw `PlatformNotSupportedException: Deny ACEs are only built on Windows`), `WriterOpenFile_refuses_a_reader_that_shares_only_read_as_v1_does_and_admits_one_that_shares_writes` and `Dispose_records_a_held_file_as_a_leftover_instead_of_throwing` (`WindowsOnly("file-lock", "Windows share-mode semantics")`).

No other file needed a skip. No assertion was weakened or deleted. Every host-neutral Paths test (BHV-PATHS-011, 013 to 018, 021 to 026, and the BHV-IDS theories) stays live; BHV-PATHS-011, the tracer test, passes on Linux.

## Deviations from Plan

**1. [Interpretation] Windows-literal set limited to tests that fail on Linux**
- **Found during:** Task 2
- **Issue:** Truth 3 says "every Windows-literal test skips"; RESEARCH's rule of thumb counts any backslash literal. BHV-PATHS-005, 007, 008, 009 and 010 spell a template with `\` but assert a failure kind, a `Subject` or an `EndsWith`, which holds on any host, and they passed on Linux. Task 2's action says "classify every failed result" and the prohibition forbids a windows-paths skip on a host-neutral test.
- **Fix:** left those five live. Skipping them would remove real Linux coverage and give the Linux leg nothing to catch if Core regressed on them. BHV-PATHS-027 and 028 (drive letters and UNC in every case) are pending on V2 today and were also left alone: plan 02-07 supplies a portable Windows path comparer, so whether they need a skip is decided when they go live.
- **Files modified:** none (a non-change). If a stricter reading is wanted, adding the skip to those tests is a one-line change each.

**2. [Rule 3 - Blocking] Stale plan commit ledger**
- **Found during:** start
- **Issue:** `.git/gsd-plan-head-before-02-15` already existed (written 2026-11-19 for an earlier plan numbering) and held `46da5eb`, so `rev-list ..HEAD` would have measured an unrelated range.
- **Fix:** overwrote it with the real base `02682b3` before the first commit. `commits: 2` is measured from that base.

**Total deviations:** 1 interpretation, 1 blocking (ledger). **Impact:** none on the delivered behaviour.

## Issues Encountered

- `lint-wiki` prints one warning (`docs/wiki/invariants/no-registry.md` has an empty `verified_by` list); it predates this plan and touches no file here.
- git prints "LF will be replaced by CRLF" for the new files; expected with `core.autocrlf`.

## Known Stubs

None added. The `_V2` classes run unbuilt operations through the existing `Pending.Op` members, which plan 02-01 already documented.

## Threat Flags

None. T-02-39 is mitigated: each skip is the first statement of a test whose literals are Windows path syntax or whose subject is a Windows-only facility, the Windows run shows 0 `windows-paths` skips, and the table above lists each test with its literal.

## Self-Check: PASSED

- All nine created files exist; both commits `29333a6` and `07ed5bf` are ancestors of HEAD.
- Acceptance criteria: 8 `*Contract_V2.cs` files; `string suffix` present in `ContractCompleteness.cs`; the V1 copy of `FindProblems` is gone (count 0); Windows `acc.trx` has 0 Failed and 0 `windows-paths`; Linux TRX has 0 Failed and 22 `platform: windows-paths` lines.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
