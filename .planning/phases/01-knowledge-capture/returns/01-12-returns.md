# Returns of plan 01-12

## Index lines

- behaviors: - [Feature inventory](behaviors/feature-inventory.md): every user-visible v1 function with its status and the page that describes it, the parity checklist for the rebuild.
- behaviors: - [UI behaviour of the main window](behaviors/ui-main-window.md): what the v1 main window does that no engine test can hold, from row actions and bulk runs to the status line, startup reminder, drag and drop, theme and scaling (BHV-UI-001 to 036).
- behaviors: - [UI behaviour of the dialogs](behaviors/ui-dialogs.md): what the v1 dialogs, startup prompt and message surfaces do that no engine test can hold, from Add Game and Scan to the restore picker, About and error reports (BHV-UI-037 to 057).

## Log lines

## [2026-12-08] create | feature inventory

Created `behaviors/feature-inventory.md`: 46 rows (FI-001 to FI-046) naming each user-visible v1 function by what it does, with the controls and shortcuts that reach it cited at `v1.0.2`. High Contrast support, screen-reader support and Alt access keys are listed with the status `deferred (2026-12-07)`. Pages touched: `behaviors/feature-inventory.md` (new).

## [2026-12-08] create | UI behaviour prose blocks

Created `behaviors/ui-main-window.md` (BHV-UI-001 to 036) and `behaviors/ui-dialogs.md` (BHV-UI-037 to 057): 57 prose blocks for the v1 behaviour that no engine test can hold, each with Given, When, Then, Evidence and v2 coverage, quoting the v1 strings at `v1.0.2`. Three blocks (High Contrast, screen-reader names, Alt access keys) carry the coverage `deferred (..., 2026-12-07)`. Every feature-inventory row now links the blocks that describe it. Two points where v1's code differs from its SPEC or ships dead wording are recorded in the blocks (BHV-UI-005, BHV-UI-043). Pages touched: `behaviors/ui-main-window.md` (new), `behaviors/ui-dialogs.md` (new), `behaviors/feature-inventory.md`.

## Unmapped rows

## Invariant links
