# Phase 7: App shell - Pattern Map

**Mapped:** 2026-12-16
**Files analyzed:** 41 new or modified (grouped where one analog serves several)
**Analogs found:** 36 / 41 (5 partial or none; see "No Analog Found")

All analog paths are git-tracked (checked with `git ls-files`). No gitignored mirror paths appear.
Legacy analogs are marked **LEGACY - do not copy behaviour**; where one is useful it is for XAML or
naming shape only, and the traps to avoid are named under each file.

## File Classification

### Core (`src/SavegameBunker.Core`)

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `Settings/SettingsStore.cs` (+ `SettingsData`, `SettingsLoad`) | service | file-I/O, CRUD | `Catalog/CatalogSession.cs` (write path) + `Catalog/CatalogFile.cs` (parse) | role-match |
| `Logging/FileLog.cs` (+ `LogLevel`) | service | file-I/O, append | `IO/IFileOperations.cs` `AppendLineAsync` contract; `Progress/ProgressThrottle.cs` for the TimeProvider style | partial |
| `Backup/ArchiveRelocator.cs` (G15 items done/total, R2-IN-04 creatable root) | service | batch, file-I/O | itself (extend in place) | exact |
| `IO/PhysicalFileOperations.cs` `CopyNewAsync` (R2-IN-02 flush) | utility | file-I/O | other durable writes in the same file (`WriteDurableAsync`) | exact |
| `Operations/OperationContracts.cs` `OperationKind` (G15 copy value) | model | n/a | itself (enum, add member) | exact |
| `Backup/StatusReport.cs` (`: GameOutcome`, Q4) | model | event-driven | `Restore/IRestoreEngine.cs` `RestoreOutcome : GameOutcome` | exact |
| `Backup/StatusVerdict.cs` + `StatusEngine.cs` (G16 `SkippedCount`) | model/service | request-response | `StatusVerdict` trailing optional `MatchedArchive = null` | exact |
| G17 copy-offer function (new, near `ArchiveStore`) | utility | transform | `Backup/ArchiveRelocator.cs` (lists both roots through `ArchiveStore`) | role-match |
| `Core.Tests/Settings/SettingsStoreTests.cs`, `Logging/FileLogTests.cs`, copy-offer tests | test | file-I/O | `Core.Tests/Backup/ArchiveRelocatorTests.cs` | role-match |
| `Core.Tests/Operations` sweep-delivers-`GameCompleted` test | test | event-driven | `Core.Tests/Operations/OperationQueueTests.cs` + `RecordingObserver.cs` | exact |

### App (`src/SavegameBunker.App`)

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `Infrastructure/IUiDispatcher.cs`, `WpfDispatcher.cs` | utility | event-driven | `Infrastructure/AppComposition.cs` (folder rules); LEGACY `MainViewModel.OnUi` (shape only) | partial |
| `ViewModels/QueueBridge.cs` | service | event-driven, pub-sub | `Core.Tests/Operations/RecordingObserver.cs` (an `IOperationObserver`) | role-match |
| `ViewModels/CommandGate.cs` | utility | event-driven | LEGACY `MainViewModel.CanBackupRow` (**do not copy**) ; research Pattern 2 | none usable |
| `ViewModels/RowListViewModel.cs`, `RowViewModel.cs` | view-model | CRUD, event-driven | LEGACY `GameRowViewModel.cs` + `MainViewModel` filter (**partial copy only**) | role-match |
| `ViewModels/ToolbarViewModel`, `StatusLineViewModel`, `StartupFlowViewModel`, dialog VMs | view-model | request-response | LEGACY `BulkBackupCoordinator.cs`, `AboutDialogViewModel.cs` | partial |
| `ViewModels/BulkSummary` (Q5 pure function) | utility | transform | `Core/Backup/BulkRunRules.cs` | exact |
| `Views/MainWindow.xaml(.cs)` | component | request-response | LEGACY `legacy/SavegameBunker/MainWindow.xaml` (**XAML shape only**) | partial |
| `Views/*Dialog*.xaml` (restore, recovery, close, copy, About, damaged games) | component | request-response | LEGACY `Views/AboutDialog.xaml.cs`, `Services/DialogService.cs` | partial |
| `Views/Converters/*` (new converters) | utility | transform | `Views/Converters/RelativeTimeConverter.cs` | exact |
| `Formatting/RelativeTimeFormat.cs`, `SizeFormat.cs` (G5) | utility | transform | themselves | exact |
| `Themes/Tokens.xaml`, `Styles.xaml`, `App.xaml` | config | n/a | `Themes/Styles.xaml` (v1 green copy, rework) | role-match |
| `Properties/Strings.resx` + `Strings.Designer.cs` | config | n/a | existing entries (`Error_*`, `RelativeTime_*`) | exact |
| `App.xaml.cs` (wire VMs in `OnStartup`) | config/bootstrap | request-response | itself | exact |

