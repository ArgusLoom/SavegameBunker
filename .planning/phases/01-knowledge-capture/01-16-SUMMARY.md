---
phase: 01-knowledge-capture
plan: 16
subsystem: wiki
tags: [wiki, unmapped-tests, view-model-tests, ui-behaviour, pitfalls]

requires:
  - phase: 01-knowledge-capture
    provides: "01-04 lint and unmapped skeleton, 01-12 BHV-UI-001 to 057, 01-15 BHV-STATUS blocks, 01-11 note that SharedTemplates is asserted only in the Add Game dialog tests"
provides:
  - "returns/01-16-returns.md: unmapped rows for all 34 classes (425 methods), each class marked set ingested, for merger 01-18"
  - "behaviors/ui-main-window.md and ui-dialogs.md: BHV-UI-058 to 061 added, nine existing blocks extended"
  - "pitfalls/: ui-busy-gating, ui-progress-on-the-thread-pool, ui-readonly-grid-bindings, ui-dialog-thread-marshalling, ui-silent-resource-failures"
affects: [01-17, 01-18, 01-20]

actuals:
  tokens: 31000
  tasks: 3
  commits: 4
plan_head_before: 1d6d5bbbdb058eecc3d028cd00cbba2701ae8dbb
plan_head_after: 957ed38b8e145e0dc28803ba6c18f9b96fb9f6a7

tech-stack:
  added: []
  patterns:
    - "A test class whose methods share one reason and one pointer is one Class.* row with the inventory count; otherwise per-method rows"
    - "duplicate: BHV-UI-nnn marks a test whose rule is held by a prose block; vm-structure is kept for property wiring, command re-query and notification order"

key-files:
  created:
    - .planning/phases/01-knowledge-capture/returns/01-16-returns.md
    - docs/wiki/pitfalls/ui-busy-gating.md
    - docs/wiki/pitfalls/ui-progress-on-the-thread-pool.md
    - docs/wiki/pitfalls/ui-readonly-grid-bindings.md
    - docs/wiki/pitfalls/ui-dialog-thread-marshalling.md
    - docs/wiki/pitfalls/ui-silent-resource-failures.md
  modified:
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/behaviors/ui-dialogs.md

key-decisions:
  - "Seven leaf classes are leaf-copy (known-games table, two formatters, drive hints, help path, URL builder, resource keys); five are listed per method because Phase 2 does not copy them"
  - "A test that pins an engine rule no contract holds is still listed (impl-detail, naming the gap), because 01-18 requires every class except ServiceContractTests to read ingested"
  - "No test is listed as vm-structure unless it pins wiring: property defaults, command re-query, notification order, token or memo bookkeeping"

requirements-completed: [KNOW-06, KNOW-01, KNOW-10]

coverage:
  - id: D1
    description: "All 34 classes have unmapped rows covering every method, with a reason from the vocabulary and a Knowledge now in pointer, and are marked set ingested"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "coverage loop over scripts/inventory-v1-tests.ps1 for the 12 leaf and the 22 view-model classes prints 0 MISSING; grep -c ' — set ingested$' gives 34; every BHV ID in the returns file is defined under docs/wiki/behaviors"
        status: pass
    human_judgment: false
  - id: D2
    description: "Class.* rows carry the inventory count"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "the generator asserts each Class.* count equals the inventory count and each per-method set equals the inventory set before it writes the file; 11 Class.* rows"
        status: pass
    human_judgment: false
  - id: D3
    description: "Every user-visible rule a view-model test pins is held by a BHV-UI block"
    requirement: "KNOW-10"
    verification:
      - kind: other
        ref: "lint-wiki.ps1 -AllowUnindexed: Wiki lint: 0 error(s), 85 warning(s). (new blocks complete, no duplicate ID)"
        status: pass
    human_judgment: true
    rationale: "Whether a row's pointer really holds the rule its test pinned was decided by reading names, assertions and, for the doubtful cases, bodies; no check compares them"
  - id: D4
    description: "UI pitfall pages follow the template and cite v1 tests, commits or UAT items"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -l '^type: pitfall' docs/wiki/pitfalls/ui-*.md gives 5; each page has a Rebuild checklist; lint reports no finding for them except not linked from index.md"
        status: pass
    human_judgment: false

duration: not captured (start time was not recorded in a persistent variable)
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 16: Unmapped view-model and leaf tests Summary

**All 425 view-model, coordinator and leaf tests are accounted for in the returns file with a reason and a pointer, four BHV-UI blocks and nine block extensions hold the rules no block held, and five UI pitfall pages carry the traps the tests guarded against.**

## Accomplishments

