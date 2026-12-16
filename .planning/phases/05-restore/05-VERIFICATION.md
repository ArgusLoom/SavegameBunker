---
phase: 05-restore
verified: 2026-12-16T17:17:28Z
status: human_needed
score: 10/12 must-haves verified
covered_files: [".planning/phases/05-restore/05-01-PLAN.md",".planning/phases/05-restore/05-01-SUMMARY.md",".planning/phases/05-restore/05-02-PLAN.md",".planning/phases/05-restore/05-02-SUMMARY.md",".planning/phases/05-restore/05-03-PLAN.md",".planning/phases/05-restore/05-03-SUMMARY.md",".planning/phases/05-restore/05-04-PLAN.md",".planning/phases/05-restore/05-04-SUMMARY.md",".planning/phases/05-restore/05-05-PLAN.md",".planning/phases/05-restore/05-05-SUMMARY.md",".planning/phases/05-restore/05-06-PLAN.md",".planning/phases/05-restore/05-06-SUMMARY.md",".planning/phases/05-restore/05-07-PLAN.md",".planning/phases/05-restore/05-07-SUMMARY.md",".planning/phases/05-restore/05-08-PLAN.md",".planning/phases/05-restore/05-08-SUMMARY.md",".planning/phases/05-restore/05-09-PLAN.md",".planning/phases/05-restore/05-09-SUMMARY.md",".planning/phases/05-restore/05-10-PLAN.md",".planning/phases/05-restore/05-10-SUMMARY.md",".planning/phases/05-restore/05-11-PLAN.md",".planning/phases/05-restore/05-11-SUMMARY.md","CLAUDE.md","SPEC.md","SavegameBunker.sln","docs/DECISIONS.md","docs/wiki/behaviors/restore-limits.md","docs/wiki/behaviors/restore-recovery.md","docs/wiki/behaviors/restore-safety-backup.md","docs/wiki/behaviors/restore-swap.md","docs/wiki/behaviors/status-diff.md","docs/wiki/index.md","docs/wiki/invariants/restore-ordering.md","docs/wiki/log.md","docs/wiki/pitfalls/folder-swap-on-windows.md","legacy/CLAUDE.md","scripts/skip-allowance.json","src/SavegameBunker.App/Properties/Strings.Designer.cs","src/SavegameBunker.App/Properties/Strings.resx","src/SavegameBunker.Core/Backup/ArchiveVerifier.cs","src/SavegameBunker.Core/Backup/SnapshotWalker.cs","src/SavegameBunker.Core/Backup/StatusEngine.cs","src/SavegameBunker.Core/Backup/StatusVerdict.cs","src/SavegameBunker.Core/EngineServices.cs","src/SavegameBunker.Core/IO/ArchiveContracts.cs","src/SavegameBunker.Core/IO/IFileOperations.cs","src/SavegameBunker.Core/IO/PhysicalFileOperations.cs","src/SavegameBunker.Core/Outcomes/ErrorCode.cs","src/SavegameBunker.Core/Outcomes/GameOutcome.cs","src/SavegameBunker.Core/Restore/ActiveRestores.cs","src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs","src/SavegameBunker.Core/Restore/Crc32.cs","src/SavegameBunker.Core/Restore/ExtractionVerifier.cs","src/SavegameBunker.Core/Restore/FolderObserver.cs","src/SavegameBunker.Core/Restore/IRestoreEngine.cs","src/SavegameBunker.Core/Restore/JournalStore.cs","src/SavegameBunker.Core/Restore/LeftoverFinder.cs","src/SavegameBunker.Core/Restore/LeftoverFolder.cs","src/SavegameBunker.Core/Restore/LeftoverScanner.cs","src/SavegameBunker.Core/Restore/RecoveryFacts.cs","src/SavegameBunker.Core/Restore/RecoveryOutcome.cs","src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs","src/SavegameBunker.Core/Restore/RestoreEngine.cs","src/SavegameBunker.Core/Restore/RestorePlan.cs","src/SavegameBunker.Core/Restore/RestorePlanJson.cs","src/SavegameBunker.Core/Restore/RestoreRecovery.cs","src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs","tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs","tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs","tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs","tests/SavegameBunker.App.Tests/AppCompositionTests.cs","tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs","tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs","tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs","tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs","tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs","tests/SavegameBunker.Core.Tests/Restore/Crc32Tests.cs","tests/SavegameBunker.Core.Tests/Restore/FolderObserverTests.cs","tests/SavegameBunker.Core.Tests/Restore/JournalStoreTests.cs","tests/SavegameBunker.Core.Tests/Restore/LeftoverScannerTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryCrashSweepTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryDrillTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryWorld.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreCrashSweepTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreJournalOrderTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryRunningTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreStatusTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreSwapHResultProbeTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreWorld.cs","tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj","tests/SavegameBunker.Drill/DrillWorld.cs","tests/SavegameBunker.Drill/Program.cs","tests/SavegameBunker.Drill/SavegameBunker.Drill.csproj"]
covered_digest: "v4:sha256:e85ed6af4088d1a25fb4283e5e201b50e80ae8bd20ab27dd32b446880925cf39"
behavior_unverified: 0
overrides_applied: 0
deferred:
  - truth: "The user is asked before a restore and sees the safety archive named in the result (the UI half of RST-01 and RST-05); Cancel is shown disabled with a reason during the swap (RST-13)"
    addressed_in: "Phase 7"
    evidence: "Phase 7 SC1 (Ctrl+B/Ctrl+R and one-click restore per row), SC3; ROADMAP placement note: 'Phase 7's startup flow shows the report and its Cancel button shows disabled with a reason'"
  - truth: "Startup calls recovery and shows the leftover report (RST-10 'startup reports'); the v2 app calls neither Recovery nor Leftovers today"
    addressed_in: "Phase 7"
    evidence: "Phase 7 SC1: 'startup shows ... any leftover-folder report'; SC4: interrupted-restore prompt (RST-08). Running the silent recovery actions at startup is not named in any Phase 7 criterion"
