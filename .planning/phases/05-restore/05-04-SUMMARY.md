---
phase: 05-restore
plan: 04
subsystem: restore-engine
tags: [restore, journal-order, aside-coverage, extraction-verifier, call-log, wiki]

requires:
  - phase: 05-restore
    provides: "05-02 RestorePlan, JournalStore and the restore contracts; 05-03 the folder-move retry set, link-safe delete and bounded extraction; 05-01 AsideCoverage"
provides:
  - RestoreEngine and EngineServices.Restore, built in the one wiring function (RST-01 to RST-06)
  - ExtractionVerifier (independent staging check, 2 s time tolerance)
  - ActiveRestores (in-process registry of running restore ids, EngineServices.ActiveRestores)
  - AsideCoverageCheck (content proof that a manifest holds every file of a folder, shared with 05-09)
  - RestoreWorld test world and 33 engine tests on the call log of the real file seam
  - wiki BHV-RESTORE-070 to 079, 130 to 134 and 147
affects: [05-05 inspector, 05-06 cancel and failure rows, 05-07 target checks, 05-09 recovery facade, 05-10 drill, phase-07 view models]

actuals:
  tokens: 29200
  tasks: 3
  commits: 3
plan_head_before: fdecfb2de4ffc0dff0ac1b3f9df1d4d9ddba2de3
plan_head_after: 047b12359325f53430dcdab1d4c11d678bb5404d

tech-stack:
  added: []
  patterns:
    - "A restore attempt object records what exists on disk (staging path, journal paths, restore id); one cleanup deletes the staging folder first and the journal only when the folder is gone"
    - "Late writes are compared by metadata right after the move-aside (put back) and by content after the move-in (kept as a named leftover), so the window without a live folder stays short"
    - "Call-order tests find a call index by a dry run in a second, identically arranged world and place FaultPlan.RunAfter on it"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/RestoreEngine.cs
    - src/SavegameBunker.Core/Restore/ExtractionVerifier.cs
    - src/SavegameBunker.Core/Restore/ActiveRestores.cs
    - src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreWorld.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreJournalOrderTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - docs/wiki/behaviors/restore-swap.md
    - docs/wiki/behaviors/restore-safety-backup.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The engine re-lists the game's archive folder to find the caller's archive by path, so the journal's ArchiveTakenAt and the manifest come from the disk; the prompt still carries the caller's own record"
  - "A manifest entry inside the reserved .savegamebunker area is refused before the question (ArchiveManifestInvalid), because the extractor would throw ArgumentException across the boundary"
  - "A failed move-aside is Failed(SaveFolderInUse) with staging and journal removed; any later swap failure keeps the journal and folders as FailedPendingRecovery(SwapFailed) with no rollback, until 05-06 routes them through the table"
  - "Step 17a reads the safety manifest through ArchiveStore.List plus ReadManifestAsync, so a safety archive that is gone is the same branch as an unreadable manifest: the old folder stays as the leftover"
  - "With nothing to protect, step 17a reuses AsideCoverageCheck with an empty manifest: covered only when the old folder holds no file"

patterns-established:
  - "Restore tests wrap the real PhysicalFileOperations in FaultInjectingFileOperations(FaultPlan.None) and assert member sequences with path roles, never counts alone"

requirements-completed: [RST-01, RST-02, RST-05, RST-06, RST-03]

coverage:
  - id: D1
    description: "A restore runs end to end through EngineServices.Restore and leaves no sibling, journal or reserved folder behind"
    requirement: "RST-01"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs#A_backed_up_tree_with_a_zero_byte_file_and_an_empty_folder_is_restored_with_its_times_and_leaves_nothing_behind"
        status: pass
    human_judgment: false
  - id: D2
    description: "The question comes before any write: a decline, a foreign archive and an open journal write nothing; an unreadable save stops before EnsureBackup"
    requirement: "RST-02"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs (BHV-RESTORE-071 to 075, 130; Windows file-lock row skips elsewhere)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The journal is published after the safety copy and before the first restore mutation; the swap runs aside, move-in, trash rename, delete; no archive is deleted"
    requirement: "RST-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreJournalOrderTests.cs#With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order"
        status: pass
    human_judgment: false
  - id: D4
    description: "The staging tree is verified against the manifest (2 s time tolerance) and the archive must name the requested game"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs#A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs#An_archive_of_another_game_copied_into_this_games_folder_is_refused_before_the_question_and_nothing_is_written"
        status: pass
    human_judgment: false
  - id: D5
    description: "A save written after the safety copy is put back or kept, never deleted; the old folder is deleted only when its content is proven to be in the safety copy"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreJournalOrderTests.cs (BHV-RESTORE-131 five rows, BHV-RESTORE-147 three rows)"
        status: pass
    human_judgment: false
  - id: D6
    description: "The Windows-only held-file rows ran locally only"
    requirement: "RST-02"
    verification:
      - kind: integration
        ref: "next push to dev/refactoring runs RestoreEngineTests#A_save_file_another_process_holds... and RestoreJournalOrderTests#An_old_folder_that_cannot_be_read_back... on windows-latest"
        status: unknown
    human_judgment: false

