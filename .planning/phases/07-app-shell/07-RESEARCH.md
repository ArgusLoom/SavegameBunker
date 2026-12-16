# Phase 7: App shell - Research

**Researched:** 2026-12-16
**Domain:** WPF shell (WPF-UI 4.3.0 + CommunityToolkit.Mvvm 8.4.2) over an already-built engine: view models, queue-driven command gating, startup flow, settings and log persistence, root change with copy offer, dialogs for restore and recovery
**Confidence:** HIGH for what `src/` already provides and for the WPF-UI behaviours proven by a spike this session; MEDIUM for the Phase 7 / Phase 8 split and the test harness (no STA tests exist in the repo yet)

<user_constraints>
## User Constraints (no CONTEXT.md exists)

The owner chose on 2026-12-16 to plan Phase 7 without `/gsd-discuss-phase`. By that decision `.planning/phases/05-restore/05-DECISION-INPUTS.md` sections E, F and G and `.planning/phases/06-design/06-UI-SPEC.md` are the locked decisions. The E/F/G amendments must be moved into the spec before the XAML is built (owner instruction). They are condensed here; the planner reads the two source files for the exact wording.

### Locked Decisions

**UI contract.** `06-UI-SPEC.md` (owner-approved 2026-12-10) is this phase's UI contract: master-detail variant B, verdict band over a list+detail split over a status bar; a `ListView` (not a DataGrid) over a grouped, virtualized list; indigo accent (#4F46C8 light, #ADA4FF dark), status colours ok/warn/bad/mute; four font sizes (12/14/20/22); spacing scale 4/8/12/16/24/32; WPF-UI mapping in spec section 13 (FluentWindow with Mica, `ui:TitleBar` with the `titlebar-icon.png` `ui:ImageIcon`, `ui:InfoBar`, `ui:ContentDialog`, `ui:Snackbar`, `ui:AutoSuggestBox`, `ui:Card`, `ui:SymbolIcon`); snackbars last 6 s and pause on hover or focus; times and sizes follow spec section 12.3; the empty first run follows section 11; startup order follows section 12.5; close-while-running copy has four cases plus "can't close yet" during the final restore step (spec section 9).

**Application layer (E, from `05-DECISION-INPUTS.md`).** E1: the operation queue is the single source of UI state; only the queue-fed bridge writes row state, on the UI thread. E3/APP-02: view models are small, newed in `App.OnStartup`, thread-agnostic behind a dispatcher interface, and filter in the view model. Commands are derived from queue state. Close during an operation asks first.

**Failure and recovery copy (F).** Leftover folders show as `InfoBar` with `Severity=Warning` in the game's detail pane, never as a startup dialog. Failure titles and the texts for `SavesChangedDuringRestore`, `JournalFolderUnavailable` and `ArchiveGameMismatch` are fixed in the F table. The recovery dialog offers only the actions the state allows: "Finish restore", "Put old saves back", "Not now", "Open folder", plus the "Keep the folders and stop asking" link ("Leaves every folder where it is."). The "previous saves are safe" sentence appears only when `PreviousSavesAreSafe`. When the old folder stays as a leftover, the "Finish restore" card says so. A "links in the save folder" note needs a Core walker change; if it is not built, the note is left out.

**Owner decisions G1-G17.**
- G1: the reminder shows once per launch (no once-per-day); the last selected game is window state; no other new settings entries.
- G2: the overlap InfoBar names both paths; "Change save folder..." is the one guided fix; "Choose another backup folder..." becomes a link.
- G3: "Back up anyway" is offered in context and in the more menu.
- G4: restore texts for the no-safety-copy case.
- G5: times and sizes follow spec section 12.3 (`RelativeTimeFormat` and `SizeFormat` change, with tests and `BHV` entries in the same commit).
- G6: a "not fully checked" row state.
- G7: `PathError` shows as Attention (App tests `Save.State` before the verdict).
- G8: `LayoutUnknown` goes to a "Can't check right now" group, from `CatalogLoad.Layout`.
- G9: partial-backup snackbar, "n incomplete" in the bulk result, detail pane lists at most 5 skipped paths.
- G10: "games list not loaded at all" dialog with Refresh in the centre; Add and Find disabled.
- G11: unparsable `settings.json` shows a snackbar.
- G12: end-of-copy snackbar, or a "Some backups weren't copied" dialog with "Use new folder" / "Keep current folder".
- G13: the typed per-game Note is cut (computed notes stay).
- G14: `ScanHit` gains the newest write time and `ScanAsync` gains progress; the "needs administrator rights" text is dropped.
- G15: relocation reports archives done/total, and `OperationKind` gains a value for the copy.
- G16: status passes the skipped-path count of the newest partial archive's manifest (v1 partials carry no number).
- G17: the copy is offered whenever the new root lacks at least one archive of the old root, compared by game and file name (same name with different contents counts as present; nothing is offered when the old root is gone). This replaces the ROADMAP wording "or the new root already holds archives".