human_verification:
  - test: "Decide the recovery path for a failed rename of the old folder to trash after the new saves are in (CleanLeftover at R5, FinishRestore at R3 with coverage Covered)."
    expected: "Either change the code to match the 05-01 table (finish as Completed with the leftover path and delete the journal), or amend the table and SPEC and accept the override given in the report."
    why_human: "05-01 (table) and 05-09 (truth) contradict each other; the code follows 05-09."
  - test: "Prohibition RST-01 (05-04): restore never deletes or overwrites an archive, on any path."
    expected: "Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended."
    why_human: "Declared 'status: unresolved' with no verification tier."
  - test: "Prohibition RST-04 (05-07): restore never moves, deletes or replaces the link itself."
    expected: "Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended."
    why_human: "Declared 'status: unresolved' with no verification tier."
  - test: "Prohibition RST-09 (05-01): recovery never silently deletes the folder holding the previous saves without a full proof; trash is never a source."
    expected: "Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended."
    why_human: "Declared 'status: unresolved' with no verification tier."
  - test: "Prohibition RST-09 (05-09): no silent recovery action deletes an old or trash folder without a verified, covering safety archive; no action restores from trash."
    expected: "Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended."
    why_human: "Declared 'status: unresolved' with no verification tier."
  - test: "Backstop RST-07 (05-01): the table's presence rows, safety state and coverage are the complete state space."
    expected: "Owner accepts the assumption or names a missing dimension. insufficient_spec."
    why_human: "The totality test covers the declared inputs only; it cannot show that no other input exists."
  - test: "Restore a game whose save folder is under a OneDrive-redirected Documents."
    expected: "The swap succeeds, or fails with a named lock reason and the saves intact."
    why_human: "Needs a real OneDrive client (05-VALIDATION.md)."
  - test: "Run RestoreLinkTests elevated on the dev host."
    expected: "The directory-symlink rows pass rather than skip."
    why_human: "Symlink privilege."
  - test: "Restore over a save folder that holds an online-only OneDrive subfolder."
    expected: "The aside folder is deleted as content; nothing outside it changes."
    why_human: "No test can create a cloud placeholder (05-VALIDATION.md)."
  - test: "Mount a spare volume inside a test save folder and restore over it."
    expected: "The mount point is removed as a link, or the old folder stays as a named leftover; no file on the mounted volume changes."
    why_human: "Needs elevation and a spare volume (05-VALIDATION.md)."
