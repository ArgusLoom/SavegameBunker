---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Codebase Structure

**Analysis Date:** 2026-12-21. Two apps side by side until Phase 9: v2 in `src/`, v1 in `legacy/`.

## Layout

```
SavegameBunker/
├── .github/workflows/        test.yml, wiki-lint.yml, release.yml, pages.yml
├── build/                    BannedSymbols.*.txt (API bans) and ReadOnlyApis.txt (reviewed read-only members)
├── docs/                     DECISIONS.md, userguide/ (en, de; still v1), wiki/ (behaviour knowledge, see docs/wiki/index.md)
├── legacy/                   v1: SavegameBunker/ (frozen app), SavegameBunker.FixtureGen/, CLAUDE.md
├── scripts/                  lint-wiki.ps1, check-test-skips.ps1, skip-allowance.json, test-linux-leg.ps1, inventory-v1-tests.ps1
├── src/
│   ├── SavegameBunker.Core/  the engine (net10.0)
│   └── SavegameBunker.App/   the WPF window (net10.0-windows)
├── tests/                    see TESTING.md
├── SPEC.md, README.md, CHANGELOG.md, CLAUDE.md
└── SavegameBunker.sln, global.json, Directory.Build.props
```

## `src/SavegameBunker.Core/` (by folder)

| Folder | Holds |
|--------|-------|
| `Backup/` | `BackupEngine` (EnsureBackup), `ArchiveWriter`, `ArchiveVerifier`, `ArchiveStore` (list, legacy reader), `ArchiveRelocator` (copy to a new root), `StatusEngine`, `Diff`, `Snapshot`, `SnapshotWalker`, `Hasher`, `Manifest`, `BulkRunRules` |
| `Restore/` | `RestoreEngine`, `RestoreArchiveInspector`, `ExtractionVerifier`, `AsideCoverageCheck`, `JournalStore`, `RestorePlan`, `RestoreRecovery`, `RestoreRecoveryTable`, `LeftoverScanner` |
| `Catalog/` | `CatalogService`, `CatalogSession` (the one writer), `CatalogFile` (parse, serialize, seed) |
| `Layout/` | `LayoutChecker` (overlap rule, CAT-03), `BoundedCanonicalizer` (time-limited path resolution) |
| `Paths/` | `PathResolver`, `IPathCanonicalizer`, `WindowsPathComparer`, `ArchiveEntryPath` |
| `Operations/` | `OperationQueue` (single slot, the UI state) and its contracts |
| `IO/` | `IFileOperations`, `PhysicalFileOperations`, `ReparseRules` |
| `Outcomes/` | `Result`, `OperationError`, `ErrorCode`, `Cancellable` |
| `Settings/`, `Logging/` | `SettingsStore`, `FileLog` |
| `KnownGames/`, `Scan/` | embedded table, `WikiUrl`, `KnownGamesScanner` |
| `Domain/`, `Progress/` | `GameId`, `ArchiveName`, `OperationProgress`, `ProgressThrottle` |
| root | `EngineServices.cs`, the one wiring function |

## `src/SavegameBunker.App/` (by folder)

| Folder | Holds |
|--------|-------|
| `ViewModels/` | `ShellViewModel` (what the window binds) with `ShellStartup` and `ShellActions`; one class per flow: `BackupActions`, `RestoreActions`, `RecoveryFlow`, `RootChangeFlow`, `ChangeSaveFolderFlow`, `CatalogChanges`, `CloseFlow`, `StatusSweep`, `StartupFlow`, `SettingsKeeper`; the pane view models (`RowListViewModel`, `DetailViewModel`, `VerdictBandViewModel`, `StatusBarViewModel`, `SnackbarViewModel`); `CommandGate` and `QueueBridge` |
| `Views/` | `MainWindow`, `GameListView`, `DetailView`, `VerdictBandView`, `StatusBarView`, `SnackbarView`, `ShellDialog`, `RecoveryDialogView`, `AboutView`, `DialogHost`, `WindowPlacer`, converters |
| `Infrastructure/` | `AppComposition`, `ShellEngine` (App's view of the engine), `ShellPlatform`, `WindowsPathCanonicalizer`, `KnownFolders`, `SingleInstanceGuard`, `ThemeTokens`, `WpfDispatcher`, `UnexpectedErrorHooks` |
| `Properties/` | `Strings.resx` (every sentence) and its generated designer file |
| `Formatting/`, `Platform/`, `Themes/`, `Icons/` | time and size words, drive hints, help path, styles and colour tokens |
| root | `App.xaml(.cs)`, `StartupErrorBox.cs`, `Messages.cs` (error code to sentence) |

## Where to add code

- Engine behaviour: a class in the matching Core folder, wired in `EngineServices`, returning a typed
  result or `ErrorCode`. Disk writes go through `IFileOperations`; the ban lists refuse anything else.
- A new window flow: its own class in `App/ViewModels/` that takes what it needs in its constructor.
  Do not grow `ShellStartup` or `ShellActions` further (CONCERNS.md).
- A new sentence: `Strings.resx`. A new error: `ErrorCode` plus its line in `Messages.cs`.
- A behaviour change: its test with a `[Trait("Behavior", "BHV-…")]` and its entry in `docs/wiki/behaviors/`
  in the same commit.

## Not in git

`bin/`, `obj/`, `TestResults/`. `tests/SavegameBunker.Tests/` holds only an untracked `obj/` left from the
v1 test project that plan 02-14 deleted.

---

*Structure analysis: 2026-12-21*