**Owner and project decisions carried in.**
- Exactly two shipped packages (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2). No DI container, logging library, serialization library or auto-update framework. Trimming stays off.
- Tooling freeze from Phase 3: this phase proposes no new guards, lints, gates or analyzer fixtures. Progress is measured by passing `_V2` results.
- The owner declined cutting APP-09, APP-10 and BAK-15 (2026-12-10). Do not re-propose.
- No early preview or interim usable slice; finish the complete product (the memory note "no early preview").
- "Complete" for this phase means the owner has run the window on Windows and accepted it against the UI spec. Green CI, a ticked box or a passing `/gsd-ui-review` is not acceptance.
- Cut order if Phase 7 must shrink: the copy offer (APP-08) goes first to v2.1; the message saying where the old archives remain stays.
- The registry is never touched. A backup destination is honoured except for the OD1 overlap layout. `settings.json` exists only under `%LOCALAPPDATA%\SavegameBunker\` for machine preferences (OD2, OD23).
- All files written to disk are English.

### Claude's Discretion

- Where the Phase 7 / Phase 8 line falls for entry points whose dialogs arrive in Phase 8 (see Open Questions Q1-Q3).
- How a sweep result reaches the observer (Q4), and whether G14 is built in Phase 7 or Phase 8 (Q6).
- The harness for window-level App tests (STA thread, dispatcher, binding-error capture).
- File and class layout inside `src/SavegameBunker.App` beyond what `ARCHITECTURE.md` section 7.2 draws.
- Settings and log file formats inside the OD2/OD23/APP-10 constraints.

### Deferred Ideas (OUT OF SCOPE)

- Auto-backup trigger, retention/prune UI, online known-games table, Steam integration, per-game backup destination, backup encryption (all in `.planning/WISHLIST.md`).
- A once-per-day reminder, any settings entry beyond window state, last catalog and `logLevel`, a typed per-game Note (G13).
- Add game, Find games and drop-to-add dialogs, change-save-folder dialog and delete-backup confirmation if the planner confirms they belong to APP-13/APP-14 in Phase 8.
- A bulk-restore engine API (D-09: the UI loops one `RestoreAsync` per game).
- Interim or early-usable previews.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| APP-01 | Command enablement derived from queue state; only the queue writes row state, on the UI thread | `OperationQueue` + `IOperationObserver` exist in Core; `QueueBridge`, `CommandGate`, `RowListViewModel`, `IUiDispatcher` are to build. Section "Architecture Patterns" patterns 1-3 |
| APP-02 | Small view models, newed in `App.OnStartup`, behind dispatcher/timer interfaces, filtering in the VM | `IUiDispatcher` (Post only) + `TimeProvider.CreateTimer`; VM-boundary architecture test before XAML; filter in `RowListViewModel` (pattern 3) |
| APP-03 | Main window per UI-SPEC, one-click backup and restore per row, Ctrl+B/Ctrl+R, overall summary | `MainWindow.xaml` is empty today; token dictionary, ListView, verdict band, status bar to build; spike proved grouped virtualized `ui:ListView` and the context-menu binding pattern |
| APP-04 | Cancel a running bulk operation and a single-row backup; finished games stay finished | `OperationQueue.CancelCurrent()`, `OperationState.CancelRequested`; `EnsureBackupResult.Cancelled`; per-game outcomes already delivered through `GameCompleted` |
| APP-05 | Progress with phase, bytes and MB/s | `OperationProgress(Id, Phase, BytesDone, BytesTotal, IsFinal)`; MB/s derived in App from successive reports and `TimeProvider` |
| APP-06 | Close during an operation asks; bulk run ends with one count per outcome kind | Close dialog (spec section 9); counts derived from `GameCompleted` outcomes (Q5 fixes the classification) |
| APP-07 | Overlapping layout rows explain why, naming both paths, with one guided fix | `CatalogLoad.Layout` gives `LayoutVerdict.Overlap(Relation, SaveFolder, BackupFolder)`; InfoBar copy in G2; the fix dialog placement is Q3 |
| APP-08 | Root change offers a copy per game; declining says where old archives remain | `ArchiveRelocator` exists; needs R2-IN-02, R2-IN-04, G15 and the G17 offer rule (Core); copy dialogs in App |
| APP-09 | `settings.json` under local app data: window state, last catalog (Reopen only), unknown entries survive, invalid fall back, unparsable untouched, comment-free | `SettingsStore` in Core over `IFileOperations` (design in pattern 6) |
| APP-10 | Open log folder from About; hand-written rotated file log, `logLevel` default `info`, no personal data beyond paths | `FileLog` in Core over unwrapped `IFileOperations.AppendLineAsync`; minimal About (Q2) |
| APP-11 | Startup reminder and destination health check; usable in 1 s with 100 games while the sweep continues | Startup flow VM (pattern 4); spike measured UI cost (~0.4-0.6 s for 100 grouped rows after Application start); measurement method in Validation Architecture |
| APP-12 | App tests for order-sensitive behaviour; every wiki UI pitfall has an App test or dated deferral | Harness design and the pitfall disposition table below |
| RST-08 | Recovery prompt offering only the actions the state allows; "safe" sentence only when verified; disk re-read before acting | `RestoreRecovery.ScanAsync/AssessAsync/ExecuteAsync` and `RecoveryDecision` exist; dialog and queued `Recovery` op to build |
</phase_requirements>

## Summary

The engine is done and ready to be driven. `EngineServices.Create(...)` wires everything; the single-slot `OperationQueue` already delivers ordered state changes and per-game outcomes to one `IOperationObserver`; every service returns typed results. What `src/SavegameBunker.App` lacks is nearly all of the shell: `MainWindow.xaml` is an empty 900x600 `Window`, there is no dispatcher abstraction, no view model, no command gate, no token dictionary for the approved indigo palette (the checked-in `App.xaml`/`Styles.xaml` are the v1 green copy), and `Strings.resx` holds only startup, second-instance, `Error_*` and formatting keys. Settings, the file log, the startup flow and every dialog are new. The Core needs a handful of small, additive changes (G15, G16, the sweep-result path, R2-IN-02, R2-IN-04 and the G17 offer rule); G5 is App-only and not done; G14 only serves the Phase 8 Find-games dialog.

A spike built this session proved the risky WPF-UI mechanics under a real `Dispatcher`: `ui:ListView` with `CollectionViewSource` grouping, `IsVirtualizingWhenGrouping`, `Recycling` and `ScrollUnit=Pixel` realizes only about 19 of 100 containers; the `ContextMenu` `PlacementTarget.Tag` pattern with the row as `CommandParameter` resolves; `ui:ContentDialogHost` plus `ContentDialog.ShowAsync` completes on `Hide(ContentDialogResult.Primary)`; and a `TraceListener` on `PresentationTraceSources.DataBindingSource` captures binding path errors, which is the basis for the binding check the architecture asks for. UI cost for application start plus a shown window with 100 grouped rows was about 0.35 s to 0.6 s on the dev laptop, so the 1-second budget leaves room for catalog load if the sweep and the engine work stay off the first frame.

The hardest planning problems are not WPF mechanics but ordering and scope: startup must run recovery before reporting leftovers and before the first sweep; restore confirmation is per game and in order; the copy offer depends on Core fixes that were deferred here from Phase 4; and several entry points on the main window lead to Phase 8 dialogs. This research gives a default for each such question so the planner can adopt without asking.

**Primary recommendation:** Build bottom-up exactly as `ARCHITECTURE.md` section 10 orders it: `IUiDispatcher` + `ManualDispatcher` + `FakeEngine`, then `QueueBridge`, `CommandGate` and the small view models with App tests on the manual dispatcher, then the VM-boundary test, then XAML from `06-UI-SPEC.md` (each view only after its VM exists, each with a binding-check test), then `SettingsStore`/`FileLog` and the root-change flow with the Core fixes, and last swap the fake for the real engine and run the UI script, the upgrade drill and the three real-restore UAT cases on Windows.

## Project Constraints (from CLAUDE.md)

- **Two shipped packages only** in `src/SavegameBunker.App` (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2); `src/SavegameBunker.Core` ships none. No DI container, logging library, serialization library or auto-update framework; trimming off. Build-only analyzers (BannedApiAnalyzers, `PrivateAssets="all"`) and test-only packages are the two exceptions. [CITED: CLAUDE.md "Hard constraints"]
- **Disk mutations only through `IFileOperations`** (`PhysicalFileOperations` is the one implementation). BannedApiAnalyzers enforce it with `build/BannedSymbols.*.txt`. The same lists ban wall-clock reads (use `TimeProvider`), `Task.Delay`, timers and `Stopwatch`, the registry, and `MessageBox` outside `StartupErrorBox`. App may use `System.Windows.Threading` and `System.Windows.Data` only under `Views/` and `Infrastructure/` (RS0030 is switched off for those two folders in `src/.editorconfig`). [CITED: CLAUDE.md "Architecture (v2)"; build/BannedSymbols.Ui.txt; src/.editorconfig]
- **Outcomes are typed**: services return results and `ErrorCode`s with parameters, never sentences. Text comes only from App `Strings.resx` (each `ErrorCode` needs an `Error_<Code>` entry, checked by `ResxCoverageTests`; `Strings.Designer.cs` is checked in and is not regenerated by the build).
- **State**: `OperationQueue` is a single-slot runner; its current item is the UI state.
- **Restore order (OD13)**: ask first, `EnsureBackup`, stage, move aside, move in, prove, rename to trash, delete; journal flushed before the first mutation. Order is load-bearing; the UI must not reorder it.
- **Backup destination honoured**: no warning, no redirect; only the OD1 overlap layout is refused. `DriveType.Removable` is not a rule anywhere.
- **No registry; no `settings.json` outside `%LOCALAPPDATA%\SavegameBunker\`**; `backupRoot` stays in the catalog; a setting never chooses which catalog loads (OD2, OD23, APP-09).
- **Conventions**: everything on disk is English; classes `sealed` unless there is a reason; file-scoped namespaces; XML doc comments on public types and methods explaining why and referencing SPEC behaviour.
- **Working guidelines**: simplicity first, surgical changes, goal-driven execution with a verify step per step.
- **Wiki rules**: read `docs/wiki/index.md` first; a behaviour change updates its test and its `BHV` entry in the same commit; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes; a v1 test is never deleted without being ported or listed in `docs/wiki/behaviors/unmapped-v1-tests.md`.
- **Test-host fact**: the test host has no `SynchronizationContext`, so `Progress<T>` reports land on the thread pool and may arrive late; assert settled state with `WaitForAsync`, never a snapshot.
- **Never read `~/.claude/gsd-core/workflows/execute-plan.md` whole** (user-level instruction): grep it or read a line range.

## Architectural Responsibility Map

This is a desktop app, so the tiers are the project's own: Core (portable engine), App view models (thread-agnostic), App views (WPF, UI thread only) and the OS/disk.

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Operation sequencing, cancel, single-slot rule | Core (`OperationQueue`) | - | The queue is the only lock; no UI code decides what may run (AR-07) |
| Command enablement | App VM (`CommandGate`) | Views bind only | Enablement derives from one queue state; one place raises `CanExecuteChanged` for all commands |
| Row state (status, busy, progress) | App VM (`RowListViewModel`, via `QueueBridge`) | - | Only one writer, UI thread via `IUiDispatcher.Post` (E1) |
| Filtering and selection | App VM | - | E3/APP-02: filter in the VM; selection kept by `GameId` so a rescan keeps it |
| Thread hop | App `Infrastructure/WpfDispatcher` | `ManualDispatcher` in App.Tests | One `Post(Action)` seam; production uses `Dispatcher.InvokeAsync` |
| Timers (search debounce, snackbar, reminder) | App VM via `TimeProvider.CreateTimer` + `Post` | - | `Task.Delay`/`Timer`/`Stopwatch` are banned; no timer interface needed |
| Dialogs and pickers | App Views (`ContentDialogHost`, folder picker) | VM exposes request/response | A VM never references a window, picker or message box (wiki pitfall `ui-dialog-thread-marshalling`) |
| Settings read/write | Core (`SettingsStore`) | App supplies the path through `AppLocations` | Logic is portable and testable on Linux; mutations go through `IFileOperations` |
| File log | Core (`FileLog`) | App supplies the folder | Same reasoning; receives the unwrapped `IFileOperations` so log writes do not shift fault-injection indices |
| Archive copy (root change) | Core (`ArchiveRelocator`) | App dialog shows progress | Verify-then-publish logic stays in the engine |
| Which games need a copy offer (G17) | Core (new small function) | App displays | Name comparison across two roots is domain logic, testable without WPF |
| Text, plurals, times, sizes | App (`Strings.resx`, `RelativeTimeFormat`, `SizeFormat`) | - | Core never produces sentences |
| Theme, backdrop, window state | App Views + `SettingsStore` | WPF-UI `ApplicationThemeManager` | Presentation only |

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF-UI | 4.3.0 | Fluent window, title bar, InfoBar, Snackbar, ContentDialog, Card, AutoSuggestBox, SymbolIcon, themed `ListView` | Already the shipped, owner-fixed package; spike this session built and ran against 4.3.0. [VERIFIED: restored into a spike project and executed this session; type list from the local package XML documentation `wpf-ui/4.3.0/lib/net10.0-windows7.0/Wpf.Ui.xml`] |
| CommunityToolkit.Mvvm | 8.4.2 | `ObservableObject`, `[ObservableProperty]` (partial properties), `[RelayCommand]`, `NotifyCanExecuteChangedFor` | Already shipped; a spike compiled `[ObservableProperty] public partial` + `[RelayCommand(CanExecute=...)]` with a command parameter on `net10.0-windows` with no extra LangVersion setting. [VERIFIED: spike build and run this session] |

### Supporting
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| xunit.v3.mtp-off | 4.0.4 | App tests (already in `tests/SavegameBunker.App.Tests`) | All App tests, VM tests on the manual dispatcher and STA window tests |
| Microsoft.NET.Test.Sdk | 18.12.0 | Test host | Existing |
| Microsoft.Extensions.TimeProvider.Testing | 10.11.1 | `FakeTimeProvider` for debounce, snackbar, throughput | Existing; VM timers use `TimeProvider.CreateTimer` |
| BannedApiAnalyzers | 5.6.0 (build-only, `PrivateAssets="all"`) | Enforces the ban lists | Existing; Phase 7 adds no list entries (tooling freeze) |

Versions come from the project files read during research. [CITED: src/SavegameBunker.App/SavegameBunker.App.csproj; tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj]

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `ui:ListView` + `CollectionViewSource` grouping | DataGrid | Rejected by the approved spec; a ListView has no edit-mode commit model, so the v1 CellTemplate TwoWay pitfall and the sort-glyph desync spike are moot |
| `ISnackbarService` | A hand-built toast control | The service exists in 4.3.0; its `Timeout` works, but pause-on-hover/focus is custom either way (spec 6 s rule) |
| `IContentDialogService` | Direct `new ContentDialog(host)` | Both exist; the spike used the direct form. One `ContentDialogHost` per window, placed last under the root grid for z-order |
| `AsyncRelayCommand` | Plain `RelayCommand` calling `TryStart` | Spec and architecture choose plain commands: the queue, not the command, tracks running state; `AsyncRelayCommand` would add a second busy flag |
| Interface for timers | `TimeProvider.CreateTimer` | No interface needed; `Timer`/`Task.Delay` are banned and `TimeProvider` is faked in tests |

**Installation:** none. Phase 7 adds no package. The csproj files already reference exactly the packages above.

**Version verification:** WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2 restored and ran in two throwaway projects this session (outside the repository). No registry query was needed since nothing new is installed.

## Package Legitimacy Audit

Phase 7 installs **no new package**. The shipped set stays WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2 (App) and none (Core); test-only and build-only packages are unchanged. The `gsd_run query package-legitimacy check` gate was therefore not run: there is nothing new to verify.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| (none added) | - | - | - | - | - | - |

**Packages removed due to [SLOP] verdict:** none
**Packages flagged as suspicious [SUS]:** none

If a plan proposes any package (a log library, a JSON library, a snackbar add-on), reject it: the two-package rule is a hard constraint.

## Architecture Patterns

### System Architecture Diagram

```
 process start
      |
      v
 App.OnStartup --(AppComposition)--> PhysicalFileOperations(TimeProvider.System)
      |                                 |  (unwrapped instance) ---------------------+
      v                                 v                                            |
 EngineServices.Create(knownFolders, locations, fileOps, canonicalizer, time)       v
      |                                                                          FileLog (Core)
      +--> SettingsStore (Core) --reads--> %LOCALAPPDATA%\SavegameBunker\settings.json
      |
      +--> ResolveCatalogPath(args) --> SingleInstanceGuard --> RecordOpenCatalogAsync
      |
      v
 new MainWindow(vms)  ----- shown immediately: "Checking your games..." band
      |
      |   UI thread                                      any thread
      |   +---------------------------+   Post(Action)   +----------------------------+
      |   | Views (XAML, ListView,    | <--------------- | QueueBridge                |
      |   | InfoBar, ContentDialog)   |                  |  : IOperationObserver      |
      |   +-------------^-------------+                  |  StateChanged(state)       |
      |                 | bindings only                  |  GameCompleted(id,game,o)  |
      |   +-------------+-------------+                  +--------------^-------------+
      |   | ViewModels                |                                 | callbacks, serialized,
      |   |  RowListViewModel (filter,|  TryStart(request)              | in Version order
      |   |   selection by GameId)    | ------------------>  OperationQueue (Core, single slot)
      |   |  ToolbarViewModel         |  CancelCurrent()         |   runs bodies on pool threads
      |   |  StatusLineViewModel      |                          v
      |   |  StartupFlowViewModel     |              Engine services: Status, Backup, Restore,
      |   |  CommandGate (all cmds)   |              Recovery, Leftovers, Relocator, Catalog
      |   +---------------------------+                          |
      |                                                          v
      +--- startup order (spec 12.5) ----------------------   disk / archives / journals
           1 load catalog (async)
           2 recovery: queued `Recovery` ops (silent actions, then one prompt per interrupted restore)
           3 leftover report: InfoBar per game (no dialog)
           4 damaged-games dialog (if any)
           5 status sweep (queued `StatusSweep`; a user op pre-empts it; re-issue if dropped Busy)
           6 reminder, once per launch, after the sweep settles (not when 2 or 4 showed a dialog)
