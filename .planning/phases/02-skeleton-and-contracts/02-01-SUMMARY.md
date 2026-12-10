---
phase: 02-skeleton-and-contracts
plan: 01
subsystem: testing
tags: [dotnet, xunit-v3, acceptance-suite, skip-gate, powershell, docker, tracer]

requires:
  - phase: 01-acceptance-suite
    provides: neutral IEngineDriver contracts, the v1 driver, scripts/check-test-skips.ps1 and its self-test harness
provides:
  - SavegameBunker.Core project (net10.0) with EngineServices.Create, PathResolver, Result/OperationError/ErrorCode
  - V2Driver (one partial per slice), Pending.Op and PathsContract_V2 in the Acceptance project
  - Skip gate rules for the V2 driver (pending only in _V2 classes, -MinV2Results floor)
  - scripts/test-linux-leg.ps1 (local Linux leg in the SDK container)
affects: [02-02, 02-03, 02-07, 02-12, 02-14, 02-15, phase-3, phase-4, phase-5]

actuals:
  tokens: 14000
  tasks: 2
  commits: 2
plan_head_before: 1ebe7fc1dbad5f7b29a961198793a89a664ae144
plan_head_after: 9bed5275826ae6b192144d8a429030fdc9f5b653

tech-stack:
  added: []
  patterns:
    - "Pending.Op(Slice, nameof(member)) is the only way V2Driver reports an unbuilt operation"
    - "One wiring function, EngineServices.Create, shared by App, V2Driver and Core tests"
    - "Core returns Result<T> with an ErrorCode; the driver maps codes to the acceptance vocabulary"
    - "Linux leg runs on a copy of the tree inside the container, never on the mounted tree"

key-files:
  created:
    - src/SavegameBunker.Core/SavegameBunker.Core.csproj
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Paths/KnownFolderValues.cs
    - src/SavegameBunker.Core/Paths/PathResolver.cs
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.Core/Outcomes/OperationError.cs
    - src/SavegameBunker.Core/Outcomes/Result.cs
    - tests/SavegameBunker.Acceptance/V2/Pending.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Paths.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Status.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Scan.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs
    - tests/SavegameBunker.Acceptance/V2/PathsContract_V2.cs
    - scripts/test-linux-leg.ps1
    - scripts/fixtures/check-test-skips/bad-pending-over-allowance/allowance.json
    - scripts/fixtures/check-test-skips/bad-pending-in-v1-class/
    - scripts/fixtures/check-test-skips/bad-v2-below-minimum/
    - scripts/fixtures/check-test-skips/good-v2-minimum/
  modified:
    - SavegameBunker.sln
    - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj
    - scripts/check-test-skips.ps1
    - scripts/test-vocabulary.psd1
    - scripts/skip-allowance.json
    - scripts/fixtures/check-test-skips/good-pending-allowed-slice/results/sample.trx
    - scripts/fixtures/check-test-skips/bad-pending-over-allowance/case.psd1

key-decisions:
  - "PathResolver keeps v1's Path.IsPathRooted check (not IsPathFullyQualified) so host path semantics stay exactly as v1; Linux is no oracle for Windows syntax"
  - "Core's PathResolver carries private Normalize/IsSameOrInside copies until plan 02-07 supplies the shared Windows path comparer"
  - "Resolve catches only ArgumentException, NotSupportedException, PathTooLongException and IOException, not every Exception"
  - "The Linux-leg tar copy also excludes .vs, because locked Visual Studio index files made tar print permission errors"

patterns-established:
  - "Pending skip format: pending: slice=<Slice> op=<Operation>, legal only in classes ending _V2 and only for slices in scripts/skip-allowance.json"
  - "Gate self-test fixtures come as a failing case plus a passing control, so a failure proves the rule and not a malformed fixture"

requirements-completed: [ARCH-06, ARCH-07, CONT-12]

