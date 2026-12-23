---
status: draft
phase: 08-remaining-ui
source: [08-18-PLAN.md]
started: 2026-12-23
updated: 2026-12-23
---

# Phase 8 UAT: what only the owner can do

This file holds the gate numbers only so far. The steps follow after the UI review. Nothing here was run, simulated or approved on your behalf as an acceptance step.

## Gate before this file

Run on 2026-12-23, Release configuration.

- `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s).
- `dotnet test SavegameBunker.sln -c Release` at commit `8ff4345`, exit 0:
  - Acceptance (V2): Passed 421, Failed 0, Skipped 6, Total 427.
  - Acceptance.V1: Passed 349, Failed 0, Skipped 25, Total 374.
  - App.Tests: Passed 1339, Failed 0, Skipped 8, Total 1347.
  - Core.Tests: Passed 1492, Failed 0, Skipped 22, Total 1514.
- `scripts/check-test-skips.ps1` over that run: 3662 results, 3601 passed, 61 skipped, 0 failed. V2 progress: 355 of 358.
- Linux leg (`scripts/test-linux-leg.ps1`) at commit `34753c5`: Acceptance (V2) Passed 374, Skipped 53, Total 427; Core.Tests Passed 1448, Skipped 66, Total 1514; 0 failed. The commits between `34753c5` and `8ff4345` change App test files only, which this leg does not run.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1` at commit `34753c5`: 0 error(s), 0 warning(s).
- CI: not recorded here yet.

The first two full test runs of the day each had one failed App test. Both were races in the tests, fixed in `1c7d433` and `8ff4345`; the third run is the one above.

A green gate is not your acceptance.