```

A reader traces the main use case as: click Back up on a row, `CommandGate` command calls `TryStart` on the queue, the queue runs the engine body on a pool thread, reports flow back through `QueueBridge`, which posts one UI-thread hop that updates the row, the status line and re-evaluates every command.

### Recommended Project Structure
```
src/SavegameBunker.Core/
  Settings/            # SettingsStore, SettingsData, SettingsLoad (new)
  Logging/             # FileLog, LogLevel (new)
  Backup/              # ArchiveRelocator (G15, R2-IN-02/04), StatusEngine (G16), copy-offer function (G17)
  Operations/          # OperationKind gains the copy value (G15)
src/SavegameBunker.App/
  Infrastructure/      # IUiDispatcher, WpfDispatcher, AppComposition (existing)
  ViewModels/          # Toolbar, RowList, Row, StatusLine, StartupFlow, dialog VMs, CommandGate, QueueBridge
  Views/               # MainWindow.xaml, dialogs, converters, code-behind (System.Windows.Threading allowed here)
  Themes/              # token dictionary (indigo), Styles.xaml reworked
  Formatting/          # RelativeTimeFormat, SizeFormat (G5)
  Properties/          # Strings.resx + Strings.Designer.cs (kept in step)
tests/SavegameBunker.App.Tests/
  Harness/             # ManualDispatcher, FakeEngine, StaHost (single UI thread + Application), BindingErrorTrace
  ViewModels/          # command gating, queue bridge, filter/selection, startup order, bulk run, close
  Views/               # binding checks, context menu target, real-click dialog test (STA)
