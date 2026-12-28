---
phase: 08-remaining-ui
verified: 2026-12-28T00:48:09Z
status: passed
score: 5/5 must-haves verified
covered_files: [".planning/phases/08-remaining-ui/08-01-PLAN.md",".planning/phases/08-remaining-ui/08-01-SUMMARY.md",".planning/phases/08-remaining-ui/08-02-PLAN.md",".planning/phases/08-remaining-ui/08-02-SUMMARY.md",".planning/phases/08-remaining-ui/08-03-PLAN.md",".planning/phases/08-remaining-ui/08-03-SUMMARY.md",".planning/phases/08-remaining-ui/08-04-PLAN.md",".planning/phases/08-remaining-ui/08-04-SUMMARY.md",".planning/phases/08-remaining-ui/08-05-PLAN.md",".planning/phases/08-remaining-ui/08-05-SUMMARY.md",".planning/phases/08-remaining-ui/08-06-PLAN.md",".planning/phases/08-remaining-ui/08-06-SUMMARY.md",".planning/phases/08-remaining-ui/08-07-PLAN.md",".planning/phases/08-remaining-ui/08-07-SUMMARY.md",".planning/phases/08-remaining-ui/08-08-PLAN.md",".planning/phases/08-remaining-ui/08-08-SUMMARY.md",".planning/phases/08-remaining-ui/08-09-PLAN.md",".planning/phases/08-remaining-ui/08-09-SUMMARY.md",".planning/phases/08-remaining-ui/08-10-PLAN.md",".planning/phases/08-remaining-ui/08-10-SUMMARY.md",".planning/phases/08-remaining-ui/08-11-PLAN.md",".planning/phases/08-remaining-ui/08-11-SUMMARY.md",".planning/phases/08-remaining-ui/08-12-PLAN.md",".planning/phases/08-remaining-ui/08-12-SUMMARY.md",".planning/phases/08-remaining-ui/08-13-PLAN.md",".planning/phases/08-remaining-ui/08-13-SUMMARY.md",".planning/phases/08-remaining-ui/08-14-PLAN.md",".planning/phases/08-remaining-ui/08-14-SUMMARY.md",".planning/phases/08-remaining-ui/08-15-PLAN.md",".planning/phases/08-remaining-ui/08-15-SUMMARY.md",".planning/phases/08-remaining-ui/08-16-PLAN.md",".planning/phases/08-remaining-ui/08-16-SUMMARY.md",".planning/phases/08-remaining-ui/08-17-PLAN.md",".planning/phases/08-remaining-ui/08-17-SUMMARY.md",".planning/phases/08-remaining-ui/08-18-PLAN.md",".planning/phases/08-remaining-ui/08-18-SUMMARY.md","SPEC.md","docs/DECISIONS.md","docs/wiki/behaviors/backup-engine.md","docs/wiki/behaviors/backup-listing.md","docs/wiki/behaviors/catalog-save.md","docs/wiki/behaviors/game-ids.md","docs/wiki/behaviors/known-games-scan.md","docs/wiki/behaviors/path-resolution.md","docs/wiki/behaviors/status-diff.md","docs/wiki/behaviors/ui-acceptance-script.md","docs/wiki/behaviors/ui-dialogs.md","docs/wiki/behaviors/ui-main-window.md","docs/wiki/behaviors/ui-shell.md","docs/wiki/concepts/wall-clock-comparison.md","docs/wiki/index.md","docs/wiki/log.md","docs/wiki/pitfalls/ui-busy-gating.md","docs/wiki/pitfalls/ui-dialog-thread-marshalling.md","docs/wiki/pitfalls/ui-progress-on-the-thread-pool.md","docs/wiki/pitfalls/ui-readonly-grid-bindings.md","docs/wiki/pitfalls/ui-silent-resource-failures.md","src/SavegameBunker.App/Formatting/SizeFormat.cs","src/SavegameBunker.App/Infrastructure/ShellEngine.cs","src/SavegameBunker.App/Infrastructure/ShellPlatform.cs","src/SavegameBunker.App/Infrastructure/ThemeApplier.cs","src/SavegameBunker.App/Infrastructure/ThemeTokens.cs","src/SavegameBunker.App/Properties/Strings.Designer.cs","src/SavegameBunker.App/Properties/Strings.resx","src/SavegameBunker.App/Themes/Styles.xaml","src/SavegameBunker.App/ViewModels/AboutViewModel.cs","src/SavegameBunker.App/ViewModels/AddGameFlow.cs","src/SavegameBunker.App/ViewModels/AddGameViewModel.cs","src/SavegameBunker.App/ViewModels/BackupActions.cs","src/SavegameBunker.App/ViewModels/BackupFolderChooser.cs","src/SavegameBunker.App/ViewModels/CatalogChanges.cs","src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs","src/SavegameBunker.App/ViewModels/ChangeSaveFolderViewModel.cs","src/SavegameBunker.App/ViewModels/CloseFlow.cs","src/SavegameBunker.App/ViewModels/DeleteBackupFlow.cs","src/SavegameBunker.App/ViewModels/DetailViewModel.cs","src/SavegameBunker.App/ViewModels/DialogButtonState.cs","src/SavegameBunker.App/ViewModels/DialogRequest.cs","src/SavegameBunker.App/ViewModels/DropFolder.cs","src/SavegameBunker.App/ViewModels/FindGamesFlow.cs","src/SavegameBunker.App/ViewModels/FindGamesViewModel.cs","src/SavegameBunker.App/ViewModels/FolderChoiceViewModel.cs","src/SavegameBunker.App/ViewModels/IShellEngine.cs","src/SavegameBunker.App/ViewModels/IShellPlatform.cs","src/SavegameBunker.App/ViewModels/RecoveryDialogViewModel.cs","src/SavegameBunker.App/ViewModels/RemoveGameFlow.cs","src/SavegameBunker.App/ViewModels/RowListViewModel.cs","src/SavegameBunker.App/ViewModels/RowViewModel.cs","src/SavegameBunker.App/ViewModels/SaveFolderCheck.cs","src/SavegameBunker.App/ViewModels/ScanProgressViewModel.cs","src/SavegameBunker.App/ViewModels/ShellActions.cs","src/SavegameBunker.App/ViewModels/ShellContext.cs","src/SavegameBunker.App/ViewModels/ShellViewModel.cs","src/SavegameBunker.App/ViewModels/StatusBarViewModel.cs","src/SavegameBunker.App/ViewModels/StatusSweep.cs","src/SavegameBunker.App/ViewModels/SuggestionRow.cs","src/SavegameBunker.App/ViewModels/ThemeSwitcher.cs","src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs","src/SavegameBunker.App/ViewModels/WikiLookup.cs","src/SavegameBunker.App/Views/AboutView.xaml","src/SavegameBunker.App/Views/AboutView.xaml.cs","src/SavegameBunker.App/Views/DetailView.xaml","src/SavegameBunker.App/Views/DetailView.xaml.cs","src/SavegameBunker.App/Views/DialogHost.cs","src/SavegameBunker.App/Views/DropTarget.cs","src/SavegameBunker.App/Views/GameListView.xaml","src/SavegameBunker.App/Views/GameListView.xaml.cs","src/SavegameBunker.App/Views/KnownGameNameBox.xaml","src/SavegameBunker.App/Views/KnownGameNameBox.xaml.cs","src/SavegameBunker.App/Views/MainWindow.xaml","src/SavegameBunker.App/Views/MainWindow.xaml.cs","src/SavegameBunker.App/Views/RecoveryDialogView.xaml","src/SavegameBunker.App/Views/ShellDialog.xaml","src/SavegameBunker.App/Views/ShellDialog.xaml.cs","src/SavegameBunker.App/Views/SnackbarView.xaml","src/SavegameBunker.App/Views/StatusBarView.xaml","src/SavegameBunker.App/Views/StatusBarView.xaml.cs","src/SavegameBunker.App/Views/VerdictBandView.xaml","src/SavegameBunker.Core/Backup/ArchiveStore.cs","src/SavegameBunker.Core/Backup/BackupEngine.cs","src/SavegameBunker.Core/Backup/ProvenEqualCache.cs","src/SavegameBunker.Core/Catalog/CatalogData.cs","src/SavegameBunker.Core/Catalog/CatalogFile.cs","src/SavegameBunker.Core/Domain/GameId.cs","src/SavegameBunker.Core/EngineServices.cs","src/SavegameBunker.Core/KnownGames/KnownGamesRanking.cs","src/SavegameBunker.Core/Operations/OperationContracts.cs","src/SavegameBunker.Core/Paths/PathResolver.cs","src/SavegameBunker.Core/Scan/KnownGamesScanner.cs","tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs","tests/SavegameBunker.App.Tests/Harness/FakePlatform.cs","tests/SavegameBunker.App.Tests/Harness/HoldingEngine.cs","tests/SavegameBunker.App.Tests/Harness/Scaling.cs","tests/SavegameBunker.App.Tests/Harness/Visuals.cs","tests/SavegameBunker.App.Tests/ShellPlatformTests.cs","tests/SavegameBunker.App.Tests/ShellTracerTests.cs","tests/SavegameBunker.App.Tests/SizeFormatTests.cs","tests/SavegameBunker.App.Tests/ViewModels/AboutTests.cs","tests/SavegameBunker.App.Tests/ViewModels/AddGameFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/BackupActionsTests.cs","tests/SavegameBunker.App.Tests/ViewModels/CatalogChangesTests.cs","tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/CloseFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/CrashReportTests.cs","tests/SavegameBunker.App.Tests/ViewModels/DeleteBackupFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/DetailViewModelTests.cs","tests/SavegameBunker.App.Tests/ViewModels/DropFolderTests.cs","tests/SavegameBunker.App.Tests/ViewModels/FindGamesFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/RemoveGameFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/ReopenTests.cs","tests/SavegameBunker.App.Tests/ViewModels/SettingsKeeperTests.cs","tests/SavegameBunker.App.Tests/ViewModels/StartupFlowTests.cs","tests/SavegameBunker.App.Tests/ViewModels/StatusSweepTests.cs","tests/SavegameBunker.App.Tests/ViewModels/VerdictBandViewModelTests.cs","tests/SavegameBunker.App.Tests/ViewModels/WikiButtonTests.cs","tests/SavegameBunker.App.Tests/Views/BlockedNoticeWindowTests.cs","tests/SavegameBunker.App.Tests/Views/DialogHostTests.cs","tests/SavegameBunker.App.Tests/Views/DropTargetTests.cs","tests/SavegameBunker.App.Tests/Views/FindGamesViewTests.cs","tests/SavegameBunker.App.Tests/Views/MainWindowBindingTests.cs","tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs","tests/SavegameBunker.App.Tests/Views/RecoveryDialogTests.cs","tests/SavegameBunker.App.Tests/Views/RestoreWindowTests.cs","tests/SavegameBunker.App.Tests/Views/ScalingTests.cs","tests/SavegameBunker.App.Tests/Views/ThemeSwitchTests.cs","tests/SavegameBunker.App.Tests/Views/WindowPlacerTests.cs","tests/SavegameBunker.Core.Tests/Backup/ArchiveStoreTests.cs","tests/SavegameBunker.Core.Tests/Backup/ProvenEqualCacheTests.cs","tests/SavegameBunker.Core.Tests/Backup/ReuseTests.cs","tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs","tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs","tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs","tests/SavegameBunker.Core.Tests/Domain/GameIdTests.cs","tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesRankingTests.cs","tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs","tests/SavegameBunker.Core.Tests/Paths/PathResolverTests.cs","tests/SavegameBunker.Core.Tests/Scan/KnownGamesScannerTests.cs"]
covered_digest: "v5:sha256:b5c6b9fe2b740247a0e4f531e90874da1e635b915d0b41f3366a4cfa48ab630c"
behavior_unverified: 0
overrides_applied: 2
overrides:
  - must_have: "The PCGamingWiki button of Add a game fills the form for an exact table match and opens nothing, otherwise opens the PCGamingWiki search for the trimmed name"
    reason: "The link now always opens the search and never changes the form (BHV-UI-265), because v1's behaviour did not do what the link says. Recorded in 08-UAT.md test 5, SPEC.md and commit 088e998."
    accepted_by: "owner"
    accepted_at: "2026-12-27T00:00:00Z"
  - must_have: "The UI acceptance script passes completely against the current approved copy"
    reason: "The owner answered the 15 items of Phase 8. The other 51 are run in 07-14 (acceptance of Phase 7), which the owner moved after Phase 8 on 2026-12-18; on 2026-12-28 the owner decided to close Phase 8 and keep them under Phase 7. Phase 9 (REL-04) still needs the whole script to pass."
    accepted_by: "owner"
    accepted_at: "2026-12-28T00:00:00Z"
