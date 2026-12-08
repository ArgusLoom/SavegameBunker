---
phase: 01-knowledge-capture
plan: 04
subsystem: testing
tags: [powershell, wiki-lint, fixtures, v1-coverage, exit-gate]

requires:
  - phase: 01-knowledge-capture
    provides: "tracer lint, inventory-v1-tests.ps1, test-vocabulary.psd1 (01-01) and the wiki skeleton (01-22)"
provides:
  - "scripts/lint-wiki.ps1 enforcing WIKI-SCHEMA section 7 plus the Phase 1 cross-reference rules, with -ExitGate auto|on|off and -V1InventoryFile"
  - "ExitGatePassed switch in scripts/test-vocabulary.psd1"
  - "27 lint fixture cases (24 bad, 3 good) run by scripts/test-scripts.ps1"
  - "docs/wiki/behaviors/unmapped-v1-tests.md with 46 pending class sections (676 methods)"
affects: [01-05, 01-06, 01-07, 01-08, 01-09, 01-10, 01-11, 01-13, 01-14, 01-15, 01-16, 01-17, 01-18, 01-20, 01-21]

actuals:
  tokens: 25000
  tasks: 3
  commits: 3
plan_head_before: 9b6d5bdb9cce0ef7dbf8d82ba5863a71119d255f
plan_head_after: eeaea814e779842ca3d167ae3be2df2939f19bd8

tech-stack:
  added: []
  patterns:
    - "Lint rules are regex-only; wiki and test text are never executed"
    - "Deferred schema rules are promoted by one switch ($deferred level) instead of per-rule flags"
    - "Fixtures pass enum parameters through LiteralArguments, paths through Arguments"

key-files:
  created:
    - docs/wiki/behaviors/unmapped-v1-tests.md
    - .planning/phases/01-knowledge-capture/returns/01-04-returns.md
    - scripts/fixtures/lint-wiki/ (24 new case folders)
  modified:
    - scripts/lint-wiki.ps1
    - scripts/test-vocabulary.psd1
    - scripts/test-scripts.ps1

key-decisions:
  - "lint-wiki.ps1 does not pin the log.md op set; it checks the heading shape and date only, so 01-03's create op passes"
  - "A pending class section is one warning naming its gap size, not one warning per method; with the exit gate on it is one error"
  - "Citations at v1.0.2 are checked against one git ls-tree listing instead of one git cat-file per path"
  - "A missing unmapped page or inventory is silent until the gate is on, then an error"

patterns-established:
  - "Exit-gate promotion: $deferred = error when -ExitGate on (or ExitGatePassed true), else warning"
  - "Unmapped page rows: Class.* needs Count equal to the inventory and excludes other rows and Ported-from keys"

requirements-completed: [KNOW-01, KNOW-02, KNOW-04, KNOW-06, KNOW-10]

duration: ~40min (start time was not captured; estimate)
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 04: Full wiki lint and unmapped-tests skeleton Summary

**Wiki lint now enforces every WIKI-SCHEMA section 7 rule plus decision-ID, trait, v1-coverage, citation and FI/UIA checks, each proven by a fixture, and the 46-class unmapped skeleton is in place.**

## Performance

- **Duration:** ~40 min (start time not captured)
- **Completed:** 2026-12-08T08:46Z
- **Tasks:** 3
- **Files modified:** 108 (3 scripts, 2 wiki/planning files, 103 fixture files)

## Accomplishments