```
Namespaces follow the existing project's structure; the folder names above are a recommendation, and `Views/` plus `Infrastructure/` are the only App folders where `System.Windows.Threading` and `System.Windows.Data` may appear without a suppression. [CITED: src/.editorconfig; build/BannedSymbols.Ui.txt]

### Pattern 1: The queue is the state; the bridge is the one writer
**What:** `QueueBridge : IOperationObserver` receives `StateChanged(OperationState)` and `GameCompleted(OperationId, GameId, GameOutcome)` from any thread, serialized and in `Version` order, and does exactly one `IUiDispatcher.Post(...)` per callback. On the UI thread it updates `RowListViewModel` (the only writer of row state), the status line and then calls `CommandGate.Refresh(state)`.
**When to use:** always; nothing else in the App writes row state.
**Facts the planner must respect** [CITED: src/SavegameBunker.Core/Operations/OperationContracts.cs and OperationQueue.cs, read this session]:
- `OperationState(Version, Id, Kind, Phase, CurrentGame, CancelRequested, StartedAtUtc)`; `QueuePhase` is `Idle`, `Running`, `AwaitingConfirmation`, `Finishing`.
- `AttachObserver` is called once, before the first operation. The observer is called outside the queue lock; an exception from it is swallowed, so the bridge must not throw.
- `TryStart` can return before the observer has seen the new state: after a successful start, read `queue.Current` or wait for the next `Version`, do not assume the callback has fired.
- A user operation pre-empts a running sweep cooperatively and the queue re-runs the sweep afterwards; a sweep that meets a busy queue is dropped, so the App's reminder or refresh timer must re-issue it.
- `Drained` is a `Task`; the close path awaits it with a bound.
**Example (shape only; names are recommendations):**
```csharp
// Source: ARCHITECTURE.md sections 7.2 and 9 (shape), IOperationObserver as read from OperationContracts.cs
internal sealed class QueueBridge(IUiDispatcher ui, RowListViewModel rows, StatusLineViewModel status, CommandGate gate)
    : IOperationObserver
{
    public void StateChanged(OperationState state) =>
        ui.Post(() => { rows.Apply(state); status.Apply(state); gate.Refresh(state); });

    public void GameCompleted(OperationId id, GameId game, GameOutcome outcome) =>
        ui.Post(() => { rows.Complete(id, game, outcome); status.Complete(id, outcome); });
}
```

### Pattern 2: One `CommandGate`, plain `RelayCommand`
**What:** `CommandGate` is the only factory for commands. Each command's `CanExecute` reads the last state it was given (`Idle` allows start; anything else does not, except Cancel). `Refresh(state)` raises `CanExecuteChanged` for every command it made, on the UI thread, from the bridge. Execute calls `queue.TryStart(request)` and handles `Busy` by doing nothing visible (the gate already disabled it). Counted-gate and released-in-`finally` rules come from the wiki pitfall `ui-busy-gating`.
**Why:** `RelayCommand` does not use `CommandManager.RequerySuggested`, so a state change that does not raise `CanExecuteChanged` leaves a menu item enabled during a bulk run (P-21). The App test asserts the raise, not the property.

### Pattern 3: `RowListViewModel` owns filter, order, selection
**What:** one stable collection of row VMs, mutated in place (never `ItemsSource = new ...` on a sweep); the filtered/grouped view is produced in the VM; selection is stored as a set of `GameId`s so tick state and `SelectedItem` survive search, clear and rescan; the multi-select tick state is authoritative in the VM, not in the control (wiki `ui-readonly-grid-bindings`, still relevant even without a DataGrid).
**Tension to resolve in planning:** the spec's grouped list uses `CollectionViewSource` with `PropertyGroupDescription`, which the spike proved virtualizes, while E3/APP-02 says "filter in the view model". Default: the VM owns one `ObservableCollection<RowViewModel>` already filtered and sorted, and the XAML `CollectionViewSource` does only `GroupDescriptions` on a precomputed `Group` property of the row (no `Filter`, no `SortDescriptions`). A group change then moves a row in the collection, which the VM does as remove+insert on the UI thread. A wiki rule applies: never `await` between creating a WPF `ICollectionView` and reading it.

### Pattern 4: Startup as a queued sequence, window first
**What:** `StartupFlowViewModel` shows the window with the "Checking your games..." band at once, then drives: catalog load, recovery, leftover report, damaged-games dialog, sweep, reminder. Recovery runs as queued `Recovery` operations so the queue, not a UI flag, keeps it off running restores (`ActiveRestores`). Recovery precedes the leftover report (the report would otherwise list folders recovery is about to resolve) and precedes the first sweep.
**Sweep body:** over rows not yet checked; after a pre-emption it must skip rows already checked, not repeat them.
**Reminder:** once per launch (G1), after the sweep settles, not when a recovery prompt or the damaged-games dialog was shown (spec 12.5). The reminder and the backup-destination health check both read engine results only.

### Pattern 5: Restore is per game, in order, never bulk in the engine
**What:** the UI loops one `IRestoreEngine.RestoreAsync(RestoreRequest, confirm, onSwapBegin, progress, ct)` per game under `OperationKind.BulkRestore` (D-09: no bulk engine API). `confirm` is a `Func<RestorePrompt, CancellationToken, ValueTask<bool>>`: the queue's `OperationContext.AwaitConfirmationAsync<T>` moves the queue to `AwaitingConfirmation` while the dialog is open; the dialog resolves on the UI thread through the dialog host; the body awaits it without blocking any thread. "Skip" returns false (`RestoreOutcome.Declined`), "Cancel all" cancels the operation token. Per-game confirmation in order is an App test (APP-12). The single-restore dialog and the bulk one differ in copy only.
**Never:** wait for the dialog on the UI thread; reference a window from a VM; show confirmation before `EnsureBackup` is known (OD13 says ask first, then back up).

### Pattern 6: `SettingsStore` and `FileLog` as Core logic over `IFileOperations`
**SettingsStore** (Core `Settings/`):
- Reads the file with `OpenSharedReadAsync` or a read-only `File` API (read-only members are allowed by the ban lists; reads do not go through `IFileOperations`).
- Parses with `System.Text.Json` (part of the runtime, not a package; the catalog parser already uses it) into a `JsonObject`, so unknown entries survive: a save re-reads the file, changes only the entries it owns (`windowState`, `lastCatalog`, `logLevel`, plus the last selected game as window state per G1) and writes the whole object back.
- Per-entry validation: an invalid value falls back to the default and is logged at warning; a file that does not parse is never written (the "unparsable untouched" rule) and surfaces the G11 snackbar once.
- Write: `WriteDurableAsync` to a temp sibling, then `ReplaceFileAsync` (the pattern `CatalogSession` uses); first-ever write uses `PublishNewAsync`/`WriteNewAsync` after `CreateDirectoryAsync` for the local data root. Comment-free output (OD23). A failed save never blocks the app: it is logged and ignored.
- `lastCatalog` is a "Reopen" offer only, never auto-loaded (OD2/APP-09).

**FileLog** (Core `Logging/`):
- Constructor takes the **unwrapped** `IFileOperations` (a fault-injection wrapper would shift call indices in crash tests; crash tests pass a null sink), a folder from `AppLocations.LocalDataRoot`, a `TimeProvider` for timestamps (`DateTime.Now`/`UtcNow` are banned) and a level.
- Append through `IFileOperations.AppendLineAsync`. Rotation by size: when the active file passes the limit, `PublishNewAsync` it to a numbered name and `DeleteFileAsync` the oldest beyond the keep count. One serialized writer (a `lock` or a channel is fine; no logging library). Thread-safe: callers are the queue threads and the UI thread.
- Levels `error`, `warning`, `info`, `debug`, default `info`. Entries carry paths where needed, no user names, no catalog contents, no file lists.
- Log failure never throws into the caller.
Both reuse the existing mutation inventory row "Local data folders ... CreateDirectory" and "File log append ... AppendLine on the unwrapped instance". [CITED: .planning/phases/02-skeleton-and-contracts/02-MUTATION-INVENTORY.md rows for settings, log]

### Pattern 7: Window close with an operation running
`Closing` handler (code-behind in `Views/`) sets `e.Cancel = true` while a dialog decision is pending, asks the four-case dialog (spec 9), then calls `CancelCurrent()` and awaits `Drained` with a bound (the existing `App.OnExit` already bounds the marker clear at 2 s; use the same style). During the final restore step (swap in progress, reported through `onSwapBegin`/`EnterFinishing`) the dialog is "can't close yet" with no cancel option. Restore cancellation is only possible at stage boundaries; the engine already guarantees that.

### Anti-Patterns to Avoid
- **`Progress<T>` in tests or VMs.** In the test host it posts to the thread pool and arrives late. App tests and Core service tests use the synchronous `RecordingProgress`; production VMs pass their own `IProgress<OperationProgress>` that posts through `IUiDispatcher` and ignores reports whose `OperationId` is not the current operation's.
- **Writing row state from anywhere but the bridge.** Late progress and `GameCompleted` ordering depend on one writer.
- **`ItemsSource = new ObservableCollection` on a sweep.** Loses selection, scroll position and focus.
- **`RelativeSource AncestorType=Window` inside a `ContextMenu`.** Separate visual tree; fails silently. Use the `PlacementTarget.Tag` pattern with the row as `CommandParameter`; menu acts on the right-clicked row, shortcuts act on the selection.
- **Blocking on `ContentDialog.ShowAsync().Result`.** The spike hit a cross-thread `InvalidOperationException` doing exactly that; await it on the dispatcher thread.
- **A second `ContentDialogHost` assumption for child windows.** Any modal child window needs its own host (restore picker case in the wiki: a delete confirmation hid behind the modal picker).
- **Resource keys that WPF-UI also defines.** A missing `DynamicResource` key renders the default silently; own keys use an app prefix and `ResourceKeyTests` covers them.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Property change plumbing, commands | Own `INotifyPropertyChanged` base, own `ICommand` | CommunityToolkit.Mvvm (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`) | Already shipped; spike confirmed the partial-property form compiles |
| Dialog chrome, InfoBar, snackbar, title bar | Custom overlays and chrome | WPF-UI `ContentDialog`+`ContentDialogHost`, `InfoBar`, `Snackbar`/`ISnackbarService`, `TitleBar` | Themed, high-contrast aware; only pause-on-hover is custom |
| Theme following and backdrop | Registry theme reads | `ApplicationThemeManager`, `SystemThemeWatcher` | The registry is banned everywhere; WPF-UI reads the system theme |
| Atomic file write and replace | `File.WriteAllText` + `File.Move` | `IFileOperations.WriteDurableAsync` + `ReplaceFileAsync` | Mutations banned outside `IFileOperations`; same pattern as `CatalogSession` |
| Throttling progress | UI-side throttle | Producer-side throttle already in the engine (`TimeProvider.GetTimestamp`) | Every report carries the op id; the App only filters by id |
| Elapsed time and throughput | `Stopwatch`, `DateTime.Now` | `TimeProvider.GetTimestamp`/`GetElapsedTime` and successive `OperationProgress` reports | Both are on the ban list |
| Debounce, snackbar timeout, reminder delay | `Task.Delay`, `DispatcherTimer`, `Timer` | `TimeProvider.CreateTimer` + `IUiDispatcher.Post` | Bans plus testability with `FakeTimeProvider` |
| Confirmation waiting | Polling or `ManualResetEvent` | `OperationContext.AwaitConfirmationAsync<T>` | The queue models the wait; phase `AwaitingConfirmation` is the UI state |
| JSON for settings | A parser or a serialization library | `System.Text.Json` (runtime, `JsonObject`) | Already used by `CatalogFile`; a package would break the two-package rule |
| Which restore actions a state allows | Own state table in the dialog | `RecoveryDecision` (`Choices`, `Silent`, `PutOldBackFrom`, `PreviousSavesAreSafe`) | Phase 5 owns the table; the dialog renders it |
| Copy of archives to a new root | Own file loop | `ArchiveRelocator.RelocateAsync` (after R2 fixes) | Verify-then-publish and conflict rules exist |

**Key insight:** every difficult piece (queueing, ordering, recovery table, relocation, layout verdicts) already exists in Core with tests. The App's job is rendering and one-writer discipline. Custom solutions would re-introduce the v1 failure classes the wiki records.

## Runtime State Inventory

Phase 7 is not a rename or migration phase. One related item is recorded because it touches stored data:

| Category | Items Found | Action Required |
|----------|-------------|------------------|
| Stored data | v1 backup folders (zip archives with v1 names) must remain readable by v2; `renamed-by-user.zip` is the fixture for a user-renamed archive | Upgrade drill (below); no data migration expected |
| Live service config | None - verified: the app has no external services | None |
| OS-registered state | None - the app registers nothing (registry banned) | None |
| Secrets/env vars | None | None |
| Build artifacts | `legacy/` stays until Phase 9; `games.json` copy in `legacy/` is not touched | None |

## Common Pitfalls

### Pitfall 1: Sweep and scan results cannot reach the observer
**What goes wrong:** `IOperationObserver.GameCompleted` takes a `GameOutcome`. `GameOutcome` is `public abstract class GameOutcome` with a `private protected` constructor; only the backup, restore and recovery result unions derive from it. `StatusReport` is `public sealed record StatusReport(SaveSummary Save, StatusVerdict Verdict, StoredArchive? Newest)` and does not, so a sweep cannot report per-game statuses through the observer. [VERIFIED: src/SavegameBunker.Core/Outcomes/GameOutcome.cs:13-18 `public abstract class GameOutcome { private protected GameOutcome() { } }`; src/SavegameBunker.Core/Backup/StatusReport.cs:46 `public sealed record StatusReport(SaveSummary Save, StatusVerdict Verdict, StoredArchive? Newest);`]
**How to avoid:** default (Q4): make `StatusReport` derive from `GameOutcome` (one line, same assembly, no behaviour change) so statuses arrive through `GameCompleted` and the bridge stays the one writer. Alternative: the sweep body posts through the dispatcher itself, which breaks the one-writer rule. Add a Core test that a sweep delivers one `GameCompleted` per checked game.

### Pitfall 2: `TryStart` returns before the observer has run
**What goes wrong:** a command reads UI state right after `TryStart` and sees the old state; or a test asserts a snapshot.
**How to avoid:** read `queue.Current`, or treat the next `StateChanged` as the truth; tests assert settled state (`WaitForAsync` or the manual dispatcher drained).

### Pitfall 3: Late progress and thread-pool `Progress<T>`
**What goes wrong:** a late report writes "100%" into a finished or different row.
**How to avoid:** op-id filter in the progress sink; a test calls the sink after completion and asserts no change (APP-12 "late progress ignored"). Hop count: each bound-property write goes through exactly one `Post` (wiki `ui-progress-on-the-thread-pool`).

### Pitfall 4: ContextMenu bindings fail silently
**What goes wrong:** menu item is enabled/disabled wrongly or does nothing; no exception.
**How to avoid:** `Tag` on the item container bound to the VM, the menu item binds `PlacementTarget.Tag.<Command>` with `RelativeSource AncestorType=ContextMenu` and `CommandParameter="{Binding}"`. The spike resolved both the command and the row parameter this way. Caveat: the spike set `Tag` in code, so the XAML `Tag="{Binding DataContext, RelativeSource={RelativeSource AncestorType=ListView}}"` form is not yet exercised; the binding-check STA test must open the menu and assert no binding errors. [VERIFIED: spike this session, output "menu item command resolved: True, param: Game 0"]