---

# Phase 8: Remaining UI Verification Report

**Phase Goal:** Every remaining v1 dialog and shortcut works again in the v2 UI, at 125-150 % text scaling, and the UI acceptance script passes completely
**Verified:** 2026-12-28T00:48:09Z
**Status:** passed, with 2 overrides (the second one added after the owner decided on 2026-12-28; the verifier had reported human_needed, 4/5)
**Re-verification:** No, initial verification

## Verdict

The code for Phase 8 is present, wired and covered by tests that passed in CI. No code gap was found.

The last clause of the goal is **not yet shown**. The acceptance script has 66 items. The Phase 8 walk-through (08-UAT.md) answered 15 of them. The other 51 are only in 07-UAT.md, where every result is `pending`.

The owner accepted Phase 8 (08-UAT.md test 26). That acceptance covers the Phase 8 items, not the other 51. On 2026-12-18 the owner moved the Phase 7 acceptance (07-14 Tasks 2 and 3) to after Phase 8, because an empty catalog gave nothing to try. That explains the order, but it does not make criterion 5 true today.

Judgment on criterion 5:

- It is UNCERTAIN, not FAILED. Nothing was observed to fail. The evidence is missing.
- No code work follows from it. It closes when 07-14 is run.
- It is not filed as deferred. 07-14 belongs to an earlier phase number. Phase 9 criterion 4 also requires the script to pass (REL-04), so it cannot be released without that run.
- If the owner wants Phase 8 closed now and the run counted under Phase 7, add this to the frontmatter and verify again:

