---
phase: 02-skeleton-and-contracts
plan: 13
subsystem: ci
tags: [github-actions, ubuntu, windows, skip-gate, architecture-tests, phase-exit]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "plan 02-01 gate flags -MinV2Results and scripts/test-linux-leg.ps1; 02-07 skip-allowance.json; 02-14 legacy/ layout; 02-15 green Linux leg of the Acceptance project; 02-12 final composition"
provides:
  - "test.yml with a Windows job and a Linux job, both gated, triggered on every push to dev/refactoring and main, on pull requests to main, workflow_call and workflow_dispatch"
  - "CiWorkflowTests: a text-level guard over triggers, runners, SHA pins, permissions, projects and gate flags"
  - "CLAUDE.md, DECISIONS.md and README.md describing the CI as it now runs"
  - "The phase exit proof of success criterion 3, on Windows, in the Linux leg and on GitHub"
affects: [phase-3, phase-4, phase-5, release]

actuals:
  tokens: 4400
  tasks: 2
  commits: 2
plan_head_before: 64347df2a0ecfd59d3784c322f31b9a262a03a9e
plan_head_after: 49f17d512785a6b8b3bc94f64b8de47f12a64519

tech-stack:
  added: []
  patterns:
    - "A workflow guard test reads the YAML as lines, drops comment lines from every block it extracts, and finds the gate by the single run: line that invokes it"

key-files:
  created:
    - tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs
  modified:
    - .github/workflows/test.yml
    - CLAUDE.md
    - docs/DECISIONS.md
    - README.md

key-decisions:
  - "The Linux job builds and tests only Core.Tests and Acceptance by project path, never the solution, because App, App.Tests and Acceptance.V1 are Windows-only"
  - "The Linux job has no Capability diagnostics step: whoami /groups is a Windows tool and the step exists to explain Windows ACL skips"
  - "The NuGet cache key of both jobs hashes src/**/*.csproj, tests/**/*.csproj, Directory.Build.props and legacy/**/*.csproj, which also repairs the stale path 02-14 left behind"

requirements-completed: [ARCH-06, CONT-12]

coverage:
  - id: D1
    description: "test.yml runs on every push to dev/refactoring and main, on pull requests to main, workflow_call and workflow_dispatch; job test (windows-latest) and job test-linux (ubuntu-latest) both run the skip gate with their result floors; actions are SHA-pinned and the token is contents: read"
    requirement: ARCH-06
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs (14 cases, 8 facts and a 6-row theory); a mutation run (unpinned cache action, wrong gate flag) failed 3 of them"
        status: pass
      - kind: integration
        ref: "GitHub Actions run 48531129355 on dev/refactoring: test (windows-latest) success in 2m0s, test-linux (ubuntu-latest) success in 1m17s"
        status: pass
    human_judgment: false
  - id: D2
    description: "Phase exit state: Paths live on V2Driver, every other V2 test pending with 'pending: slice=<Slice> op=<Operation>' for a slice in the allowance, no result failed, V1Driver passes everything, on Windows and in the Linux leg"
    requirement: CONT-12
    verification:
      - kind: integration
        ref: "dotnet test SavegameBunker.sln -c Release plus scripts/check-test-skips.ps1 -MinV1Results 1 -MinV2Results 1: 1400 results, 1093 passed, 307 skipped, 0 failed; scripts/test-linux-leg.ps1: 910 results, 604 passed, 306 skipped, 0 failed"
        status: pass
    human_judgment: false
  - id: D3
    description: "legacy/ is unchanged since the move commit, the wiki lint and the script self-tests pass, and the three documents describe the new CI"
    verification:
      - kind: other
        ref: "git diff --quiet 72dd423 HEAD -- legacy/ (exit 0); lint-wiki.ps1: 0 errors, 0 warnings; test-scripts.ps1: 67 passed, 0 failed; grep 'plain pushes to' prints 0 in DECISIONS.md and README.md"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 13: CI on both operating systems Summary

