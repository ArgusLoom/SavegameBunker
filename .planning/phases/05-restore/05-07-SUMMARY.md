---
phase: 05-restore
plan: 07
subsystem: restore-swap
tags: [restore, links, rst-04, v2-driver, wiki]

requires:
  - phase: 05-restore
    provides: "05-04 RestoreEngine order with the step 4 and step 14 slots, 05-06 FolderObserver"
provides:
  - "Restore swaps at the resolved target and re-resolves with RequireDisjointAsync immediately before the swap"
  - "Volume-root and missing-parent targets are refused before the question"
  - "V2Driver.RestoreAsync drives EngineServices.Restore"
  - "wiki BHV-RESTORE-100 to 105"
affects: [05-11 RST trace and the committed skip allowance]

actuals:
  tokens: 0
  tasks: 3
  commits: 2
plan_head_before: b07eca039dde5fdea1f71ea099cc2a14d7f2f93e
plan_head_after: e2d04fa

tech-stack:
  added: []
  patterns:
    - "A cataloged volume root is SaveFolderNoSibling before the overlap check, because that root contains every backup on its volume"
    - "Step 14 returns the layout error unchanged; SaveFolderChanged only when the new canonical path differs from plan.Target"

key-files:
  created:
    - tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs
  modified:
    - src/SavegameBunker.Core/Restore/RestoreEngine.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs
    - docs/wiki/behaviors/restore-swap.md

key-decisions:
  - "SaveFolderNoSibling for a cataloged volume root is decided before RequireDisjointAsync; otherwise the overlap check hides it"
  - "The step 14 layout row makes the backup root a link cycle so the canonicalizer returns null (LayoutUnknown), which is what an unplugged volume root does too"

patterns-established:
  - "Staging, old and trash are derived only from plan.Target, the canonical path"

requirements-completed: [RST-04]

coverage:
  - id: D1
    description: "A junction or directory-symlink save folder is restored at its resolved target, twice, and stays a link to that target"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#A_directory_symlink_save_folder_is_restored_at_its_target_and_stays_a_link (the junction row skips with platform: junction off Windows)"
        status: pass
    human_judgment: false
  - id: D2
    description: "No mutating call of a link restore receives the unresolved link path"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#No_mutating_call_of_a_link_restore_receives_the_link_path"
        status: pass
    human_judgment: false
  - id: D3
    description: "Retargeting the link after extraction returns SaveFolderChanged and both targets keep their files"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#Retargeting_the_link_after_extraction_returns_SaveFolderChanged_and_both_targets_keep_their_files"
        status: pass
    human_judgment: false
  - id: D4
    description: "A dangling link and a save folder below a linked ancestor restore at the resolved path"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#A_dangling_link_is_restored_into_its_target_and_then_resolves and A_save_folder_below_a_linked_ancestor_is_restored_at_the_resolved_path"
        status: pass
    human_judgment: false
  - id: D5
    description: "A missing parent is SaveFolderParentMissing and a volume root is SaveFolderNoSibling, both before the question"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#A_save_folder_whose_parent_is_missing_fails_before_the_question and A_volume_root_save_folder_fails_before_the_question_and_touches_no_drive"
        status: pass
    human_judgment: false
  - id: D6
    description: "A layout check that fails at step 14 keeps LayoutUnknown, not SaveFolderChanged"
    requirement: "RST-04"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs#A_layout_check_that_fails_before_the_swap_keeps_its_own_error"
        status: pass
    human_judgment: false
  - id: D7
    description: "Every inherited Restore row of RestoreContract_V2 and RobustnessContract_V2 passes or skips with platform:, except BHV-RESTORE-019 on Linux"
    requirement: "RST-04"
    verification:
      - kind: integration
        ref: "dotnet test tests/SavegameBunker.Acceptance -c Release --filter Slice=Restore (see Execution record)"
        status: fail
    human_judgment: true
    rationale: "BHV-RESTORE-019 expects SwapFailed while a file is held with FileShare.ReadWrite|FileShare.Delete. Linux rename succeeds, so the engine returns Restored. The plan forbids editing the shared contract to add the platform: file-lock skip. Owner decision."