```yaml
overrides:
  - must_have: "The UI acceptance script passes completely against the current approved copy"
    reason: "The Phase 7 items are run in 07-14, moved after Phase 8 by owner decision of 2026-12-18"
    accepted_by: "<owner>"
    accepted_at: "<ISO timestamp>"
```

## Goal Achievement

### Observable Truths

The five ROADMAP success criteria. The PLAN must-haves are folded under the criterion they detail.

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Add a game with type-ahead, PCGamingWiki search and drag and drop; scan and add several (APP-13; plans 01 to 06, 08 to 10) | VERIFIED (one must-have PASSED (override)) | `AddGameFlow`, `KnownGamesRanking.Rank` called from `AddGameViewModel`, `DropTarget` wired to the window's drag handlers, `FindGamesFlow` writes `CatalogEditKind.AddGames`. Entry points bound in `MainWindow.xaml` and `GameListView.xaml`. Owner: 08-UAT tests 3 to 10. Override: the exact-match form fill of the PCGamingWiki link (plan 05) |
| 2 | Delete an archive from the restore picker, change a save folder, open About, switch the theme (APP-13; plans 07, 11 to 14) | VERIFIED | `DetailView.xaml` binds `DeleteBackup.Command`; `DeleteBackupFlow` reads the restore journals before the question and again inside the operation; `ShellEngine.DeleteArchiveAsync` deletes only a listed archive. `RemoveGame.Command` and the three `Theme` commands are bound. Owner: tests 1, 2, 11, 14, 15. Change save folder and About were built before Phase 8 and have flow tests; their script items UIA-009 and UIA-048 are among the 51 |
| 3 | Every dialog and menu popup is usable at 125-150 % (APP-14; plans 02, 15) | VERIFIED | `ScalingTests` runs factors 1.0, 1.25, 1.5 in both themes over the dialogs, the menus, the suggestion popup and the drop card. Owner: test 13 (UIA-051) at 100, 125, 150 % and a larger Windows text size |
| 4 | Ctrl+B and Ctrl+R act on the selection with a focused search box and after filtering, never on a stale one (APP-14; D-04) | VERIFIED | `KeyBinding` to `BackUpCommand` and `RestoreCommand`, which read `Rows.SelectedRow`. Behaviour held by `MenuAndShortcutTests` (BHV-UI-145, 299, 300), passed in CI |
| 5 | The acceptance script passes completely, and each UI pitfall for these dialogs has an App test or a dated deferral | PASSED (override) | Second half verified: the five `ui-*` pitfall pages have dated v2 coverage, no behaviour entry is still "deferred (Phase 8", wiki lint 0 errors and 0 warnings. First half not shown: 51 of 66 items have no result |