### Tests (`tests`)

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `App.Tests/Harness/ManualDispatcher.cs`, `FakeEngine.cs` | test util | event-driven | `Core.Tests/Operations/RecordingObserver.cs`, `OperationQueueTests.cs` gate style | role-match |
| `App.Tests/Harness/StaHost.cs`, `BindingErrorTrace.cs` | test util | event-driven | none in repo (research code example) | none |
| `App.Tests/ViewModels/*Tests.cs` | test | event-driven | `Core.Tests/Operations/OperationQueueTests.cs` | role-match |
| `App.Tests/ViewModelBoundaryTests` (VM-boundary) | test | n/a | `App.Tests/AppArchitectureTests.cs` | exact |
| `App.Tests/Views/MainWindowBindingTests` | test | request-response | none (STA new) | none |
| `App.Tests/RelativeTimeFormat/SizeFormat` case changes | test | transform | `App.Tests/SizeFormatTests.cs`, `RelativeTimeConverterTests.cs` | exact |
| `App.Tests/ResourceKeyTests.cs`, `ResxCoverageTests.cs` (extend) | test | n/a | themselves | exact |
| `Acceptance/V2/UpgradeDrill_V2.cs` | test | file-I/O | `Acceptance/V2/V2Driver.cs` + `RestoreContract_V2.cs` | role-match |

## Pattern Assignments

### `Settings/SettingsStore.cs` (service, file-I/O)