### Pitfall 5: WPF-UI style keys use the WPF-UI types
**What goes wrong:** `BasedOn="{StaticResource {x:Type ListViewItem}}"` fails at runtime ("resource ... cannot be found"); `TargetType="ListViewItem"` with `BasedOn` of the WPF-UI style throws `InvalidOperationException` ("can only be based on a Style with a target type that is the base type").
**How to avoid:** use `TargetType="{x:Type ui:ListViewItem}"` with `BasedOn="{StaticResource {x:Type ui:ListViewItem}}"`; the WPF-UI controls dictionary registers its styles under keys such as `Wpf.Ui.Controls.ListView`, `Wpf.Ui.Controls.ListViewItem`, `Wpf.Ui.Controls.InfoBar` and `Wpf.Ui.Controls.ContentDialogHost`. [VERIFIED: spike this session; the key list was printed from the merged `ControlsDictionary`]

### Pitfall 6: Dialog host placement and modal child windows
**What goes wrong:** a dialog opens behind another element or behind a modal child window.
**How to avoid:** one `ui:ContentDialogHost` per window, last child of the root grid, spanning all rows; any modal child window gets its own host. Test with a real click on a dialog button (BHV-UI-049 in the wiki is the model). [CITED: docs/wiki/pitfalls/ui-dialog-thread-marshalling.md]

### Pitfall 7: Binding errors are invisible unless traced
**What goes wrong:** a typo in a binding path shows an empty field and no failure.
**How to avoid:** the App test harness attaches a `TraceListener` to `PresentationTraceSources.DataBindingSource` at `Warning` level, shows the window, and asserts the listener received nothing. Spike proof: a deliberately wrong path produced exactly one captured message ("property not found"). [VERIFIED: spike this session]

### Pitfall 8: Missing resx text and resource keys
**What goes wrong:** a new `ErrorCode` or UI string has no text; a `DynamicResource` key typo renders the control default.
**How to avoid:** keep `Strings.resx` and `Strings.Designer.cs` in step (the build does not regenerate the designer); `ResxCoverageTests` and `ResourceKeyTests` already fail on a missing `Error_<Code>` or key. Provide singular and plural forms for every counted sentence. [CITED: tests/SavegameBunker.App.Tests/ResxCoverageTests.cs]

### Pitfall 9: First-time root change reads as offline (R2-IN-04) and the copy is not flushed (R2-IN-02)
**What goes wrong:** the owner picks a new, never-created backup folder; `ArchiveStore.IsRootReachable` is a `Directory.Exists` check, so the relocator answers `BackupRootUnavailable`. Separately, `PhysicalFileOperations.CopyNewAsync` closes the target without `Flush(true)` before it is verified and published, so a power loss after publish can leave a short file that a hash compare already passed from the cache. [CITED: .planning/phases/04-backup-and-status/04-REVIEW-DISPOSITION.md R2-IN-02, R2-IN-04; src/SavegameBunker.Core/IO/PhysicalFileOperations.cs `CopyNewAsync`, src/SavegameBunker.Core/Backup/ArchiveStore.cs `IsRootReachable`]
**How to avoid:** both are Phase 7 obligations in the disposition file. Default fix: flush to disk (`FlushAsync` then `Flush(true)`) in `CopyNewAsync` before the stream is disposed; in the relocator treat a target root that does not exist but whose parent exists as creatable (create it through `CreateDirectoryAsync`) and keep `BackupRootUnavailable` for an unreachable source or a missing parent. IN-05 (wording of `BackupRootUnavailable`) is settled by the root-change UI copy. R2-IN-03 (hidden/system attributes) is accepted as a note unless the planner has time: default leave as is, record in the plan.

### Pitfall 10: Leftover and copy copy must not promise safety
**What goes wrong:** the copy offer or leftover InfoBar calls an `-old-` or `-trash-` folder safe to delete.
**How to avoid:** Phase 5 recorded the rule "Phase 7 copy must not call an -old- or -trash- leftover safe to delete"; texts follow the F table, and the "Finish restore" card says the old folder stays when coverage is not `Covered`. [CITED: .planning/phases/05-restore/05-DECISION-INPUTS.md; 05-REVIEW-FIX.md notes]

### Pitfall 11: The 1-second claim is measured after the sweep starts, not before
**What goes wrong:** a test passes because the sweep ran first.
**How to avoid:** the in-process test gates the sweep body (a `TaskCompletionSource` the test holds) and asserts the window and VM are usable while the sweep is still running; the wall-clock figure is a manual measurement (below).

### Pitfall 12: STA and `Application` in tests
**What goes wrong:** WPF controls throw on a non-STA thread; a second `Application` in one AppDomain throws.
**How to avoid:** one shared fixture that starts a single STA thread, creates the one `Application`, loads `Wpf.Ui.Markup.ThemesDictionary` and `ControlsDictionary` programmatically, and runs `Dispatcher.Run()`; tests marshal in with `await ui.InvokeAsync(...)`. xunit v3 has no built-in STA support. Spike proof of the same shape: STA thread, `Application` created on it, window shown off-screen (`Left=-3000`, `ShowActivated=False`), `Dispatcher.InvokeAsync` driving an async body. The one-`Application`-per-AppDomain rule is general WPF behaviour `[ASSUMED]`.

## Code Examples

### Binding-error capture for the App test harness
```csharp
// Source: spike run this session (PresentationTraceSources is in WindowsBase/PresentationFramework)
internal sealed class BindingErrorTrace : TraceListener
{
    public List<string> Errors { get; } = [];
    public override void Write(string? message) { }
    public override void WriteLine(string? message) { if (message is not null) Errors.Add(message); }

    public static BindingErrorTrace Attach()
    {
        PresentationTraceSources.Refresh();
        var listener = new BindingErrorTrace();
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        return listener;
    }
}
```

### Grouped, virtualized WPF-UI list (the part the spike proved)
```xml
<!-- Source: spike this session; 100 rows, 3 groups -> 19 realized containers -->
<ui:ListView ItemsSource="{Binding Source={StaticResource Rows}}" SelectionMode="Extended"
             VirtualizingPanel.IsVirtualizing="True"
             VirtualizingPanel.VirtualizationMode="Recycling"
             VirtualizingPanel.IsVirtualizingWhenGrouping="True"
             VirtualizingPanel.ScrollUnit="Pixel">
  <ui:ListView.ItemContainerStyle>
    <Style TargetType="{x:Type ui:ListViewItem}" BasedOn="{StaticResource {x:Type ui:ListViewItem}}">
      <Setter Property="ContextMenu">
        <Setter.Value>
          <ContextMenu>
            <MenuItem Header="{x:Static p:Strings.Menu_BackUp}"
                      Command="{Binding PlacementTarget.Tag.BackUpCommand, RelativeSource={RelativeSource AncestorType=ContextMenu}}"
                      CommandParameter="{Binding}"/>
          </ContextMenu>
        </Setter.Value>
      </Setter>
    </Style>
  </ui:ListView.ItemContainerStyle>
</ui:ListView>
```
The `Tag` on each item container (a binding to the list VM) is the one line the spike did not exercise in XAML; the binding-check test covers it.

### Dialog through the host, awaited on the UI thread
```csharp
// Source: spike this session, Wpf.Ui.Controls.ContentDialog 4.3.0 (ShowAsync completed with Primary after Hide)
var dialog = new ContentDialog(host) { Title = "Confirm", Content = "Sure?", PrimaryButtonText = "Yes", CloseButtonText = "Cancel" };
ContentDialogResult result = await dialog.ShowAsync();   // never .Result / .Wait() on the UI thread
```

### Command gate raising for all commands
```csharp
// Source: ARCHITECTURE.md section 9 (shape); RelayCommand.NotifyCanExecuteChanged is CommunityToolkit.Mvvm 8.4.2
internal sealed class CommandGate
{
    private readonly List<RelayCommand> _all = [];
    private QueuePhase _phase = QueuePhase.Idle;

    public RelayCommand Make(Action execute, Func<bool>? extra = null)
    {
        var command = new RelayCommand(execute, () => _phase == QueuePhase.Idle && (extra?.Invoke() ?? true));
        _all.Add(command);
        return command;
    }

    public void Refresh(OperationState state)
    {
        _phase = state.Phase;
        foreach (RelayCommand command in _all) command.NotifyCanExecuteChanged();
    }
}
```

### Sampling data the status line derives (no new Core type needed for MB/s)
```csharp
// Source: Core OperationProgress(Id, Phase, BytesDone, BytesTotal, IsFinal) as read; MB/s is App-derived
long delta = report.BytesDone - _lastBytes;
TimeSpan elapsed = time.GetElapsedTime(_lastStamp);   // TimeProvider, not Stopwatch
double mbPerSecond = elapsed > TimeSpan.Zero ? delta / elapsed.TotalSeconds / 1_000_000d : 0;
```

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| v1: single `MainWindow.xaml.cs` with DataGrid, code-behind handlers, v1 green accent | Master-detail `ListView`, VMs with a queue bridge, indigo tokens | v2.0, UI-SPEC approved 2026-12-10 | New resource dictionary; v1 `Styles.xaml` copy is replaced in part |
| v1 refused close while running | Close dialog with four cases | v2.0 (BHV-UI-023 superseded) | Close path needs the queue's `Drained` |
| v1 reminder once per session, no persistence | Once per launch, `settings.json` only for window state, Reopen and `logLevel` | G1, OD2, OD23 | `SettingsStore` exists only in v2 |
| `[ObservableProperty]` on fields | `[ObservableProperty] public partial` properties | CommunityToolkit.Mvvm 8.4 | Spike compiled the partial form on net10.0-windows |
| `DialogHost` (ContentPresenter) | `ContentDialogHost` | WPF-UI 4.x | Both exist in 4.3.0; use the host form |

**Deprecated/outdated:**
- DataGrid sort-glyph spike (ROADMAP "spike for an hour if DataGrid is kept"): moot, the spec chose `ListView`. Record a dated dismissal.
- v1 `legacy/` accent resources: stay frozen until Phase 9.

## Phase 7 vs Phase 8 split (question 2)