duration: 75min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 04: The restore engine Summary

`EngineServices.Restore` replaces a game's saves in the order the plan fixes: ask, probe, safety copy, journal, extract, verify, move aside, put back anything written since the probe, move in, prove by content that the safety copy holds the old folder, rename to trash, delete, delete the journal. The order is proven by the call log of the real file seam on Windows and on the Linux leg.

## What was built

- `RestoreEngine`: steps 1 to 20 of the plan, with the game-identity check (step 5), the blocking-journal answers (step 6), the readability probe in the `EnsureBackup` failure shape (step 9), the progress relay (step 10), the extraction exception mapping (step 12), the staging check (step 13), the metadata put-back (16a) and the content proof (17a). Never throws for I/O failures; cancellation before the swap deletes staging and the journal under `CancellationToken.None`.
- `ExtractionVerifier` (`TimeTolerance` = 2 s, content decides), `ActiveRestores` (lock-guarded set, registered before the journal and removed in the cleanup), `AsideCoverageCheck` (path and length first, then SHA-256, unread files only when nothing uncovered was found).
- `EngineServices.Restore` (public) and `EngineServices.ActiveRestores` (internal) built in the one wiring function.
- `RestoreWorld` plus `RestoreEngineTests` (20) and `RestoreJournalOrderTests` (13).
- Wiki: BHV-RESTORE-070, 077 to 079, 131 to 134 and 147 in `restore-swap.md`; 071 to 076 and 130 in `restore-safety-backup.md`; index and log.

## Execution record

Task 1 (tracer): `33ccb59`. No `blocking-human` gate, so `<verify>` was re-run end to end (build 0 warnings, 10 tests green, Linux leg 2 of 2) and execution expanded.
Task 2: `90028c5` (20 of 20 on Windows; Linux leg 19 passed, 1 platform skip).
Task 3: `047b123` (13 of 13 on Windows; Linux leg 12 passed, 1 platform skip).
Whole solution `dotnet test -c Release -warnaserror`: 0 failed (Core 1068 passed, App 131, Acceptance 369, V1 348). Unfiltered `scripts/test-linux-leg.ps1`: 0 failed. Core suite as user 1001 in the SDK container: 0 failed. lint-wiki 0 errors.

Mutation checks of the two guards, run on the finished engine and reverted: disabling step 16a fails four rows (added, changed, empty-folder and `ActiveRestores` late-write rows); making step 17a always answer "covered" fails the three BHV-RESTORE-147 rows (the held-file row hung on the fake clock, which is itself a failure, because the engine then tried to rename a held folder).

## Deviations from Plan

**1. [Rule 3 - Blocking] Wiki entries landed with the first test that uses their id**
- **Found during:** Task 1 and Task 2, lint-wiki ("Behavior trait ... is not defined in the wiki").
- **Fix:** the plan puts the entries in Tasks 2 and 3; BHV-RESTORE-070 and 134 went into the Task 1 commit, 071 to 076, 130 and 132 into the Task 2 commit, the rest into Task 3. The project rule ("a behaviour change updates its test and its BHV entry in the same commit") and the lint need the entry beside its test. Same as 05-02.
- **Commits:** 33ccb59, 90028c5, 047b123

**2. [Process] Tasks 2 and 3 were not committed RED then GREEN**
- Both are `tdd="true"`, but the engine was written whole in Task 1 (the plan gives its complete order there), so every new row passed on its first run and there is no RED commit and no RED evidence. The plan is `type: execute`. The two guards were instead checked by mutation (see above), which shows the rows fail against an engine without 16a or 17a.

