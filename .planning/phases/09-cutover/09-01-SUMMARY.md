---
phase: 09-cutover
plan: 01
subsystem: testing
tags: [fixtures, v1-compatibility, restore, manifest, wpf, resx]

requires:
  - phase: 05-restore-engine
    provides: RestorePrompt and the restore question the new line is added to
provides:
  - four archives written by v1.0.2 over restored v2 archives, with the names v1 gave them
  - RestorePrompt.ArchiveHasStaleManifest (default false) and the text Restore_Prompt_StaleManifest (BHV-UI-330)
affects: [09-02 (recognition of a v1 backup with a stale manifest), 09-11 (deleting legacy/)]

actuals:
  tokens: 37756
  basis: touched
  tasks: 2
  commits: 3
commits: 3
plan_head_before: 82010f8d6466405b9b2bc6c82880ff332f51fc02
plan_head_after: 9db5ead338d4d400554bf7b288fb6a28d826b9b4

tech-stack:
  added: []
  patterns:
    - "Fixtures only v1 can write are made by a one-off program outside the repository, on a subst drive so no user folder reaches the data"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/Fixtures/archives/v1-over-v2/changed-flat.zip
    - tests/SavegameBunker.Acceptance/Fixtures/archives/v1-over-v2/changed-tree.zip
    - tests/SavegameBunker.Acceptance/Fixtures/archives/v1-over-v2/unchanged.zip
    - tests/SavegameBunker.Acceptance/Fixtures/archives/v1-over-v2/unchanged-empty-folder.zip
  modified:
    - tests/SavegameBunker.Acceptance/Fixtures/fixtures.sha256
    - tests/SavegameBunker.Acceptance/Fixtures/README.md
    - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
    - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
    - src/SavegameBunker.App/ViewModels/RestorePromptText.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RestoreActionsTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/concepts/fixture-corpus.md
    - docs/wiki/log.md
    - .planning/phases/06-design/06-UI-SPEC.md

key-decisions:
  - "The generator built from a git archive copy of legacy/SavegameBunker and SavegameBunker.Core at HEAD, so nothing was written into legacy/"
  - "Restore_Prompt_StaleManifest is a draft in UI-SPEC section 16; the owner confirms it at the Phase 9 checkpoint"

requirements-completed: [REL-03]

coverage:
  - id: D1
    description: "Four archives written by v1.0.2 over restored v2 archives, listed with hashes, names and recipe"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Acceptance#FixtureIntegrityTests (6 passed)"
        status: pass
      - kind: other
        ref: "Task 1 python check of 09-01-PLAN.md (printed 'fixtures ok')"
        status: pass
    human_judgment: false
  - id: D2
    description: "The restore question shows the line about a list of files that does not match, for one game and for several, only when the prompt says so"
    requirement: REL-03
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ViewModels/RestoreActionsTests.cs#Behavior=BHV-UI-330 (2 passed)"
        status: pass
    human_judgment: true
    rationale: "The wording is a draft the owner confirms at the Phase 9 checkpoint, and the dialog with the line was not looked at in the running app"

duration: 14min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 01: v1-over-v2 archives and the stale-manifest line Summary

**Four archives written by v1.0.2's own restore and backup over v2 archives are in the fixture corpus, and the restore question can say that a backup's list of files does not match its files and is ignored.**

## Performance

- **Duration:** about 14 min
- **Started:** 2026-12-28T19:36:47Z
- **Completed:** 2026-12-28T19:50:00Z
- **Tasks:** 2
- **Files:** 16 (4 new, 12 changed)

## Accomplishments

- The archives that D-04 needs exist and can outlive `legacy/`.
- `RestorePrompt.ArchiveHasStaleManifest` and its line in the question, before the engine accepts such an archive.

## Task Commits

1. **Task 1: Four archives written by the real v1** - `c5397de` (test)
2. **Task 2: The question can say what is different** - `1081ff3` (test, red), `9db5ead` (feat)

## The four archives

Read back from the ZIP files, in entry order. Times are the ZIP entry times (local). The v2 backups ran under a clock at 2026-11-30 17:00 UTC. All names fall on 2026-12-28.

`changed-flat.zip`, v1 name `2026-12-28_203846.zip`