Facts: APP-13 and APP-14 are Phase 8 requirements in `.planning/REQUIREMENTS.md`; the exact text of those two and the spec sections they cover should be re-read by the planner (not re-quoted here). The spec's entry points that lead to dialogs and the recommended Phase 7 treatment:

| Main-window entry point | Phase 7 does | Phase 8 does |
|---|---|---|
| Backup (row button, context menu, Ctrl+B), Back up anyway (G3), Back up selected | Full | - |
| Restore per backup, Ctrl+R, confirm-restore dialog, "Restore newest backups..." (bulk) | Full (per-game confirm, Skip, Cancel all) | - |
| Recovery prompt, leftover InfoBars, close dialog, reminder, damaged-games dialog, games-list-not-loaded dialog (G10) | Full | - |
| Settings menu: Change backup folder, Refresh, Open games list in editor, Reopen last list, Open log folder, theme, About | Full (About minimal, Q2) | - |
| Add game, Find games, drop-folder-to-add | Present, disabled, with one resx hint (Q1) | Dialogs, G14 if Q6 says so |
| Change save folder (guided overlap fix, G2) | InfoBar explains and names both paths; button present but disabled until Phase 8 (Q3) | Dialog |
| Remove from list, delete a backup | Present only if the spec places them on the main window as plain menu items; default: disabled placeholder | Dialogs and confirmations |

This table is a default for the planner (Open Questions Q1-Q3). The 06-UI-SPEC section numbering was not re-quoted; verify each entry against it.

## Core contract changes (question 1)

Already done: `EngineServices.Create(knownFolders, locations, fileOperations, canonicalizer, timeProvider)`; the queue with `AttachObserver`, `TryStart`, `CancelCurrent`, `Drained`; `OperationContext.SetCurrentGame`, `AwaitConfirmationAsync<T>`, `EnterFinishing`, `ReportGameCompleted`; recovery (`ScanAsync`, `AssessAsync`, `ExecuteAsync`), leftovers (`LeftoverScanner.FindAsync`), layout verdicts in `CatalogLoad.Layout`, `ArchiveRelocator`, `StatusEngine`. [CITED: src/SavegameBunker.Core/EngineServices.cs and the Core files named in the research notes]

| Item | State | Default action |
|---|---|---|
| Sweep result via observer | Gap (Pitfall 1) | `StatusReport : GameOutcome` (Q4) |
| G5 times/sizes | Not done: `RelativeTimeFormat` still v1 (just now, minutes, hours, days under 30 then `yyyy-MM-dd`); `SizeFormat` KB/MB/GB with one decimal | App-only change to the spec 12.3 rules, tests and `BHV` entries in the same commit |
| G15 relocation progress and kind | Not done: relocator progress is bytes only (phase `Publishing`); `OperationKind` has no copy value | Add an `OperationKind` member for the copy; add optional items done/total to the progress report (extra trailing optional members of `OperationProgress`, or a small separate record); update relocator tests (BHV-BACKUP-320..333, 342) and `V2Driver` |
| G16 skipped count | Not done | Add `int? SkippedCount = null` as a trailing optional member of `StatusVerdict`; fill it from the newest partial archive's manifest `Skipped` count in `StatusEngine` (partial branch near the verdict logic); null for v1 partials |
| G14 scan hit newest write time + progress | Not done | Q6 default: Phase 8 (only consumer is Find games) |
| G17 copy-offer rule | New | Small Core function over `ArchiveStore.List(root, game)` of both roots comparing by game and file name; nothing when the old root is unreachable; tested in Core.Tests |
| R2-IN-02 flush | Open | Pitfall 9 |
| R2-IN-04 never-created root | Open | Pitfall 9 |
| R2-IN-03 attributes | Accepted note | No change unless cheap |
| Links-in-save-folder note (F) | Needs Core walker change | Default: leave the note out (the F table allows it) |
| `SettingsStore`, `FileLog` | New Core types | Patterns above |

Every Core change that alters behaviour updates its test and its `BHV` entry in the same commit and runs `scripts/lint-wiki.ps1`. The tooling freeze applies: no new guard, lint or analyzer fixture for any of it.

## WPF-UI 4.3 specifics (question 3)

- **Types present in 4.3.0** (local package XML): `FluentWindow` (`WindowBackdropType`, `ExtendsContentIntoTitleBar`, `WindowCornerPreference`), `TitleBar` (`Icon`, `Title`, `Header`, `CenterContent`, `TrailingContent`, `ShowMaximize`, `ShowMinimize`, `ShowClose`, `CloseClicked`, `ForceShutdown`), `InfoBar` (`IsOpen`, `IsClosable`, `Title`, `Message`, `Severity`), `Snackbar` (`Timeout`, `IsCloseButtonEnabled`, `Appearance`, `Icon`, `Show/ShowAsync/Hide`, built with a `SnackbarPresenter`), `ISnackbarService` (`SetSnackbarPresenter`, `Show(title, message, appearance, icon, timeout)`, `DefaultTimeOut`), `ContentDialog`, `ContentDialogHost`, `IContentDialogService`, `AutoSuggestBox`, `Card`, `SymbolIcon`, `ImageIcon`, `ui:ListView`, `ApplicationThemeManager`, `SystemThemeWatcher`, `Wpf.Ui.Markup.ThemesDictionary` and `ControlsDictionary`. [VERIFIED: local `Wpf.Ui.xml` for 4.3.0 read this session; spike instantiated `FluentWindow`, `TitleBar`, `InfoBar`, `ListView`, `ContentDialog`, `ContentDialogHost`]
- **Class hierarchy (reflection in the spike):** `InfoBar`, `Snackbar`, `ContentDialog`, `Card` are `ContentControl`; `TitleBar` is a `Control`.
- **No NavigationView is needed** for the master-detail layout.
- **InfoBar:** use `Severity=Warning` for leftovers (F) and `Error` for overlap; it is a normal element in the detail pane, so it is part of the binding check.
- **Snackbar:** `Timeout` exists; pause on hover or focus is custom (restart the timer from `MouseEnter`/`GotKeyboardFocus` handlers in `Views/`, since timers are `TimeProvider`-based in VMs and the view only forwards hover state to the VM).
- **ContentDialog:** call on the UI thread, await it; the spike's blocking `.Result` threw a cross-thread error. One host per window.
- **Grouped ListView:** virtualization works with grouping in the combination above (19 of 100 containers realized). The spec's "sticky group headers" are marked "to verify in the build"; this is a visual check the owner does at acceptance, not a spike result.
- **DataGrid:** not used; the sort-glyph desync spike is dismissed.
- **Window start cost:** application start with `ThemesDictionary` and `ControlsDictionary` about 0.18-0.28 s; window shown with 100 grouped rows and idle about 0.55-0.57 s cumulative; both on an 11th-gen Intel i7 laptop, Release build, window off-screen, no engine work. [VERIFIED: spike output this session; single machine, three runs informal] The measured figure that matters is the final acceptance run on the reference machine (below).

## Test strategy for App tests (question 4)

**VM-boundary test (ARCHITECTURE section 9):** an architecture test over IL metadata asserting no ViewModel type references `System.Windows.*` types other than what the toolkit needs (`ICommand` only), green before XAML starts. This extends the existing `AppArchitectureTests`; it is an ordinary test, not a new guard, so the tooling freeze is respected. [ASSUMED: the freeze text reads "no new guards, lints, gates or analyzer fixtures"; the VM-boundary test is already named in `ARCHITECTURE.md` section 9/10, so it is a Phase 7 deliverable the roadmap asked for. Confirm with the owner at plan review if in doubt.]

**Harness:**
1. `ManualDispatcher : IUiDispatcher` in App.Tests: `Post` queues; `RunPending()` runs; tests drain deterministically.
2. `FakeEngine` in App.Tests: a hand-written queue-driven fake exposing the same service interfaces the VMs depend on (the VMs depend on small interfaces, not on the concrete `EngineServices`), with gates for holding a body open. The real `EngineServices` is used in a second set of integration tests against temp folders.
3. `StaHost` (collection fixture): STA thread + `Application` + dictionaries + `Dispatcher.Run`, `InvokeAsync` marshal; windows shown off-screen. One per test run.
4. `BindingErrorTrace` (above) attached by `StaHost`; every window test asserts it is empty.
5. `RecordingProgress` (already linked from Core.Tests) for synchronous progress.

**APP-12 list to cover:** actions blocked mid-bulk (assert `CanExecuteChanged` was raised for every command); per-game confirmation in order; cancel (bulk and single row; finished games stay finished); window close during an operation (four cases, final-step "can't close yet"); rescan with selection kept; partial failure in a bulk run (counts: backed up, already up to date, blocked, failed, cancelled, and "incomplete"); late progress ignored; menu target versus selection (the menu acts on the right-clicked row, Ctrl+B on the selection); startup order (recovery before leftover report before first sweep; reminder after the sweep, once, not after a dialog); settings behaviours; overlap InfoBar naming both paths.

**Wiki pitfall disposition (APP-12 "App test or dated deferral"):**

| Wiki pitfall | Disposition |
|---|---|
| `ui-busy-gating` | App test: counted gate, `CanExecuteChanged` raised for all commands, flags released in `finally` (forced exception test) |
| `ui-dialog-thread-marshalling` | App test: no VM references window/picker/message box (VM-boundary test); real-click dialog test (STA); modal child window owns its host (test when the picker exists, otherwise dated deferral to Phase 8 with the picker) |
| `ui-progress-on-the-thread-pool` | App test: hop count per bound write, late report ignored, settled-state assertions; synchronous `IProgress` in service tests |
| `ui-readonly-grid-bindings` | The DataGrid part is dismissed with a dated note (ListView, no CellTemplate commit); App test: multi-select tick state authoritative in the VM keyed by `GameId`, survives search and clear |
| `ui-silent-resource-failures` | Existing `ResourceKeyTests`/`ResxCoverageTests` extended by the new keys; test thread-safe string lookup; singular/plural forms for counted sentences |

**Quick check that needs no code:** the dated deferral entries go into `docs/wiki/pitfalls/*.md` or a Phase 7 note, in English, with the date 2026-12-16 or the date they are written.

## Startup and the 1-second target (question 5)

