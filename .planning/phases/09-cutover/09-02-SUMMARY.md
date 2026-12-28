---
phase: 09-cutover
plan: 02
subsystem: restore
tags: [restore, manifest, v1-compatibility, untrusted-archive, safety]

requires:
  - phase: 09-cutover
    provides: the four v1-over-v2 fixtures and RestorePrompt.ArchiveHasStaleManifest (09-01)
provides:
  - recognition of a v1 backup that carries a stale v2 manifest (ArchiveInspection.HasStaleManifest), in two narrow shapes
  - the restore question and result for such an archive (completeness from the archive's name)
  - failure before the journal when such an archive is first seen after the safety copy
affects: [09-03 (status and recovery for the same archives), 09-13 (owner checkpoint and 09-UAT.md)]

actuals:
  tokens: 61604
  basis: touched
  tasks: 3
  commits: 6
commits: 6
plan_head_before: 8edb275e8f1e144aef66dc6fde39eb8a10430fd9
plan_head_after: 9d1db603e141b3b0b804ba470dcc774a42d32b74

tech-stack:
  added: []
  patterns:
    - "A ZIP entry's wall-clock digits are read only through PhysicalFileOperations.EntryWallClock"
    - "Tests build refused neighbours by re-zipping a real v2 archive with chosen entry order and times"

key-files:
  created:
    - tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs
    - tests/SavegameBunker.Acceptance/V2/StaleManifestDrillTests.cs
  modified:
    - src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs
    - src/SavegameBunker.Core/Restore/RestoreEngine.cs
    - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
    - SPEC.md
    - docs/DECISIONS.md
    - docs/wiki/behaviors/restore-limits.md
    - docs/wiki/invariants/untrusted-archive-limits.md
    - docs/wiki/log.md

key-decisions:
  - "A v1 backup with a stale manifest is recognised only when it has no folder entry, keeps v1's walk order, and either a save is newer than the manifest and not newer than the archive's name, or only the manifest's empty folders are missing (D-04)"
  - "Such an archive is restored with the CRC-32 and length check (SHA-256 when only empty folders are missing), and is never verified against its manifest or reused as a safety copy"
  - "A stale manifest first seen after the safety copy ends the restore as ArchiveUnreadable before the journal; the restore order does not change"

requirements-completed: [REL-03]

coverage:
  - id: D1
    description: "A v1 backup of changed saves is asked about with the stale-list line and restored; Cancel writes nothing"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs#Behavior=BHV-RESTORE-156"
        status: pass
      - kind: e2e
        ref: "tests/SavegameBunker.Acceptance/V2/StaleManifestDrillTests.cs#A_backup_1_0_2_made_over_a_restored_v2_archive_is_asked_about_and_restored"
        status: pass
    human_judgment: false
  - id: D2
    description: "Unchanged v1 backups restore, with or without a lost empty folder, and keep the SHA-256 check"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs#Behavior=BHV-RESTORE-157"
        status: pass
    human_judgment: false
  - id: D3
    description: "Neighbours stay refused, and a stale manifest seen only after the safety copy ends the restore"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs#Behavior=BHV-RESTORE-158, BHV-RESTORE-159"
        status: pass
    human_judgment: false
  - id: D4
    description: "What the rule still lets through beyond a v1 backup, pinned by tests and written in SPEC, DECISIONS and the wiki"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs#Behavior=BHV-RESTORE-162"
        status: pass
    human_judgment: true
    rationale: "The owner has to accept these three kinds; 09-UAT.md (09-13) does not exist yet"

duration: 25min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 02: restore of a v1 backup with a stale manifest Summary

**v2 recognises a v1 backup that carries the manifest of an older v2 archive, asks first, and restores it; every neighbour that cannot be told apart from damage is refused as before.**

## Performance

- **Duration:** about 25 min
- **Completed:** 2026-12-28T20:16:00Z
- **Tasks:** 3
- **Files:** 10

## Accomplishments

- Shape A (saves changed since): the manifest is dropped, the plan is the legacy one, the check is CRC-32 and length.
- Shape B (only empty folders missing): a copy of the manifest without empty folders, so the SHA-256 check stays.
- Refused neighbours, the second-inspection failure and the three kinds that still pass are tested and documented.

## Task Commits

1. **Task 1: a changed v1 backup, end to end** - `4c8aff4` (test, red), `10eb09f` (feat), `51083cb` (fix, wiki log)
2. **Task 2: unchanged backups, neighbours, second inspection** - `008d3c0` (test, red), `b591a32` (feat)
3. **Task 3: SPEC, DECISIONS, invariant page** - `9d1db60` (docs)

## Red runs

- Task 1: 5 of 7 Core tests and the drill failed on assertions. Today's refusal, read once through a temporary assertion that was then removed: `ArchiveCorrupt: The archive holds 'slot3.sav', which the manifest does not list.` The two that passed are the v2 and legacy "no extra line" rows.
- Task 2: 4 of 26 failed: the three shape B tests (`Assert.True() Failure` / empty prompt list) and the second inspection (`Expected: RestoreFailed, Actual: RestoreRestored`). The neighbour rows were green already, because they describe today's refusals.
- `gsd_run check tdd-red-evidence` was not run: it has no adapter for `dotnet test` output. The RED entry above rests on the assertion messages.

## Mutation checks

Each was built, run against `RestoreStaleManifestTests` and `RestoreArchiveInspectorTests`, and reverted; `git diff` was empty after each.

| Disabled | Red (of 53) | A test that turned red |
|---|---|---|
| folder-entry condition | 2 | `What_cannot_be_told_..._refused_before_the_question("a folder entry, although a save is newer")` |
| order condition | 2 | the "behind the manifest" and "7-Zip" rows of `A_v2_archive_in_which_a_save_was_replaced_...` |
| comparison with the manifest's time | 9 | `What_cannot_be_told_..._refused_before_the_question("a file the zip lacks, old times")` |
| comparison with the name's time | 1 | `A_v2_archive_in_which_a_save_was_replaced_...("replaced in its place, the name kept")` |
| SHA-256 check of shape B (null manifest) | 3 | `Other_bytes_of_the_same_length_are_never_restored_..._only_lost_its_folder_entries` |

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: exit 0, 0 warnings, 0 errors.
- Plan verify commands of Tasks 1, 2 and 3: all passed (BHV-RESTORE-157/158/159/162 each found and green; `Core.Tests.Restore` 411 passed, 6 skipped; `ArchiveVerifierTests|ReuseTests` 52 passed; wiki lint 0 errors).
- Whole Core tests: 1544 passed, 22 skipped, 0 failed. Whole acceptance suite: 422 passed, 6 skipped, 0 failed.
- Linux leg (`scripts/test-linux-leg.ps1`): exit 0; skip gate 1994 results, 1871 passed, 123 skipped, 0 failed.
- App tests were not run: no App file changed.
- `ArchiveVerifier.cs` and `legacy/` have no diff since the start of the plan. In Core, `HasStaleManifest` occurs in the inspector and the restore engine, and as part of the name `ArchiveHasStaleManifest` in `IRestoreEngine.cs` (09-01).

## Deviations from Plan

**1. Red and green are separate commits**
- The dispatch asked for a red `test(09-02)` commit first, so the Task 2 `feat` commit lists code and `restore-limits.md` but not the tests, which are in `008d3c0`. The acceptance line about one `git log -1 --stat` is met only by the two commits together.

**2. [Rule 1 - Bug] The first wiki log entry landed inside the header line**
- **Found during:** Task 1; wiki lint reported it, and the commit ran anyway because the lint result was not chained to it.
- **Fix:** `51083cb`. Lint 0 errors since.

**3. [Rule 2] One test beyond the plan**
- `A_stale_archive_is_never_reused_as_the_safety_copy_even_when_the_saves_equal_its_files` proves the prohibition "never counted as verified".

## Assumptions and open points

- A recognised archive with changed saves may also hold further entries under `.savegamebunker/` besides the manifest (v1 packs whatever lay there). Before, the membership check refused them; now they are accepted and never extracted. The plan sets no condition on them.
- The question and the line about the list were not looked at in the running app (still open from 09-01). This plan makes the line reachable, in the single and the several-games question, together with the "files are missing" line for a `-partial` name.
- For the owner, at 09-13: the planner's two shapes and the failure at the second inspection, and the three kinds that still pass (DECISIONS row, BHV-RESTORE-162). 09-13 is where `09-UAT.md` is made; its case 6 today says only "read the question", so the three kinds have to be added there.
- Status, list order and relocation still read a stale manifest as before (09-03 covers the status).

## TDD Gate Compliance

`test(09-02)` `4c8aff4` precedes `feat(09-02)` `10eb09f`; `test(09-02)` `008d3c0` precedes `feat(09-02)` `b591a32`.

## Self-Check: PASSED

- Both new test files exist and are tracked.
- `4c8aff4`, `10eb09f`, `51083cb`, `008d3c0`, `b591a32` and `9d1db60` are ancestors of HEAD.