| Entry | Time | Bytes |
|---|---|---|
| `options.cfg` | 2026-11-28 16:00:00 | 9 |
| `slot1.sav` (changed) | 2026-12-05 19:00:00 | 19 |
| `.savegamebunker/manifest.json` | 2026-11-30 18:00:00 | 551 |

`changed-tree.zip`, v1 name `2026-12-28_203847.zip`

| Entry | Time | Bytes |
|---|---|---|
| `slot1.sav` | 2026-11-28 16:00:00 | 19 |
| `slot2.sav` | 2026-11-28 16:00:00 | 18 |
| `slot3.sav` (added) | 2026-12-05 19:00:00 | 19 |
| `.savegamebunker/manifest.json` | 2026-11-30 18:00:00 | 893 |
| `profile/progress.dat` (changed) | 2026-12-05 19:01:00 | 18 |

`profile/history.dat` is in the manifest and not in the archive (removed); the empty `screenshots` folder is in the manifest and not in the archive.

`unchanged.zip`, v1 name `2026-12-28_203847.zip`

| Entry | Time | Bytes |
|---|---|---|
| `slot1.sav` | 2026-11-28 16:00:00 | 19 |
| `.savegamebunker/manifest.json` | 2026-11-30 18:00:00 | 561 |
| `profile/settings.cfg` | 2026-11-28 16:00:00 | 18 |

`unchanged-empty-folder.zip`, v1 name `2026-12-28_203847.zip`

| Entry | Time | Bytes |
|---|---|---|
| `slot1.sav` | 2026-11-28 16:00:00 | 19 |
| `.savegamebunker/manifest.json` | 2026-11-30 18:00:00 | 408 |

Confirmed for all four: v1 wrote no folder entry; every file at the root comes before the manifest; every changed file is newer than the manifest entry and not newer than the name v1 gave; no other file is newer than the manifest. The manifest text names `fixture-game` and `Q:/Saves/FixtureGame` and no user or machine. A search of entry names and unpacked contents for the user name, the computer name and `@` found nothing; no entry has an extra field.

## Verification

- Task 1 verify command: exit 0. `fixtures ok`, build 0 warnings and 0 errors, `FixtureIntegrityTests` 6 passed, wiki lint 0 errors.
- Red run before the line was added: both BHV-UI-330 rows failed on `Assert.Equal() Failure: Collections differ`.
- Task 2 verify command: exit 0. Build 0 warnings, BHV-UI-330 2 passed, `RestoreActionsTests` and `ScalingTests` 122 passed, wiki lint 0 errors.
- Affected projects whole: Core tests 1518 passed, 22 skipped; App view tests 270 passed; other App tests 1157 passed, 8 skipped; 0 failed.
- `subst` shows no mapping and no scratch project is inside the repository. `legacy/` has no diff.

## Decisions Made

None beyond the two in the frontmatter.

## Deviations from Plan

**1. [Rule 3 - Blocking] The generator references a copy of the two projects**
- **Found during:** Task 1
- **Issue:** A direct project reference writes build output into `legacy/`, which the dispatch forbids.
- **Fix:** `git archive HEAD` of `legacy/SavegameBunker`, `src/SavegameBunker.Core` and the root build files into the session scratch folder. `BackupService.cs` and `RestoreService.cs` show no diff against tag `v1.0.2`.
- **Committed in:** not a repository change

**Total deviations:** 1 (blocking). The producers of the archives are the same source files.

## TDD Gate Compliance

Task 2: `test(09-01)` `1081ff3` precedes `feat(09-01)` `9db5ead`. The red commit holds the record member and the string as stubs, so the tests compiled and failed on their assertions.

## Issues Encountered

None.

## Next Phase Readiness

- 09-02 can start. Its archives are linked into the Core tests under `Fixtures/v1-over-v2/`; a test must place each one under the name in the README table.
- Nothing sets `ArchiveHasStaleManifest` yet, as planned: 09-02 sets it in the engine.
- Open for the owner: the wording of `Restore_Prompt_StaleManifest`. The restore question with the extra line was not looked at in the running app.

## Self-Check: PASSED

- The four ZIP files exist and are tracked.
- `c5397de`, `1081ff3` and `9db5ead` are ancestors of HEAD.
- `uat.classify-coverage` reported no missing or malformed block.
