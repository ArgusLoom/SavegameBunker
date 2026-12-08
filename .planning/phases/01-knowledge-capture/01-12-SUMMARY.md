---
phase: 01-knowledge-capture
plan: 12
subsystem: wiki
tags: [wiki, feature-inventory, ui-behaviour, prose-blocks, parity-checklist]

requires:
  - phase: 01-knowledge-capture
    provides: "01-04 lint rules (FI rows, prose-block fields, citations at v1.0.2), 01-06 about.md and the CONVENTIONS section 6 formats"
provides:
  - "behaviors/feature-inventory.md: 46 FI rows (43 active, 3 deferred) naming every user-visible v1 function, each linked to its prose blocks"
  - "behaviors/ui-main-window.md: BHV-UI-001 to 036, prose blocks for the main window"
  - "behaviors/ui-dialogs.md: BHV-UI-037 to 057, prose blocks for dialogs, startup prompt and message surfaces"
  - "returns/01-12-returns.md for merger 01-17 (three index lines, two log entries, no unmapped rows)"
affects: [01-16, 01-17, 01-18]

actuals:
  tokens: 19400
  tasks: 2
  commits: 2
plan_head_before: 2a91dd19ef7d0e3364a8bc58168d4c1fdd230869
plan_head_after: 39edd8f33d0b3f3e248a8d153489f5774b47de39

tech-stack:
  added: []
  patterns:
    - "One FI row per function, naming every control and shortcut that reaches it; the Behaviour page cell lists the BHV-UI blocks with anchor links"
    - "Prose blocks quote v1 strings from Themes/Strings.en.xaml and cite the XAML or view-model lines at v1.0.2"

key-files:
  created:
    - docs/wiki/behaviors/feature-inventory.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/behaviors/ui-dialogs.md
    - .planning/phases/01-knowledge-capture/returns/01-12-returns.md
  modified: []

key-decisions:
  - "Where the v1 code differs from SPEC (Restore stays enabled with an unset backup folder and reports a named error), the block records the code, because source code outranks SPEC in the hierarchy"
  - "Where v1 ships wording it never shows (the PCGamingWiki outcome strings, whose result the Add Game dialog discards), the block records that no message appears"
  - "A block is written for each deferred function too, with v2 coverage deferred (reason, 2026-12-07), so the inventory row has a page to link and the deferral stays documented"
  - "Block IDs are numbered main window first (001 to 036), dialogs after (037 to 057); plan 01-16 appends from 058"

requirements-completed: [KNOW-10, KNOW-01]

coverage:
  - id: D1
    description: "feature-inventory.md lists 46 functions as FI rows with all five columns, every Behaviour page cell a resolving link, and the three deferred functions kept as deferred (2026-12-07)"
    requirement: "KNOW-10"
    verification:
      - kind: other
        ref: "grep -cE '^| FI-[0-9]{3} |' gives 46; deferred (2026-12-07) count 4 (3 rows plus the introduction); empty Behaviour page cells 0; lint-wiki.ps1 -AllowUnindexed prints 'Wiki lint: 0 error(s), 73 warning(s).'"
        status: pass
    human_judgment: false
  - id: D2
    description: "57 BHV-UI prose blocks, each with Given, When, Then, Evidence and v2 coverage, lint-complete and every block referenced by at least one FI row"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -c '^### BHV-UI-' over both pages sums to 57; lint reports no incomplete prose block; script check lists 0 unreferenced blocks"
        status: pass
    human_judgment: false
  - id: D3
    description: "The prose blocks state what v1 actually does, in the v1 strings, and the inventory misses no user-visible function"
    requirement: "KNOW-10"
    verification: []
    human_judgment: true
    rationale: "No check compares prose with behaviour; plan 01-21's owner sign-off and plan 01-18's derived UI script are the review"
  - id: D4
    description: "No function is described by control position"
    requirement: "KNOW-10"
    verification: []
    human_judgment: true
    rationale: "A judgment prohibition in the plan; checked by reading and by a search for position words, which is not a proof"

duration: not captured (start time was not recorded in a persistent variable)
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 12: Feature inventory and UI prose blocks Summary

**A 46-row parity checklist of everything a v1 user can see or do, backed by 57 sourced BHV-UI prose blocks for the main window, the dialogs and the message surfaces, with High Contrast, screen-reader names and Alt access keys kept as deferred rows**

## Performance

- **Duration:** not captured
- **Completed:** 2026-12-08
- **Tasks:** 2
- **Files modified:** 4 (4 created)

## Accomplishments

- `feature-inventory.md` has 46 rows, FI-001 to FI-046. Each is named by what it does ("Back up one game", "Startup reminder for games with unsaved changes", "Window scaling at 125% and 150%"), names every control and shortcut that reaches it with a `@v1.0.2` citation, and links the blocks that describe it. A function reachable from two controls is one row (Ctrl+B and the row button are FI-001).
- `ui-main-window.md` (BHV-UI-001 to 036) covers row actions, busy gating, the first-backup folder pick, the three bulk runs, tick boxes and search, empty states, the game and status cells, the busy-row display, the bulk progress panel, the status line and free-space hint, the status strip, the close guard, the startup reminder and startup report, Refresh, Backup folder, Open the games list, folder drop, theme, scaling, title and tooltips, plus the three deferred functions.
- `ui-dialogs.md` (BHV-UI-037 to 057) covers Add Game (confirm, suggestions, validation, live folder check, Browse, shared-folder note, PCGamingWiki), the Find games window, its skipped notes and its status outcomes, Change Save Folder, the restore picker with its delete flow, the restore confirmation, About and the user guide link, the three message surfaces, the startup reminder wording and the unexpected-failure report.
- Strings are quoted from `Themes/Strings.en.xaml` at the tag, and every block cites XAML or view-model lines, a SPEC section or a UAT item. Where v2 decisions change the behaviour, the block says so (OD13 moves the restore question ahead of the safety backup, OD15 removes the archive kind behind the "safety backup" tag).
- The returns file gives merger 01-17 three index lines and two log entries; it has no unmapped rows and no invariant links.