---

# Phase 5: Restore Verification Report

**Phase Goal:** A restore replaces a save folder only after the user confirmed and a verified safety copy exists, any crash or kill at any point leaves a state the app can finish or undo; v1 (`legacy/`) stays until Phase 9 (D-10)
**Verified:** 2026-12-16T17:17:28Z at `a9e0001` (code identical to `5021d6a` plus documentation commits)
**Status:** human_needed
**Re-verification:** No, initial verification

The goal holds in the engine. No must-have failed and no data-loss path was found. One contradiction between two plans needs an owner decision, and four prohibitions are still formally unresolved. The v2 app has no restore UI and no startup recovery call yet; ROADMAP places both in Phase 7.

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | SC1: ask before any write; safety copy gate; readability probe; result names the safety archive; no `-pre-restore`; overlap check before the swap; no archive deleted | VERIFIED | `RestoreEngine.RunAsync`: `confirm` at line 132 precedes the probe, `EnsureBackup` (154), `RestoreGate` (158) and journal (208). The engine deletes only staging, trash and journal files. Restore tests pass |
| 2 | SC2: own extractor into a sibling staging folder, refused entries, manifest verification, fail closed; swap at the resolved link target, re-resolved before the move-aside | VERIFIED | `RestoreArchiveInspector`, `ExtractionVerifier`, `ExtractArchiveAsync` (bounded, flushed, sets times); `ExtractToDirectory` is banned and absent from `src/`. Re-resolve at `RestoreEngine.cs:258-267`; only `onSwapBegin` sits between it and the move. Link tests pass |
| 3 | SC3: write-once journal flushed before the first mutation; pure recovery with totality test; unknown states preserved; no catalog re-resolve; silent cleanup only when verified and covered | VERIFIED | `JournalStore.PublishAsync`; `RestoreRecoveryTable.Decide` switch matches rows R1 to R12, RU, RJ, RT, RC; `RestoreRecovery` holds no catalog type |
| 4 | SC4: bounded retry on recorded codes; link-safe delete that clears read-only; failed cleanup after the swap is success with a leftover; leftovers reported, not touched | UNCERTAIN | Retry (5 attempts, `FolderMoveLockCodes`), `DeleteTree`, `LeftoverScanner` and the in-process engine verified. The recovery path returns `RecoveryFailed` when the old-to-trash rename fails after the new saves are in (see Warning 1) |
| 5 | SC5: call-index crash tests over backup, restore and catalog write; fresh-process drill; cancel at boundaries, not during the swap; acceptance suite green with zero pending; `legacy/` kept | VERIFIED | `BackupEngineFaultTests`, `CatalogFaultTests`, `RestoreCrashSweepTests`, `RecoveryCrashSweepTests`, `RecoveryDrillTests` pass. V2 acceptance 417 passed, 6 skipped, 0 failed, 0 `pending:`. `git diff 686da7f..HEAD -- legacy tests/SavegameBunker.Acceptance.V1 .github ':!legacy/CLAUDE.md'` is empty |
| 6 | An aside folder is deleted only when its content is proven to be in the safety copy, including links and a left-out `.savegamebunker` | VERIFIED | `AsideCoverageCheck.cs:44-51`; engine step 17a; recovery re-check before every aside delete |
| 7 | Strict journal reader; a parsing lone `.tmp` is a journal; an unreadable file is never deleted silently and blocks a new restore | VERIFIED | `JournalStore.ReadAsync` and `CheckTargetAsync` (lines 162-212); `JournalStoreTests` pass |
| 8 | After a restore, status reads up to date and names the restored archive | VERIFIED | `RestoreStatusTests` pass |
| 9 | Recovery never acts on a restore still running in the process | VERIFIED | `ActiveRestores` shared in `EngineServices`; `IsRunning` in scan, execute and every guard; `RestoreRecoveryRunningTests` pass |
| 10 | Phase exit: empty pending allowance, SPEC, DECISIONS, CLAUDE.md, wiki and STATE updated; wiki lint clean | VERIFIED | `skip-allowance.json` is `[]`; CLAUDE.md lines 141-146 carry the new order; lint 0 errors, 0 warnings |
| 11 | Backstop: the recovery state space is complete (RST-07) | UNCERTAIN | insufficient_spec, see human verification |
| 12 | Backstop assumptions for RST-01, RST-06, RST-09, RST-10, RST-13 behave as stated | VERIFIED | Declined-restore, missing-journals-folder, strict-reader, leftover-scanner and cancel tests pass. Acceptance of the assumptions themselves is in STATE.md "Owner assumptions (Phase 5)" |

