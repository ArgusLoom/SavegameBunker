---
phase: "7"
slug: "app-shell"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-16"
---

# Phase 7 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Seeded from the
> "Validation Architecture" section of `07-RESEARCH.md`; the planner fills the per-task map.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with Microsoft.NET.Test.Sdk 18.12.0 |
| **Config file** | none beyond the per-project `.csproj` |
| **Quick run command** | `dotnet test tests/SavegameBunker.App.Tests` (App) or `dotnet test tests/SavegameBunker.Core.Tests` (Core), with a narrow `--filter` |
| **Full suite command** | `dotnet test SavegameBunker.sln` |
| **Portable leg** | `pwsh -NoProfile -File scripts/test-linux-leg.ps1` |
| **Estimated runtime** | not measured for this phase |

---

## Sampling Rate

- **After every task commit:** the narrow `--filter` for the touched area plus `dotnet build SavegameBunker.sln`
- **After every plan wave:** `dotnet test tests/SavegameBunker.App.Tests` and `dotnet test tests/SavegameBunker.Core.Tests`
- **Before `/gsd-verify-work`:** `dotnet test SavegameBunker.sln` green, `scripts/lint-wiki.ps1` clean, and the V2 acceptance pass count not below 354

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 07-01-1 | 07-01 | 1 | APP-03 | T-07-01, T-07-03 | One game at a time through the queue; names never act as formats | App integration, window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~ShellTracerTests\|FullyQualifiedName~ViewModelBoundaryTests\|FullyQualifiedName~ResxCoverageTests\|FullyQualifiedName~AppCompositionTests" && dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~CompositionTests\|FullyQualifiedName~AppExemptFolderScanTests"` | ❌ new | ⬜ pending |
| 07-01-2 | 07-01 | 1 | APP-01, APP-02 | T-07-01, T-07-02 | No second write action can start; a throwing callback cannot stop the queue | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~CommandGateTests\|FullyQualifiedName~QueueBridgeTests\|FullyQualifiedName~ShellTracerTests"` | ❌ new | ⬜ pending |
| 07-01-3 | 07-01 | 1 | APP-03 | - | The approved texts are in the spec before a surface is built | text check | text check in 07-01 Task 3 `<automated>` | ✅ | ⬜ pending |
| 07-02-1 | 07-02 | 2 | APP-03, APP-11 | - | A sweep result reaches its row and no other | Core unit | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~StatusSweepDeliveryTests\|FullyQualifiedName~OutcomeFactoryTests\|FullyQualifiedName~OutcomeShapeTests"` | ❌ new | ⬜ pending |
| 07-02-2 | 07-02 | 2 | APP-03 | T-07-04 | A crafted manifest cannot give an absurd count | Core unit | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~StatusEngineTests\|FullyQualifiedName~BackupNeedTests" && dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~StatusContract_V2"` | ✅ | ⬜ pending |
| 07-02-3 | 07-02 | 2 | APP-11 | T-07-05 | A missing drive is not taken for a new backup folder | Core unit, both platforms | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~ArchiveStoreTests\|FullyQualifiedName~StatusEngineTests\|FullyQualifiedName~ArchiveRelocatorTests" && pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/07-02-t3-linux -Projects tests/SavegameBunker.Core.Tests -MinV2Results 0 -Filter "FullyQualifiedName~ArchiveStoreTests\|FullyQualifiedName~StatusEngineTests\|FullyQualifiedName~StatusSweepDeliveryTests"` | ✅ | ⬜ pending |
| 07-03-1 | 07-03 | 3 | APP-08 | T-07-06 | A copied archive is flushed before it counts | Core unit | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~SavegameBunker.Core.Tests.IO\|FullyQualifiedName~ArchiveRelocatorTests\|FullyQualifiedName~FaultInjectionTests\|FullyQualifiedName~HasherTests\|FullyQualifiedName~ArchiveOpenerTests"`, then the source check of the flush in 07-03 Task 1 `<automated>` | ✅ | ⬜ pending |
| 07-03-2 | 07-03 | 3 | APP-05, APP-08 | T-07-08, T-07-58 | The copy blocks other actions; equal or nested folders are refused; a question without a game keeps the queue busy | Core unit | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~ArchiveRelocatorTests\|FullyQualifiedName~ProgressTests\|FullyQualifiedName~OperationQueueTests"` | ✅ | ⬜ pending |
| 07-03-3 | 07-03 | 3 | APP-08 | T-07-07, T-07-09 | A same-named archive is never overwritten; a dead share ends in time | Core unit, both platforms | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~RootComparisonTests\|FullyQualifiedName~ArchiveRelocatorTests\|FullyQualifiedName~CompositionTests\|FullyQualifiedName~EngineServicesTests" && pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/07-03-t3-linux -Projects tests/SavegameBunker.Core.Tests -MinV2Results 0 -Filter "FullyQualifiedName~RootComparisonTests\|FullyQualifiedName~ArchiveRelocatorTests\|FullyQualifiedName~PhysicalFileOperationsTests"` | ❌ new | ⬜ pending |
| 07-04-1 | 07-04 | 4 | APP-09 | T-07-10, T-07-11 | Bad values fall back; an unparsable file, one with comments included, is never overwritten | Core unit | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~SettingsStoreTests\|FullyQualifiedName~ConventionTests\|FullyQualifiedName~CorePortabilityTests"` | ❌ new | ⬜ pending |
| 07-04-2 | 07-04 | 4 | APP-10 | T-07-12, T-07-13, T-07-14 | One entry is one line; the log has a size limit | Core unit, both platforms | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~FileLogTests\|FullyQualifiedName~BanListGuardTests\|FullyQualifiedName~BanExemptionTests" && pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/07-04-t2-linux -Projects tests/SavegameBunker.Core.Tests -MinV2Results 0 -Filter "FullyQualifiedName~FileLogTests\|FullyQualifiedName~SettingsStoreTests"` | ❌ new | ⬜ pending |
| 07-05-1 | 07-05 | 5 | APP-03 | - | Times and sizes read as the spec says | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~RelativeTimeConverterTests\|FullyQualifiedName~SizeFormatTests\|FullyQualifiedName~ElapsedFormatTests\|FullyQualifiedName~ResxCoverageTests"` | ✅ | ⬜ pending |
| 07-05-2 | 07-05 | 5 | APP-03 | T-07-16 | A missing resource is a failing test | App, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~ThemeTokensTests\|FullyQualifiedName~ResourceKeyTests\|FullyQualifiedName~ShellTracerTests"` | ❌ new | ⬜ pending |
| 07-05-3 | 07-05 | 5 | APP-03 | T-07-15 | A path error or an unfinished check never reads as backed up | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~GameStateTests\|FullyQualifiedName~ViewModelBoundaryTests\|FullyQualifiedName~ResxCoverageTests"` | ❌ new | ⬜ pending |
| 07-06-1 | 07-06 | 6 | APP-02, APP-12 | T-07-17 | Row state is written by the bridge only | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~RowListViewModelTests\|FullyQualifiedName~ViewModelBoundaryTests\|FullyQualifiedName~ResxCoverageTests"` | ❌ new | ⬜ pending |
| 07-06-2 | 07-06 | 6 | APP-02, APP-12 | T-07-17, T-07-19 | Late reports are ignored; a dead share does not stall the window | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~StatusSweepTests\|FullyQualifiedName~DetailViewModelTests\|FullyQualifiedName~ShellTracerTests\|FullyQualifiedName~ViewModelBoundaryTests"` | ❌ new | ⬜ pending |
| 07-06-3 | 07-06 | 6 | APP-03, APP-05 | T-07-18 | Blocked and unknown games are counted in words | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~VerdictBandViewModelTests\|FullyQualifiedName~ProgressMeterTests\|FullyQualifiedName~StatusBarViewModelTests\|FullyQualifiedName~QueueBridgeTests\|FullyQualifiedName~ViewModelBoundaryTests"` | ❌ new | ⬜ pending |
| 07-07-1 | 07-07 | 7 | APP-03, APP-12 | - | Every binding resolves in both themes | App, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~ViewModelBoundaryTests\|FullyQualifiedName~ResourceKeyTests\|FullyQualifiedName~ResxCoverageTests\|FullyQualifiedName~ShellTracerTests"` | ❌ new | ⬜ pending |
| 07-07-2 | 07-07 | 7 | APP-12 | T-07-20, T-07-21 | A menu acts on its own row; paths open as folders only | App, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~MenuAndShortcutTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~UiBanListGuardTests\|FullyQualifiedName~AppArchitectureTests" && dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~AppExemptFolderScanTests"` | ❌ new | ⬜ pending |
| 07-07-3 | 07-07 | 7 | APP-12 | T-07-22, T-07-23, T-07-56 | The safe answer is the default; no dialog blocks the UI thread; nothing starts behind an open dialog | App, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~DialogHostTests\|FullyQualifiedName~SnackbarViewModelTests\|FullyQualifiedName~CommandGateTests\|FullyQualifiedName~MenuAndShortcutTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~ViewModelBoundaryTests"` | ❌ new | ⬜ pending |
| 07-08-1 | 07-08 | 8 | APP-03, APP-04 | T-07-25, T-07-27 | A cancelled backup leaves no file | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~BackupActionsTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~MenuAndShortcutTests\|FullyQualifiedName~ResxCoverageTests"` | ❌ new | ⬜ pending |
| 07-08-2 | 07-08 | 8 | APP-03 | T-07-24, T-07-26, T-07-28 | A refused change writes nothing; no volume rule | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~CatalogChangesTests\|FullyQualifiedName~BackupFolderChooserTests\|FullyQualifiedName~BackupActionsTests\|FullyQualifiedName~DriveHintsTests"` | ❌ new | ⬜ pending |
| 07-08-3 | 07-08 | 8 | APP-01, APP-04, APP-06, APP-12 | T-07-25 | Every outcome has exactly one count | App unit and integration | `dotnet test tests/SavegameBunker.App.Tests -c Release` | ❌ new | ⬜ pending |
| 07-09-1 | 07-09 | 9 | APP-03, APP-04 | T-07-30, T-07-31, T-07-57 | Cancel is the default; a safety copy is named only if it exists; an open interrupted restore disables Restore, not Back up | App integration, window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~RestoreActionsTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~MenuAndShortcutTests\|FullyQualifiedName~ResxCoverageTests"` | ❌ new | ⬜ pending |
| 07-09-2 | 07-09 | 9 | APP-12 | T-07-32 | An answer belongs to one game and one run | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~BulkRestoreTests\|FullyQualifiedName~RestoreActionsTests\|FullyQualifiedName~BulkBackupTests"` | ❌ new | ⬜ pending |
| 07-09-3 | 07-09 | 9 | APP-06, APP-12 | T-07-29, T-07-33 | The window cannot close during the swap; an open question closes it without a write | App unit, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release` | ❌ new | ⬜ pending |
| 07-10-1 | 07-10 | 10 | APP-11 | T-07-37 | A failed step does not stop the start; a damaged list is not touched | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~StartupFlowTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~ShellTracerTests\|FullyQualifiedName~ResxCoverageTests"` | ❌ new | ⬜ pending |
| 07-10-2 | 07-10 | 10 | RST-08 | T-07-34, T-07-35, T-07-36, T-07-38, T-07-58 | Only offered choices; the disk is read again first; safe only when proven; nothing else can start between two questions | App integration, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~RecoveryFlowTests\|FullyQualifiedName~RecoveryDialogTests\|FullyQualifiedName~StartupFlowTests\|FullyQualifiedName~ViewModelBoundaryTests"` | ❌ new | ⬜ pending |
| 07-10-3 | 07-10 | 10 | APP-03, APP-11 | - | One reminder per launch | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release` | ❌ new | ⬜ pending |
| 07-11-1 | 07-11 | 11 | APP-07 | T-07-39, T-07-44 | An overlapping folder cannot be stored | App integration, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~OverlapNoticeTests\|FullyQualifiedName~ChangeSaveFolderFlowTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~GameStateTests"` | ❌ new | ⬜ pending |
| 07-11-2 | 07-11 | 11 | APP-08 | T-07-40, T-07-43 | The old folder is never written | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~RootChangeFlowTests\|FullyQualifiedName~BackupFolderChooserTests\|FullyQualifiedName~CatalogChangesTests"` | ❌ new | ⬜ pending |
| 07-11-3 | 07-11 | 11 | APP-05, APP-08 | T-07-41, T-07-42 | The switch comes only after a full copy or by choice | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release` | ❌ new | ⬜ pending |
| 07-12-1 | 07-12 | 12 | APP-09 | T-07-46, T-07-49 | The window is always on a screen; the file cannot block start or close | App integration, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~SettingsKeeperTests\|FullyQualifiedName~WindowPlacerTests\|FullyQualifiedName~AppCompositionTests\|FullyQualifiedName~MainWindowCloseTests" && dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~CompositionTests\|FullyQualifiedName~AppExemptFolderScanTests"` | ❌ new | ⬜ pending |
| 07-12-2 | 07-12 | 12 | APP-09, APP-10 | T-07-45 | The recorded list is never loaded by itself | App unit | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~ReopenTests\|FullyQualifiedName~AboutTests\|FullyQualifiedName~StartupFlowTests\|FullyQualifiedName~MainWindowBindingTests\|FullyQualifiedName~MenuAndShortcutTests"` | ❌ new | ⬜ pending |
| 07-12-3 | 07-12 | 12 | APP-10 | T-07-47, T-07-48 | No stack trace in the window; no silent error | App integration | `dotnet test tests/SavegameBunker.App.Tests -c Release && dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~FileLogTests\|FullyQualifiedName~SettingsStoreTests\|FullyQualifiedName~CompositionTests"` | ❌ new | ⬜ pending |
| 07-13-1 | 07-13 | 13 | APP-08 | T-07-50, T-07-52 | v1 fixtures are only read | Acceptance, both platforms | `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~UpgradeDrillTests\|FullyQualifiedName~FixtureIntegrityTests\|FullyQualifiedName~ContractCompletenessV2Tests" && pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/07-13-t1-linux -Projects tests/SavegameBunker.Acceptance -MinV2Results 0 -Filter "FullyQualifiedName~UpgradeDrillTests" && dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~CompositionTests"` | ❌ new | ⬜ pending |
| 07-13-2 | 07-13 | 13 | APP-11, APP-12 | T-07-51 | Usable while the sweep is held | App, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release` | ❌ new | ⬜ pending |
| 07-13-3 | 07-13 | 13 | APP-12 | T-07-51 | Every item has evidence or is reported open | full suite, lint | `dotnet test SavegameBunker.sln -c Release --logger "trx" --results-directory TestResults/07-13-t3` | ✅ | ⬜ pending |
| 07-14-1 | 07-14 | 14 | APP-03 | T-07-55 | No personal path in the file | full suite, text check | `dotnet test SavegameBunker.sln -c Release` | ❌ new | ⬜ pending |
| 07-14-2 | 07-14 | 14 | RST-08 | T-07-53, T-07-54 | Test data only; owner result only | manual, owner | none, `07-UAT.md` | n/a | ⬜ pending |
| 07-14-3 | 07-14 | 14 | APP-03, APP-08, APP-11 | T-07-54 | Owner result only | manual, owner | none, `07-UAT.md` | n/a | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

The commands are the test part of each task's `<automated>` body; the build and `scripts/lint-wiki.ps1` around them are in
the plans. "❌ new" means the task writes its tests first. The Wave 0 items below are not a wave of their own: 07-01 creates
the harness, and each plan creates the tests it names.

---

## Wave 0 Requirements

- [ ] `tests/SavegameBunker.App.Tests/Harness/` — manual dispatcher, fake engine, STA host, binding-error trace
- [ ] View-model tests: command gate, queue bridge, row list, startup flow, bulk summary, close, root change, recovery dialog
- [ ] STA window tests: binding check, context-menu target, real-click dialog
- [ ] Core tests: settings store, file log, copy offer, relocator extension (G15, R2-IN-02, R2-IN-04), status verdict (G16), sweep delivery to the observer
- [ ] Upgrade drill in the V2 acceptance suite

Framework install: none.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Owner accepts the window against `06-UI-SPEC.md` | APP-03 | Phase completion is defined as owner acceptance (ROADMAP, Phase 7 Process) | Run `dotnet run --project src/SavegameBunker.App` and walk the main-window part of the UI acceptance script |
| Window usable within 1 second with 100 games | APP-11 | The target is defined on the reference machine | Measure as planned from the research section "Startup and the 1-second target" |
| Restore with an online-only OneDrive subfolder, and with a volume mounted inside the save folder (`05-UAT.md` tests 9 and 10) | Phase 5 carry-over | Needs a machine with that setup | Run these two first, with test data only; nothing outside the old folder may change |
| Restore under a OneDrive-redirected Documents (`05-UAT.md` test 7) | Phase 5 carry-over | Needs a machine with that setup | After tests 9 and 10, with test data only |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