- `scripts/lint-wiki.ps1` is complete: frontmatter enums and sources forms, wikilinks outside code, broken or repository-leaving relative links, duplicate IDs, incomplete prose blocks, log order (equal dates allowed, index order unchecked), Decision/Behavior/Slice trait rules, v1 coverage with UD-4 `Class.*` counts and double claims, citations at the tag, FI and UIA cross-checks.
- `-ExitGate auto|on|off` promotes exactly the schema's deferred warnings (missing Test target, unknown Behavior trait, missing `@v1.0.2` file, pending sections, uncovered active features). `auto` follows `ExitGatePassed` in `scripts/test-vocabulary.psd1`, currently `$false`.
- The accepted decision list lives only in `scripts/test-vocabulary.psd1` (UD-1); `grep -c OD13 scripts/lint-wiki.ps1` is 0.
- 27 fixture cases pass in `scripts/test-scripts.ps1` (29 total with the two skip-gate cases): 24 bad cases and 3 good cases.
- `docs/wiki/behaviors/unmapped-v1-tests.md` holds 46 `Status: pending` sections generated from the inventory (676 methods). The real wiki lints at 0 errors with `-AllowUnindexed`; with `-ExitGate on` it reports 62 errors, which is the work left for later plans (46 pending sections plus the existing `@v1.0.2` citation problems).

## Task Commits

1. **Task 1: Page-level rules** - `71af26d` (feat). Contains the whole `lint-wiki.ps1`, because the page-level and cross-reference rules were written as one script and cannot be split by file.
2. **Task 2: Cross-reference rules** - `f6d6143` (feat). `ExitGatePassed` plus the cross-reference fixtures.
3. **Task 3: Unmapped skeleton** - `eeaea81` (docs). Page and returns file.

**Plan metadata:** committed after this file (docs: complete plan).

## Files Created/Modified

- `scripts/lint-wiki.ps1` - full lint, regex only, no execution of wiki or test text
- `scripts/test-vocabulary.psd1` - adds `ExitGatePassed = $false`
- `scripts/test-scripts.ps1` - adds `LiteralArguments` to the case format
- `scripts/fixtures/lint-wiki/*` - one folder per rule, each with `case.psd1`
- `docs/wiki/behaviors/unmapped-v1-tests.md` - 46 pending sections
- `.planning/phases/01-knowledge-capture/returns/01-04-returns.md` - index line and `create` log entry for the merger

## Decisions Made

- **Log op set not pinned (answers the 01-03 note).** WIKI-SCHEMA section 7 lists no op rule, so the lint checks only `## [YYYY-MM-DD] <op> | <subject>` shape and date order. `good-equal-log-dates` proves a `create` op passes. This plan's returns file also uses `create`, as the plan says. `docs/wiki/log.md` and `about.md` list only `ingest|query|lint|update`; plan 01-06 (CLAUDE.md "The Wiki" and about.md) or the merger should either add `create` to that list or relabel the two `create` entries before the schema file is deleted.
- **Pending sections warn once per class.** A per-method warning would print 676 lines.
- **Citation lookup uses one `git ls-tree -r --name-only v1.0.2`.** Same answer as `git cat-file -e` per path, one process. A missing tag yields one finding at the deferred level, not a crash.
- **Missing unmapped page.** Silent when the gate is off and no `-V1InventoryFile` is given (so fixtures without the page stay minimal); an error when the gate is on.
- **Extra checks beyond the plan text, all error-level and cheap:** a Ported-from key that is not a v1 test, an unmapped row naming a non-v1 test or a class other than its section, a `Methods at v1.0.2` line that disagrees with the inventory, an unmapped row with an empty or unresolvable `Knowledge now in` (BHV IDs must exist), FI status format, a UIA item without a **Covers** line, a Decision trait outside Contracts.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `Read-Frontmatter` dropped empty lists**
- **Found during:** Task 1 (first run on the real wiki: "requires a non-empty sources list" on pages that had sources)
- **Issue:** `$fields[$key] = if ($value) {...} else { [List]::new() }` unrolls the empty list to `$null`, so every `key:` followed by `- item` lines lost its list. The tracer fixtures had no lists, so it never showed.
- **Fix:** assign in each branch of an `if` statement.
- **Files modified:** `scripts/lint-wiki.ps1`
- **Verification:** real wiki now parses `sources`; `bad-empty-sources` still fails as intended.
- **Committed in:** `71af26d`