**Score:** 10/12 (0 present, behavior-unverified)

### Required Artifacts and Key Links

All artifacts declared in the eleven plans exist and are substantive (`verify.artifacts`: 39/39). `verify.key-links` reports every link "Target not referenced in source", because C# wires by type name and not by file path. Checked by hand instead:

| From | To | Status |
|------|----|--------|
| `EngineServices` | `JournalStore`, `RestoreEngine`, `RestoreRecovery`, `LeftoverScanner`, `ActiveRestores` | WIRED |
| `RestoreEngine` | backup engine, `RestoreGate`, journal, inspector, verifier, layout check, `Diff`, `AsideCoverageCheck`, `FolderObserver`, `Decide` | WIRED |
| `RestoreRecovery` | `Decide`, journal store, coverage check, folder observer | WIRED |
| `SavegameBunker.App` | `Restore`, `Recovery`, `Leftovers` | NOT CALLED (Phase 7) |

Data-flow trace (Level 4) does not apply: the phase renders nothing.

### Behavioral Spot-Checks

| Check | Result |
|-------|--------|
| `dotnet test SavegameBunker.sln -c Release` (once) | 0 failed: Core 1354 / 20 skipped, V2 acceptance 417 / 6, V1 acceptance 348 / 25, App 131 / 8 |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| Temporary probe: save folder template ending in `/` or `//` | Restored correctly; no sibling inside the save folder (file removed, tree clean) |
| Temporary probe: fail the old-to-trash rename in FinishRestore | `RecoveryFailed`, new saves live, old folder and journal kept |
| Temporary probe: fail that rename in silent CleanLeftover | `RecoveryFailed`, journal kept, zero choices |

The Linux leg was not rerun. The recovery drill ends its child process with `Process.Kill`, not `FailFast`. No conventional `probe-*.sh` scripts exist.

### Review Fixes Marked "Requires Human Verification"

| Finding | Checked in code | Result |
|---------|-----------------|--------|
| CR-01 left-out folder | `AsideCoverageCheck.cs:46`, test `A_folder_the_walk_leaves_out_is_not_covered_so_the_old_folder_is_kept` | Holds |
| CR-02 unreadable journal | `JournalStore.cs:202-206`, `:177` | Holds. One permanently unreadable journal blocks every game until KeepFolders, and no UI offers it before Phase 7 |
| WR-01 error codes | `RestoreEngine.ApplyDecisionAsync` returns `SwapFailed` for whatever stays for recovery | Holds |
| WR-02 links | `SnapshotWalker` sets `SkippedLinks`; coverage answers `NotChecked` | Holds. The restored folder still lacks the link |
| WR-03 journals folder | `File.GetAttributes`, only not-found is empty | Holds |
| WR-04 cancel cleanup | `attempt.CleanupFailed` reaches `Cancelled` | Holds |
| WR-07 per-call state | `Call` object in `RestoreRecovery` | Holds |
| WR-08 removed checks | Neither verifier builds a cancelled result | Holds |

