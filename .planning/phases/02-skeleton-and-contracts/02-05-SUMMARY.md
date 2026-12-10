---
phase: 02-skeleton-and-contracts
plan: 05
subsystem: contracts
tags: [error-codes, resx, cancellation, timeprovider, progress, xunit]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "OperationError/Result<T>/ErrorCode (02-01), App Strings.resx and designer (02-16), RecordingProgress link and FakeTimeProvider package (02-02), API ban lists (02-03/02-04)"
provides:
  - "ErrorParametersAttribute on every ErrorCode; Error_<Code> texts in App's Strings.resx; Messages.Describe as the only error-to-text path"
  - "Result<T>.IsCancelled and Result.Cancelled<T>(); Cancellable.RunAsync with cleanup under CancellationToken.None"
  - "OperationId, OperationPhase, OperationProgress (with IsFinal) and the internal ProgressThrottle over TimeProvider"
affects: [02-06, 02-07, 02-11, 02-12, phase-3, phase-4, phase-5, phase-7]

plan_head_before: 36be063afd2cbfd44e86090b2d9878719c1f7a5e
plan_head_after: 23f1b664530d4c20fbb0f5f81786f6457c8e9d9a

actuals:
  tokens: 13100
  tasks: 3
  commits: 6

tech-stack:
  added: []
  patterns:
    - "Error text lives only in App: code + ordered arguments in Core, Error_<Code> resx entry, coverage test over both"
    - "Services map the caller's token to their own Cancelled case through one helper; cleanup is best-effort after a body outcome and strict after a normal return"
    - "Time enters Core only as a TimeProvider argument; progress is throttled at the producer"

key-files:
  created:
    - src/SavegameBunker.Core/Outcomes/ErrorParametersAttribute.cs
    - src/SavegameBunker.Core/Outcomes/Cancellable.cs
    - src/SavegameBunker.Core/Progress/OperationId.cs
    - src/SavegameBunker.Core/Progress/OperationPhase.cs
    - src/SavegameBunker.Core/Progress/OperationProgress.cs
    - src/SavegameBunker.Core/Progress/ProgressThrottle.cs
    - src/SavegameBunker.App/Messages.cs
    - tests/SavegameBunker.App.Tests/ResxCoverageTests.cs
    - tests/SavegameBunker.App.Tests/MessagesTests.cs
    - tests/SavegameBunker.Core.Tests/Outcomes/OutcomeShapeTests.cs
    - tests/SavegameBunker.Core.Tests/Outcomes/CancellationTests.cs
    - tests/SavegameBunker.Core.Tests/Outcomes/TimeProviderTests.cs
    - tests/SavegameBunker.Core.Tests/Progress/ProgressTests.cs
  modified:
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.Core/Outcomes/Result.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/.editorconfig

key-decisions:
  - "OutcomeShapeTests exempts Deconstruct from the out-parameter rule: C# deconstruction is an out-parameter method, so every positional record (KnownFolderValues) has one"
  - "Cleanup runs through a private quiet helper whose catch-all is the one CA1031 suppression, scoped to Cancellable.cs with a reason"
  - "ProgressThrottle serves one operation and forwards under its lock, so the sink sees reports in report order"
  - "Messages.Format is a small internal seam so the argument-order truth can be tested without a multi-argument error code"

requirements-completed: [CONT-04, CONT-05, CONT-06, CONT-07]

coverage:
  - id: D1
    description: "Every ErrorCode declares its parameters and has an Error_<Code> resx text whose format items match; no orphan texts; designer and resx key sets equal"
    requirement: CONT-04
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ResxCoverageTests.cs (all facts)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Messages.Describe formats resx text with arguments as values, never shows Detail, names the code when a text is missing"
    requirement: CONT-04
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/MessagesTests.cs (all facts)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Core exposes no out parameter (Deconstruct aside) and no Message/Text/Description/Caption string property; outcome types are factory-only"
    requirement: CONT-04
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Outcomes/OutcomeShapeTests.cs"
        status: pass
    human_judgment: false
  - id: D4
    description: "Result.Cancelled and Cancellable.RunAsync with cleanup once under CancellationToken.None, never masking the body"
    requirement: CONT-06
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Outcomes/CancellationTests.cs (12 facts)"
        status: pass
    human_judgment: false
  - id: D5
    description: "No Core source references the system clock of TimeProvider; FakeTimeProvider drives time without waiting"
    requirement: CONT-05
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Outcomes/TimeProviderTests.cs (3 facts)"
        status: pass
    human_judgment: false
  - id: D6
    description: "OperationProgress with id and IsFinal; ProgressThrottle on the injected clock"
    requirement: CONT-07
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Progress/ProgressTests.cs (12 cases)"
        status: pass
    human_judgment: false