coverage:
  - id: D1
    description: "BHV-PATHS-011 passes through V2Driver, EngineServices.Create and Core PathResolver on Windows and in the Linux SDK container"
    requirement: ARCH-06
    verification:
      - kind: integration
        ref: "dotnet test tests/SavegameBunker.Acceptance --filter FullyQualifiedName~PathsContract_V2 (31 passed, 50 pending)"
        status: pass
      - kind: integration
        ref: "pwsh scripts/test-linux-leg.ps1 -ResultsDir TestResults/02-01-linux -Projects tests/SavegameBunker.Acceptance -Filter PathsContract_V2.Relative_template_resolves_against_the_base_directory"
        status: pass
    human_judgment: false
  - id: D2
    description: "Skip gate rejects a pending skip outside _V2 classes and a run with too few _V2 results; the new fixtures prove both fail closed"
    requirement: ARCH-06
    verification:
      - kind: unit
        ref: "pwsh scripts/test-scripts.ps1 (67 passed; 23 check-test-skips cases)"
        status: pass
    human_judgment: false
  - id: D3
    description: "PathResolver resolves from injected KnownFolderValues only; no process-environment access in Core"
    requirement: ARCH-07
    verification:
      - kind: other
        ref: "grep -v '^\\s*//' src/SavegameBunker.Core/Paths/PathResolver.cs | grep -c 'Environment\\.' prints 0"
        status: pass
    human_judgment: false

duration: 70min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 01: Tracer skeleton Summary

**BHV-PATHS-011 now runs end to end through V2Driver, EngineServices.Create and a new net10.0 Core PathResolver, on Windows and in the Linux SDK container, behind a skip gate that fails closed on pending skips outside `_V2` classes and on missing `_V2` results.**

## Performance

- **Duration:** about 70 min, including an interruption for a usage limit
- **Started:** 2026-12-10 (not recorded to the second, the run was resumed)
- **Completed:** 2026-12-10
- **Tasks:** 2
- **Files modified:** 7 modified, 21 created (33 listed in the plan, 11 of them gate fixtures)

## Accomplishments

