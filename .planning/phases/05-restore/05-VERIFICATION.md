---
phase: 05-restore
verified: 2026-12-16T20:32:21Z
status: passed
score: 12/12 must-haves verified
covered_files: [".planning/phases/05-restore/05-01-PLAN.md",".planning/phases/05-restore/05-01-SUMMARY.md",".planning/phases/05-restore/05-02-PLAN.md",".planning/phases/05-restore/05-02-SUMMARY.md",".planning/phases/05-restore/05-03-PLAN.md",".planning/phases/05-restore/05-03-SUMMARY.md",".planning/phases/05-restore/05-04-PLAN.md",".planning/phases/05-restore/05-04-SUMMARY.md",".planning/phases/05-restore/05-05-PLAN.md",".planning/phases/05-restore/05-05-SUMMARY.md",".planning/phases/05-restore/05-06-PLAN.md",".planning/phases/05-restore/05-06-SUMMARY.md",".planning/phases/05-restore/05-07-PLAN.md",".planning/phases/05-restore/05-07-SUMMARY.md",".planning/phases/05-restore/05-08-PLAN.md",".planning/phases/05-restore/05-08-SUMMARY.md",".planning/phases/05-restore/05-09-PLAN.md",".planning/phases/05-restore/05-09-SUMMARY.md",".planning/phases/05-restore/05-10-PLAN.md",".planning/phases/05-restore/05-10-SUMMARY.md",".planning/phases/05-restore/05-11-PLAN.md",".planning/phases/05-restore/05-11-SUMMARY.md","CLAUDE.md","SPEC.md","SavegameBunker.sln","docs/DECISIONS.md","docs/wiki/behaviors/restore-limits.md","docs/wiki/behaviors/restore-recovery.md","docs/wiki/behaviors/restore-safety-backup.md","docs/wiki/behaviors/restore-swap.md","docs/wiki/behaviors/status-diff.md","docs/wiki/index.md","docs/wiki/invariants/restore-ordering.md","docs/wiki/log.md","docs/wiki/pitfalls/folder-swap-on-windows.md","legacy/CLAUDE.md","scripts/skip-allowance.json","src/SavegameBunker.App/Properties/Strings.Designer.cs","src/SavegameBunker.App/Properties/Strings.resx","src/SavegameBunker.Core/Backup/ArchiveVerifier.cs","src/SavegameBunker.Core/Backup/SnapshotWalker.cs","src/SavegameBunker.Core/Backup/StatusEngine.cs","src/SavegameBunker.Core/Backup/StatusVerdict.cs","src/SavegameBunker.Core/EngineServices.cs","src/SavegameBunker.Core/IO/ArchiveContracts.cs","src/SavegameBunker.Core/IO/IFileOperations.cs","src/SavegameBunker.Core/IO/PhysicalFileOperations.cs","src/SavegameBunker.Core/Outcomes/ErrorCode.cs","src/SavegameBunker.Core/Outcomes/GameOutcome.cs","src/SavegameBunker.Core/Restore/ActiveRestores.cs","src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs","src/SavegameBunker.Core/Restore/Crc32.cs","src/SavegameBunker.Core/Restore/ExtractionVerifier.cs","src/SavegameBunker.Core/Restore/FolderObserver.cs","src/SavegameBunker.Core/Restore/IRestoreEngine.cs","src/SavegameBunker.Core/Restore/JournalStore.cs","src/SavegameBunker.Core/Restore/LeftoverFinder.cs","src/SavegameBunker.Core/Restore/LeftoverFolder.cs","src/SavegameBunker.Core/Restore/LeftoverScanner.cs","src/SavegameBunker.Core/Restore/RecoveryFacts.cs","src/SavegameBunker.Core/Restore/RecoveryOutcome.cs","src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs","src/SavegameBunker.Core/Restore/RestoreEngine.cs","src/SavegameBunker.Core/Restore/RestorePlan.cs","src/SavegameBunker.Core/Restore/RestorePlanJson.cs","src/SavegameBunker.Core/Restore/RestoreRecovery.cs","src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs","tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs","tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs","tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs","tests/SavegameBunker.App.Tests/AppCompositionTests.cs","tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs","tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs","tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs","tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs","tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs","tests/SavegameBunker.Core.Tests/Restore/Crc32Tests.cs","tests/SavegameBunker.Core.Tests/Restore/FolderObserverTests.cs","tests/SavegameBunker.Core.Tests/Restore/JournalStoreTests.cs","tests/SavegameBunker.Core.Tests/Restore/LeftoverScannerTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryCrashSweepTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryDrillTests.cs","tests/SavegameBunker.Core.Tests/Restore/RecoveryWorld.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreCrashSweepTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreJournalOrderTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryRunningTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTableTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreStatusTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreSwapHResultProbeTests.cs","tests/SavegameBunker.Core.Tests/Restore/RestoreWorld.cs","tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj","tests/SavegameBunker.Drill/DrillWorld.cs","tests/SavegameBunker.Drill/Program.cs","tests/SavegameBunker.Drill/SavegameBunker.Drill.csproj"]
covered_digest: "v4:sha256:a709fe406ab215be7174cc507fff0de1d9eb01f2eb1205b665f536ac75ba004a"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: human_needed
  previous_score: 10/12
  gaps_closed:
    - "Recovery path for a failed rename of the old folder to trash (previous Warning 1): code now ends with a leftover and deletes the journal (8bf5a4f)"
    - "Four prohibitions and the RST-07 completeness backstop: owner confirmed in UAT"
  gaps_remaining: []
  regressions: []
