---
phase: 05-restore
plan: 01
subsystem: restore-recovery
tags: [recovery-table, pure-function, totality-test, hresult-probe, wiki]

requires:
  - phase: 04-backup-and-status
    provides: ArchiveVerifier and the safety-archive manifest the table's S and C inputs describe
provides:
  - RestoreRecoveryTable.Decide, NeedsSafetyVerdict and NeedsCoverage (RST-07, RST-09)
  - RecoveryFacts (FolderPresence, SafetyArchiveState, JournalCondition, AsideCoverage, RecoveryInput)
  - RestoreRecoveryTableTests with a 13608-input totality walk
  - RestoreSwapHResultProbeTests, six swap failures pinned on windows-latest (D-03, RST-12)
  - wiki page behaviors/restore-recovery.md (BHV-RESTORE-042 to 047, 049) and BHV-RESTORE-048
affects: [05-03 retry classifier, 05-04 engine, 05-06, 05-07, 05-09 recovery facade, 05-10, phase-07 recovery cards]

actuals:
  tokens: 18600
  tasks: 3
  commits: 5
plan_head_before: 25e030c5f3732d13cc85772693f55397d51f469d
plan_head_after: edc65d2aa7dad03c5288601266abd4d14ca6c430

tech-stack:
  added: []
  patterns:
    - "One pure static decision class pinned by an exhaustive enumeration (all 13608 inputs) instead of sampled rows"
    - "Probe test that records an environment value and asserts it, so a runner change shows both values in the failure"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/RecoveryFacts.cs
    - src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreSwapHResultProbeTests.cs
    - docs/wiki/behaviors/restore-recovery.md
  modified:
    - docs/wiki/behaviors/restore-swap.md
    - docs/wiki/index.md
    - docs/wiki/log.md
    - .planning/STATE.md

key-decisions:
  - "A coverage value counts only for a verified archive with exactly one aside folder; Decide normalises every other C to NotChecked before any arm reads it"
  - "A parent ACL denial and a held file both end as IOException 0x80070005, so plan 05-03 cannot tell them apart by code"
  - "NeedsSafetyVerdict and NeedsCoverage follow the plan's text exactly, so R4, R7 and R12 still request a coverage hash that does not change their decision"

patterns-established:
  - "Decision rows are classified once (Classify) and the decision arms read S and C only where the table names them"

requirements-completed: [RST-07, RST-09, RST-12]

coverage:
  - id: D1
    description: "Decide is a pure total function over all 13608 inputs; every input maps to its table row"
    requirement: "RST-07"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs#Decide_is_total_over_all_13608_inputs_and_every_decision_has_no_dead_end"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs#Every_input_maps_to_the_row_the_table_names"
        status: pass
    human_judgment: false
  - id: D2
    description: "Silent CleanLeftover only at R5/R6 with a verified, covering archive; every prompt offers KeepFolders; trash is never a source"
    requirement: "RST-09"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs#A_silent_cleanup_of_an_aside_folder_needs_R5_or_R6_a_verified_archive_and_covered_coverage"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs#Put_old_back_comes_from_the_old_folder_or_the_verified_archive_and_never_from_the_trash_folder"
        status: pass
    human_judgment: false
  - id: D3
    description: "Exception types and HResults of six swap failures recorded on windows-latest and pinned"
    requirement: "RST-12"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreSwapHResultProbeTests.cs (test.yml run 49610465768, commit f5cce9d)"
        status: pass
    human_judgment: false

duration: 20min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 01: Recovery state table and swap HResult probe Summary

`RestoreRecoveryTable.Decide` implements the reviewed recovery state table as one pure function, proven total over all 13608 inputs, and the six swap failures the retry classifier will key on are pinned from a green windows-latest run.

## What was built

- `RecoveryFacts.cs`: `FolderPresence`, `SafetyArchiveState`, `JournalCondition`, `AsideCoverage`, `RecoveryInput`.
- `RestoreRecoveryTable.cs`: `RecoveryRow` (R1 to RC), `RecoveryChoice` (with `KeepFolders`), `SilentAction`, `PutOldBackSource`, `RecoveryDecision`, `Decide`, `NeedsSafetyVerdict`, `NeedsCoverage`. One `Classify` switch over (L, O, N, T); the decision arms read S and the normalised C only where the table names them.
- `RestoreRecoveryTableTests` (26 tests): the enumeration asserts exactly 13608 inputs; properties 1 to 12 of the table section are each held over all of them; per-row tests for R1 to R12, RU, RJ, RT, RC.
- `RestoreSwapHResultProbeTests` (6 tests) and BHV-RESTORE-048.
- Wiki: new `behaviors/restore-recovery.md` (BHV-RESTORE-042 to 047 and 049), index and log entries, and the D-12 bullet in STATE.md.

## Execution record

