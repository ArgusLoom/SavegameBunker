---
phase: 08-remaining-ui
plan: 05
subsystem: ui
tags: [wpf, add-game, change-save-folder, pcgamingwiki, browser]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: AddGameViewModel with taken suggestions (08-04)
provides:
  - "The PCGamingWiki lookup in Add a game and Change save folder (BHV-UI-265 to 267)"
  - "IShellPlatform.OpenHttps, refused unless WikiUrl.IsAllowed"
  - "ViewModels/WikiLookup, the one lookup both dialogs use"
affects: [08-15, 08-17]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 34cd76f6d22548ea91076b6b28d33c13df151c28
plan_head_after: f08a3224c4d0ef0a53acd9389ecf73d12a8afe7f
commits: 2
actuals:
  tokens: 6100
  tasks: 1
  commits: 2

tech-stack:
  added: []
  patterns:
    - "A dialog that asks the platform for something says a failure under the control that asked"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/WikiLookup.cs
    - tests/SavegameBunker.App.Tests/ViewModels/WikiButtonTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/IShellPlatform.cs
    - src/SavegameBunker.App/Infrastructure/ShellPlatform.cs
    - src/SavegameBunker.App/ViewModels/AddGameViewModel.cs
    - src/SavegameBunker.App/ViewModels/AddGameFlow.cs
    - src/SavegameBunker.App/ViewModels/ChangeSaveFolderViewModel.cs
    - src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Harness/FakePlatform.cs
    - tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/log.md

key-decisions:
  - "The link replaces a typed folder only with a folder: an exact name whose folder cannot be worked out here keeps what the player chose"
  - "A lookup that did not open is said under the link, and the line goes when the name is edited"

coverage:
  - id: D1
    description: "An exact table name fills the form and opens nothing; any other name opens the search for the trimmed name"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/WikiButtonTests.cs (BHV-UI-265)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Only a PCGamingWiki address is started; a failure is said in the dialog"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/WikiButtonTests.cs (BHV-UI-266)"
        status: pass
    human_judgment: true
    rationale: "No test and no check opened a browser; the real start of the default browser is the owner's check"
  - id: D3
    description: "Change save folder has the link for its game"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs (BHV-UI-267)"
        status: pass
    human_judgment: false

duration: 15min
completed: 2026-12-23
---

# Phase 8 Plan 05: PCGamingWiki lookup Summary

**Add a game and Change save folder have the PCGamingWiki link; a known name fills the form instead, and nothing but a PCGamingWiki address can be opened through it.**

## Performance

- Duration: about 15 minutes (from the commit times; the start was not recorded).
- Tasks: 1. Commits: 2 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `ff6b2c5` | test(08-05): the PCGamingWiki lookup of Add a game and Change save folder, failing |
| `f08a322` | feat(08-05): Add a game and Change save folder look a game up on PCGamingWiki |

## TDD Gate Compliance

- **RED** (`ff6b2c5`): `WikiButtonTests` and `ChangeSaveFolderFlowTests`, 24 cases, 12 failed. Target `Any_other_name_opens_the_search_for_the_trimmed_name_once_and_says_nothing` failed on its assertion (the platform received nothing); `gsd-tools check tdd-red-evidence` gave `RED_EVIDENCE_OK` (record under `.gsd/tdd-evidence/08-05/`, ignored).
- Green already at RED: `An_exact_name_without_a_folder_on_this_PC_keeps_the_typed_folder`, because the stub command did nothing. It holds the rule that the link does not empty the field.
- Three of the failures were "no button named WikiLink", which is the missing surface.
- **GREEN** (`f08a322`). No refactor commit. No test was changed in the GREEN commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 warnings, 0 errors |
| App tests, whole project (includes the classes of the plan's filter) | 1093 passed, 0 failed, 8 skipped (of 1101) |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `grep -c OpenHttps .../ShellPlatform.cs` | 1 |
| `grep -c IsAllowed .../ShellPlatform.cs` | 1 |

The full solution, the Linux leg and CI were not run.

## Looked at

Renders of the test window at 1000 x 500 in both themes: Add a game with the link off and with the failure line, and Change save folder likewise. Everything fits without scrolling in these states. The throwaway render test was removed.

## Real app check

Release build on a temp catalog, driven by UI Automation; no other instance was running; `settings.json` and `open-catalog.txt` were saved and restored.

- Change save folder: the link is there, enabled, with the tooltip text.
- Add a game: the link is off with a blank name and on after a name was typed.
- **The link was not pressed**, on the orchestrator's instruction, so no browser was opened. The plan's check of pressing it for an exact and an unknown name is covered by the tests over `FakePlatform` only. **Open: the real start of the default browser is the owner's check.**
- **Not usable yet:** Find games, drop of a folder, Remove from list, delete of a backup, theme switch, user guide link.

## Deviations from Plan

**1. [Rule 1] The link never empties the folder field.** The plan says an exact match replaces the folder. A table game whose folder cannot be worked out on this PC has no folder to put there, so the typed one stays.

**2. One new file, `ViewModels/WikiLookup.cs`,** so both dialogs share the opening and its two messages, and one shared template `WikiLinkTemplate` in `ShellDialog.xaml`.

## Decisions Made

See `key-decisions`.

## Open for later

- **Owner acceptance:** the real browser start; deviation 1.
- **08-17:** UIA-038 still holds the v1 steps and is marked Phase 8.
- **08-15:** the dialogs with the link at 125 and 150 percent.

## Known Stubs

None.

## Self-Check: PASSED

The two created files exist, and both commits are ancestors of HEAD.