- Task 1 (`3736125`): 12 leaf classes. Seven are `leaf-copy` `Class.*` rows with their counts (KnownGamesCatalogTests 20, ElapsedFormatTests 15, DriveHintsTests 11 with the destination invariant, RelativeTimeConverterTests 9, HelpPathTests 8, WikiUrlTests 4, ResourceKeyTests 2). DirectoryWalkTests, DropFolderTests, ShellOpenTests, CrashReportTests and StringsTests (31 methods) are per-method rows pointing at the BHV-UI or BHV-STATUS block that holds the rule.
- Task 2 (`5e90b96`, log entry `456b8b1`): 22 view-model and coordinator classes, 325 methods. Four are `Class.*` rows (ScanHitRowViewModelTests 2, AboutDialogViewModelTests 3, MainViewModelStartupHealthTests 4, AddGameFlowTests 1); the rest are per method. Rows are mostly `duplicate: BHV-UI-nnn` with engine IDs added where a contract also holds the rule; `vm-structure` is used only for wiring (command re-query on a flag flip, notification order, property defaults, claim order).
- New prose blocks: BHV-UI-058 (which note a row shows when several apply), BHV-UI-059 (a picked backup folder is stored with forward slashes), BHV-UI-060 (edits refused while the games list cannot be trusted), BHV-UI-061 (the crash report holds no stack frame or developer vocabulary).
- Extended blocks: BHV-UI-003 (whitespace counts as unset), 011 (ticks kept), 012 (a scan blocks only a scan), 013 (header box states, ticks survive more changes), 026 (file order), 038 (id derivation), 043 (the wiki button overrides a typed folder), 046 (case-insensitive id check), 049 (a vanished or locked archive is a failure).
- Task 3 (`957ed38`): busy gating, progress on the thread pool, read-only grid bindings and dialog thread marshalling, each with Trap, Symptom, Why it happens, What works, Rebuild checklist and Distilled from, plus the Index lines and the log entry in the returns file.

## Deviations from Plan

**1. [Rule 3 - Blocking] Engine-pinning tests are listed, not left out**
- **Found during:** Task 2
- **Issue:** the plan says a test that pins an engine rule with no contract is "not listed" and reported to 01-20, but the lint and plan 01-18 require every class to read ingested, which needs every method listed.
- **Fix:** the two RestorePickerDeleteTests methods that pin `BackupService.DeleteArchive` are listed as `impl-detail` with the gap named in the reason and BHV-UI-049 as the pointer. They are not `vm-structure`.
- **Files modified:** returns/01-16-returns.md
- **Commit:** `5e90b96`

**2. [Rule 2 - Missing critical] A fifth pitfall page**
- **Found during:** Task 1 and 3
- **Issue:** StringsTests and ResourceKeyTests guard two traps (a missing DynamicResource key renders the default, a lazily loaded string dictionary is not thread-safe) that none of the four named pages fits, so their pointers would have had no home.
- **Fix:** `pitfalls/ui-silent-resource-failures.md`.
- **Commit:** `957ed38`

**3. [Rule 1 - Gap in earlier plan] Existing blocks extended**
- **Found during:** Task 2
- **Issue:** nine blocks written by 01-12 left out a rule a test pins (listed above), so a `duplicate:` row would have pointed at a block that did not hold it.
- **Fix:** the detail was added in place, with the test as Evidence.
- **Commit:** `5e90b96`

**4. [Process] The Task 2 log entry went into its own commit (`456b8b1`)**, because the first generation of the returns file omitted it.

**Total deviations:** 4 (1 blocking, 1 missing functionality, 1 gap, 1 process). **Impact:** none on scope; the returns file and pages are what the plan asked for, plus one page.

## Engine gaps reported to plan 01-20

- `BackupService.DeleteArchive` has no contract test: success removes exactly that file, a vanished archive returns `Archive not found: {path}`, a locked archive returns a failure instead of throwing, access denied likewise. v1 reaches it only through `RestorePickerViewModelTests` (`A_locked_archive_fails_to_delete_without_crashing`, `An_archive_removed_since_it_was_listed_fails_instead_of_reporting_a_success`, `Confirming_a_delete_removes_exactly_that_one_file_and_updates_the_list`). The first two are listed with an `impl-detail` row and the third as a duplicate of BHV-UI-049. If 01-20 ports them, it must not name these v1 keys in a Ported from line (that would be a double claim); a new test with no Ported from line is enough.
- `CatalogSession` is app-layer, not engine; its rules are in BHV-UI-060, so no gap.

## Notes for the merger 01-18

- The returns file has 5 Index lines, 2 Log entries, 34 `set ingested` sections and no Invariant links.
- The unmapped rows reference BHV-UI-058 to 061, which exist on the main line now.
- Rows were not applied to `unmapped-v1-tests.md` (the merger does that); I checked them with the plan's coverage loop and a generator that asserts counts and method sets, not with the lint on the merged page.

## Known Stubs

None.

## Threat Flags

None. Documentation and returns only.

## Self-Check: PASSED

- Created files exist: `returns/01-16-returns.md`, the five `docs/wiki/pitfalls/ui-*.md` pages.
- Commits `3736125`, `5e90b96`, `456b8b1`, `957ed38` are ancestors of HEAD.
- Coverage loops report 0 MISSING for all 34 classes; 34 `set ingested` sections; 5 pitfall pages; lint `Wiki lint: 0 error(s), 85 warning(s).`
