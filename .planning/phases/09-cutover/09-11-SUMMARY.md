---
phase: 09-cutover
plan: 11
subsystem: repo
tags: [cutover, v1-removal, ci, claude-md, wiki]

requires:
  - phase: 09-cutover
    provides: v1-over-v2 fixtures (09-01), app.manifest in the App project (09-04), release.yml on the App (09-05), README, SPEC and DECISIONS without legacy/ (09-07 to 09-09)
provides:
  - a repository with one app; v1 is at the tag v1.0.2
  - CLAUDE.md and the wiki describe that state
affects: [09-12 proof and dry run, 09-13 history checkpoint]

actuals:
  tokens: 250000
  tasks: 2
  commits: 2
commits: 2
plan_head_before: 2e0009e7c9742d990c92429d3a0df45dd0558179
plan_head_after: f2f14d00dab27b9f1ba4ec5311353187ac77cd0a

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - SavegameBunker.sln
    - .github/workflows/test.yml
    - CLAUDE.md
    - README.md
    - tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs
    - tests/SavegameBunker.Acceptance/InfrastructureTests/ContractCompletenessV2Tests.cs
    - tests/SavegameBunker.Acceptance/Fixtures/README.md
    - tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs
    - tests/.editorconfig
    - docs/wiki/about.md
    - docs/wiki/concepts/fixture-corpus.md
    - docs/wiki/concepts/v1-driver-mapping.md

key-decisions:
  - "The self-tests of ContractCompleteness lived in the deleted V1 project; they moved to ContractCompletenessV2Tests, because the rule still guards the _V2 classes"
  - "AcceptanceContract no longer implements IAsyncLifetime: without the v1 skip both methods were empty"

requirements-completed: []

coverage:
  - id: D1
    description: "legacy/, the V1 acceptance suite and what existed only for them are gone, and the suite passes"
    requirement: "REL-04"
    verification:
      - kind: other
        ref: "Task 1 verify of 09-11-PLAN.md: folders absent, grep for v1 names empty, Release build 0 warnings, all test projects 0 failed, skip gate with -MinV2Results 359, lint-wiki 0 errors"
        status: pass
      - kind: unit
        ref: "scripts/test-scripts.ps1 (67 passed, 0 failed)"
        status: pass
    human_judgment: false
  - id: D2
    description: "CLAUDE.md and the wiki describe the repository without v1"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 2 verify of 09-11-PLAN.md (grep counts on CLAUDE.md, no legacy/ in about.md, index.md and behaviour pages, lint-wiki 0 errors)"
        status: pass
      - kind: manual_procedural
        ref: "every command of CLAUDE.md run once; both dotnet run forms under the start rule"
        status: pass
    human_judgment: true
    rationale: "Greps show which words are gone, not that every rule kept its strength."

duration: about 45min
completed: 2026-12-29
status: complete
---

# Phase 9 Plan 11: Delete v1 Summary

**`legacy/` and the V1 acceptance suite are deleted with their dependents; the repository builds and tests one
app, and CLAUDE.md and the wiki speak of v1 as history at the tag `v1.0.2`.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `e85e206` | chore(09-11): delete v1 and what existed only for it |
| 2 | `f2f14d0` | docs(09-11): CLAUDE.md and the wiki describe the repository without v1 |

Commit 1: 139 files, 106 of them deletions. The changes under `src/` are comments only.

Before the deletion, what was left of the two folders after `git rm` was listed: only files under `bin/` and
`obj/`. The tags v1.0.0, v1.0.1 and v1.0.2 are unchanged.

Precondition of Task 1: the summaries of 09-01 to 09-10 exist and none reports an open item that needs v1.

## Test counts

Full run of every test project before the deletion and after it, on this PC, Release.

| Project | Before | After | Difference |
|---|---|---|---|
| Acceptance | 429 | 429 | 6 removed, 6 moved in |
| Core.Tests | 1579 | 1569 | 10 removed |
| App.Tests | 1435 | 1432 | 3 removed |
| Acceptance.V1 | 375 | gone | 375 removed |
| All | 3818 (61 skipped) | 3430 (36 skipped) | 0 failed both times |

`_V2` results: 356 of 359 pass, before and after. The other 3 are skips the gate allows; none is pending.

### Deleted v2-side tests