**Score:** 5/5 truths, one of them by override (0 present, behavior-unverified)

### Required Artifacts

`verify.artifacts` over the 18 plans: all declared files exist and are substantive. One pattern miss, in 08-18-PLAN: 08-UAT.md no longer contains `result: pending`, because the owner filled it in. That is the intended end state.

### Key Link Verification

`verify.key-links` reports every link as unverified, because it searches the source for the literal target path. Checked by symbol instead.

| From | To | Status |
|------|----|--------|
| `MainWindow.xaml`, `GameListView.xaml` | Add game, Find games, Remove from list, theme commands | WIRED |
| `MainWindow.xaml.cs` | `DropTarget`, `ThemeApplier.Apply` | WIRED |
| `DropTarget` | `AddGame.Command` (CanExecute and Execute) | WIRED |
| `DetailView.xaml` | `DeleteBackup.Command` | WIRED |
| Flows | `CatalogEditKind.AddGame`, `AddGames`, `RemoveGame` | WIRED |
| `FindGamesFlow`, `DeleteBackupFlow` | queue with `OperationKind.Scan`, `OperationKind.Delete` | WIRED |
| `CloseFlow` | waits for `CatalogWrite` and `Delete` | WIRED |
| `WikiLookup` | `IShellPlatform.OpenHttps`, gated by `WikiUrl.IsAllowed` | WIRED |
| `ShellViewModel` | `AboutViewModel` with `_platform.OpenGuide` | WIRED |

