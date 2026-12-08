---
phase: 01-knowledge-capture
plan: 23
subsystem: infra
tags: [github-actions, ci, powershell, wiki-lint, trx, skip-gate]

requires:
  - phase: 01-knowledge-capture
    provides: "01-22: scripts/lint-wiki.ps1, scripts/test-scripts.ps1, scripts/check-test-skips.ps1, scripts/skip-allowance.json"
provides:
  - ".github/workflows/wiki-lint.yml: ubuntu-latest lint plus script self-tests with full history and tags"
  - "test.yml: dev/refactoring push trigger, trx logger, capability diagnostics, hashFiles-guarded pending-skip gate"
affects: [01-24, 01-04, 01-05]

actuals:
  tokens: 800
  tasks: 2
  commits: 2
plan_head_before: 6b86acd75266eca8072496f65727d0cb4f47bcd4
plan_head_after: d5f2fef67c7b424916ddf44f5d28809f9d5b3237

tech-stack:
  added: []
  patterns:
    - "Workflow steps that call repo scripts are guarded by hashFiles so a hotfix branch without the scripts still passes"
    - "No GitHub expression inside any run: line; checkout pinned by SHA with the version comment"

key-files:
  created:
    - .github/workflows/wiki-lint.yml
  modified:
    - .github/workflows/test.yml

key-decisions:
  - "Capability diagnostics step uses if: !cancelled() so the runner group list still prints when the Test step fails"
  - "Wiki-lint job runs on dev/refactoring and main pushes plus every pull request, filtered by docs/wiki, tests, scripts and the workflow file"

requirements-completed: [KNOW-02, KNOW-09]

coverage:
  - id: D1
    description: "wiki-lint.yml parses, checks out with fetch-depth 0 and fetch-tags, and runs the lint and self-tests on ubuntu-latest"
    requirement: "KNOW-02"
    verification:
      - kind: other
        ref: "python yaml.safe_load .github/workflows/wiki-lint.yml; grep fetch-depth: 0; pwsh -NoProfile -File scripts/test-scripts.ps1 prints 'Script self-tests: 40 passed, 0 failed.'"
        status: pass
    human_judgment: true
    rationale: "The job has not run on a real GitHub runner; the plan forbids pushing or triggering remote CI, so only local YAML parsing and the self-tests were checked"
  - id: D2
    description: "test.yml writes trx, runs diagnostics and the hashFiles-guarded skip gate, with all three action pins unchanged"
    requirement: "KNOW-09"
    verification:
      - kind: other
        ref: "python yaml.safe_load .github/workflows/test.yml; diff of 'uses:' lines against 8db835c exits 0; grep hashFiles(...check-test-skips.ps1...) count 1"
        status: pass
    human_judgment: true
    rationale: "The Windows job has not run remotely; trx output and the gate on windows-latest are verified only by the first push to dev/refactoring"

duration: 6min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 23: CI wiring for the wiki lint and skip gate Summary

**ubuntu wiki-lint workflow (full history and tags, lint plus script self-tests) and a trx logger, capability diagnostics and hashFiles-guarded pending-skip gate on the Windows test job**

## Performance

- **Duration:** about 6 min (start time not captured; estimated from clock)
- **Completed:** 2026-12-08T09:10Z
- **Tasks:** 2
- **Files modified:** 2 (1 created, 1 modified)

## Accomplishments

- `.github/workflows/wiki-lint.yml` runs `./scripts/lint-wiki.ps1` and `./scripts/test-scripts.ps1` with `shell: pwsh` on `ubuntu-latest`, with `fetch-depth: 0` and `fetch-tags: true` so the lint can read `v1.0.2`. Triggers: push to `dev/refactoring` and `main`, and pull requests, for `docs/wiki/**`, `tests/**`, `scripts/**` and the workflow file.
- `test.yml` now also triggers on push to `dev/refactoring`, passes `--logger trx --results-directory TestResults` to `dotnet test`, prints `whoami /groups` as non-failing diagnostics, and runs `check-test-skips.ps1` only when `hashFiles('scripts/check-test-skips.ps1') != ''`, so a v1.0.x hotfix on main without the scripts still passes.
- All three existing action SHA pins are unchanged and in order; no `run:` line contains a `${{ }}` expression; `permissions: contents: read` on both files.

## Task Commits

1. **Task 1: ubuntu wiki-lint job** - `028908b` (feat)
2. **Task 2: trx plus skip gate on the Windows test job** - `d5f2fef` (feat)

**Plan metadata:** committed separately (docs: complete plan)

## Files Created/Modified

- `.github/workflows/wiki-lint.yml` - new lint and self-test job
- `.github/workflows/test.yml` - push trigger, trx logger, diagnostics step, skip gate step, header comment

## Decisions Made

- The diagnostics step carries `if: ${{ !cancelled() }}` (an expression in `if:`, not in `run:`) so the runner capability list is printed even when tests fail, which is when it is most useful. `continue-on-error: true` keeps it from ever failing the job.
- The pending-skip gate keeps the default `success()` condition: if tests fail the job is already red and trx may be partial.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- `scripts/lint-wiki.ps1` run without `-AllowUnindexed` currently reports 14 errors, all "page is not linked from index.md" for wiki pages created by earlier wave plans, plus 71 warnings (pending unmapped v1 tests). This is the documented wave-3 state (only merger plans run the lint without `-AllowUnindexed`, see the 01-22 summary). The new wiki-lint job runs the lint without that flag, as the plan specifies, so it will be red on dev/refactoring until the merger plan indexes those pages. Not fixed here: out of scope for a CI-wiring plan.
- The self-test runner reports 40 cases (the 01-22 summary says 4; later plans added fixtures). All pass.
- Git prints LF/CRLF warnings on add; informational.
- `.git/gsd-plan-head-before-01-23` was written from HEAD `6b86acd` before the first commit, so `commits: 2` is measured.

## Known Stubs

None.

## Threat Flags

None. T-01-01 is mitigated: no `${{ }}` in any `run:` line, `permissions: contents: read`, actions pinned by SHA, existing pins verified unchanged against `8db835c`.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- CI is wired; remote behaviour is unverified because the plan forbids pushing. The first push to `dev/refactoring` is the real test of both workflows.
- Expect the wiki-lint job red until the merger plan (01-24) links every wiki page from `docs/wiki/index.md`.

## Self-Check: PASSED

- Created file `.github/workflows/wiki-lint.yml` exists; commits `028908b` and `d5f2fef` are ancestors of HEAD.
- Acceptance criteria re-run: `runs-on: ubuntu-latest` count 1, `fetch-tags: true` count 1, `dev/refactoring` count 2 in test.yml, `hashFiles(...)` count 1, no `${{` on any `run:` line in either file, `uses:` pin diff against `8db835c` exits 0.
- Plan verification re-run: both workflows parse with PyYAML, both referenced scripts exist, self-tests print `Script self-tests: 40 passed, 0 failed.`

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*