| Test | Results | Reason |
|---|---|---|
| `ResourceKeyTests.Copied_resource_files_are_byte_identical_to_their_legacy_originals` | 3 | compared with the v1 files |
| `StrictnessTests.Legacy_v1_evaluates_non_strict` | 1 | evaluated the v1 project |
| `StrictnessTests.Every_v2_project_evaluates_strict`, row of the V1 suite | 1 | the project is gone |
| `KnownGamesCatalogTests.The_embedded_table_is_byte_identical_to_the_reviewed_legacy_file` | 1 | compared with the v1 file |
| `ProjectReferenceTests.Only_the_v1_acceptance_adapter_references_legacy` | 7 | there is no v1 code left to reference |
| `DecisionSkipReasonTests` (six facts) | 6 | the class it tested is gone |

The 375 results of the V1 project were the contract classes against v1, `V1MessageMapTests` and
`ContractCompletenessTests`. The last one moved (see Deviations).

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | every part passed. `dotnet test` ran as one call per project at the same time (plan note), not as one solution call |
| `scripts/test-scripts.ps1` | 67 passed, 0 failed |
| Task 2 verify command | exit 0, `Wiki lint: 0 error(s), 0 warning(s).` |
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| `dotnet test SavegameBunker.sln -c Release` | first run: 1 failure in App.Tests (below). Rerun: exit 0, 423 + 1547 + 1424 passed |
| `dotnet run ... SavegameBunker.App` without argument, under the start rule | window opened, open list was `games.json` beside the built exe, closed by its window |
| `dotnet run ... -- <invented list>`, under the start rule | window opened with that list, closed by its window |
| `scripts/test-linux-leg.ps1` | exit 0; 1998 results, 0 failed; 317 of 359 `_V2` pass, the rest skipped for the platform |
| Owner's data folder | listed before and after: the same |

The commands of CLAUDE.md were run with `-c Release` (phase rule), not in the Debug form CLAUDE.md shows.
No `games.json` lay beside the built exe before the start; the one the run wrote was removed.

The one failure: `BackupFolderChooserTests.Cancelling_the_first_backup_dialog_changes_no_file_starts_no_backup_and_says_so`,
at `Assert.True(Shell.BackUpCommand.CanExecute(null))`. No App code changed. It passed in the two earlier full
runs, in a run of its class (27 of 27) and in the rerun. Logged in `deferred-items.md`.

## Deviations from Plan

**1. [Rule 2] The self-tests of the completeness guard would have gone with v1**
- **Found during:** Task 1
- **Issue:** `ContractCompleteness` stays and guards the `_V2` subclasses, but its only self-tests were in the
  V1 project. The research did not list them.
- **Fix:** the six facts are in `ContractCompletenessV2Tests` with the `_V2` suffix; the editorconfig section
  for their sample classes points at that file.
- **Commit:** `e85e206`

**2. [Rule 1] Comments that the deletion made untrue, in files the plan did not list**
- `BackupContract`, `BackupLayoutContract`, `RestoreContract`, `RobustnessContract`, `IBackupDriver`,
  `IStatusDriver`, `ContractCompletenessV2Tests` spoke of the v1 skip or driver. Comment changes only.
- **Commit:** `e85e206`

**3. [Rule 1] Wiki pages outside the plan's list spoke of the v1 adapter as present**
- Thirteen behaviour, concept, invariant and case pages: text changed to the past tense, no behaviour entry
  changed. `about.md` says once what the remaining "skipped on v1" notes mean.
- **Commit:** `f2f14d0`

**4. README bullet (asked for in the dispatch)**
- The list of files under `%LOCALAPPDATA%\SavegameBunker` now names the path of the open games list, as
  SPEC.md does.
- **Commit:** `f2f14d0`

## Deferred Issues

In `deferred-items.md`: the once-failed test above, and the comments of `scripts/check-test-skips.ps1` that
still say CI passes `-MinV1Results 1` and name `DecisionSkipReason` (the plan forbids changing the script).

## For the owner

`SavegameBunker.FixtureGen` and the V1 adapter are not part of the tag `v1.0.2`. After this plan they exist
only in the history of this branch, which the history options of D-02 (09-13) would condense.

## Known Stubs

None.

## User Setup Required

None.

## Next Phase Readiness

This is the last commit of the phase that changes code or tests, apart from fixes that 09-12 or the owner ask
for. REL-01 and REL-04 stay open until the later plans that list them.

## Note on `actuals`

`tokens` is the diff alone (about 1,000,000 characters, nearly all of it deleted v1 code), without the files
read and the test output. `basis` is left out, so the figure does not calibrate estimates.

## Self-Check: PASSED

Both task commits are ancestors of HEAD, the two deleted folders are absent and the coverage classifier reports
no error.
