---
phase: 02-skeleton-and-contracts
plan: 14
subsystem: build-layout
tags: [legacy, v1, msbuild, solution, release-workflow, wiki]

requires:
  - phase: 01-acceptance-suite
    provides: v1 test inventory (unmapped-v1-tests, v1-baseline) that lets tests/SavegameBunker.Tests be deleted
  - phase: 02-skeleton-and-contracts
    provides: plan 02-01 Core project, V2 skip gate and Acceptance project layout
provides:
  - legacy/SavegameBunker (v1 app, 79 exact renames) and legacy/SavegameBunker.FixtureGen
  - legacy/Directory.Build.props (chains to the root props only) and legacy/.editorconfig (root)
  - SavegameBunker.sln with a legacy solution folder and without the v1 unit-test project
  - release.yml publishing v1 from legacy/
affects: [02-02, 02-04, 02-13, 02-15, phase-3]

actuals:
  tokens: 3000
  tasks: 2
  commits: 2
plan_head_before: 22e708e4de7f27785d32aa2d72c97efd41c0a527
plan_head_after: 423c27f3dfa3bbd244afe69db99f18687ae182d3

tech-stack:
  added: []
  patterns:
    - "legacy/ chains to the root props with GetPathOfFileAbove so strictness added to src/ and tests/ never reaches v1"

key-files:
  created:
    - legacy/Directory.Build.props
    - legacy/.editorconfig
  modified:
    - SavegameBunker.sln
    - tests/SavegameBunker.Acceptance.V1/SavegameBunker.Acceptance.V1.csproj
    - legacy/SavegameBunker.FixtureGen/SavegameBunker.FixtureGen.csproj
    - .github/workflows/release.yml
    - CLAUDE.md
    - README.md
    - tests/SavegameBunker.Acceptance/Fixtures/README.md
    - docs/wiki/concepts/fixture-corpus.md
    - docs/wiki/log.md

key-decisions:
  - "Rename check baseline is the pre-move HEAD (22e708e), not 3bb1003, because the owner changed six v1 files after the plan was written"
  - "Wiki @v1.0.2 source references and the V1Driver provenance strings keep their old src/ and tests/ paths: they name files as the tag holds them"
  - "test.yml is left to plan 02-13 as the plan says, so its NuGet cache key still names the old csproj path until then"

requirements-completed: [ARCH-01]

duration: 15min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 14: v1 into legacy/ Summary

**v1 now builds, tests and ships from `legacy/SavegameBunker` with every one of its 79 files an exact rename, evaluating `TreatWarningsAsErrors=false` and `AnalysisLevel=latest` through a props file that chains to the root only; the v1 unit-test project is gone.**

## Performance

- **Duration:** about 15 min
- **Completed:** 2026-12-10
- **Tasks:** 2
- **Files:** 79 renamed, 51 deleted, 2 created, 9 edited

## Accomplishments

- `git mv` of the app and of the FixtureGen project (the latter with its single ProjectReference fixed to `..\SavegameBunker\SavegameBunker.csproj`); stale `bin`/`obj` removed so nothing points at the old paths.
- `legacy/Directory.Build.props` imports the root props through `GetPathOfFileAbove`; `legacy/.editorconfig` stops the lookup. `dotnet msbuild -getProperty` confirms both values.
- `tests/SavegameBunker.Tests` removed from the index, disk and solution; the v1 app sits in a new `legacy` solution folder.
- `Acceptance.V1` references the moved project: 348 passed, 25 skipped, 0 failed; the skip gate accepts the TRX. Whole-solution `dotnet test`: Acceptance 85 passed / 53 pending skips, V1 348 passed.
- `release.yml` names `legacy/SavegameBunker/SavegameBunker.csproj` three times (cache key, `<Version>` read, publish). CLAUDE.md, README.md and the fixture documents name the new paths. Wiki lint: 0 errors (the one warning, empty `verified_by` on `invariants/no-registry.md`, is the known Phase 2 item).

## Task Commits

1. **Task 1: Move v1, isolate it, delete the v1 unit tests, repoint sln and V1 suite** - `72dd423` (refactor)
2. **Task 2: Repoint release workflow and command paths, wiki log entry** - `423c27f` (chore)

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Rename-check baseline 3bb1003 no longer matches the tree**
- **Found during:** Task 1
- **Issue:** `git diff 3bb1003 -- src/SavegameBunker` already showed six changed files (owner commits `cccdc11` and `1ebe7fc`, known-games table), so the plan's literal check could never print 79.
- **Fix:** ran the same check against the pre-move HEAD `22e708e` (before commit, working tree vs HEAD) and again after the move commit (`22e708e` vs HEAD): both print 79 with no non-R100 line. The files moved byte-identical as they stood, as the project notes require.
- **Files modified:** none (verification only)

**2. [Rule 3 - Blocking] Stale plan-ledger file**
- **Found during:** Task 1, ledger setup
- **Issue:** `.git/gsd-plan-head-before-02-14` already held `4d241c3`, left by an earlier run, so `commits:` would have been measured from the wrong base.
- **Fix:** overwrote it with the real pre-plan HEAD `22e708e` before the first commit.

**3. [Note] `root = true` comment wording**
- The first draft of `legacy/.editorconfig` repeated the phrase in its comment, which would have made the plan's `grep -c 'root = true'` print 2. The comment was reworded; the count is 1.

---

**Total deviations:** 2 auto-fixed (1 bug, 1 blocking), 1 note
**Impact on plan:** none on scope; all acceptance criteria met with the baseline change.

## Issues Encountered

- The plan's verify chain starts with `Remove-Item -ErrorAction SilentlyContinue` through `pwsh -Command`; on a missing folder pwsh exits 1 and short-circuits the `&&` chain. I ran the steps one by one instead (all pass).
- `git add` and `git diff` print LF-to-CRLF warnings on touched files; no EOL-only changes were committed.

## Known Stubs

None.

## Threat Flags

None. T-02-02 is mitigated as planned: isolation proven by `-getProperty`, the R100 check proves no v1 byte changed.

## User Setup Required

None.

## Next Phase Readiness

- Plan 02-02 can add strict props under `src/` and `tests/`; `legacy/` already sits outside them.
- Plan 02-13 must repoint `test.yml` (its NuGet cache key still hashes `src/SavegameBunker/SavegameBunker.csproj`).
- Plan 02-04 owns the ARCH-08 wording in CLAUDE.md.
- `legacy/SavegameBunker.FixtureGen/Program.cs` still prints the old `tests/SavegameBunker.FixtureGen` path into a generated README; the file is frozen by the plan, so the fixture README was edited by hand instead.

## Self-Check: PASSED

- legacy/Directory.Build.props, legacy/.editorconfig, legacy/SavegameBunker/SavegameBunker.csproj, legacy/SavegameBunker.FixtureGen/Program.cs exist; tests/SavegameBunker.Tests does not.
- Commits `72dd423` and `423c27f` are ancestors of HEAD.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
