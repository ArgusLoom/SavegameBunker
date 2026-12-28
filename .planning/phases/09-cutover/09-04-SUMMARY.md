---
phase: 09-cutover
plan: 04
subsystem: infra
tags: [publish, single-file, manifest, line-endings, reproducible-build, wpf]

requires:
  - phase: 09-cutover
    provides: the suite as 09-03 left it
provides:
  - the v2 app project publishes one file, SavegameBunker.exe, with v1's asInvoker manifest
  - LF in every checkout except the solution file, so the checkout rule of a system no longer changes the exe
affects: [09-05 (release workflow publishes this project), 09-12 (proof by two clones)]

actuals:
  tokens: 25902
  basis: touched
  tasks: 2
  commits: 2
commits: 2
plan_head_before: 2ae09a5316dfa30038b561cf5f32e452a7792cce
plan_head_after: bbbadea1ae6cff956acc9bed3640025b01182460

tech-stack:
  added: []
  patterns:
    - "Single-file, self-contained and win-x64 apply only under PublishSingleFile; developer build and test stay framework-dependent"

key-files:
  created:
    - src/SavegameBunker.App/app.manifest
  modified:
    - src/SavegameBunker.App/SavegameBunker.App.csproj
    - src/SavegameBunker.App/Infrastructure/ThemeTokens.cs
    - src/SavegameBunker.App/Views/AboutView.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - tests/SavegameBunker.App.Tests/Views/ThemeSwitchTests.cs
    - .gitattributes

key-decisions:
  - "No PackageId is set on the App project: restore and build reported no clash with the legacy project of the same assembly name"
  - "The version stays 2.0.0 (planner default)"

requirements-completed: [REL-02]

coverage:
  - id: D1
    description: "Publishing the App project with the release flags gives one file, SavegameBunker.exe, with no games.json, .xml or .pdb"
    requirement: REL-02
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-04-PLAN.md (one-file check run in bash without profile aliases)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The published exe starts, writes the template in an empty folder, and shows icons, colours, both themes and About"
    verification:
      - kind: e2e
        ref: "Task 1 smoke command of 09-04-PLAN.md (smoke ok: SavegameBunker)"
        status: pass
      - kind: manual_procedural
        ref: "Screenshots of the published exe, looked at by the executor agent (not kept in the repository)"
        status: pass
    human_judgment: true
    rationale: "Icons and theme colours are a visual judgment; only the agent looked, not the owner"
  - id: D3
    description: "A fresh local clone has LF in every text file except the solution file"
    requirement: REL-02
    verification:
      - kind: other
        ref: "git ls-files --eol on a fresh clone on Windows with core.autocrlf=true: 0 CRLF or mixed files besides SavegameBunker.sln"
        status: pass
    human_judgment: false
  - id: D4
    description: "The whole suite is green on the LF working tree and no test depended on CRLF"
    requirement: REL-02
    verification:
      - kind: integration
        ref: "dotnet test of the four test projects of SavegameBunker.sln, then scripts/check-test-skips.ps1 (3818 results, 0 failed)"
        status: pass
    human_judgment: false
  - id: D5
    description: "Deterministic is on; ContinuousIntegrationBuild is on under GitHub Actions only"
    requirement: REL-02
    verification:
      - kind: other
        ref: "dotnet msbuild -getProperty on the App project, with and without GITHUB_ACTIONS=true"
        status: pass
    human_judgment: false

duration: 19min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 04: the exe that ships Summary

**The v2 app project now publishes the single file `SavegameBunker.exe` with v1's manifest, and every text file except the solution is checked out with LF.**

## Performance

- **Duration:** about 19 min
- **Completed:** 2026-12-28T21:10Z
- **Tasks:** 2
- **Files:** 7

## Accomplishments

- Assembly name `SavegameBunker`, `app.manifest` (copy of v1, `asInvoker`), `PublishDocumentationFiles=false`, and the single-file property group with v1's comment on trimming. No catalog file in the project (D-09). No package added.
- The published exe was about 68 MB (68,290,750 bytes) and alone in its folder.
- `* text=auto eol=lf`; the local working tree was refreshed (403 files deleted and restored from git).

## Task Commits

1. **Task 1: the shipped exe** - `84882c2` (build)
2. **Task 2: LF for every source file** - `bbbadea` (build). The commit holds `.gitattributes` only.

