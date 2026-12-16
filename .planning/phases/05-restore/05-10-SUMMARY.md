---
phase: 05-restore
plan: 10
subsystem: restore-recovery
tags: [restore, recovery, crash-sweep, drill, rst-11, wiki]

requires:
  - phase: 05-restore
    provides: "05-07 restore at the resolved target, 05-09 RestoreRecovery and RecoveryWorld, 05-01 recovery table"
provides:
  - "tests/SavegameBunker.Drill: fresh-process drill (setup, restore-crash, recover-crash, assess, execute)"
  - "RecoveryDrillTests: every RST-11 recovery scenario in separate processes"
  - "RestoreCrashSweepTests and RecoveryCrashSweepTests: every mutating call under four fault modes"
  - "wiki BHV-RESTORE-120 to 129"
affects: [05-11 RST trace and freeze check]

actuals:
  tokens: 21425
  tasks: 3
  commits: 4
plan_head_before: 990b68e1f3f360c049a3a79f2f4b5b7e184be87d
plan_head_after: 259be994333022504b71dfa1d8333767f90811c6

tech-stack:
  added: []
  patterns:
    - "A drill process dies by Process.Kill on itself, never Environment.FailFast, which raises a Windows error dialog"
    - "A sweep copies the whole test world and puts it back at the same path, because journals hold absolute paths"

key-files:
  created:
    - tests/SavegameBunker.Drill/SavegameBunker.Drill.csproj
    - tests/SavegameBunker.Drill/Program.cs
    - tests/SavegameBunker.Drill/DrillWorld.cs
    - tests/SavegameBunker.Core.Tests/Restore/RecoveryDrillTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreCrashSweepTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RecoveryCrashSweepTests.cs
  modified:
    - SavegameBunker.sln
    - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
    - docs/wiki/behaviors/restore-recovery.md
    - docs/wiki/index.md

key-decisions:
  - "A drill crash is a self-kill, not Environment.FailFast: FailFast pops a Windows error dialog that holds the process until clicked"
  - "restore-crash move-in dies with the move-in still to do (MidSwap); recover-crash move-in dies after the move-in"
  - "The swept late write is injected through onSwapBegin, because one FaultPlan holds one fault"

requirements-completed: [RST-11]

coverage:
  - id: D1
    description: "A process killed mid-restore or mid-recovery is assessed and settled by fresh processes"
    requirement: "RST-11"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RecoveryDrillTests.cs (BHV-RESTORE-120, 124 to 128), Windows and Linux leg"
        status: pass
    human_judgment: false
  - id: D2
    description: "Every mutating call of a restore, under four fault modes, lands in a named row and loses no save"
    requirement: "RST-11"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreCrashSweepTests.cs (BHV-RESTORE-121, 123, 129), Windows and Linux leg"
        status: pass
    human_judgment: false
  - id: D3
    description: "Every recovery action, under four fault modes, lands in a row the next recovery settles"
    requirement: "RST-11"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RecoveryCrashSweepTests.cs (BHV-RESTORE-122, 129), Windows and Linux leg"
        status: pass
    human_judgment: false

duration: 25min
completed: 2026-12-16
status: complete
---

# Phase 5 Plan 10: Crash sweeps and the recovery drill Summary

Restore and recovery are crash-swept at every mutating call, and a drill in real, separate processes settles every recovery
scenario RST-11 names. The sweeps and the drill found no product defect; `src/` is unchanged.

## Commits

| Commit | Content |
| ------ | ------- |
| `d8ee9ea` | Task 1: drill project, tracer test, BHV-RESTORE-120 |
| `1552de5` | Task 2: restore and recovery sweeps, BHV-RESTORE-121, 122, 123, 129 |
| `c757744` | Drill crash by self-kill instead of `Environment.FailFast` |
| `259be99` | Task 3: remaining drill scenarios, BHV-RESTORE-124 to 128 |

## Verification

At `259be99`:

- `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors.
- Core tests on Windows: Failed 0, Passed 1339, Skipped 20, Total 1359.
- Core tests on the Linux leg (`scripts/test-linux-leg.ps1`, Docker): Failed 0, Passed 1300, Skipped 59, Total 1359. Skip gate passed.
- No drill or sweep row skipped on either leg.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "BHV-RESTORE-12[0-9]" docs/wiki/behaviors/restore-recovery.md`: 10.
- Not run: the App tests and both acceptance suites. This plan changes no product code.