**`test.yml` now runs Core.Tests and the V2 acceptance suite on `ubuntu-latest` as well as the whole solution on `windows-latest`, on every push to `dev/refactoring` and `main`, each job gated by `check-test-skips.ps1`; `CiWorkflowTests` pins the shape, and the first GitHub run of both jobs is green.**

## Performance

- **Duration:** about 8 min (2026-12-10 10:55Z to 11:04Z)
- **Tasks:** 2 (tracer, then auto)
- **Files:** 1 created, 4 modified

## Accomplishments

- Job `test` (id kept) gains `-MinV2Results 1` and the repaired cache key. New job `test-linux` builds and tests `tests/SavegameBunker.Core.Tests` and `tests/SavegameBunker.Acceptance`, runs the same guard pair as the Windows job, and gates with `-MinV2Results 1`. Same three pinned actions, `contents: read` only, no secrets.
- `CiWorkflowTests` (14 cases, run on both OSes): both push branches, the other three triggers, a single `permissions:` block holding only `contents: read`, no `secrets` text, both runners, every `uses:` pinned to a 40-hex SHA with at least six of them (plus a theory that proves the pin check rejects tags, branches and short or non-hex revisions), both gate lines with their flags, the Linux job's four `dotnet` commands by exact project token and no solution or WPF project, and the missing-script guard pair in both jobs. Temporarily unpinning the cache action and changing a gate flag made 3 cases fail; the file was restored.
- CLAUDE.md, DECISIONS.md and README.md describe the new CI; neither DECISIONS.md nor README.md says plain pushes to `main` are untested any more.

## Task Commits

1. **Task 1 (tracer): the Linux job, widened triggers and gate flags, workflow guard test** - `56fe0a8` (feat)
2. **Task 2: documentation of the new CI** - `49f17d5` (docs)

Tracer gate: Task 1's verify chain (the guard filter on Core.Tests, then `scripts/test-linux-leg.ps1`) passed end to end before Task 2 started. The Linux leg ran 495 Core.Tests results (489 passed, 6 skipped) and the Acceptance project, and the gate accepted the TRX files.

## Phase exit check (success criterion 3)

Windows, `dotnet test SavegameBunker.sln -c Release` then the gate with both floors (`TestResults/02-13-exit`):

| Project | Passed | Skipped | Failed |
|---------|--------|---------|--------|
| Acceptance (V2 and infrastructure) | 148 | 267 | 0 |
| Acceptance.V1 | 348 | 25 | 0 |
| App.Tests | 111 | 6 | 0 |
| Core.Tests | 486 | 9 | 0 |

Gate: 1400 results, 1093 passed, 307 skipped, 0 failed.

V2 results by outcome (classes ending `_V2`): Windows 93 passed, 264 skipped, 0 failed. Linux leg 68 passed, 289 skipped, 0 failed.

Pending V2 results per slice (all are in the allowance Catalog, Backup, Status, Scan, Restore; Paths has none):

| Slice | Windows | Linux leg |
|-------|---------|-----------|
| Backup | 100 | 94 |
| Catalog | 58 | 58 |
| Status | 54 | 49 |
| Scan | 26 | 26 |
| Restore | 23 | 23 |
| Total pending | 261 | 250 |

The remaining V2 skips are classified platform skips, not pending: Windows 3 (`symlink privilege not held`), Linux 39 (25 `windows-paths`, 10 `deny-acl`, 4 `junction probe failed`). The V1 suite passes every non-skipped result: 348 passed, 25 skipped by design (`decision:` and `platform:` reasons), 0 failed. Paths run live on V2Driver and pass.

Other checks: `legacy/` is byte-identical to the move commit `72dd423`; `lint-wiki.ps1` 0 errors and 0 warnings; `test-scripts.ps1` 67 passed, 0 failed; `grep -c 'outcome="Failed"'` is 0 in every exit TRX.