## Task Commits

1. **Task 1: Feature inventory from views, view models, SPEC and the v1 UAT files** - `fe42add` (docs)
2. **Task 2: BHV-UI prose blocks for the main window and the dialogs** - `39edd8f` (docs)

**Plan metadata:** committed separately (docs: summary, then state and roadmap)

## Files Created/Modified

- `docs/wiki/behaviors/feature-inventory.md` - 46 FI rows with anchor links to the blocks
- `docs/wiki/behaviors/ui-main-window.md` - BHV-UI-001 to 036
- `docs/wiki/behaviors/ui-dialogs.md` - BHV-UI-037 to 057
- `.planning/phases/01-knowledge-capture/returns/01-12-returns.md` - index lines and log entries for merger 01-17

## Decisions Made

- SPEC says Restore is disabled while the backup folder is unset or unreachable; the v1 code leaves it enabled and reports a named error before the picker opens. BHV-UI-005 records the code and names the SPEC difference, so plan 01-18's script does not expect a disabled button.
- The Add Game dialog calls `OpenHttps` and discards its result, so v1 shows no message after the PCGamingWiki button even though the three outcome strings exist. BHV-UI-043 records the silence instead of promising a message.
- The three deferred functions have blocks too (BHV-UI-034 to 036), with v2 coverage `deferred (..., 2026-12-07)`. This keeps the Behaviour page cell non-empty and states what v1 did, which is what a later owner decision needs.
- The "Where in v1" column cites the controls; the Function column and the blocks never use position words. A few layout phrases ("as a second line") describe what appears, not which control it is.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Content errors caught while self-reviewing the first draft**
- **Found during:** Task 2
- **Issue:** BHV-UI-004 listed the confirmation after the three-step display, but v1 asks after step 1; BHV-UI-012 named a scan as a catalog update that disables Add game and Scan, which the code does not do (Scan gates only itself and the catalog writes); BHV-UI-031 claimed a by-eye test at 150% that no source supports; BHV-UI-041 asserted a template form the page could not back; BHV-UI-057 misplaced the startup catch.
- **Fix:** each block was reworded to what the cited lines show (the start-up catch covers any unhandled failure while starting, the picker converts through `ToTemplate`, the 128 px column is a recorded measurement and not a scaling test).
- **Files modified:** `docs/wiki/behaviors/ui-main-window.md`, `docs/wiki/behaviors/ui-dialogs.md`
- **Verification:** blocks re-read against the dumped v1 sources; lint 0 errors
- **Commit:** `39edd8f` (the fixes landed before the Task 2 commit)

**2. [Rule 3 - Blocking] Task 1 links resolve only after Task 2**
- **Found during:** Task 1
- **Issue:** the plan's own `fails_when` says link resolution is checked in Task 2, so the Task 1 commit links to page names whose pages exist only from Task 2.
- **Fix:** Task 1 committed page-level links as planned; Task 2 replaced them with anchor links to the blocks and ran the lint.
- **Files modified:** `docs/wiki/behaviors/feature-inventory.md`
- **Commit:** `39edd8f`

**Total deviations:** 2 (1 content fix before commit, 1 planned two-step link resolution). **Impact:** no scope change.

## Issues Encountered

- Lint prints 73 warnings, none from this plan's pages: the unindexed-page warnings are expected under `-AllowUnindexed` (merger 01-17 indexes the pages), the missing `ui-acceptance-script.md` warning clears with plan 01-18, and the rest are the 46 pending unmapped sections and earlier plans' citations.
- Git prints LF/CRLF warnings on add; informational.

## Known Stubs

None.

## Threat Flags

None. Documentation only; T-01-26 is mitigated by the per-row citations at the tag and the lint's link resolution, with plan 01-21's sign-off still to come.

## Next Phase Readiness

Ready for 01-15 on the same tree. Merger 01-17 applies `returns/01-12-returns.md`. Plan 01-16 can cite BHV-UI-001 to 057 from its unmapped rows and append new blocks from BHV-UI-058. Plan 01-18 retargets the FI rows that engine pages hold and derives `ui-acceptance-script.md` from the 43 active rows.

## Self-Check: PASSED

- FOUND: `docs/wiki/behaviors/feature-inventory.md`, `docs/wiki/behaviors/ui-main-window.md`, `docs/wiki/behaviors/ui-dialogs.md`, `.planning/phases/01-knowledge-capture/returns/01-12-returns.md`
- FOUND commits: `fe42add`, `39edd8f`
- Acceptance criteria: FI rows 46 (at least 30), deferred count 4 (at least 3), empty Behaviour cells 0, BHV-UI blocks 57 (at least 25), `**v2 coverage:**` in `ui-main-window.md` 36 (at least 1)
- Plan verification: `lint-wiki.ps1 -AllowUnindexed` prints `Wiki lint: 0 error(s), 73 warning(s).`