**Analog:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs` (write) and `Catalog/CatalogFile.cs` (parse).

**Write through temp and replace** (CatalogSession.cs 259-285). Copy this shape; each step is its own `IFileOperations` call, temp is deleted on failure, `OperationCanceledException` rethrown after cleanup:
```csharp
var files = _service.FileOperations;
var temp = CatalogService.TempPathFor(target);
try
{
    await files.WriteDurableAsync(temp, content, cancellationToken).ConfigureAwait(false);
    if (replace) await files.ReplaceFileAsync(temp, target, cancellationToken).ConfigureAwait(false);
    else         await files.PublishNewAsync(temp, target, cancellationToken).ConfigureAwait(false);
    return null;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    await DeleteQuietlyAsync(temp).ConfigureAwait(false);
    return ex.Message;
}
```
First-ever write: `CreateDirectoryAsync(LocalDataRoot)` then `PublishNewAsync` (research Pattern 6).

**Parse** - `CatalogFile.cs` lines 25-35 and 205-206 use `System.Text.Json` with `ReadCommentHandling = Skip`, `AllowTrailingCommas = true`. Settings differs: parse into `JsonObject` so unknown entries survive, and write **comment-free** (OD23). Unparsable file: never write, surface the G11 snackbar (`JsonException` path at CatalogFile.cs 65-67 shows the catch shape).

**Do not copy:** the byte-baseline compare (`CompareWithDiskAsync`) and `.bak` safety copy; settings has no hand-edit refusal rule, only "unparsable is untouched".

---

### `Logging/FileLog.cs` (service, append)

**Analog:** `IO/IFileOperations.cs` line 119-121 (`AppendLineAsync(path, line, ct)`, Mutating) and the remark at 31-34: log receives the **unwrapped** instance. Rotation uses `PublishNewAsync` + `DeleteFileAsync` (same file, lines 69, 84). Time comes from an injected `TimeProvider` (`DateTime.Now`/`UtcNow` are banned; `Progress/ProgressThrottle.cs` is the repo's TimeProvider-in-Core style, read it before writing). No close analog for a lock-serialized append writer; research Pattern 6 is the spec. Log failure never throws.

---

### `Backup/ArchiveRelocator.cs` (G15, R2-IN-04) (service, batch)

**Analog:** itself. Extension points:

**Progress tally** (ArchiveRelocator.cs 63-79): `Tally` reports `new OperationProgress(operation, OperationPhase.Publishing, _done, total, false)`. G15 adds archives done/total as trailing optional members of `OperationProgress` (`Progress/OperationProgress.cs` line 16: `record OperationProgress(OperationId Id, OperationPhase Phase, long BytesDone, long BytesTotal, bool IsFinal)`) so existing call sites compile.

**Root checks** (ArchiveRelocator.cs ~96-135): blank root and same/inside check return `BackupRootUnavailable` / `RelocationSameRoot`; R2-IN-04 loosens only the "target root does not exist but parent does" case (create through `CreateDirectoryAsync`); source-unreachable stays `BackupRootUnavailable`.

**Tests:** extend `Core.Tests/Backup/ArchiveRelocatorTests.cs` (BackupWorld, `Ct => TestContext.Current.CancellationToken`, `SeedAlphaAsync`, `[Trait("Behavior","BHV-BACKUP-3xx")]`; 320-339 reserved). Wiki entry `docs/wiki/behaviors/archive-relocation.md` in the same commit.

---

### `Backup/StatusReport.cs` (Q4) and `StatusVerdict.cs` (G16) (model)

**Analog for `: GameOutcome`:** `Restore/IRestoreEngine.cs` 50-52:
```csharp
public abstract class RestoreOutcome : GameOutcome
{
    private protected RestoreOutcome() { }
```
`GameOutcome` (Outcomes/GameOutcome.cs 13-18) has a `private protected` ctor, so `StatusReport` (a `sealed record` at StatusReport.cs 46) deriving from it must be same-assembly; a record deriving from a class is legal. Check for exhaustive switches over `GameOutcome` subtypes (assumption A4).

**Analog for G16:** `StatusVerdict.cs` line 46: `record StatusVerdict(StatusVerdictKind Kind, DateTime? NewestTakenAt, TimeSpan? Elapsed, StoredArchive? MatchedArchive = null)`. Add `int? SkippedCount = null` the same way. Fill it in the partial branch at StatusEngine.cs 169-171 (`return new StatusVerdict(StatusVerdictKind.LastBackupPartial, newest.TakenAt, null);`), from the manifest `Skipped` count; null for v1 partials.

---

### G17 copy-offer function (utility, transform)

**Analog:** `Backup/ArchiveRelocator.cs` + `Backup/ArchiveStore.cs` (`List(root, game)` through the same store; names compared with `Domain/ArchiveNameComparer.cs`). Compare by game and file name only, nothing offered when old root is unreachable. Place it in Core `Backup/`, unit-test beside `ArchiveRelocatorTests`.

---

### `ViewModels/QueueBridge.cs` (service, event-driven)

**Analog:** `tests/SavegameBunker.Core.Tests/Operations/RecordingObserver.cs` - implements `IOperationObserver` (`StateChanged`, `GameCompleted`, `OperationFaulted`). The contract to honour is `OperationContracts.cs` 116-132: calls come from any thread, one at a time, in `Version` order, never under the queue lock; an exception from the observer is swallowed, so the bridge must not throw.

**Core pattern** (research Pattern 1, one `Post` per callback, bridge is the only writer):
```csharp
public void StateChanged(OperationState state) =>
    ui.Post(() => { rows.Apply(state); status.Apply(state); gate.Refresh(state); });
public void GameCompleted(OperationId id, GameId game, GameOutcome outcome) =>
    ui.Post(() => { rows.Complete(id, game, outcome); status.Complete(id, outcome); });
// also implement OperationFaulted(OperationId, Exception): post, show failure, never throw
```
Attach once before the first operation: `engine.Queue.AttachObserver(bridge)` (`AppComposition.cs` doc comment names this).

**Do not copy:** v1 `MainViewModel.OnUi` (below).

---

### `Infrastructure/IUiDispatcher.cs`, `WpfDispatcher.cs` (utility)

**Analog (rules):** `src/.editorconfig` switches RS0030 off only for `Views/` and `Infrastructure/`, so `System.Windows.Threading` belongs in `WpfDispatcher` only. Seam is `Post(Action)`; production uses `Dispatcher.InvokeAsync`.

**LEGACY - do not copy behaviour:** `legacy/SavegameBunker/ViewModels/MainViewModel.cs` 1236-1248:
```csharp
private static void OnUi(Action action)
{
    var dispatcher = System.Windows.Application.Current?.Dispatcher;
    if (dispatcher is null || dispatcher.CheckAccess()) action();
    else dispatcher.Invoke(action);   // blocking Invoke + static Application.Current in a VM
}
```
v2 differs: VM never touches `Application`/`Dispatcher`, hop is non-blocking `Post`, and a test uses `ManualDispatcher`.

---

### `ViewModels/CommandGate.cs` (utility, event-driven)

**Analog:** none usable in the repo. Use research Pattern 2 (plain `RelayCommand`, `CanExecute` reads the last `QueuePhase`, `Refresh(state)` raises `NotifyCanExecuteChanged` on every made command).

**LEGACY - do not copy behaviour:** `MainViewModel.cs` 1332-1365: per-command `CanBackupRow` re-derives enablement from five unrelated flags and `AsyncRelayCommand.IsRunning`:
```csharp
private bool CanBackupRow(GameRowViewModel? row) =>
    row is not null && !row.IsBusy && !IsBulkBackupRunning && !IsBulkPreparing
    && !RefreshCommand.IsRunning && !ChangeBackupRootCommand.IsRunning && !IsChoosingBackupRoot;
```
That is the v1 failure class P-21 (enablement scattered over flags, a missed `NotifyCanExecuteChanged` leaves a menu item live). v2 has one source (queue phase) and one raise point.

---

### `ViewModels/RowListViewModel.cs`, `RowViewModel.cs` (view-model, CRUD)

**Analog (shape only):** `legacy/SavegameBunker/ViewModels/GameRowViewModel.cs`.

**Copy:** the toolkit partial-property form with private setters (lines 20-27):
```csharp
[ObservableProperty] public partial string StatusText { get; private set; }
[ObservableProperty] [NotifyPropertyChangedFor(nameof(HasNewestBackup))]
public partial DateTime? NewestBackupAt { get; private set; }
```
Raw `DateTime?` bound through `RelativeTimeConverter` plus converter-less tooltip (lines 29-47) is the same "relative, exact on hover" rule the v2 spec keeps.

**Do not copy:** `[ObservableProperty] public partial bool IsBusy { get; set; }` (line ~66) and the checked-box `IsSelected` with a public setter written by a TwoWay binding. In v2 `IsBusy` is derived from the queue by the bridge only; selection is a `GameId` set in `RowListViewModel` (wiki `ui-readonly-grid-bindings`). Also do not copy the filter debounce:

**LEGACY - do not copy:** `MainViewModel.cs` 62-65:
```csharp
private readonly System.Windows.Threading.DispatcherTimer _filterDebounce = new() { Interval = TimeSpan.FromMilliseconds(150) };
```
`DispatcherTimer` is banned and untestable in the test host. v2: `TimeProvider.CreateTimer` + `IUiDispatcher.Post`, tested with `FakeTimeProvider` (`App.Tests/RelativeTimeConverterTests.cs` 15-20 shows the FakeTimeProvider setup).

**Also do not copy:** legacy `StatusSweepCoordinator.Reset` (per-row `ScanToken`, lines ~55-65). v2 uses the queue's operation id and the bridge's one writer; late-report filtering is by `OperationId`, not a per-row counter. Do not replace the collection on a sweep (`ItemsSource = new ...`).

---

### `ViewModels/BulkSummary` (Q5 pure function, utility)

**Analog:** `src/SavegameBunker.Core/Backup/BulkRunRules.cs` (static class of pure functions with `BulkRunOutcome(Kind, Succeeded, Attempted, Names)` and a table-test friendly shape; `BackupOutcome(targets, failed)` line 67, `RestoreOutcome(...)` line 92). Reuse its counting vocabulary where it fits; new function classifies `GameOutcome` into backed up / already up to date / blocked / failed / cancelled / incomplete per research Q5. Table test in App.Tests.

---

### `ViewModels/StartupFlowViewModel.cs`, dialog VMs (view-model, request-response)

**Analog:** `App.xaml.cs` 32-74 for the order and fail-safe: composition, `ResolveCatalogPath`, `SingleInstanceGuard.TryAcquire` **before any window**, `RecordOpenCatalogAsync` not awaited, window shown, outer try/catch to `StartupErrorBox`. Phase 7 inserts VM construction between `engine` creation and `new MainWindow(...)`; the window ctor takes VMs, not `EngineServices`.

**Queued ops pattern:** bodies are `new OperationRequest(kind, async (ctx, ct) => ...)` (OperationContracts.cs 85); confirmation uses `ctx.AwaitConfirmationAsync(game, confirmCt => dialog..., ct)` (lines 165-189). Per-game restore confirm passes `RestoreAsync(request, confirm, onSwapBegin: ctx.EnterFinishing, progress, ct)` (`IRestoreEngine` lines 290-295).

**LEGACY - do not copy behaviour:** `ViewModels/BulkBackupCoordinator.cs` (298 lines, awaits dialogs inside a coordinator holding `IsBusy` flags) and `Services/DialogService.cs` 128-141 (`Dispatcher.Invoke` waits; a blocking wait on the UI thread). v2 VMs expose request/response; views show the dialog and complete a `TaskCompletionSource`.

---

### `Views/MainWindow.xaml` (component)

**Analog:** current stub `src/SavegameBunker.App/Views/MainWindow.xaml(.cs)` (empty `Window`; `MainWindow(EngineServices)` ctor, `InitializeComponent(); Title = Strings.MainWindowTitle;`). Change the base to `ui:FluentWindow`, ctor takes VMs. The `Strings.` access pattern for text is already set in `.xaml.cs` line 174-ish; XAML uses `{x:Static p:Strings.Menu_BackUp}` (research Grouped list example).

**Core XAML (copy from research, spike-proven):** `ui:ListView` + `CollectionViewSource` grouping with `IsVirtualizingWhenGrouping`, `Recycling`, `ScrollUnit=Pixel`; item container style `TargetType="{x:Type ui:ListViewItem}" BasedOn="{StaticResource {x:Type ui:ListViewItem}}"`; context menu items bind `PlacementTarget.Tag.<Command>` with `RelativeSource AncestorType=ContextMenu` and `CommandParameter="{Binding}"`. One `ui:ContentDialogHost` last under the root grid.

**LEGACY - XAML shape only, do not copy behaviour (`legacy/SavegameBunker/MainWindow.xaml`):**
- Lines 321-332: `KeyBinding` Ctrl+B/Ctrl+R with `CommandParameter="{Binding ElementName=GamesGrid, Path=CurrentItem}"` - acts on `CurrentItem`. v2: shortcuts act on the selection, the menu acts on the right-clicked row (research APP-12).
- Lines 660-690: the overflow `ContextMenu` uses code-behind `Click` handlers because bindings "silently" fail in the flyout tree. v2 uses the `PlacementTarget.Tag` pattern and a binding-check test, not click handlers.
- `ui:DataGrid` (whole grid): rejected by the UI spec; v2 is a `ListView`.
- `legacy/.../MainWindow.xaml.cs` 118-124 `MainWindow_Closing`: `e.Cancel = true` and a "close blocked" notice. v2 asks the four-case dialog, cancels the current op and awaits `Queue.Drained` bounded; "can't close yet" only while `QueuePhase.Finishing`.

---

### `Views/*Dialog*.xaml` and dialog hosting (component)

**Analog:** `legacy/SavegameBunker/Views/AboutDialog.xaml.cs` (a `FluentWindow` that owns its own dialog host because a modal child hides the parent's host) - copy that single idea for any modal child window. Code snippet to follow for dialogs: research "Dialog through the host, awaited on the UI thread" (`new ContentDialog(host){...}; await dialog.ShowAsync();`).

**LEGACY - do not copy:** `Services/DialogService.cs` queue-and-block design and its `MessageBox` use; `MessageBox` is banned outside `StartupErrorBox`.

---

### `Views/Converters/*` (utility, transform)

**Analog:** `src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs`, 295-312 as read: `[ValueConversion(...)]`, `public sealed class`, injectable `TimeProvider Clock { get; set; } = TimeProvider.System;`, null/wrong type returns `string.Empty` (not an exception), `ConvertBack` throws `NotSupportedException`. UTC kind converted to local through `Clock.LocalTimeZone`. Registered by key in `App.xaml` (`RelTime`); new keys use the `SavegameBunker` prefix so `ResourceKeyTests` covers them.

---

### `Formatting/RelativeTimeFormat.cs`, `SizeFormat.cs` (G5)

**Analog:** themselves. Keep: pure static `Describe`, strings only from `Strings.resx`, `Plural(count, singular, plural)` with `CompositeFormat.Parse` and `CultureInfo.InvariantCulture` (RelativeTimeFormat.cs 225-228), unit chosen as a number not by text (SizeFormat.cs 256-264). G5 changes thresholds and decimals to spec 12.3.

**Tests:** edit `App.Tests/SizeFormatTests.cs` (`[Theory]` + `[InlineData(bytes, expected)]`, lines 13-26) and `RelativeTimeConverterTests.cs` (fixed `FakeTimeProvider`, one `[Fact]` per boundary) in the same commit; add `[Trait("Behavior", "BHV-...")]` and update the wiki page; run `scripts/lint-wiki.ps1`.

---

### `Properties/Strings.resx` + `Strings.Designer.cs` (config)

**Analog:** existing entries, `Strings.resx` lines 20-60:
```xml
<data name="Error_PathUnresolvedVariable" xml:space="preserve">
  <value>The variable {0} cannot be resolved on this PC.</value>
  <comment>ErrorCode.PathUnresolvedVariable; {0} is the variable token, for example %DOCUMENTS%.</comment>
</data>
```
Every entry has a `<comment>` naming its use and `{n}` meaning. Add singular and plural forms for each counted sentence. `Strings.Designer.cs` is checked in and not regenerated: edit both files together (csproj lines 49-58). Each new `ErrorCode` needs `Error_<Code>` (`ResxCoverageTests`).

---

### `Themes/Tokens.xaml`, `Styles.xaml`, `App.xaml` (config)

**Analog:** `src/SavegameBunker.App/Themes/Styles.xaml` and `App.xaml` (v1 green copy; rework to the indigo token dictionary). Rules from research pitfall 5 and `ResourceKeyTests`: own keys prefixed `SavegameBunker`/`Palette`, defined with `x:Key` in an app XAML; restyle WPF-UI controls with `{x:Type ui:ListViewItem}` keys. `Icons/SavegameBunkerIcons.xaml` stays a `Resource`, not a `Page` (csproj 26-28).

---

### `App.Tests/Harness/ManualDispatcher.cs`, `FakeEngine.cs` (test util)

**Analog:** `Core.Tests/Operations/OperationQueueTests.cs` lines 14-45 - gate-based determinism, no sleeps:
```csharp
private static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
private static OperationRequest Blocked(OperationKind kind, TaskCompletionSource entered, TaskCompletionSource release) =>
    new(kind, async (_, ct) => { entered.TrySetResult(); await release.Task.WaitAsync(ct); });
```
and `RecordingObserver.cs` (records events in order, lists contract violations, `WhenStatesAsync(count)` waiter). `ManualDispatcher.Post` queues, `RunPending()` drains. Use the repo's synchronous `RecordingProgress` (linked in `App.Tests.csproj`, `Shared\RecordingProgress.cs`), never `Progress<T>`.

---

### `App.Tests/ViewModelBoundaryTests.cs` (test)

**Analog:** `tests/SavegameBunker.App.Tests/AppArchitectureTests.cs` 12-22: reflect over `typeof(AppComposition).Assembly`, assert an empty list with a message:
```csharp
Assert.True(registry.Length == 0, "App references the registry: " + string.Join(", ", registry));
```
Same shape: enumerate VM types and assert no referenced `System.Windows.*` type other than `ICommand`. One ordinary test, not a guard (tooling freeze, Q7).

---

### `App.Tests/ViewModels/*Tests.cs`, `Core.Tests` sweep test (test)

**Analog:** `OperationQueueTests.cs` (queue + `RecordingObserver`, `FakeTimeProvider _clock`, assert `observer.Violations` empty). Test-host note from CLAUDE.md: assert settled state, no `Progress<T>` snapshot. Per research APP-12 list.

---

### `App.Tests/Harness/StaHost.cs`, `BindingErrorTrace.cs`, `Views/*` (test)

**Analog:** none in repo. Use research "Binding-error capture" code (`TraceListener` on `PresentationTraceSources.DataBindingSource`, Level Warning) and Pitfall 12 (one STA thread, one `Application`, load `ThemesDictionary` and `ControlsDictionary`, `Dispatcher.Run`, window off-screen `Left=-3000`, `ShowActivated=False`). Must be an xunit v3 collection fixture. The real-click dialog test model is `docs/wiki/behaviors/ui-dialogs.md` BHV-UI-049 (line 120).

---

### `Acceptance/V2/UpgradeDrill_V2.cs` (test, file-I/O)

**Analog:** `tests/SavegameBunker.Acceptance/V2/V2Driver.cs` 14-43 (builds the engine through `EngineServices.Create` with synthetic `KnownFolderValues`, `AppLocations` under temp, `PhysicalFileOperations`, `PortablePathCanonicalizer`) and `V2/RestoreContract_V2.cs`. Fixtures: `Acceptance/Fixtures/archives/v1/plain.zip`, `renamed-by-user.zip`, `partial.zip`; catalogs in `Fixtures/catalogs/` (read `forward-slashes.json`, `comments.json` to pick). Read-only use of fixtures (README says they cannot be regenerated).

---

## Shared Patterns

### Thread hop and one writer
**Source:** `Core/Operations/OperationContracts.cs` 106-132 (observer contract) + research Pattern 1.
**Apply to:** `QueueBridge`, `RowListViewModel`, `StatusLineViewModel`, every progress sink.
Exactly one `IUiDispatcher.Post` per callback; progress sinks ignore reports whose `OperationId` is not the current operation's (no `Progress<T>`).

### Error and outcome typing
**Source:** `Core/Outcomes/OperationError.cs`, `ErrorCode.cs`; `Restore/IRestoreEngine.cs` `RestoreOutcome.Match<T>(restored, declined, stopped, failed, cancelled)` (lines 106-111).
**Apply to:** every VM that renders an outcome. Exhaustive `Match`, text only from `Strings.resx` (`Error_<Code>`), no sentence in Core or VMs.

### Mutations only through `IFileOperations`
**Source:** `Core/IO/IFileOperations.cs` (Mutating/NonMutating markers, doc lines 25-42).
**Apply to:** `SettingsStore`, `FileLog`, relocator. Reads may use read-only BCL (`File.ReadAllBytesAsync` as in `CatalogSession.CompareWithDiskAsync`) or `OpenSharedReadAsync`. Ban lists `build/BannedSymbols.*.txt`; no new entries (tooling freeze).

### Clock and timers
**Source:** `App.Tests/RelativeTimeConverterTests.cs` 15-20 (`FakeTimeProvider`), `RelativeTimeConverter.Clock`.
**Apply to:** debounce, snackbar timeout, reminder delay, MB/s, log timestamps. `TimeProvider.CreateTimer`/`GetTimestamp`/`GetElapsedTime`; `Task.Delay`, `DispatcherTimer`, `Stopwatch`, `DateTime.Now` are banned.

### Startup order and fail-safe
**Source:** `src/SavegameBunker.App/App.xaml.cs` 32-74, exit path 84-121 (bounded `WaitAsync(TimeSpan.FromSeconds(2), TimeProvider.System)`).
**Apply to:** `App.OnStartup` edits and the window `Closing` handler (same bounded-await style for `Queue.Drained`).

### Doc and file conventions
**Source:** every Core/App file read: `sealed` classes, file-scoped namespaces, XML doc comments explaining why and citing requirement ids (e.g. `CAT-05`, `OD13`), English only. Test classes `public sealed class XTests`, `[Trait("Behavior","BHV-...")]`, `Ct => TestContext.Current.CancellationToken` in Core tests.

### Wiki and behaviour entries
**Source:** `docs/wiki/behaviors/*.md` (e.g. `archive-relocation.md`, `ui-main-window.md`). A behaviour change updates its test and BHV entry in the same commit; run `pwsh -NoProfile -File scripts/lint-wiki.ps1`.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `Logging/FileLog.cs` | service | append, rotate | No log writer or rotation exists; contract only in `IFileOperations` and research Pattern 6 |
| `ViewModels/CommandGate.cs` | utility | event-driven | v1 equivalent is the anti-pattern; build from research Pattern 2 |
| `Infrastructure/WpfDispatcher.cs` | utility | event-driven | No v2 dispatcher exists; research gives `Dispatcher.InvokeAsync` shape |
| `App.Tests/Harness/StaHost.cs`, `BindingErrorTrace.cs`, STA window tests | test util | event-driven | No STA or WPF window test exists in `tests/`; use research code and spike notes |
| `ViewModels/StartupFlowViewModel.cs` ordering | view-model | event-driven | Order is new in v2 (spec 12.5); `App.xaml.cs` only covers the pre-window part |

## Metadata

**Analog search scope:** `src/SavegameBunker.Core`, `src/SavegameBunker.App`, `legacy/SavegameBunker` (ViewModels, Views, Services, MainWindow), `tests/SavegameBunker.App.Tests`, `tests/SavegameBunker.Core.Tests` (Operations, Backup, Catalog), `tests/SavegameBunker.Acceptance` (V2, Fixtures), `docs/wiki`.
**Files scanned:** about 45 read in full or by range; the rest listed through `git ls-files`.
**Tracked-source gate:** all analog paths came from `git ls-files` output; none is under a `.gsd` mirror.
**Pattern extraction date:** 2026-12-16
**Line numbers:** from this session's reads; a few ranges for large files (ArchiveRelocator 96-135, StatusEngine 169-171, `GameRowViewModel` IsBusy ~66) are approximate and should be re-checked by the executor before quoting.