- `SavegameBunker.Core` exists (no package, no Windows API, `InvariantGlobalization=false`) with `EngineServices.Create(KnownFolderValues)`, an instance `PathResolver` (`Resolve` returns `Result<string>`, `ToTemplate` keeps v1's longest-root rule) and the `Result`/`OperationError`/`ErrorCode` primitives. No `out` parameters.
- Acceptance references Core only (never the App), so it builds and runs on Linux. `V2Driver` implements every `IEngineDriver` member; the Paths members that Core backs are live, the rest call `Pending.Op`.
- `PathsContract_V2` on Windows: 31 passed, 50 pending skips, gate green. In the Linux container the BHV-PATHS-011 test passes and the gate accepts the TRX with `-MinV2Results 1`.
- Gate gains the `_V2`-only pending rule, `-MinV2Results`, a `_V2` row in the step summary, the `windows-paths` capability and a six-slice allowance. Three new fixtures (two failing, one control) bring the skip-gate self-tests to 23 cases, 67 script self-tests in total, all passing.

## Task Commits

1. **Task 1: End-to-end tracer (contract to Core to TRX to gate, Windows and Linux)** - `2ed5011` (feat)
2. **Task 2: Gate fail-closed fixtures** - `9bed527` (test)

**Plan metadata:** committed separately after this file (docs: complete plan)

## Files Created/Modified

- `src/SavegameBunker.Core/**` - the tracer slice of Core (project, wiring function, path resolver, outcome primitives)
- `tests/SavegameBunker.Acceptance/V2/**` - `Pending`, `V2Driver` (seven partials), `PathsContract_V2`
- `scripts/check-test-skips.ps1`, `test-vocabulary.psd1`, `skip-allowance.json` - the V2 gate rules
- `scripts/test-linux-leg.ps1` - local Linux leg
- `scripts/fixtures/check-test-skips/` - two adjusted cases and three new ones

## Decisions Made

See `key-decisions`. In short: v1 path semantics are kept verbatim (`Path.IsPathRooted`), the shared Windows path comparer waits for plan 02-07, and the exception filter in `Resolve` is narrowed to the path-related types.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Tracked-file edits were lost mid-run and redone**
- **Found during:** resume after the usage-limit pause, before Task 1's commit
- **Issue:** `git status` showed only untracked files. The edits to `SavegameBunker.sln`, the Acceptance csproj, `check-test-skips.ps1`, `test-vocabulary.psd1`, `skip-allowance.json` and two fixtures had been reverted in the working tree, outside this agent (no stash existed, and the owner's `1ebe7fc` does not touch those files). The untracked files were intact.
- **Fix:** re-applied the six tracked changes exactly as before, re-ran build, script self-tests and the Windows stages, then committed.
- **Files modified:** the six tracked files above
- **Verification:** `dotnet build`, `scripts/test-scripts.ps1`, the full Task 1 verify chain
- **Committed in:** `2ed5011`

**2. [Rule 1 - Bug] Linux leg printed tar permission errors on `.vs`**
- **Found during:** Task 1, first Linux run
- **Issue:** locked Visual Studio index files under `.vs/` made `tar` print "Permission denied" for the copy into `/w`. The run still passed, but the log looked like a failure.
- **Fix:** added `--exclude=.vs` next to the plan's `.git`, `bin`, `obj`, `TestResults` exclusions.
- **Files modified:** `scripts/test-linux-leg.ps1`
- **Verification:** second Linux run is clean and passes

**3. [Plan wording] `IsPathFullyQualified` versus v1's `IsPathRooted`**
- The plan's read_first note names `IsPathFullyQualified`, but v1 uses `Path.IsPathRooted`, and the action says to keep v1's semantics. v1's check was kept, which matches the action and the ARCH-07/BHV-PATHS contracts that already pass.

**4. [Narrowing] Exception filter in `Resolve`**
- v1 caught every `Exception`; the Core copy catches `ArgumentException`, `NotSupportedException`, `PathTooLongException` and `IOException`, the types `Path.GetFullPath` and `Path.Combine` document. An unexpected exception type now surfaces instead of being reported as an unusable path.

---

**Total deviations:** 2 auto-fixed (1 blocking, 1 bug), 2 notes
**Impact on plan:** no scope change; the lost edits cost a redo only.

## Issues Encountered

- A usage-limit pause interrupted the run; resumed from the working tree. The reverted tracked edits are described in deviation 1. Cause not established.
- `ls`/EOL: git warns that LF will become CRLF on the new files. Expected with `core.autocrlf`; no EOL-only commits were made.

## Known Stubs

All `Pending.Op` members in `V2Driver` (Catalog, Backup, Status, Scan, Restore slices, plus `IsSafeId`, `DeriveId` and `IsSameOrInside` in Paths) are intentional: they skip with a `pending:` reason, the gate allows them only for the slices in `scripts/skip-allowance.json`, and the allowance shrinks as phases build each slice (Paths leaves in plan 02-07). Not recorded in WINDOWS.md for that reason.

## Threat Flags

None. No new network endpoint, auth path or trust-boundary file access beyond the plan's threat model (T-02-01 mitigated by the gate rules and fixtures, T-02-03 accepted).

## User Setup Required

None - no external service configuration required. The Linux leg needs Docker and network access to restore NuGet packages inside the container.

## Next Phase Readiness

- Plan 02-02 can turn on the strict props and analyzers; Core already avoids static members on generic types (CA1000).
- Plan 02-07 replaces the private path-comparison helpers in `PathResolver` and removes `Paths` from the allowance.
- Plan 02-15 adds the other `_V2` classes and makes the Linux leg green on the whole Acceptance project; the Windows-literal Paths tests still need Windows (RESEARCH Pitfall 1).

## Self-Check: PASSED

- Created files exist (Core project, V2 folder, `test-linux-leg.ps1`, three fixture folders): verified with `git ls-files`.
- Commits `2ed5011` and `9bed527` are ancestors of HEAD.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