- **Order:** window first; catalog load async; recovery before leftover report before first sweep; damaged-games dialog; sweep in the background; reminder after the sweep. The window must be usable (list interactive, search focusable, Back up enabled for rows already known) without waiting for the sweep.
- **How to measure:** (a) in-process test with a gated sweep asserting the VM and window are usable before the sweep finishes (automated, runs in CI); (b) a manual run on the reference machine with a temp catalog of 100 games: log "window usable" at `info` using `TimeProvider.System.GetTimestamp()`/`GetElapsedTime` from `OnStartup` to the first `ContentRendered` and from process start to `ContentRendered` (the `Process` start time is read-only and banned in Core only; the App-side reading belongs in `Infrastructure/`). Record the figure in the acceptance note. No new script or guard.
- **Reference spike data:** 0.55-0.57 s from process-internal start to a shown, idle window with 100 grouped rows and no engine work; the engine work and catalog read must fit in the remaining margin or run after the first frame. The status sweep is already off the UI thread (queue).
- The sweep itself runs the real folder walk and hash of every game; it is not part of the 1-second claim, which is the usable window.

## Upgrade drill and the real-restore UAT cases (question 8)

**Upgrade drill (MILESTONE-CONTEXT W3):** a v1 backup folder with two games and one renamed archive opened by v2, listed and actually restored, including a change of backup root. No test for it exists yet (grep for upgrade tests in `tests/` found none; the only users of `renamed-by-user.zip` are `ArchiveStoreTests` and `ArchiveVerifierTests`). Default plan: add `UpgradeDrill_V2` in `tests/SavegameBunker.Acceptance/V2` (portable, runs on both Linux and Windows legs) that uses the v1 fixtures (`Fixtures/archives/v1/plain.zip`, `renamed-by-user.zip`, `partial.zip`, and a catalog from `Fixtures/catalogs/`) copied into a temp backup root laid out as v1 wrote it, builds the engine through `EngineServices.Create`, lists archives (the renamed one included), runs a real `RestoreAsync` into a temp save folder with `confirm = true`, then relocates to a new root with `Relocator.RelocateAsync` and lists and restores again from the new root. The fixture README says the v1 archives cannot be regenerated, so the test only reads them. Plus one manual step in the Phase 7 UAT: open a copy of the owner's own v1 backup folder in the v2 window. [CITED: .planning/MILESTONE-CONTEXT.md W3 lines 146-163; tests/SavegameBunker.Acceptance/Fixtures/README.md] The planner must read the fixture catalogs to pick names; this research did not.

**Three real-restore UAT cases** (`05-UAT.md` tests 7, 9, 10; the owner marked them passed without a recorded run, so Phase 7 is where they first have a UI): 
1. Test 9 first: restore over a save folder holding an online-only OneDrive subfolder; expected: the aside folder is deleted as content, nothing outside it changes. 
2. Test 10 second: mount a spare volume inside a test save folder and restore over it; expected: the mount point is removed as a link or the old folder stays as a named leftover; no file on the mounted volume changes. 
3. Test 7: restore a game whose save folder is under a OneDrive-redirected Documents; expected: the swap succeeds or fails with a named lock reason and the saves intact. 
Test data only, never real saves. [CITED: .planning/phases/05-restore/05-UAT.md; 05-VALIDATION.md "Manual-Only Verifications"] The dev host at Phase 5 time had Documents not redirected and OneDrive not running, so the owner may need another machine or setup; flag this in the plan as an owner step.

## Open Questions

Every question carries a recommended default; the planner adopts the default unless the owner overrides it.

1. **Which Phase 8 entry points appear on the Phase 7 main window?**
   - What we know: Add game, Find games, drop-to-add, change save folder, delete backup have dialogs in Phase 8; the owner wants no early or interim preview.
   - What's unclear: whether disabled controls count as a preview.
   - Recommendation: show them as disabled controls with one removable resx hint ("Available in the next step"), not hidden, so the layout matches the spec; Phase 7 acceptance is judged on Phase 7 scope. Default adopted.

2. **About dialog in Phase 7 or Phase 8?**
   - What we know: APP-10 says the log folder opens "from About".
   - Recommendation: build a minimal About in Phase 7 (name, version, "Open log folder", Close) and let Phase 8 add anything else. Default adopted.

3. **Where does "Change save folder..." (G2) live?**
   - Recommendation: Phase 7 renders the overlap InfoBar naming both paths and the "Choose another backup folder..." link (root change is Phase 7); the "Change save folder..." button is present and disabled with the Q1 hint until Phase 8 builds the dialog. If the owner wants the guided fix working in Phase 7, the cut-order rule still applies: APP-08 (copy offer) moves to v2.1 first.

4. **How does a sweep reach the observer?**
   - Recommendation: make `StatusReport` derive from `GameOutcome` (Pitfall 1); the sweep body calls `ReportGameCompleted` per game. Add the Core test.

5. **Which bulk outcomes count as "blocked"?**
   - What we know: APP-06 lists backed up, already up to date, blocked, failed, cancelled; G9 adds "n incomplete".
   - Recommendation: backed up = `Created` (partial counts here with the "n incomplete" suffix), already up to date = `Reused`, blocked = `Failed` carrying a layout error (`LayoutSaveFolderContainsBackup`, `LayoutSaveFolderInsideBackup`, `LayoutUnknown`) or `BackupRootUnavailable`, failed = any other `Failed`, cancelled = `Cancelled`; `NothingToProtect` is counted as already up to date. One pure function in the App VM layer with a table test.

6. **G14 (scan hit newest write time, scan progress): Phase 7 or 8?**
   - Recommendation: Phase 8, together with the Find games dialog, its only consumer. If the planner prefers one Core batch, it is an additive field on `ScanHit` plus a progress parameter on `ScanAsync` and costs two Core tests.

7. **Is the VM-boundary test allowed under the tooling freeze?**
   - What we know: `ARCHITECTURE.md` section 10 requires it green before XAML; the freeze bans new guards, lints and gates.
   - Recommendation: write it as one ordinary App test in the existing `AppArchitectureTests` style and say so in the plan, not as an analyzer rule or CI gate.

8. **Settings entries and file name details.**
   - Recommendation: entries `windowState` (left, top, width, height, maximized, last selected game), `lastCatalog` (path), `logLevel`; no schema version entry; unknown entries preserved; file name `settings.json`; log files `savegamebunker.log` rotated at 1 MB keeping the newest 5 (numbers are defaults, not owner decisions; record them in the plan and `docs/DECISIONS.md` if they change).

9. **Where is the throughput figure shown, and when does it hide?**
   - Recommendation: spec 12.3 rules; hide MB/s until two reports at least one second apart exist, show phase and bytes immediately.

10. **R2-IN-03 (hidden/system archive attributes)?**
    - Recommendation: leave as accepted; do not widen the Phase 7 Core change set.

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | Only one `Application` per AppDomain, so the harness needs one shared STA host | Pitfall 12 | Low; if wrong, per-test hosts would still work but cost time |
| A2 | The VM-boundary test is permitted under the tooling freeze because `ARCHITECTURE.md` already requires it | Test strategy, Q7 | Medium; owner may read it as a new guard and ask to drop or relax it |
| A3 | The Phase 8 dialog list (Add, Find, drop, change save folder, delete backup) and the disabled-placeholder treatment match the spec's intent | Phase split, Q1-Q3 | Medium; main-window layout and acceptance scope depend on it |
| A4 | `StatusReport : GameOutcome` is acceptable in `StatusEngine` consumers (no exhaustive switch over `GameOutcome` subtypes that would break) | Pitfall 1, Q4 | Low-medium; a Core build error shows it at once |
| A5 | Log rotation numbers (1 MB, keep 5), settings entry names | Q8 | Low; invented defaults, owner can change |
| A6 | Producer-side progress throttle already exists in the engine (so no UI throttle is needed) | Don't Hand-Roll | Low-medium; if absent, App needs coalescing in the progress sink |
| A7 | The XAML `Tag` binding on the item container (not set in XAML in the spike) works as in code | Pitfall 4 | Low; the binding-check test would show it |
| A8 | `Process` start time reading and similar measurement stays inside `Infrastructure/` and is not banned there | Startup measurement | Low; the log can instead record only `OnStartup` to `ContentRendered` |
| A9 | Treating a non-existent target root whose parent exists as creatable (R2-IN-04) matches owner intent | Pitfall 9 | Medium; owner may want an explicit "create folder?" step |

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK 10 | Build, tests (pinned by `global.json`: 10.0.400, `latestFeature`) | yes | 10.0.405 installed (8, 9, 11 also present) | - |
| Windows desktop runtime | App, App tests, STA tests | yes | `Microsoft.WindowsDesktop.App` 10.0.16 present | - |
| Windows 11 desktop session | Owner acceptance, STA window tests | yes (dev host) | 10.0.26300 | Linux/macOS cannot run the App; Core tests and V2 acceptance still run |
| Reference machine for the 1-second figure | APP-11 manual measurement | partial | dev laptop: 11th-gen Intel i7-1165G7, about 31 GB RAM | The owner names the reference machine at acceptance |
| OneDrive client with Documents redirected | UAT test 7 | not verified | - | Owner step on a machine that has it; Phase 5 notes the dev host has neither |
| OneDrive online-only subfolder | UAT test 9 | not verified | - | Owner step |
| Spare volume + elevation to mount it in a folder | UAT test 10 | not verified | - | Owner step |
| PowerShell `pwsh` for `scripts/lint-wiki.ps1` and `scripts/test-linux-leg.ps1` | Wiki lint, Linux leg | not probed this session | - | Run before committing wiki/test changes |

**Missing dependencies with no fallback:** none for building; the three UAT cases need owner-side setup.
**Missing dependencies with fallback:** reference machine and cloud setups are owner steps.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with Microsoft.NET.Test.Sdk 18.12.0 |
| Config file | per-project `.csproj`; none beyond that |
| Quick run command | `dotnet test tests/SavegameBunker.App.Tests` (App) and `dotnet test tests/SavegameBunker.Core.Tests` (Core) |
| Full suite command | `dotnet test SavegameBunker.sln` |
| Portable-only leg | `pwsh -NoProfile -File scripts/test-linux-leg.ps1` (Core.Tests and V2 acceptance in the SDK container) |