### Requirements Coverage

Plan frontmatter covers exactly the twelve phase IDs; none is missing or orphaned. RST-08 is mapped to Phase 7 and stays pending in REQUIREMENTS.md.

| Requirement | Source plans | Status | Evidence |
|-------------|--------------|--------|----------|
| RST-01 | 02, 04, 11 | SATISFIED (engine) | Truth 1; prompt UI in Phase 7 |
| RST-02 | 04, 11 | SATISFIED | Truth 1 |
| RST-03 | 03, 04, 05, 08, 11 | SATISFIED | Truth 2 |
| RST-04 | 07, 11 | SATISFIED | Truth 2 |
| RST-05 | 02, 04, 08, 11 | SATISFIED (engine) | `RestoreRestored.SafetyCopy`; display in Phase 7 |
| RST-06 | 02, 04, 06, 11 | SATISFIED | Truths 3 and 7 |
| RST-07 | 01, 09, 11 | SATISFIED | Truth 3; completeness assumption open (11) |
| RST-09 | 01, 09, 11 | SATISFIED | Truths 3 and 6 |
| RST-10 | 06, 09, 11 | SATISFIED (engine) | `LeftoverScanner`; not called at startup until Phase 7; see Info 1 |
| RST-11 | 10, 11 | SATISFIED | Truth 5 |
| RST-12 | 01, 03, 06, 11 | SATISFIED with Warning 1 | Truth 4 |
| RST-13 | 06, 11 | SATISFIED (engine) | Cancel tests; disabled button in Phase 7 |

### Anti-Patterns and Findings

No `TBD`, `FIXME`, `XXX`, `TODO`, `HACK` or `PLACEHOLDER` marker in the restore sources or in `src/` and `tests/`.

| # | Location | Finding | Severity |
|---|----------|---------|----------|
| 1 | `RestoreRecovery.cs:254-257`, `:288-291` | A failed old-to-trash rename returns `Failed` and keeps the journal. `05-01-PLAN.md:186-187` says the action ends "done with a leftover" and the journal is deleted; a 05-09 truth says "a failed move ends Failed". For silent CleanLeftover the decision has no choices, so while the rename keeps failing the user cannot choose KeepFolders and every new restore of that game is refused with `RestoreInterrupted`. No data is lost; a released lock clears it at the next start | Warning |
| 2 | `JournalStore.cs:170-172` (review IN-03, open) | An interrupted restore of a nested save folder does not block a restore of the outer one | Warning |
| 3 | `LeftoverScanner.cs:77-80` (review IN-01, open) | A linked save folder whose template ends in a separator misses v1 leftovers beside the link | Info |
| 4 | review IN-02, IN-04, IN-05 | Still open | Info |
| 5 | `origin/dev/refactoring` | 20 commits behind; the review fixes have not run on windows-latest CI (local gates only) | Info |

**Suggested override**, if finding 1 is intended:

```yaml
overrides:
  - must_have: "failed cleanup after the swap is succeeded with a leftover, not a failed restore"
    reason: "In recovery a failed old-to-trash rename keeps the journal so the next start retries (05-09 truth); no data is lost"
    accepted_by: "{name}"
    accepted_at: "{ISO timestamp}"
```

An override should also answer the missing KeepFolders escape for the silent R5 case. Otherwise the fix is small: in both places, set the leftover to the old folder and delete the journal.

### Human Verification Required

The ten items are listed in the `human_verification` frontmatter: one decision (finding 1), four unresolved prohibitions, one completeness assumption and four manual Windows rows. The prohibitions each have supporting code and tests, but that does not resolve them.

---

_Verified: 2026-12-16T17:17:28Z_
_Verifier: Claude (gsd-verifier)_