deferred:
  - truth: "The user is asked before a restore and sees the safety archive named in the result (the UI half of RST-01 and RST-05); Cancel is shown disabled with a reason during the swap (RST-13)"
    addressed_in: "Phase 7"
    evidence: "Phase 7 SC1 (Ctrl+B/Ctrl+R and one-click restore per row), SC3; ROADMAP placement note: 'Phase 7's startup flow shows the report and its Cancel button shows disabled with a reason'"
  - truth: "Startup calls recovery and shows the leftover report (RST-10 'startup reports'); the v2 app calls neither Recovery nor Leftovers today"
    addressed_in: "Phase 7"
    evidence: "Phase 7 SC1: 'startup shows ... any leftover-folder report'; SC4: interrupted-restore prompt (RST-08). Running the silent recovery actions at startup is not named in any Phase 7 criterion"
---

# Phase 5: Restore Verification Report

**Phase Goal:** A restore replaces a save folder only after the user confirmed and a verified safety copy exists, any crash or kill at any point leaves a state the app can finish or undo; v1 (`legacy/`) stays until Phase 9 (D-10)
**Verified:** 2026-12-16T20:32:21Z at `ce874e0` (HEAD; source last changed in `e22b8f4`)
**Status:** passed
**Re-verification:** Yes. The earlier report (`human_needed`, 10/12, at `a9e0001`) was stale because `8bf5a4f` and `e22b8f4` changed covered source. The code was re-read; verdicts were not carried over.

The goal holds in the engine. No must-have fails and no data-loss path was found. The one contradiction the earlier report raised is closed in code. The v2 app still has no restore UI and does not call recovery at startup; ROADMAP places both in Phase 7.

