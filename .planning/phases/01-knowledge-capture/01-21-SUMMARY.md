---
phase: 01-knowledge-capture
plan: 21
subsystem: wiki
tags: [wiki, exit-gate, merge, ci, knowledge-capture, sign-off]

requires:
  - phase: 01-knowledge-capture
    provides: "wave 6 returns of 01-19 and 01-20, the skip gate and CI wiring of 01-22 and 01-23, the lint and vocabulary of 01-04"
provides:
  - "docs/wiki fully indexed: all 46 v1 class sections in unmapped-v1-tests.md read Status: ingested"
  - "scripts/test-vocabulary.psd1 ExitGatePassed = $true, so the CI lint enforces the exit-gate rules from now on"
  - ".planning/WIKI-SCHEMA.md retired; its rules live in docs/wiki/about.md and CLAUDE.md"
  - "Owner sign-off on the V1Driver mapping, the UI acceptance script and both CI jobs"
affects: [02-skeleton-and-contracts]

actuals:
  tasks: 3
  commits: 3
plan_head_before: 99b1679
plan_head_after: 270364b

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - docs/wiki/index.md
    - docs/wiki/log.md
    - docs/wiki/about.md
    - docs/wiki/behaviors/unmapped-v1-tests.md
    - docs/wiki/concepts/layout-generators.md
    - docs/wiki/invariants/no-silent-failure.md
    - docs/wiki/invariants/untrusted-archive-limits.md
    - docs/wiki/invariants/absent-versus-malformed-catalog.md
    - docs/wiki/invariants/destination-is-the-users-choice.md
    - docs/wiki/invariants/save-folder-never-half-written.md
    - scripts/test-vocabulary.psd1
    - scripts/lint-wiki.ps1
    - .planning/MILESTONE-CONTEXT.md
  deleted:
    - .planning/WIKI-SCHEMA.md

key-decisions:
  - "The wave 6 merge also touched three invariant pages the plan did not list (absent-versus-malformed-catalog, destination-is-the-users-choice, save-folder-never-half-written), because the 01-20 returns named BHV-ROBUST IDs for them"
  - "layout-generators.md citations rewritten to full v1.0.2 repository paths, and its directory-symlink row corrected to match DirectoryWalk (the root is not link-checked); about.md gains the merge and review log ops already in use"
  - "Good lint fixtures pin -ExitGate off so they keep testing the pre-gate rules after the flag flip"

requirements-completed: [KNOW-01, KNOW-02, KNOW-03, KNOW-04, KNOW-05, KNOW-06, KNOW-07, KNOW-08, KNOW-09, KNOW-10]

coverage:
  - id: D1
    description: "Wave 6 returns merged; every v1 class ingested"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "check-returns-merged.ps1 -Merger 01-21: 2 file(s), 44 line(s) checked, 0 unmerged; Status: pending 0, Status: ingested 46"
        status: pass
    human_judgment: false
  - id: D2
    description: "Exit gate holds: full suite, skip gate with empty allowance, exit-gate lint"
    requirement: "KNOW-02"
    verification:
      - kind: other
        ref: "dotnet test -c Release: 782 + 52 (3 skipped) + 347 (25 skipped) passed, 0 failed; Skip gate: 1209 result(s), 1181 passed, 28 skipped, 0 failed; lint-wiki -ExitGate on: 0 error(s)"
        status: pass
    human_judgment: false
  - id: D3
    description: "v1 untouched: only the InternalsVisibleTo line differs from v1.0.2, tag not moved"
    requirement: "KNOW-03"
    verification:
      - kind: other
        ref: "git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests: one line (SavegameBunker.csproj, 1 0); v1.0.2^{commit} = 2eebb47"
        status: pass
    human_judgment: false
  - id: D4
    description: "Owner sign-off on mapping, UI script and CI"
    requirement: "KNOW-05"
    verification:
      - kind: other
        ref: "GitHub Actions on dev/refactoring at b3d31a5: test (windows-latest) and wiki-lint (ubuntu-latest) both success; owner typed approved on 2026-12-09"
        status: pass
    human_judgment: true
---

# Phase 1 Plan 21: Merge wave 6, exit gate, owner sign-off — Summary

**The knowledge-capture phase's exit gate holds locally and in CI, the wiki is fully ingested and
indexed, WIKI-SCHEMA.md is retired, and the owner approved the V1Driver mapping, the UI acceptance
script and both CI jobs.**

## Tasks

1. **Merge wave 6 returns** (`ae0f0b6`): returns of 01-19 and 01-20 applied verbatim; index gains
   the cases section, eight pitfalls, Robustness and the V1 driver mapping; ServiceContractTests
   ingested, so all 46 classes are; BHV-ROBUST IDs linked into five invariants.
2. **Exit gate** (`f409f0a`, `270364b`): `ExitGatePassed = $true`, allowance left empty; full suite,
   skip gate and exit-gate lint green; `layout-generators.md` citations fixed to full v1.0.2 paths;
   WIKI-SCHEMA.md compared with about.md and CLAUDE.md and removed.
3. **Owner sign-off** (checkpoint): approved on 2026-12-09, after the phase code review's 17
   warnings were fixed (`01-REVIEW-FIX.md`) and CI ran green on the fixed branch.

## Deviations

- Three invariant pages outside `files_modified` were edited by the merge, as listed under
  key-decisions; the plan's action allows this ("If a returns file names another invariant page,
  edit it too and list it in the summary").
- The plan's SUMMARY was written after the sign-off, in a later session, because the run that
  completed Tasks 1 and 2 ended at the checkpoint.

## Open items

- Code review Info findings IN-01 to IN-07 remain open (outside the fix scope); see
  `01-REVIEW-DISPOSITION.md`.
- The lint's one standing warning: `docs/wiki/invariants/no-registry.md` has an empty
  `verified_by` list.