### Data-Flow Trace (Level 4)

| Artifact | Source | Status |
|----------|--------|--------|
| Suggestion list | `KnownGamesCatalog.All` and `ProbeKnownGamesAsync` (real folder check) | FLOWING |
| Find games results | `ShellEngine.ScanKnownGamesAsync` | FLOWING |
| Delete question and backup rows | `ArchiveStore` listing of the game | FLOWING |

### Behavioral Spot-Checks

The App suite was not run locally: it takes the window focus. Evidence is CI run 52196417356 on commit `3cf80c9`, read with `gh run view`. `git diff 3cf80c9..HEAD` touches only `08-SECURITY.md` and `08-VALIDATION.md`.

| Check | Result | Status |
|-------|--------|--------|
| Acceptance (V2), Windows | 426 passed, 1 skipped, 0 failed; V2 358 of 358 | PASS |
| Acceptance.V1, Windows | 352 passed, 22 skipped, 0 failed | PASS |
| Core.Tests, Windows | 1528 passed, 3 skipped, 0 failed | PASS |
| App.Tests, Windows | 1407 passed, 0 skipped, 0 failed | PASS |
| Core.Tests, Linux | 1464 passed, 67 skipped, 0 failed | PASS |
| Acceptance (V2), Linux | 374 passed, 53 skipped, 0 failed | PASS |
| `scripts/lint-wiki.ps1`, local | 0 errors, 0 warnings | PASS |

### Probe Execution

Step 7c: skipped, the phase declares no probes.

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|----------|
| APP-13 | 01 to 14, 16 to 18 | Add game, scan, restore picker with delete, change save folder, About, theme | SATISFIED | Truths 1 and 2 |
| APP-14 | 02, 10, 15 to 18 | Dialogs at 125-150 %; Ctrl+B and Ctrl+R with focused search and after filtering | SATISFIED | Truths 3 and 4 |

No requirement is orphaned: REQUIREMENTS.md maps only APP-13 and APP-14 to Phase 8. Both are still unchecked and "Pending" there.

### Anti-Patterns Found

No `TBD`, `FIXME`, `XXX`, `TODO` or `HACK` marker in `src`, `tests` or `scripts` (the only match is test file content in `ReuseTests.cs`). The "Not available yet" placeholder is gone.

| Item | Severity | Impact |
|------|----------|--------|
| G-08-3-2: a failure while a dialog is open is still reported only after the dialog closes. The repeat is merged; "say a failure of Browse in the open dialog" was not built | Info | Owner accepted |
| G-08-4: Esc had no effect from the owner's keyboard; cause not found. A scripted Esc and the tests work | Info | Owner closed it without a fix |
| The walk-through fixes (`6080ded`, `088e998`, `089b792`) came after 08-REVIEW.md and have no code review of their own | Info | Covered by tests in the green CI run |
| `deferred-items.md`: UIA-056 and UIA-064 need the process ended during the swap, which is hard to hit by hand | Info | Affects the pending run. UIA-035 steps 5 and 6 describe another way, not yet tried |

### Human Verification Required

#### 1. The rest of the acceptance script

**Test:** Run UIA-001 to 009, 011 to 034, 044 to 046, 048, 052 and 054 to 066. Use 07-UAT.md (07-14 Tasks 2 and 3).
**Expected:** Every item passes in light and dark. A failed item becomes a gap.
**Why human:** Only the owner runs the script. No result is recorded.

07-UAT.md was written on 2026-12-18, before Phase 8. Its gate numbers are old, and its draft texts and assumptions may no longer match the window. Its instruction to record UIA-047 as `not possible` is overtaken by 08-UAT.md test 17, where the owner accepted the automated tests. 07-UAT.md also holds the restore cases 9, 10 and 7, which are not Phase 8 must-haves.

### Gaps Summary

No code gaps. One open human item keeps the status at `human_needed`.

---

_Verified: 2026-12-28T00:48:09Z_
_Verifier: Claude (gsd-verifier)_