## First GitHub run (final ARCH-06 proof)

`dev/refactoring` was pushed at `49f17d5`. Run 48531129355 (workflow `test`, event push): job `test` on windows-latest succeeded in 2m0s, job `test-linux` on ubuntu-latest succeeded in 1m17s. Both ran their pending-skip gate step (the "Require the gate script" guard step was skipped as designed because the script exists). The `wiki-lint` workflow on the same push was also started and was not part of this plan.

## Deviations from Plan

**1. [Rule 3 - Blocking] Stale plan commit ledger**
- **Found during:** start
- **Issue:** `.git/gsd-plan-head-before-02-13` could hold a value from an earlier numbering of this plan.
- **Fix:** overwrote it with the real pre-plan HEAD `64347df` before the first commit; `commits: 2` is measured from it.

**2. [Rule 1 - Bug] Analyzer CA1859 on the first build of the guard test**
- **Found during:** Task 1
- **Issue:** the helper methods returned `IReadOnlyList<string>` and the strict test props (`AnalysisLevel 10.0-all`, warnings as errors) reject that.
- **Fix:** the three block helpers return `List<string>`. No suppression added.
- **Committed in:** `56fe0a8`

**3. [Interpretation] README.md sentence outside lines 190-193**
- **Found during:** Task 2
- **Issue:** a second README sentence ("CI first runs the full test suite on `windows-latest`") would have contradicted the new bullet.
- **Fix:** it now reads "`windows-latest` and `ubuntu-latest`". One phrase, same paragraph family; no other README text changed.
- **Committed in:** `49f17d5`

**4. [Interpretation] CLAUDE.md first sentence**
- **Issue:** "The app and its xUnit suite run on Windows only" would contradict the added Linux sentence. It now says the app, the App tests and the V1 suite run on Windows only, and `dotnet test` is no longer listed among the commands that need Windows, because Core.Tests and the V2 suite run on Linux. The rest of the file is untouched.
- **Committed in:** `49f17d5`

**Total deviations:** 1 blocking, 1 bug, 2 interpretations. **Impact:** none on scope.

## Issues Encountered

- The plan's Task 2 verify chain begins with `Remove-Item -ErrorAction SilentlyContinue` through `pwsh -Command`, which exits 1 on a missing folder and would short-circuit the `&&` chain. I ran each step on its own; all passed.
- `git add` prints LF-to-CRLF warnings; no line-ending-only changes were committed.
- `release.yml`'s header comment still says the test project cannot run on Ubuntu and that the suite runs "on windows-latest". The plan does not list that file, so it is left alone and noted here for a later touch.
- `tests/SavegameBunker.Tests/` still exists on disk as untracked build output (bin/obj) from before the move; git ignores it and it is not part of this plan.

## Known Stubs

None.

## Threat Flags

None. T-02-36 (SHA pins), T-02-37 (`contents: read`, no secrets) and T-02-38 (both jobs run the gate with floors) are asserted by `CiWorkflowTests`; no action was added.

## User Setup Required

None. The owner may make the new `test-linux` check required on `main`; the Windows job id `test` is unchanged, so an existing required check still works.

## Next Phase Readiness

- Phase 2 is complete: every phase from here measures progress with the same gate on both operating systems, and each slice that goes live shrinks its pending count.
- ARCH-06 and CONT-12 close with this plan.

## Self-Check: PASSED

- `.github/workflows/test.yml` and `tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs` exist; commits `56fe0a8` and `49f17d5` are ancestors of HEAD; `git rev-list --count 64347df..HEAD` printed 2 before this SUMMARY.
- Acceptance criteria re-run: `ubuntu-latest` 2, `-MinV2Results 1` 2, SHA-pinned `uses:` 6; `plain pushes to` 0 in DECISIONS.md and README.md; `ubuntu-latest` 1 in CLAUDE.md; Failed outcomes in the exit TRX files 0.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