Sweep blindness check (T-05-51), two temporary engine mutations, both reverted and not committed:

- The restore deletes the old folder without coverage proof: 5 sweep rows failed.
- PutOldBack at R10 deletes the trash before the saves are back: 4 sweep rows failed.

## Sweep durations

Wall time of each test class, from the TRX files. No time limit was raised, `.github/workflows/test.yml` is unchanged, and
the matrix was not reduced.

| Class | Results | Windows, sweeps only | Linux, sweeps only | Windows, full Core run | Linux, full Core run |
| ----- | ------- | -------------------- | ------------------ | ---------------------- | -------------------- |
| RecoveryCrashSweepTests | 117 | 38.3 s | 6.8 s | 52.4 s | 16.8 s |
| RestoreCrashSweepTests | 15 | 14.6 s | 4.3 s | 19.8 s | 13.2 s |
| RecoveryDrillTests | 12 | not run | not run | 38.9 s | 24.8 s |

## Deviations from Plan

**1. [Coordinator correction] The drill kills itself instead of calling `Environment.FailFast`**
- Issue: on Windows every `FailFast` popped an "unknown hard error" dialog that needed a click, on the owner's machine. One
  background run timed out after 60 s because the dialog held the crashed process. That run was stopped.
- Fix: `Die()` writes the marker line to stderr, then `Process.GetCurrentProcess().Kill()` and
  `Thread.Sleep(Timeout.Infinite)`. No finally block and no flush runs, and the exit code is non-zero on both systems.
- The plan's wording ("ends itself with Environment.FailFast") is not met. The artifact check `contains: "FailFast"` on
  `Program.cs` now matches only the comment that says why it is not used. The wiki text no longer names `FailFast` as the
  crash.
- `d8ee9ea` still contains `FailFast`. Do not run the drill at that commit on Windows.
- Commit: `c757744` (the doc comments in the tests and the wiki sentence are in `259be99`).

**2. [Rule 1 - Plan contradiction] What `move-in` means differs between the two crash commands**
- The plan says `RunAfter` on the role's call. For `restore-crash move-in` that lands in R5, but Task 1 and four Task 3
  scenarios require MidSwap or both sibling folders.
- `restore-crash move-in` dies right after the call before the move-in. `recover-crash ... move-in` dies after the move-in,
  as Task 3's stop-during-recovery row requires. For a restore, `aside` and `move-in` therefore leave the same disk.

**3. [Implementation] The swept late write uses `onSwapBegin`, not `RunAfter` on the extraction**
- One `FaultPlan` holds one fault, so a sweep cannot also carry a `RunAfter`. `onSwapBegin` is after the safety copy, the
  extraction and its check, and before the first move.
- The two unswept late-write facts use `RunAfter` on the extraction, as the plan says.

**4. [Implementation] "A copy of the world" is a snapshot put back at the same path**
- Journals hold absolute paths, so a choice cannot run on a copy elsewhere.

**5. [CLAUDE.md] Wiki entries are in each task's commit, not all in Task 3**
- CLAUDE.md requires the test and its BHV entry in the same commit.

**6. [TDD] No RED commit for Tasks 2 and 3**
- The product code came from 05-04 to 05-09, so the new tests passed against it. The two mutations above are the evidence
  that the sweeps can fail.
- The one failure on the first sweep run was in the test arrangement: a scene with no folder had no `saves` parent, which
  the table reads as CannotObserve. The arrangement now creates the parent. A real restore refuses a missing parent.

**7. [Small additions]** The recovery sweep also covers `DeleteUnpublishedJournal`, and a two-row drill theory covers the
`publish` and `trash` roles the plan names but no scenario used.

## Known Stubs

None.

## Threat Flags

None. T-05-27 (every drill path is under the test's temp folder, LocalDataRoot `<world>/local`), T-05-28 (60 s timeout and
kill, which fired once during deviation 1) and T-05-51 (late-write rows in both sweeps) are in place. T-05-SC: no new
package; the drill reuses `Microsoft.Extensions.TimeProvider.Testing` 10.11.1.

## Authentication Gates

None.

## Notes for later plans

- Process death is not power loss. Nothing here proves that unflushed data survives.
- The dialog runs may have left `sgb-core-tests-*` folders in the temp directory and unclicked dialogs on the desktop.
- 05-11's freeze check: `.github/` was not touched.

## Self-Check: PASSED

- Six created files exist.
- Commits `d8ee9ea`, `1552de5`, `c757744`, `259be99` are ancestors of HEAD.