## Uses of the old assembly name

The whole repository outside `.planning` was searched. As an assembly, `SavegameBunker.App` was used only in the five pack URIs named by the plan (`ThemeTokens.cs`, `AboutView.xaml`, two in `MainWindow.xaml`, `ThemeSwitchTests.cs`). All five are renamed. The other hits are the namespace, the project name (solution, `ShippedPackageTests`, `CiWorkflowTests`) and folder paths, and stay.

## Real app

All starts ran under the start rule. No other instance was running. The owner's data folder was found and left the same after every start.

- **Smoke command:** `smoke ok: SavegameBunker`, run twice (before the Task 1 commit and again after it as the tracer gate). The template was written for the test catalog path.
- **Looked at,** on the published exe with a test catalog of three invented games:
  - Icons: title bar, row tiles and status glyphs, Back up, Settings, the About shield.
  - Themes: Light and Dark from the Settings menu, main window and About in each. Colours applied.
  - About: "Version 2.0 · Built 1 Jan. 2027" (the `BuildDate` of the verify command).
- **Empty folder start:** the exe copied to an empty folder and started without an argument showed the first-run screen and wrote `games.json` beside itself.
- The test catalog named a backup folder that did not exist, so the rows read "Can't check". No backup or restore was run.

## Verification

- **Task 1:** build 0 warnings, 0 errors. App tests in two halves: 270 passed, and 1157 passed with 8 skipped. Publish: one file. No pack URI names the old assembly.
- **Tracer gate:** the whole Task 1 verify sequence ran again after the commit, all exit codes 0. Tracer verified end-to-end.
- **Task 2:** first rule has `eol=lf`, the last line is the fixtures rule, the fresh clone has 0 CRLF or mixed files besides the solution. Build with `--no-incremental`: 0 warnings, 0 errors.
- **Suite on the LF tree:**

| Run | Passed | Skipped | Failed |
|---|---|---|---|
| Core | 1557 | 22 | 0 |
| Acceptance (V2) | 423 | 6 | 0 |
| Acceptance (V1) | 350 | 25 | 0 |
| App, views | 270 | 0 | 0 |
| App, rest | 1157 | 8 | 0 |

- **Skip gate:** `3818 result(s), 3757 passed, 61 skipped, 0 failed.`, `V2 progress: 356 of 359 _V2 result(s) pass.` `ShippedPackageTests` is part of the Core run and was not changed.
- **`Deterministic`:** `true`.
- **`ContinuousIntegrationBuild`:** empty without `GITHUB_ACTIONS`, `true` with `GITHUB_ACTIONS=true`.
- **Wiki lint:** 0 errors, 0 warnings.
- **Not run:** the Linux leg, and a checkout on Linux. The exe was not built twice to compare bytes (09-12).

## Deviations from Plan

**1. [Rule 3] The one-file check of the Task 1 verify command fails in this shell**
- **Found during:** Task 1
- **Issue:** the shell aliases `ls` to `ls -F`, so `ls -A` printed `SavegameBunker.exe*` and the string comparison returned 1.
- **Fix:** ran the same check in `bash --noprofile --norc`, which returned 0. `find` also listed only the one file. The plan text is unchanged.

**2. The single test runs were split**
- Task 1: the App tests ran in two halves one after the other (`~App.Tests.Views`, then the rest).
- Task 2: instead of `dotnet test SavegameBunker.sln`, the four test projects of the solution ran separately (Core, acceptance, V1 whole; App in the same two halves), the first three beside the App halves at lower priority. All TRX files went to `TestResults/09-04-t2`.

**3. A second script for the visual check**
- The smoke command shows no icons or themes, so a scratch script (same start rule, not committed) switched the themes, opened About and saved window pictures.

**Total deviations:** 3. No scope change.

## Notes for later plans

- Until 09-11 the legacy project and the App project have the same assembly name. Nothing needed changing for that.
- `release.yml` still publishes `legacy/`; 09-05 changes that.
- Another existing checkout keeps its CRLF files until they are restored from git.

## Self-Check

## Self-Check: PASSED

- `84882c2` and `bbbadea` are ancestors of HEAD.
- `src/SavegameBunker.App/app.manifest` and the published `SavegameBunker.exe` exist.
- The coverage block parses: 5 entries, 4 auto-passed, 1 for a human.