Do not pipe `dotnet test` through `Select-Object -First` (it kills the run; known project gotcha). Test host has no `SynchronizationContext`; assert settled state.

### Phase Requirements -> Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| APP-01 | All commands re-evaluated on every queue state change; no row action during a bulk run | VM (manual dispatcher) | `dotnet test tests/SavegameBunker.App.Tests --filter "FullyQualifiedName~CommandGate"` | Wave 0 |
| APP-01 | Row state written only by the bridge, on the UI dispatcher | VM | `--filter "FullyQualifiedName~QueueBridge"` | Wave 0 |
| APP-02 | VMs have no WPF dependency; filter in VM; selection by `GameId` survives search/clear/rescan | architecture + VM | `--filter "FullyQualifiedName~ViewModelBoundary|RowList"` | Wave 0 |
| APP-03 | Window shows toolbar, list, detail, status bar with no binding errors; Ctrl+B/Ctrl+R; menu targets the clicked row | STA window | `--filter "FullyQualifiedName~MainWindow"` | Wave 0 |
| APP-04 | Cancel bulk and single row; finished games stay finished | VM + Core integration | `--filter "FullyQualifiedName~Cancel"` | Wave 0 |
| APP-05 | Phase, bytes and MB/s from successive reports on `FakeTimeProvider`; late reports ignored | VM | `--filter "FullyQualifiedName~Progress"` | Wave 0 |
| APP-06 | Close dialog four cases + "can't close yet"; one count per outcome kind (Q5 table) | VM + STA | `--filter "FullyQualifiedName~Close|BulkSummary"` | Wave 0 |
| APP-07 | Overlap row names both paths; guided link present (button disabled per Q3) | VM + STA | `--filter "FullyQualifiedName~Overlap"` | Wave 0 |
| APP-08 | Offer when new root lacks an archive of the old root (G17); decline names where archives remain; copy progress archives done/total | Core + VM | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Relocat|CopyOffer"`; App `~RootChange` | Core partly exists (relocator tests); rest Wave 0 |
| APP-09 | Unknown entries survive, invalid fall back, unparsable untouched, atomic save, comment-free | Core | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~SettingsStore"` | Wave 0 |
| APP-10 | Rotation, levels, clock reads via `TimeProvider`, unwrapped file operations, thread safety; About opens the log folder command | Core + VM | `--filter "FullyQualifiedName~FileLog"`; App `~About` | Wave 0 |
| APP-11 | Window usable while a gated sweep runs; recovery before leftover report before sweep; reminder once after sweep | VM + STA | `--filter "FullyQualifiedName~Startup"` | Wave 0 |
| APP-12 | Per-game confirmation in order; partial failure in a bulk run; rescan keeps selection; the pitfall table above | VM + STA | whole App.Tests | Wave 0 |
| RST-08 | Recovery dialog offers only `RecoveryDecision.Choices`; "safe" sentence only when `PreviousSavesAreSafe`; disk re-read via `AssessAsync` before `ExecuteAsync`; Open folder uses `OpenFolderPath` | VM + Core integration | `--filter "FullyQualifiedName~Recovery"` | Core recovery tests exist; dialog VM Wave 0 |
| (G5) | Times and sizes per spec 12.3 | unit | `--filter "FullyQualifiedName~RelativeTimeFormat|SizeFormat"` | Formatter tests exist; cases change |
| (G15/G16/Q4) | Relocation progress and kind; skipped count in verdict; sweep delivers `GameCompleted` | Core + V2 acceptance | `dotnet test tests/SavegameBunker.Core.Tests`; `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~_V2"` | Partly exist; new cases Wave 0 |
| (Upgrade drill) | v1 fixtures opened, listed, restored, relocated | V2 acceptance | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~UpgradeDrill"` | Wave 0 |

### Sampling Rate
- **Per task commit:** the narrow `--filter` for the touched area plus `dotnet build SavegameBunker.sln`.
- **Per wave merge:** `dotnet test tests/SavegameBunker.App.Tests` and `dotnet test tests/SavegameBunker.Core.Tests`.
- **Phase gate:** `dotnet test SavegameBunker.sln` green (V2 acceptance: 354 of 357 pass today with 3 platform skips, so progress is the `_V2` count not dropping and the new cases passing), `pwsh -NoProfile -File scripts/lint-wiki.ps1` clean, then the owner runs the window on Windows against `06-UI-SPEC.md` (acceptance), the upgrade drill manual step and the three UAT cases.

### Wave 0 Gaps
- [ ] `tests/SavegameBunker.App.Tests/Harness/ManualDispatcher.cs`, `FakeEngine.cs`, `StaHost.cs`, `BindingErrorTrace.cs` - shared test infrastructure.
- [ ] VM test files for `CommandGate`, `QueueBridge`, `RowListViewModel`, startup flow, bulk summary, close, root change, recovery dialog.
- [ ] STA window tests (`MainWindowBindingTests`, context-menu target, real-click dialog).
- [ ] `tests/SavegameBunker.Core.Tests/Settings/SettingsStoreTests.cs`, `Logging/FileLogTests.cs`, copy-offer tests, relocator extension for G15/R2-IN-02/R2-IN-04, status test for G16, sweep `GameCompleted` test.
- [ ] `tests/SavegameBunker.Acceptance/V2/UpgradeDrill_V2.cs` (name is a recommendation).
- [ ] `docs/wiki/behaviors` BHV entries for every changed behaviour (G5, G15, G16, settings, log, startup, close) and the dated-deferral lines for the pitfall table.
- [ ] Framework install: none (xUnit v3 and the test SDK are already referenced).

## Security Domain

`security_enforcement` is not set to false in this research context, so the section is included. This is a local, single-user desktop app with no network, no accounts and no registry access.

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | No accounts or credentials |
| V3 Session Management | no | No sessions |
| V4 Access Control | limited | Single-instance guard exists; the app never writes outside the catalog's folders, the chosen backup root, save folders and `%LOCALAPPDATA%\SavegameBunker\` |
| V5 Input Validation | yes | Settings and catalog are untrusted files: parse with `System.Text.Json`, validate each entry, fall back and log; never write an unparsable file; path comparisons on resolved paths (OD1) |
| V6 Cryptography | no | Archives are plain zips (encryption is on the wishlist, not in scope); content comparison uses the existing hashing, none hand-rolled |
| V7 Error handling and logging | yes | Typed errors; log carries paths only, no personal data beyond paths; log failure never throws into callers |
| V12 Files and resources | yes | All mutations through `IFileOperations`; links and reparse points handled by the Phase 5 restore; the log folder open uses a plain folder path from `AppLocations`, never a user-supplied string |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Hand-edited or malicious `settings.json` / `games.json` | Tampering | Per-entry validation, fallback, unparsable file left untouched, no execution of content |
| Path traversal or overlap between backup root and save folder | Tampering | OD1 overlap rule on resolved paths; restore swaps at the resolved target of a link |
| Dangerous restore over linked or mounted folders | Tampering / Denial | Phase 5 engine rules (unchanged); UAT cases 9 and 10 verify with real mounts |
| Log injection or leakage of personal data | Information disclosure | Log carries paths and codes only; entries are single lines, newlines in values replaced before append |
| Opening a folder with a crafted path | Elevation | "Open folder" and "Open log folder" take paths the engine computed (`OpenFolderPath`, `AppLocations`), never free text |
| Second instance racing the first on the same catalog | Tampering | Existing `SingleInstanceGuard` and the open-catalog marker |
| Crash mid-restore leaving folders | Denial | Journaled recovery (Phase 5); Phase 7 only presents the prompt and re-reads disk state before acting |

## Sources

### Primary (HIGH confidence)
- Local WPF-UI 4.3.0 package XML documentation (`Wpf.Ui.xml`) - control members and types, read this session.
- Two throwaway spike projects built and run this session (outside the repository): WPF-UI window/list/menu/dialog/binding trace with real `Dispatcher`; CommunityToolkit.Mvvm 8.4.2 partial properties and `NotifyCanExecuteChangedFor`.
- Repository source read this session: `src/SavegameBunker.Core/Operations/OperationContracts.cs`, `OperationQueue.cs`, `Outcomes/GameOutcome.cs`, `Backup/StatusReport.cs`, `Backup/StatusVerdict.cs`, `EngineServices.cs`, `IO/PhysicalFileOperations.cs`, `IO/IFileOperations.cs`, `Backup/ArchiveRelocator.cs`, `Restore/*`, `src/SavegameBunker.App/*` startup and formatting files, `build/BannedSymbols.*.txt`, `src/.editorconfig`.

### Secondary (MEDIUM confidence)
- `.planning/REQUIREMENTS.md`, `ROADMAP.md`, `STATE.md`, `MILESTONE-CONTEXT.md`, `.planning/research/ARCHITECTURE.md` sections 4.4, 7, 8.4, 9, 10, `.planning/research/PITFALLS.md` P-17 and P-21, `.planning/phases/06-design/06-UI-SPEC.md`, `.planning/phases/05-restore/05-DECISION-INPUTS.md`, `05-UAT.md`, `05-VALIDATION.md`, `04-REVIEW-DISPOSITION.md`, `02-MUTATION-INVENTORY.md`, `tests/SavegameBunker.Acceptance/Fixtures/README.md`, wiki pitfalls and behaviours under `docs/wiki/`.

### Tertiary (LOW confidence)
- None used. No web search was run; WPF-UI facts come from the local package and the spike, not from web documentation.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH - fixed by the owner, restored and exercised this session.
- Architecture: HIGH for Core contracts (read from source), MEDIUM for the Phase 7/8 split and the VM layout (design from `ARCHITECTURE.md`, nothing built yet).
- Pitfalls: HIGH for the WPF-UI key and dialog pitfalls (reproduced), MEDIUM for harness behaviour under xunit v3 (spike used its own host, not an xunit fixture).

**Research date:** 2026-12-16
**Valid until:** 2027-01-15 (stable stack; revisit if WPF-UI or the toolkit version changes or if Core queue contracts change before planning)