Task 1 (tracer): `f17ba4f`. Tracer feedback gate: no `gate="blocking-human"`, so `<verify>` was re-run end to end (build 0 warnings, 9 tests green, lint-wiki 0 errors) and execution expanded.
Task 2 (TDD): RED `5326d6b` (11 of 26 tests failed on their planned assertions, for example "R3 ... -> RecoveryDecision { Row = MidSwap, Choices = [KeepFolders] }" where `[FinishRestore, PutOldBack, KeepFolders]` was expected; the other 15 passed because the tracer's prompt-only default already satisfied them), GREEN `7618c2c` (26 of 26; also 26 of 26 through `scripts/test-linux-leg.ps1`).
Task 3: `f5cce9d` (probe, pushed), `edc65d2` (wiki confirmation, pushed).

RED semantic assessment: the target tests executed and failed on `Assert.True(... $"{input} -> {decision}")` with the actual decision in the message; none failed on a build, load or fixture fault. The plan is `type: execute`, so the plan-level `gsd_run check tdd-red-evidence` classifier was not run.

## Recorded HResults

windows-latest run `49610465768` (test.yml, commit `f5cce9d`, conclusion success): all six probe tests ran on the Windows job, none skipped, and each assertion held, so the windows-latest value equals the pinned value. The local value is from the dev machine.

| Scenario | Exception type | HResult | Local value | windows-latest value |
|----------|----------------|---------|-------------|----------------------|
| a. file held open inside the folder, move | `System.IO.IOException` | `0x80070005` | `0x80070005` | `0x80070005` |
| b. child process cwd inside the folder, move | `System.IO.IOException` | `0x80070020` | `0x80070020` | `0x80070020` |
| c. parent folder denies the user (delete child, write data), move | `System.IO.IOException` | `0x80070005` | `0x80070005` | `0x80070005` |
| d. held file behind a directory symlink, move of the resolved target | `System.IO.IOException` | `0x80070005` | not measured (symlink privilege missing, skipped) | `0x80070005` |
| e. move-in onto a recreated live folder | `System.IO.IOException` | `0x800700B7` | `0x800700B7` | `0x800700B7` |
| f. delete of a tree with a held second file (first file gone) | `System.IO.IOException` | `0x80070020` | `0x80070020` | `0x80070020` |

Scenario c: the plan's start value was `UnauthorizedAccessException` (assumption A3); the machine printed `IOException`, matching the cross-AI review, so the pin follows the runner. For plan 05-03: a lasting ACL denial and a held file share one code, 0x80070005, and a classifier keyed on the HResult alone cannot tell them apart.

## Deviations from Plan

**1. [Rule 3 - Blocking] Wiki `sources` cannot name `src/` Core files**
- **Found during:** Task 1, lint-wiki
- **Issue:** the plan asks `restore-recovery.md` to cite the two Core files; the lint accepts only `path@v1.0.2`, a commit hash, a repository document or a `.planning` path, and the tooling freeze forbids changing it.
- **Fix:** sources are `.planning/phases/05-restore/05-01-PLAN.md`, `.planning/phases/05-restore/05-DECISION-INPUTS.md` and commit `18b69dd`; the page body names `RestoreRecoveryTable.Decide`.
- **Commit:** f17ba4f

**2. [Rule 1 - Interpretation] Properties 5 and 7 read the effective coverage**
- The properties say "C is not NotCovered" and "C = Covered". With the plan's own normalisation rule (a coverage counts only for a verified archive and exactly one aside folder), the raw C of an unverified input is meaningless, so the tests compare the effective C. Reading the raw value would contradict property 12.

**3. [Rule 3 - Blocking] RED needed compilable stubs**
- `NeedsSafetyVerdict` and `NeedsCoverage` were added as `=> false` stubs in the RED commit so the target tests fail on assertions, not on a build error. Task 2 replaced them.

**4. [Rule 1 - Bug] Probe scenario b raced the child's start-up**
- The first run did not fail: the move won against a child whose working directory was not yet taken. The test now reads ping's first output line before it moves. Pin unchanged (0x80070020).

**5. [Skip vocabulary] Scenario e uses `platform: windows-paths`**
- The plan names file-lock, deny-acl and symlink only; scenario e needs none of them. `windows-paths` is the vocabulary entry for "only a Windows host can judge", so the skip reads `platform: windows-paths the swap's Win32 error codes exist only on Windows`. Every scenario skips off Windows with its own capability.

**6. [Scope note] STATE.md commit carries the orchestrator's pending edits**
- `.planning/STATE.md` already held uncommitted orchestrator changes (phase pointer, last activity) when Task 2 added its bullet, so the Task 2 commit includes them. `.planning/state.json` was left for the orchestrator.

**7. [Verify note] Task 3 CI evidence is for `f5cce9d`**
- The verify command queries the run of HEAD. The run `49610465768` covers `f5cce9d`, the commit that holds all code and tests; `edc65d2` and the later documentation commits change only wiki and planning files.

## Known Stubs

None.

## Threat Flags

None. The plan adds a pure function and tests; the probe writes only inside a temp folder and restores the ACL it sets.

## Notes for later plans

- 05-03 Task 1 has no unconfirmed pin to close: the phrase "windows-latest not reached" was never written, and the probe's six pins ran green on windows-latest.
- `NeedsCoverage` is true for R4, R7 and R12 when the archive is verified and one aside folder exists, though coverage does not change those decisions; the plan's text defines it that way and 05-09 may skip the hash for those rows if it wants to.

## Self-Check: PASSED