duration: 8 min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 05: Outcomes, cancellation, clock and progress Summary

**Typed error codes whose only text lives in App's resx (proven by a coverage test), a first-class Cancelled result with one cancellation helper that cleans up under CancellationToken.None, an injected-clock rule, and producer-throttled progress that carries its operation id and an explicit IsFinal flag**

## Performance

- **Duration:** 8 min
- **Started:** 2026-12-10T05:58:13Z
- **Completed:** 2026-12-10T06:06:03Z
- **Tasks:** 3
- **Files modified:** 18 (17 planned plus `src/.editorconfig`)

## Accomplishments

- A Core path failure reaches App as code plus arguments and becomes text only through `Messages.Describe` and `Strings.resx`. `ResxCoverageTests` fails on a missing attribute, a missing or extra `Error_` text, an n+1 or n-1 format-item count, and designer/resx drift.
- `Result<T>` has a third case, `Result.Cancelled<T>()`. `Cancellable.RunAsync` returns the caller's Cancelled outcome for a pre-cancelled token or a body that observed it, runs cleanup once with `CancellationToken.None` in every case (also for a skipped body), and drops a cleanup exception unless the body returned normally (review 02-05 LOW).
- `OperationProgress` carries `OperationId` and `IsFinal`; `BytesTotal == 0` means unknown. `ProgressThrottle` forwards the first report, phase changes and `IsFinal` reports, otherwise one per interval from the last forwarded report, on `TimeProvider.GetTimestamp/GetElapsedTime` (review 02-05 MEDIUM).
- Review dispositions for 02-05 are all in: `IsFinal` replaces equal-byte finality, cleanup semantics are specified and tested, `Messages.Describe` never reads `Detail` (T-02-15), arguments are values (T-02-16), the throttle bounds UI updates (T-02-17).

## Task Commits

1. **Task 1: error code to message tracer** - `0c68514` (feat)
2. **Task 2: Cancelled and the cancellation helper** - `8e65e78` (test, RED), `192bbb6` (feat, GREEN), `08ee485` (test, TimeProvider rule)
3. **Task 3: progress and throttle** - `8b356be` (test, RED), `23f1b66` (feat, GREEN)

**Plan metadata:** the docs commit that carries this file.

Tracer gate (Task 1): auto mode is off and `<verify>` is automated-only, so the verify chain was re-run end to end before Task 2 (App 21 passed, Core.Tests green); log line: tracer verified end-to-end, expanding.

## TDD Gate Compliance

RED evidence is semantic, from the runner output, with compile-only stubs so the targets fail on assertions and not on build errors:

- Task 2 RED (`8e65e78`): `dotnet test --filter CancellationTests` gave 9 failed, 3 passed. Failures were assertions on the cleanup count, the Cancelled outcome and `IsCancelled` (for example `A_token_cancelled_before_start_yields_cancelled_without_invoking_the_body`, `A_cancelled_result_is_neither_a_success_nor_a_failure`). The stub ran the body and nothing else. GREEN: 12 of 12.
- Task 3 RED (`8b356be`): `--filter ProgressTests` gave 4 failed, 8 passed. Failures were `A_report_inside_the_interval_in_the_same_phase_is_dropped`, `The_interval_is_measured_from_the_last_forwarded_report_not_the_last_reported_one` and both `Equal_byte_counts_without_the_final_flag_...` cases. The stub forwarded every report. GREEN: 12 of 12.
- The plan is `type: execute`, so the plan-level `check tdd-red-evidence` classifier was not used.

## Decisions Made

- `Deconstruct` is exempt from the no-out-parameter shape rule (see deviation 1); the exemption is documented on the test class and pinned by sample types.
- The cleanup helper's catch-all is suppressed for one file with a reason in `src/.editorconfig`, the project's established place for scoped suppressions.
- `ProgressThrottle` is one-per-operation and holds its lock while forwarding to keep report order; a throttle is not shared across operations, so an id change is not a forward trigger.
- `Messages.Format(template, arguments)` is an internal seam under `Describe`, so "arguments fill `{0}..{n-1}` in list order" is tested without needing a multi-argument code (all four current codes have at most one).
- `MessagesTests` builds the engine with `EngineServices.Create(KnownFolderValues)` as the plan says; plan 02-12 owns the sweep to `AppComposition.CreateEngine()`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] The out-parameter scan flagged `KnownFolderValues.Deconstruct`**
- **Found during:** Task 1 (first run of `OutcomeShapeTests`)
- **Issue:** the plan's rule ("no public or protected method or constructor has an `out` parameter") also matches the compiler-generated `Deconstruct(out ...)` of every positional record, so the test failed on a type from plan 02-01.
- **Fix:** methods named `Deconstruct` are exempt; the rule targets `TryX(out ...)` outcome shapes, and deconstruction returns nothing. Sample types prove the scan still finds `TryRead(out ...)`, a protected constructor with `out` and a `Message` property, and ignores a public `Deconstruct` and private members.
- **Files modified:** `tests/SavegameBunker.Core.Tests/Outcomes/OutcomeShapeTests.cs`
- **Committed in:** `0c68514`