duration: 18min
completed: 2026-12-16
status: complete
---

# Phase 5 Plan 07: Linked save folder and the V2 restore driver Summary

The restore swaps at the resolved target of a linked save folder, re-resolves that target immediately before the swap, and the acceptance driver now calls EngineServices.Restore. One inherited Windows file-lock row fails on Linux and cannot be fixed inside this plan.

## What was built

- Step 4 in `PrepareAsync`. A cataloged volume root (`Path.GetDirectoryName` null or empty) returns `Failed(SaveFolderNoSibling)` before `RequireDisjointAsync`, because that root contains every backup on its volume and the overlap check would hide the code. After the archive is known to be in the game's folder, the canonical target is checked the same way, and a parent that `FolderObserver.Observe` does not report Present returns `Failed(SaveFolderParentMissing)`. Both are before the question.
- Step 14 in `RunAsync`, after verification and before the swapping report. `RequireDisjointAsync` runs again. A failure deletes the staging folder and the journal and returns that layout error unchanged. A success whose canonical path is not `plan.Target` under `WindowsPathComparer` does the same cleanup and returns `Failed(SaveFolderChanged)` naming the cataloged save folder. The live folder is not touched. Staging, old and trash were already derived from `plan.Target` only (`RestorePlan.Create`).
- `V2Driver.RestoreAsync` loads the catalog, finds the listed archive or builds a placeholder from the path, asks with `PromptInfo(prompt.SaveFolder, null, archives listed at prompt time)`, reports 1, 2 and 3 on the first Walking, Extracting and Swapping report, and maps the outcome. Archive-entry codes (`ArchiveEntryReservedName` and the other `ArchiveEntry*` codes) map to `ArchiveUnreadable`, because the hostile-names row refuses the archive with one of them and must not throw.
- `RestoreLinkTests` and wiki BHV-RESTORE-100 to 105. BHV-RESTORE-106 to 109 stay reserved and unused.

## Execution record

Task 1 (tracer): `7622a5f` engine, `e2d04fa` driver. BHV-RESTORE-041 on this host skips. It does not pass here.

Task 2: `e2d04fa`. Link rows, wiki.

Task 3: the driver mapping in `e2d04fa`, then the slice run below. Not green, because of BHV-RESTORE-019.

Host (this machine, Linux, .NET 10).

`dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s).

`dotnet test tests/SavegameBunker.Core.Tests -c Release --filter FullyQualifiedName~RestoreLinkTests`: Failed 0, Passed 8, Skipped 1, Total 9. The skip is `platform: junction NTFS junctions exist only on Windows` (`A_junction_save_folder_is_restored_at_its_target_and_stays_a_junction`). The symlink, call-log, retarget, dangling, ancestor, missing-parent, volume-root and layout-error rows passed.

`dotnet test tests/SavegameBunker.Acceptance -c Release --filter Slice=Restore`: Failed 1, Passed 44, Skipped 4, Total 49.

- RestoreContract_V2: Failed 1, Passed 36, Skipped 4
- RobustnessContract_V2: Failed 0, Passed 8, Skipped 0

The failure is `RestoreContract_V2.A_locked_save_folder_fails_the_remove_old_step_leaves_the_save_dir_intact_and_removes_the_temp_dir` (BHV-RESTORE-019). Expected `Failed` / `SwapFailed`. Actual `Restored`. A file held with `FileShare.ReadWrite | FileShare.Delete` does not stop `Directory.Move` on Linux, and the contract has no `platform: file-lock` skip. The four skips are `platform: deny-acl not enforced (PlatformNotSupportedException 0x80131539)` (three rows) and `platform: junction probe failed (Win32Exception 0x80004005)` (BHV-RESTORE-041). No `pending:` skip.

Temporary allowance `TestResults/05-07-no-pending.json` is `{ "pendingAllowedSlices": [] }`. It is git-ignored and was not committed.

- Task 1 gate, `check-test-skips.ps1 -ResultsDir TestResults/05-07-t1 -AllowanceFile TestResults/05-07-no-pending.json -MinV2Results 1`: exit 0. `Skip gate: 1 result(s), 0 passed, 1 skipped, 0 failed.`
- Slice gate, same allowance on `TestResults/05-07-acc2`: exit 1. `Skip gate: 49 result(s), 44 passed, 4 skipped, 1 failed.` The one finding is the lock row's outcome `Failed`.

`grep` of non-comment `Pending.Op` in `V2Driver.Restore.cs` is 0. The five codes `SavesChangedDuringRestore`, `JournalFolderUnavailable`, `ArchiveGameMismatch`, `BackupRootUnavailable`, `RestoreInterrupted` each appear once. `git log --oneline 686da7f..HEAD -- tests/SavegameBunker.Acceptance/Contracts` prints nothing.

`dotnet test SavegameBunker.sln -c Release --filter Slice=Restore` does not produce a V1 result on this host. `SavegameBunker.Acceptance.V1` and `SavegameBunker.App.Tests` abort: testhost wants `Microsoft.WindowsDesktop.App` 10.0.0, which is not installed. Core.Tests prints `No test matches the given testcase filter` and exits 0, as the plan measured. `-MinV1Results 1` cannot pass here.

`scripts/test-linux-leg.ps1` was not a Linux run. The PowerShell image has no `docker` CLI (`docker-cli: absent`, exit 2), so the script cannot start. If the CLI were present, the script would bind-mount the path pwsh resolved inside that container (`/work`); the host daemon would see an empty tree. The host `dotnet test` figures above are the Linux Core and Acceptance runs.

lint-wiki: 0 errors, 0 warnings, after installing git in the PowerShell image, mounting the main repo's `.git` at the worktree gitdir path, and setting `safe.directory`. The image has no git of its own.

`scripts/skip-allowance.json` was not changed. Restore stays listed there. That is plan 05-11.

## Deviations from Plan

**1. [Rule 3 - Blocking] A cataloged volume root is refused before the overlap check**
- Found during: Task 2
- Issue: `RequireDisjointAsync` on `/` (or `C:\`) reports `LayoutSaveFolderContainsBackup`, because the root contains the backup. `SaveFolderNoSibling` would never be returned, and BHV-RESTORE-104 could not pass.
- Fix: `IsVolumeRoot(game.SaveFolder)` returns `SaveFolderNoSibling` before the overlap check. Step 4 still checks the canonical target after the archive is known to be in the game's folder.
- Files: `src/SavegameBunker.Core/Restore/RestoreEngine.cs`
- Verification: `A_volume_root_save_folder_fails_before_the_question_and_touches_no_drive` passed. No marker directory appeared on the volume root.
- Commit: `7622a5f`

**2. [Rule 3 - Blocking] The step 14 layout row uses a link cycle, not a renamed folder**
- Found during: Task 2
- Issue: Renaming the backup folder away still canonicalizes on a mounted volume, so `RequireDisjointAsync` stays Disjoint and the restore would succeed. An unplugged volume fails because its root does not resolve (`PortablePathCanonicalizer` returns null).
- Fix: `RunAfter` on `ExtractArchiveAsync` moves the backup folder aside and puts a self-link at the backup-root path. The canonicalizer gives up on the cycle and the check returns `LayoutUnknown`.
- Files: `tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs`
- Verification: the row asserts `ErrorCode.LayoutUnknown`, not `SaveFolderChanged`, and the save folder is byte-identical. Passed.
- Commit: `e2d04fa`

**3. [Rule 1 - Bug] Archive-entry codes are mapped to ArchiveUnreadable**
- Found during: Task 3
- Issue: `Restoring_the_hostile_names_archive_...` threw `InvalidOperationException` for `ArchiveEntryReservedName`. The plan's table did not list the `ArchiveEntry*` codes. The contract allows Failed or Restored and must not throw.
- Fix: all seven `ArchiveEntry*` codes map to `ArchiveUnreadable`, with the game's display name as the subject.
- Files: `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs`
- Verification: that row passed on the re-run (RobustnessContract_V2: 8 passed, 0 failed).
- Commit: `e2d04fa`

**4. [Process] Tests and wiki share a commit**
- The wiki lint refuses a Behavior trait whose id is not in the wiki. `RestoreLinkTests` and the BHV-RESTORE-100 to 105 entries are one commit. Same as 05-06.

**5. [Rule 4 - STOP] BHV-RESTORE-019 fails on Linux and the contract cannot be edited here**
- Found during: Task 3
- Issue: the row expects `SwapFailed` while a save file is held with `FileShare.ReadWrite | FileShare.Delete`. On Linux that hold does not block `Directory.Move`, so the engine returns `Restored`. The engine is doing what the OS allows. Core tests for the same fact skip with `platform: file-lock`. This contract row does not.
- Not fixed: the plan forbids editing `tests/SavegameBunker.Acceptance/Contracts/`, and the acceptance check requires `git log 686da7f..HEAD -- tests/SavegameBunker.Acceptance/Contracts` to stay empty. Making Linux fail a rename the kernel allows would be a new restore rule, not RST-04.
- Needs an owner decision: add a `platform: file-lock` skip to that one contract row (a later plan, or an explicit exception to the contract freeze), or accept that the Linux leg of the inherited Restore slice is red on this row until it runs on Windows.

**Total deviations:** 3 auto-fixed (1, 2, 3). **1 process.** **1 stopped for an owner decision (5).** **Impact:** RST-04 link behavior is implemented and covered on this host except the Windows junction rows, which skip with `platform:`. The inherited V2 Restore slice is one failure short of green on Linux.

## Known Stubs

None in the driver. `V2Driver.RestoreAsync` no longer returns `Pending.Op`.

## Threat Flags

T-05-19 (re-resolve; retarget returns `SaveFolderChanged`), T-05-20 (call log has no link path), T-05-21 (volume root refused before the question) and T-05-46 (`LayoutUnknown` passed through) are implemented and passed on this host, except the junction rows, which skip with `platform:`. T-05-52 is only half met: the temporary empty allowance was used, and it rejects the lock row as a failure rather than a pending skip. No `pending:` skip was observed. T-05-SC: no package added.

## Authentication Gates

None.

## Issues Encountered

BHV-RESTORE-019, described in deviation 5. The rest of the Restore slice on this host passed or skipped with `platform:`.

## Next Phase Readiness

Blocked on the owner decision in deviation 5 before the plan's Task 3 verify can be called green on Linux. The link engine and the driver are in place for 05-11. 05-09 was not started. `RestoreWorld.cs` was not edited. Nothing was pushed. STATE.md and ROADMAP.md were not edited.

## Resolution (2026-12-16)

Deviation 5 is resolved. `b92717c` skips BHV-RESTORE-019 on Linux (`platform: file-lock`), and both CI legs are green at `e6a455e`. The sections above record the state before that commit.

## Self-Check: PASSED (after the resolution above)

- `src/SavegameBunker.Core/Restore/RestoreEngine.cs` contains `SaveFolderChanged` and `UnplaceableTarget`
- `tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs` exists
- `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs` calls `_engine.Restore.RestoreAsync` and has no `Pending.Op`
- `docs/wiki/behaviors/restore-swap.md` holds BHV-RESTORE-100 to 105
- RestoreLinkTests: Failed 0, Passed 8, Skipped 1
- Acceptance `Slice=Restore`: Failed 1, Passed 44, Skipped 4. The failure is BHV-RESTORE-019 on Linux (deviation 5). The plan's verify is not green until that row is skipped or run on Windows.