Three environment-dependent manual cases were answered "pass" by the owner without a test run. They are listed under "Untested cases" and are not claimed as exercised.

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | SC1: ask before any write; safety copy gate; readability probe; result names the safety archive; no `-pre-restore`; overlap check before the swap; no archive deleted | VERIFIED | `RestoreEngine.RunAsync`: `confirm` precedes the probe, `EnsureBackup`, `RestoreGate` and the journal. The engine deletes only staging, trash and journal files. Restore tests pass |
| 2 | SC2: own extractor into a sibling staging folder, refused entries, manifest verification, fail closed; swap at the resolved link target, re-resolved before the move-aside | VERIFIED | `RestoreArchiveInspector`, `ExtractionVerifier`, `ExtractArchiveAsync`. `ExtractToDirectory` does not occur in `src/`. Link tests pass (4 symlink tests skip unelevated; owner ran `RestoreLinkTests` elevated: 11 passed, 0 skipped) |
| 3 | SC3: write-once journal flushed before the first mutation; pure recovery with totality test; unknown states preserved; no catalog re-resolve; silent cleanup only when verified and covered | VERIFIED | `JournalStore.PublishAsync`; `RestoreRecoveryTable.Decide`; `RestoreRecovery` holds no catalog type. Journal-order, table and totality tests pass |
| 4 | SC4: bounded retry on recorded codes; link-safe delete that clears read-only; failed cleanup after the swap is success with a leftover; leftovers reported, not touched | VERIFIED | In-process engine unchanged and passing. Recovery now matches: see "Check of the owner's code decision" below. Previously UNCERTAIN |
| 5 | SC5: call-index crash tests over backup, restore and catalog write; fresh-process drill; cancel at boundaries, not during the swap; acceptance suite green with zero pending; `legacy/` kept | VERIFIED | Crash-sweep, drill and cancel tests are in the passing set. Full suite at HEAD (run by the orchestrator): exit 0, 2260 passed, 0 failed, 59 skipped. `scripts/skip-allowance.json` is `{ "pendingAllowedSlices": [] }`. `git diff 686da7f..HEAD -- legacy tests/SavegameBunker.Acceptance.V1 .github ':!legacy/CLAUDE.md'` is empty |
| 6 | An aside folder is deleted only when its content is proven to be in the safety copy, including links and a left-out `.savegamebunker` | VERIFIED | `AsideCoverageCheck.cs:55-62`: the left-out and link condition is applied after the comparisons, so a file known to be uncovered stays `NotCovered` (WR-09, test BHV-RESTORE-150). Recovery re-checks before every aside delete |
| 7 | Strict journal reader; a parsing lone `.tmp` is a journal; an unreadable file is never deleted silently and blocks a new restore | VERIFIED | `JournalStore.ReadAsync` and `CheckTargetAsync`. Now also: `KeepFolders` on an unreadable journal re-lists first and returns `StateChanged` if the file can be read (WR-10, test BHV-RESTORE-151) |
| 8 | After a restore, status reads up to date and names the restored archive | VERIFIED | `RestoreStatusTests` pass |
| 9 | Recovery never acts on a restore still running in the process | VERIFIED | `ActiveRestores` shared through `EngineServices`; `Guard` returns `StateChanged` when the restore id is active; `RestoreRecoveryRunningTests` pass |
| 10 | Phase exit: empty pending allowance, SPEC, DECISIONS, CLAUDE.md, wiki and STATE updated; wiki lint clean | VERIFIED | `skip-allowance.json` empty; `lint-wiki.ps1` run now: 0 errors, 0 warnings. `e22b8f4` updated SPEC, DECISIONS and STATE for the new rules |
| 11 | Backstop: the recovery state space is complete (RST-07) | VERIFIED (owner acceptance) | Totality test covers the declared inputs. The owner accepted the completeness assumption in UAT test 6. This is an accepted assumption, not a proof |
| 12 | Backstop assumptions for RST-01, RST-06, RST-09, RST-10, RST-13 behave as stated | VERIFIED | Declined-restore, missing-journals-folder, strict-reader, leftover-scanner and cancel tests pass |

**Score:** 12/12 (0 present, behavior-unverified)

### Check of the owner's code decision (UAT test 1, commit `8bf5a4f`)

The owner chose to change the code to match the 05-01 table. The code now does so:

- `RestoreRecovery.RenameToTrashAsync` (lines 551-571) wraps the old-to-trash move. If the move fails with `RecoveryFailed`, it sets `call.Leftover = plan.Old` and calls `DeleteJournalAsync`, which returns `RecoveryCompleted` carrying the leftover path.
- It is called from both places the earlier report named: `CleanLeftoverAsync` (silent R5) and `FinishRestoreAsync` (R3 with `Covered`).
- A cancel or a running restore is not turned into a leftover: the helper returns any non-`RecoveryFailed` result unchanged, and `Guard` produces those before the move.
- No deletion was added. A failed rename leaves the old folder in place, so the data stays; the journal goes, so a stuck lock no longer refuses every new restore of the game.
- Test `A_failed_rename_to_trash_after_the_restore_is_complete_names_the_leftover_and_ends_the_journal` (BHV-RESTORE-149) drives both paths with a fault on the move. It passed in the targeted run.
- The table rows are unchanged and agree: R3 withholds `FinishRestore` only for `NotCovered` (`RestoreRecoveryTable.cs:185`).