**2. [Rule 3 - Blocking] Fixture runner could not pass `-ExitGate on`**
- **Found during:** Task 2
- **Issue:** `test-scripts.ps1` treats every string argument as a path to resolve against the case folder, so an enum value like `on` became a path.
- **Fix:** added an optional `LiteralArguments` hashtable to the case format, passed through unchanged.
- **Files modified:** `scripts/test-scripts.ps1` (not in the plan's file list)
- **Verification:** `bad-trait-unknown-id-exitgate` and the other four `-ExitGate on` cases pass.
- **Committed in:** `71af26d`

**3. [Rule 2 - Missing critical] 13 fixtures beyond the 14 listed**
- **Found during:** Tasks 1 and 2
- **Issue:** The must-have truths name rules (empty sources, outside-repo links, empty and out-of-place Decision traits, pending section at the gate, missing Test target at the gate, missing citation at the gate, UIA covering an unknown FI, uncovered active FI at the gate, status enum, source forms) that the listed 14 fixtures do not exercise.
- **Fix:** added `bad-link-outside-repo`, `bad-status-enum`, `bad-empty-sources`, `bad-source-form`, `bad-empty-decision-trait`, `bad-decision-outside-contracts`, `bad-exitgate-test-missing`, `bad-exitgate-citation`, `bad-exitgate-pending`, `bad-uia-unknown-fi`, `bad-fi-uncovered-exitgate`.
- **Committed in:** `71af26d`, `f6d6143`

---

**Total deviations:** 3 (1 bug, 1 blocking, 1 missing critical)
**Impact on plan:** No scope creep beyond the lint's own proof. The plan's "12 bad and 2 good" became 24 bad and 3 good in the folder (the extra counts include the two earlier tracer fixtures).

## Issues Encountered

- The real wiki lint without `-AllowUnindexed` still reports one error (`concepts/layout-generators.md` is not in `index.md`; 01-03's index line waits in its returns file for merger 01-08). Task 1's acceptance line "real wiki, 0 errors" is therefore met only with `-AllowUnindexed`, which is what the plan's verification section and the CONVENTIONS section 7 prescribe for non-merger plans.
- 17 warnings on the real wiki: `concepts/layout-generators.md` cites bare file names (`BackupServiceTests.cs@v1.0.2`, `ReparseFile.cs@v1.0.2`, `BackupService.cs@v1.0.2`, `PathCompare.cs@v1.0.2`) that are not paths at the tag. They are warnings now and become errors at the exit gate, so the page needs full paths (`tests/SavegameBunker.Tests/...`, `src/SavegameBunker/...`) before then. That is 01-03's page, outside this plan's files; the merger or 01-21 should fix it.
- A `[ASSUMPTION]` in the plan held: a key in a pending section counts as listed-pending (warning), and a key ported twice is allowed while ported-and-listed is a double claim.

## Known Stubs

None. The 46 empty tables in `unmapped-v1-tests.md` are the intended skeleton; each port plan fills its classes.

## Threat Flags

None. The lint adds no network, auth or write surface; `T-01-09` (no `Invoke-Expression`, `iex`, scriptblock creation: grep count 0), `T-01-10` (links leaving the repository are errors, `Test-Path -LiteralPath` only) and `T-01-11` (double claims, wrong `Class.*` counts and incomplete ingested sections are errors) are mitigated and fixture-proven.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Port plans can set their class sections `Status: ingested` and add rows; the lint will fail any lost v1 test.
- Plan 01-21 flips `ExitGatePassed` and must first clear the pending sections and the bare-name citations above.
- Merger 01-08 applies this plan's returns (index line, `create` log entry) and 01-03's.

## Self-Check: PASSED

Created files exist; commits `71af26d`, `f6d6143`, `eeaea81` are ancestors of HEAD; `pwsh -NoProfile -File scripts/test-scripts.ps1` reports 29 passed, 0 failed; `pwsh -NoProfile -File scripts/lint-wiki.ps1 -AllowUnindexed` reports 0 errors.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*