**2. [Rule 3 - Blocking] CA1031 on the cleanup helper**
- **Found during:** Task 2 GREEN build
- **Issue:** dropping a cleanup exception needs a catch of every exception type, which trips CA1031 under `10.0-all` and warnings-as-errors.
- **Fix:** CA1031 set to none in a `[SavegameBunker.Core/Outcomes/Cancellable.cs]` section of `src/.editorconfig`, with a reason line above the severity line (the file-level rule from plan 02-02 holds).
- **Files modified:** `src/.editorconfig` (not in the plan's file list)
- **Committed in:** `192bbb6`

**3. [Rule 3 - Blocking] Analyzer findings in the new tests, fixed without suppression**
- **Found during:** Task 1 build
- **Issue:** CA1822, CA1812, CA1859 and xUnit2030/xUnit2013 on first drafts of the tests and sample types.
- **Fix:** sample types are abstract (never instantiated, so no CA1812); helpers return concrete types; assertions use `Assert.Contains`/`Assert.Single`.
- **Committed in:** `0c68514`, `8b356be`

### Plan interpretations and additions

- **Extra facts beyond the plan's behaviour lists:** `The_interval_is_measured_from_the_last_forwarded_report...` (pins the throttle's reference point), `The_scan_...` self-tests for `OutcomeShapeTests` and `TimeProviderTests` (so the guards are not vacuous), `A_stray_brace_in_an_argument_does_not_throw`, `A_missing_cleanup_is_allowed`, and `Ok_and_fail_results_are_not_cancelled`.
- **TimeProviderTests token:** the source scan looks for the text `TimeProvider.System` in non-comment lines of `src/SavegameBunker.Core/**/*.cs` (plan wording: "TimeProvider's static system-clock property"); the same grep from the acceptance criteria prints 0.
- **Strings.Designer.cs** was edited by hand in generator shape (the build does not run the resx generator); property order follows the generator's alphabetical order, and the coverage test pins key-set equality.
- **Stale ledger:** `.git/gsd-plan-head-before-02-05` did not exist; it was written with the real pre-plan HEAD `36be063` before the first commit.

---

**Total deviations:** 3 auto-fixed (1 Rule 1, 2 Rule 3) plus 4 interpretations. **Impact on plan:** no change to scope or contract shapes; one file outside the plan's list (`src/.editorconfig`), one test rule narrowed to its intent.

## Issues Encountered

None beyond the deviations above. Verified with `dotnet test SavegameBunker.sln -c Release`: App.Tests 21, Acceptance 87 passed (328 skipped, pending V2 slices), Acceptance.V1 348 passed (25 skipped), Core.Tests 93, all with 0 failures; build 0 warnings, 0 errors.

## Known Stubs

None. (The RED-phase stubs in `Cancellable.cs`, `Result.cs` and `ProgressThrottle.cs` were replaced in the GREEN commits.)

## Threat Flags

None. No new network, auth or file surface; the threat register T-02-15, T-02-16 and T-02-17 is covered by `MessagesTests` (Detail never shown, braces literal) and `ProgressTests` (throttle bounds forwarded reports).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 02-06 (parallel wave) and 02-07 can add error codes: each new `ErrorCode` member needs `[ErrorParameters(...)]` and an `Error_<Member>` resx entry plus a designer property, or `ResxCoverageTests` fails.
- Plan 02-12 must sweep `MessagesTests` from `EngineServices.Create(KnownFolderValues)` to `AppComposition.CreateEngine()` when the overload is replaced.
- Producers in phases 4-5 must set `IsFinal` on their last report; the throttle will not infer it.

## Self-Check: PASSED

- Created files exist (all 13 key-files.created present on disk).
- Commits `0c68514`, `8e65e78`, `192bbb6`, `08ee485`, `8b356be`, `23f1b66` are ancestors of HEAD.
- Acceptance criteria re-run: `Error_` resx entries 4; `ErrorParameters` count in ErrorCode.cs 5 (>= 4); `CancellationToken.None` count in Cancellable.cs 4 (>= 1); non-comment `TimeProvider.System` hits in Core 0; `FakeTimeProvider` and `RecordingProgress` present in ProgressTests.cs.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