The earlier Warning 1 and its suggested override are withdrawn. No override is used.

### Changes in `e22b8f4` (second review fixes), re-checked in code

| Finding | Where | Result |
|---------|-------|--------|
| WR-09 left-out check ran before the comparison | `AsideCoverageCheck.cs:55-62` | Fixed; test BHV-RESTORE-150 |
| WR-10 `KeepFolders` deleted an unreadable journal unseen | `RestoreRecovery.cs`, new block before the `choice is null` branch | Fixed; test BHV-RESTORE-151 |
| IN-06 partial archive unreadable at the question | `RestoreRestored.ArchiveIsComplete`, `WithArchiveCompleteness` | Reported on the result; recorded in STATE.md and DECISIONS.md as a planner default, owner to confirm |
| IN-01 trailing separator in the save folder template | `LeftoverScanner.cs`, `TrimEndingDirectorySeparator` | Fixed; test added |
| IN-02 leftover report included folders recovery owns | `LeftoverScanner.OwnedByJournalsAsync` counts `Conflicting` journals and returns null (report nothing) when journals cannot be listed | Fixed; two tests (BHV-RESTORE-118) |
| IN-03 nested save folders not blocked | `JournalStore.CheckTargetAsync` uses `IsSameOrInside` both ways | Fixed; test BHV-RESTORE-152 |
| IN-04 unlistable archive folder reported as "not found" | `RestoreEngine.FindInArchiveFolder` returns `readable`; `ArchiveUnreadable` | Fixed |
| IN-05 acceptance driver collapses codes | `V2Driver.Restore.cs` | Documented only (comment: contract is shared with v1); Core tests assert the exact codes |

### Required Artifacts and Key Links

All artifacts declared in the eleven plans exist and are substantive; every file in the covered set exists. `verify.key-links` cannot match C# type wiring by file path, so wiring was checked by hand:

| From | To | Status |
|------|----|--------|
| `EngineServices` | `JournalStore`, `RestoreEngine`, `RestoreRecovery`, `LeftoverScanner`, `ActiveRestores` | WIRED |
| `RestoreEngine` | backup engine, `RestoreGate`, journal, inspector, verifier, layout check, `AsideCoverageCheck`, `FolderObserver`, `Decide` | WIRED |
| `RestoreRecovery` | `Decide`, journal store, coverage check, folder observer | WIRED |
| `SavegameBunker.App` | `Restore`, `Recovery`, `Leftovers` | NOT CALLED (Phase 7) |

Data-flow trace (Level 4) does not apply: the phase renders nothing.

### Behavioral Spot-Checks

| Check | Result |
|-------|--------|
| `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~SavegameBunker.Core.Tests.Restore"` (run now) | 0 failed, 384 passed, 6 skipped. The skips are the directory-symlink tests, which need elevation |
| Full `dotnet test SavegameBunker.sln` at HEAD (run by the orchestrator, not repeated) | exit 0, 2260 passed, 0 failed, 59 skipped |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| Owner ran `RestoreLinkTests` elevated on the dev host | 11 passed, 0 skipped, 0 failed (UAT test 8) |

The Linux leg and CI on `windows-latest` were not run for these two commits. The recovery drill ends its child process with `Process.Kill`, not `FailFast`. No conventional `probe-*.sh` scripts exist.

### Probe Execution