**3. [Rule 2 - Missing critical] A manifest entry in the reserved area is refused before the question**
- **Issue:** `ExtractArchiveAsync` throws `ArgumentException` for an entry below `.savegamebunker/`; the plan leaves that to the 05-05 inspector, which does not exist yet, so a crafted manifest would have thrown across the boundary after the journal was published.
- **Fix:** step 5 refuses it as `ArchiveManifestInvalid`. 05-05 keeps or replaces the check.
- **Commit:** 33ccb59

**4. [Interpretation] A minimal mapping of swap failures stands in for 05-06**
- The boundary must not throw, and the plan says 05-06 maps failures of steps 12 to 19. Until then: a failed move-aside is `Failed(SaveFolderInUse)` with staging and journal removed (nothing had changed); a failed move-in, or a failed put-back after step 16a, is `FailedPendingRecovery(SwapFailed)` with the journal and folders left as they are and no rollback attempt; a failed trash rename or delete is `Restored` with `LeftoverPath` naming the old or the trash folder; a journal that cannot be deleted at the end is left for recovery. 05-06 replaces these with table routing and tests the cleanup states.
- **Commit:** 33ccb59

**5. [Rule 2 - Missing critical] The folder-appeared race is refused before the journal**
- If the save folder is missing at the probe but `EnsureBackup` then finds saves, the journal would carry a safety archive for a folder that "did not exist", which the strict reader refuses. The engine returns `Failed(SavesChangedDuringRestore)` before the journal is published. No test reaches it.
- **Commit:** 33ccb59

**6. [Interpretation] The archive is found again in the listing**
- The plan says only `FullPath` is used and the time is re-derived. The engine therefore looks the archive up by path in `ArchiveStore.List` (a direct child of the game's folder that is not listed is `ArchiveNotFound`), and takes `TakenAt` and the manifest from the disk. The prompt keeps the caller's record, as the test row requires.
- **Commit:** 33ccb59

**7. [Interpretation] Progress: "once each" is the collapsed phase sequence**
- The restore's own reports go through a `ProgressThrottle` so extraction bytes reach the caller; Walking and Swapping are exactly one report each and Extracting is one step with several byte reports. The rows assert the collapsed sequence and the single Walking and Swapping report.
- **Commit:** 90028c5

**8. [Interpretation] `ActiveRestores` is released in the cleanup, not in a `finally` around steps 11 to 20**
- `Cancellable.RunAsync` runs the cleanup after the body, so releasing in the cleanup keeps the id registered until the journal and staging are gone. The observable behaviour (registered from before the journal, empty after every outcome) is what BHV-RESTORE-133 asserts.

**9. [Interpretation] `ExtractionVerifier` returns `Result<bool>` and sets no `Cause`**
- The error is `VerificationFailed` with the staging folder as its argument and the first differing path and reason as detail; the engine rebuilds it with the archive path. The plan's "with the cause" is carried by that detail text.

## Known Stubs

None.

## Threat Flags

None. T-05-10 (path and manifest read from the disk), T-05-11 (verification before the aside, order pinned by call log), T-05-12 (no archive delete in any logged call), T-05-37 (put-back and content proof), T-05-38 (game identity), T-05-39 (exceptions stay inside), T-05-40 (`ActiveRestores`) are implemented and tested; T-05-53 stays accepted (the engine holds no lock). The plan adds no network, auth or package surface.

## Notes for later plans

- 05-05: the inspector replaces step 5; keep the game-identity check and the reserved-area refusal (or move them), and add legacy archives (`ExtractionEntry.LastWriteUtc` null).
- 05-06: the swap failure mapping in `SwapAsync` is the placeholder of deviation 4; `Attempt` and `DiscardAsync` are the cleanup it tests. A cancel during step 17a's reads is impossible (token None) by plan.
- 05-07: step 14 and the parent and volume-root checks go at the marked places in `RunAsync` and `PrepareAsync`.
- 05-09: `AsideCoverageCheck.CheckAsync` and `ExtractionVerifier.VerifyAsync` are internal and read-only; `ActiveRestores.Contains` is the skip test.
- The Windows-only held-file rows have not yet run on windows-latest.

## Self-Check: PASSED