SKIPPED: the phase declares no `probe-*.sh` scripts.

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
| RST-07 | 01, 09, 11 | SATISFIED | Truth 3; completeness assumption accepted by owner (truth 11) |
| RST-09 | 01, 09, 11 | SATISFIED | Truths 3 and 6 |
| RST-10 | 06, 09, 11 | SATISFIED (engine) | `LeftoverScanner`; not called at startup until Phase 7 |
| RST-11 | 10, 11 | SATISFIED | Truth 5 |
| RST-12 | 01, 03, 06, 11 | SATISFIED | Truth 4; recovery matches the in-process rule since `8bf5a4f` |
| RST-13 | 06, 11 | SATISFIED (engine) | Cancel tests; disabled button in Phase 7 |

### Prohibitions (owner-resolved in UAT)

The earlier report left four prohibitions "unresolved" with a non-authoritative verifier judgment of "held". The owner reviewed and confirmed each in UAT tests 2 to 5. The code was re-read after the two commits and nothing weakens them: the engine still deletes only staging, trash and journal files; no path moves, deletes or replaces a link itself; no recovery delete runs without a verified, covering safety archive; no action restores from trash. `RenameToTrashAsync` adds no delete.

| Prohibition | Source | Owner result |
|-------------|--------|--------------|
| Restore never deletes or overwrites an archive (RST-01) | 05-04 | confirmed (UAT 2) |
| Restore never moves, deletes or replaces the link itself (RST-04) | 05-07 | confirmed (UAT 3) |
| Recovery never silently deletes the previous-saves folder without a full proof; trash is never a source (RST-09) | 05-01 | confirmed (UAT 4) |
| No silent recovery action deletes an old or trash folder without a verified, covering safety archive (RST-09) | 05-09 | confirmed (UAT 5) |

### Untested cases

The owner answered "pass" for these three, but no test was run. The UAT notes say so. They are not exercised, and this report does not describe them as exercised. The owner has answered them, so they are not raised again as human-verification items.

| UAT | Case | Expected | State |
|-----|------|----------|-------|
| 7 | Restore a game whose save folder is under a OneDrive-redirected Documents | The swap succeeds, or fails with a named lock reason and the saves intact | Not run. The v2 app had no restore UI, Documents was not redirected and OneDrive was not running on the dev host |
| 9 | Restore over a save folder that holds an online-only OneDrive subfolder | The aside folder is deleted as content; nothing outside it changes | Not run. No test can create a cloud placeholder |
| 10 | Mount a spare volume inside a test save folder and restore over it | The mount point is removed as a link, or the old folder stays as a named leftover; no file on the mounted volume changes | Not run. Needs elevation and a spare volume |

The in-process link, reparse-point and lock paths for these cases are covered by tests with simulated faults and real symlinks. Behaviour against a live OneDrive client and a real mount point is unobserved.

### Anti-Patterns Found

No `TBD`, `FIXME`, `XXX`, `TODO`, `HACK` or `PLACEHOLDER` marker in `src/SavegameBunker.Core/Restore`, `src/SavegameBunker.Core/IO` or `tests/SavegameBunker.Core.Tests/Restore`.

| # | Location | Finding | Severity |
|---|----------|---------|----------|
| 1 | `origin/dev/refactoring` | The review fixes and `8bf5a4f`/`e22b8f4` have run only on local gates, not on `windows-latest` CI | Info |
| 2 | `IRestoreEngine.cs` `ArchiveIsComplete` | Null means both "legacy archive" and "not read"; the second case is announced through the partial flag only when the manifest could be read afterwards. Recorded as a planner default | Info |
| 3 | `V2Driver.Restore.cs` | Several engine codes share `SwapFailed` and `RecoveryPending` is not mapped (shared contract with v1). Documented in a comment | Info |
| 4 | Phase 7 dependency | One permanently unreadable journal blocks restores of its target until `KeepFolders` is chosen, and no UI offers it before Phase 7 | Info |

### Human Verification Required

None open. The earlier ten items were answered in `05-UAT.md` (10 passed, 0 issues); the three untested cases are stated above.

### Gaps Summary

No gaps. The previously contested point (failed rename to trash during recovery) is fixed in code and tested. RST-08, the restore prompt, the disabled Cancel button and the startup calls for recovery and the leftover report belong to Phase 7 and are listed as deferred.

---

_Verified: 2026-12-16T20:32:21Z_
_Verifier: Claude (gsd-verifier)_
