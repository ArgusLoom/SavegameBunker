# Phase 8: Remaining UI - Pattern Map

**Mapped:** 2026-12-21
**Files analyzed:** 24 new/modified
**Analogs found:** 22 / 24 (all analogs are git-tracked `src/` or `tests/` files; `legacy/` used only as behaviour source for DropFolder)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `App/ViewModels/AddGameFlow.cs` | flow | request-response (dialog, then catalog write) | `App/ViewModels/ChangeSaveFolderFlow.cs` | exact |
| `App/ViewModels/AddGameViewModel.cs` (+ `KnownGameSuggestion.cs`) | dialog content VM | event-driven (typing, live check) | `ChangeSaveFolderViewModel.cs` + `FolderChoiceViewModel.cs` | exact |
| `App/ViewModels/RemoveGameFlow.cs` | flow | request-response | `ChangeSaveFolderFlow.cs` (dialog + `CatalogChanges.ApplyAsync`) | role-match |
| `App/ViewModels/FindGamesFlow.cs` + `FindGamesViewModel.cs` + `ScanHitRowViewModel.cs` | flow + VM | batch / streaming progress | `RecoveryFlow.cs` (queued op + dialogs) and `RestoreActions.StartBulk` (queue op with progress) | role-match |
| `App/ViewModels/DeleteBackupFlow.cs` | flow | request-response, queued op | `RestoreActions.cs` (queue start) + `RecoveryFlow.cs` (journal scan) | role-match |
| `App/ViewModels/ThemeSwitcher.cs` | service | event-driven | `App/Infrastructure/ThemeTokens.cs` | role-match |
| `App/ViewModels/DropFolder.cs` | utility | transform | `legacy/SavegameBunker/Services/DropFolder.cs` (behaviour only, port) | exact (port) |
| `App/ViewModels/Phase8Flows.cs` (holder) | provider | n/a | `ShellViewModel` field wiring (lines 77-78) | partial |
| `ShellViewModel.cs` (modify: commands) | viewmodel | request-response | its own `ChangeSaveFolderCommand` (line 102) and `ChangeSaveFolder` (603-623) | exact |
| `IShellEngine.cs` / `ShellEngine.cs` (modify) | service interface | CRUD | existing members `ProbeSaveFolderAsync` (127), `ScanRecoveryAsync` (155) | exact |
| `IShellPlatform.cs` + Windows impl (add `OpenHttps`, `OpenGuide`) | platform | request-response | `OpenFolder` / `OpenInEditor` in same interface | exact |
| `Core/Operations/OperationContracts.cs` (add `OperationKind.Delete`) | model | n/a | existing `OperationKind` enum (lines 11-39) | exact |
| `Core/Scan/KnownGamesScanner.cs` (progress, last played) | service | batch | itself (`ScanAsync`, line 78) | exact |
| `Views/ShellDialog.xaml` (templates) | view | n/a | `ChangeSaveFolderViewModel` template (line 140), `FolderFieldTemplate` (16) | exact |
| `Views/MainWindow.xaml(.cs)`, `GameListView.xaml`, `DetailView.xaml`, `AboutView.xaml` | view | n/a | themselves; placeholders listed by `grep Phase8_NotAvailable` | exact |
| `App/ViewModels/AboutViewModel.cs` (modify) | viewmodel | request-response | itself (`OpenLogFolderCommand`, line 33) | exact |
| `ChangeSaveFolderFlow.cs` (modify: wiki link) | flow | request-response | itself + new `AddGameViewModel` wiki command | exact |
| `tests/.../ViewModels/AddGameFlowTests.cs` etc. (one per flow) | test | request-response | `ChangeSaveFolderFlowTests.cs` | exact |
| `tests/.../Views/*` (shortcut, scaling, theme, drop) | test | event-driven | `MenuAndShortcutTests.cs`, `WindowRig` | exact |
| `tests/.../Harness/FakeEngine.cs`, `FakePlatform.cs`, `FakeDialogs.cs` (extend) | test harness | n/a | themselves | exact |
| Core tests for ranking / scan progress | test | batch | existing KnownGamesScanner tests in Core.Tests | role-match |

No-analog: scaling test technique (`SetRootDpi`), `AutoSuggestBox` in dialog, drag overlay. See bottom.

## Pattern Assignments

### `AddGameFlow.cs`, `RemoveGameFlow.cs`, `FindGamesFlow.cs` (flow)

**Analog:** `src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs`

**Class shape and constructor** (lines 21-42): `internal sealed class`, readonly fields, `ArgumentNullException.ThrowIfNull` on every parameter, XML doc that cites SPEC section and requirement ids.
```csharp
internal sealed class ChangeSaveFolderFlow
{
    private readonly IShellEngine _engine;
    private readonly IShellPlatform _platform;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;
    private readonly CatalogChanges _changes;
    public ChangeSaveFolderFlow(IShellEngine engine, IShellPlatform platform, IShellDialogs dialogs, IUiDispatcher ui, CatalogChanges changes) { ... }
```

**Dialog + write pattern** (lines 80-105): build `FolderChoiceViewModel`, content VM, `DialogRequest` whose "use" button carries `State: choice.UseState`, show it, guard Enter on a disabled button, then write through `CatalogChanges`:
```csharp
var choice = new FolderChoiceViewModel(Check, current => PickAsync(name, current ?? currentFolder), _ui);
var content = new ChangeSaveFolderViewModel(name, currentFolder, problem, choice);
var request = new DialogRequest(
    Format(Strings.ChangeSave_Title, name), DialogSeverity.Info, [],
    [
        new DialogButton("use", Strings.FolderChoice_Use, IsDefault: true, State: choice.UseState),
        new DialogButton("cancel", Strings.Shell_Cancel, IsDismiss: true),
    ],
    Content: content);
string answer = await _dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);
if (answer != "use" || !choice.UseState.IsEnabled || !usable.TryGetValue(choice.Folder.Trim(), out string? chosen)) { return null; }
string template = _engine.ToSaveTemplate(chosen);
return await _changes.ApplyAsync(
    data => data with { Games = [.. data.Games.Select(entry => entry.Id == game.Value ? entry with { SaveDirTemplate = template } : entry)] },
    new CatalogEdit(CatalogEditKind.ChangeSaveFolder, name, 1), cancellationToken).ConfigureAwait(false);
```
- Add game: replace the `Select` with `Games = [.. data.Games, new CatalogGame(id, name, template)]`; refuse duplicate id (case-insensitive) in the flow before write (RESEARCH Pitfall 4).
- Remove from list: no `FolderChoiceViewModel`; a plain `DialogRequest` with `Cancel` as `IsDefault: true` and a `Danger`-role "Remove from list" button (`DialogButtonRole.Danger`, DialogRequest.cs line 24). Write `data with { Games = [.. data.Games.Where(g => g.Id != game.Value)] }`, edit kind `RemoveGame`.
- Find games AddGames: one `CatalogEdit(CatalogEditKind.AddGames, null, count)`; `CatalogChanges.Again` (CatalogChanges.cs lines 78-90) already words `AddGame`, `AddGames`, `RemoveGame`; no change needed there.

**Live check with generation guard** (lines 108-156, `LookAsync`): probe, map `probe.Overlap` to `ErrorCode.LayoutSaveFolderContainsBackup/InsideBackup`, `SaveFolderKind.Missing` -> `Strings.SaveFolder_Missing` (D-03: refused except from a known-game suggestion). Swallow non-cancel exceptions into `CannotCheck` with the same `#pragma warning disable CA1031` comment.

**Format helper** (lines 177-178): `string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments)`. Copy; names are arguments, never format strings.

**Gate rule:** the flow is reached only through a command (see ShellViewModel below), never by direct call.

---

### `AddGameViewModel.cs`, `KnownGameSuggestion.cs` (dialog content VM)

**Analog:** `ChangeSaveFolderViewModel.cs` (whole file, 37 lines) and `FolderChoiceViewModel.cs`

Content VM is a plain sealed class holding no wording, exposing `Choice` (a `FolderChoiceViewModel`):
```csharp
internal sealed class ChangeSaveFolderViewModel
{
    public ChangeSaveFolderViewModel(string gameName, string currentFolder, string? problem, FolderChoiceViewModel choice) { ...; Choice = choice; }
    public FolderChoiceViewModel Choice { get; }
}
```
For observable fields (name text, suggestions, id message) use the `FolderChoiceViewModel` style (CommunityToolkit partial properties):
```csharp
internal sealed partial class FolderChoiceViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Folder { get; set; } = string.Empty;
    partial void OnFolderChanged(string value) { _running?.Cancel(); int generation = ++_generation; ... Settled = Task.Run(() => CheckAsync(value, generation, source.Token)); }
```
- Reuse `Settled` (internal, `Task`) as the test sync point; late answer dropped when `generation != _generation` (lines 90-95); results marshalled with `_ui.Post(...)`.
- Id derivation: `GameId.Derive(displayName)` and `GameId.IsValid` (Core/Domain/GameId.cs).
- Wiki button: `WikiUrl.IsAllowed` before `IShellPlatform.OpenHttps`.

---

### `ShellViewModel.cs` (modify) and `Phase8Flows.cs` (holder)

**Analog:** `ShellViewModel.cs` lines 77-78, 102, 603-623.

Flow field built in ctor (do NOT add parameters to `ShellStartup`/`ShellActions`; construct here and expose through one holder):
```csharp
_changeSaveFolder = new ChangeSaveFolderFlow(engine, platform, dialogs, ui, _changes);
```
Command through the gate (O-01 and busy rules for free):
```csharp
ChangeSaveFolderCommand = Gate.MakeStart<RowViewModel>(ChangeSaveFolder, row => _catalog is { Fatal: null } && row is not null);
```
Start-method shape: read all UI-thread state before the first await, run under `ObserveAsync`, snackbar on `Saved` via `_ui.Post`:
```csharp
FlowTask = ObserveAsync(async () =>
{
    CatalogChangeResult? result = await _changeSaveFolder.RunAsync(catalog, game, name, current, problem, CancellationToken.None).ConfigureAwait(false);
    if (result is { Outcome: CatalogChangeOutcome.Saved })
    {
        _ui.Post(() => Snackbar.Show(Format(Strings.ChangeSave_Saved, name)));
    }
});
```
- Add game, Find games, Remove: `Gate.MakeStart(...)` / `Gate.MakeStart<RowViewModel>(...)` (parameterless variant at line 100: `RefreshCommand = Gate.MakeStart(Refresh)`).
- Theme entries: `Gate.MakeWindowAction<T>` is for commands that start nothing, but O-01 says a dialog blocks them: check `CommandGate` (lines 72-78); `MakeWindowAction` does not read `_dialogOpen`, so for "enabled while running, off while a dialog is open" pass `extra: _ => !Gate.IsDialogOpen` (`IsDialogOpen`, CommandGate.cs line 35).
- Drop: handler must call the Add command's `CanExecute(path)` first (RESEARCH Pitfall 1); `CommandGate.StartCommands` (line 32) is walked by an existing test proving every start command is refused during a bulk run, so a new `MakeStart` is covered for free.

---

### `DeleteBackupFlow.cs` (flow, queued op, D-02)

**Analog:** `RestoreActions.cs` line 239 (queue start) and `RecoveryFlow.cs` (journal scan, dialogs, engine ctor lines 29-40).

Queue start shape (RestoreActions.cs 239-262): `_engine.Queue.TryStart(new OperationRequest(OperationKind.X, async (context, cancellationToken) => { ... }))`; `context.SetCurrentGame(id)`; UI callbacks via `_ui.Post` guarded by `_engine.Queue.Current.Id == id`. A busy queue returns `StartResult` with `IsStarted == false`; same used in `CatalogChanges.ApplyAsync` line 101-105:
```csharp
StartResult start = _engine.Queue.TryStart(new OperationRequest(OperationKind.CatalogWrite, (_, token) => RunAsync(change, edit, done, token)));
if (!start.IsStarted) { return new CatalogChangeResult(CatalogChangeOutcome.Busy); }
```
D-05: add `Delete` to `OperationKind` (OperationContracts.cs 11-39; XML `<summary>` per member) and to `CloseFlow` handling (grep `OperationKind.Scan` in `CloseFlow.cs` before editing).

D-02 check: use `IShellEngine.ScanRecoveryAsync(ct)` (IShellEngine.cs line 155) plus `RowListViewModel.IsRestoreLocked(GameId)` (RowListViewModel.cs line 144, `internal`). Refusal is a `DialogRequest` with one default Close button. Engine delete: new `IShellEngine.DeleteArchiveAsync` forwarding to `ArchiveStore.DeleteAsync(string?, ct)` returning `Result<string>`; failure codes `ArchiveNotFound`, `ArchiveUnreadable`, `ArchiveLocked`, `Cancelled` (ArchiveStore.cs 313-341) worded via `Messages.Describe(OperationError)`; use `DialogRequest.Failure(title, error, fixText, closeText)` (DialogRequest.cs line 83).

---

### `ThemeSwitcher.cs` (session-only theme)

**Analog:** `src/SavegameBunker.App/Infrastructure/ThemeTokens.cs` (lines 20-60) and `MainWindow.xaml.cs` line 57.

Existing watcher the switcher must undo/redo:
```csharp
Loaded += (_, _) => SystemThemeWatcher.Watch(this, WindowBackdropType.Mica, updateAccents: false);
```
`ThemeTokens.Attach` already reacts to `ApplicationThemeManager.Changed`, so the switcher only calls `ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: false)` after `SystemThemeWatcher.UnWatch(window)` (RESEARCH Code Examples). Do not touch `SettingsKeeper` (D-01); test asserts `settings.json` bytes unchanged.

---

### `DropFolder.cs` (utility, transform)

**Analog (behaviour source only):** `legacy/SavegameBunker/Services/DropFolder.cs`, tracked. Port the method body unchanged into v2 namespace `SavegameBunker.App.ViewModels`; v2 conventions: `sealed`/static, file-scoped namespace, XML docs that say why, braces on every `if`.
```csharp
public static bool TrySingleExistingDirectory(string[]? paths, out string directory)
{
    directory = "";
    if (paths is not { Length: 1 }) return false;
    var path = paths[0];
    if (string.IsNullOrWhiteSpace(path)) return false;
    try { if (!Directory.Exists(path)) return false; } catch { return false; }
    directory = path; return true;
}
```
(v2 style: the bare `catch` needs the `CA1031` pragma as in ChangeSaveFolderFlow.cs 150-152.)

---

### `IShellEngine.cs`, `IShellPlatform.cs` (interface additions)

**Analog:** same files. Rule in `IShellEngine`: members are added "when a view model first calls them". Members to add: new-folder probe (shape of `ProbeSaveFolderAsync`, line 127), scan with progress, `DeleteArchiveAsync`. `IShellPlatform`: add `OpenHttps(string url)` and `OpenGuide()` returning `OpenResult` like `OpenFolder(string path)` (doc remark: path/URL passed as one argument, never a built command line, T-07-20). Update `ShellEngine` and `FakeEngine`/`FakePlatform` in the same plan.

---

### `Views/ShellDialog.xaml` (templates)

**Analog:** lines 140-170+ (`ChangeSaveFolderViewModel` template) and 16-85 (`FolderFieldTemplate`, reuse via `ContentControl Content="{Binding}" ContentTemplate="{StaticResource FolderFieldTemplate}"` line 132).
```xml
<DataTemplate DataType="{x:Type vm:ChangeSaveFolderViewModel}">
    <StackPanel>
        <TextBlock Style="{StaticResource LabelText}" Text="{x:Static p:Strings.ChangeSave_Current}" />
        <TextBlock x:Name="CurrentSaveFolder" Style="{StaticResource BodyText}" Text="{Binding CurrentFolder}" TextTrimming="CharacterEllipsis" ToolTip="{Binding CurrentFolder}" />
```
Rules: text only from `{x:Static p:Strings.Key}` or the VM; `AutomationProperties.AutomationId` on interactive controls; status uses `BandTone` DataTriggers (lines 59-62); brushes via `DynamicResource SavegameBunker*Brush`.

---

### Tests (one file per flow)

**Analog:** `tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs`

Header, helpers, and flow construction (lines 22-37):
```csharp
public sealed class ChangeSaveFolderFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static GameId Id(string id) => GameId.Create(id)!;
    private static ChangeSaveFolderFlow FlowOver(IShellEngine engine, IShellDialogs? dialogs = null, FakePlatform? platform = null)
    {
        var changes = new CatalogChanges(engine, dialogs ?? new FakeDialogs(), "C:/fake/games.json", _ => Task.CompletedTask, () => { });
        return new ChangeSaveFolderFlow(engine, platform ?? new FakePlatform(), dialogs ?? new FakeDialogs(), new InlineDispatcher(), changes);
    }
```
Test style: `[Fact]`/`[Theory]` with `[Trait("Behavior", "BHV-UI-nnn")]` on every test, long sentence-style names, `new FakeEngine(("alpha", "Alpha Quest"))`, scripted `engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(...))`, `engine.SaveProbes` call log, `FakeDialogs.Answer` to script a button, `FakeDialogs.Requests` to inspect the shown dialog. New BHV ids continue from BHV-UI-254 (re-grep first).

Window tests: `MenuAndShortcutTests.cs` lines 210-235 (Ctrl+B in list/detail/search box):
```csharp
await host.InvokeAsync(async () =>
{
    using WindowRig rig = await WindowRig.OpenAsync(Games(backedUp));
    rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
    await rig.SettleAsync();
    Press(Visuals.Get<FrameworkElement>(rig.Window, "SearchBox"), Key.B, ctrl: true);
    await UntilAsync(rig, () => backedUp.Count == expected);
```
Use for new Ctrl+R-from-search-box and after-filter tests. `WindowRig.OpenAsync(engine, settle, platform, settings, log)` (WindowRig.cs line 49). Waits use `UntilAsync`, never snapshots (thread-pool progress).

Harness extension: `FakeDialogs` (scripted `Answer`, `WhileOpen`, `Events`, sets gate open flag around each request, so flows see O-01), `FakePlatform` (add recorder lists `OpenedUrls`, `OpenedGuides` mirroring `_folders`/`OpenedFolders`, plus a settable `OpenResult` like `FolderResult`), `FakeEngine` (add scripted funcs in the style of `SaveProbe`/`BackUpResult`, plus `Events` words).

## Shared Patterns

### Dialog host and O-01
**Source:** `DialogRequest.cs` (lines 28-76) and `FakeDialogs.cs`. **Apply to:** every new dialog. Buttons: `new DialogButton(id, text, Role, IsDefault, Closes, IsDismiss, Run, State)`; exactly one default; destructive dialogs default to Cancel; `DismissId` covers Esc. No `MessageBox`, no child window.

### Commands only via `CommandGate`
**Source:** `CommandGate.cs` lines 55-99. **Apply to:** footer buttons, first-run buttons, no-match "Add game...", drop, remove, delete, find, theme, About link. Parameter type mismatch disables the command (WPF placeholder safe).

### One catalog writer path
**Source:** `CatalogChanges.cs` lines 96-120 (`ApplyAsync` + `CatalogChangeOutcome`). **Apply to:** Add, Remove, AddGames. Result handling: `Saved` -> snackbar, `Refused` -> dialog already shown by the writer, `Busy`/`Cancelled`/`Faulted` -> nothing more.

### Wording
**Source:** `Strings.resx` via `Properties.Strings`, errors through `Messages.Describe(OperationError.Of(code, arg))`. **Apply to:** all text. `ResxCoverageTests` and `ResourceKeyTests` fail a missing key. English only.

### Marshalling and observation
**Source:** `FolderChoiceViewModel.cs` lines 90-96 (`_ui.Post`, generation check) and `ShellViewModel.ObserveAsync` (used at line 615). **Apply to:** scan progress, live checks, delete refresh.

### Conventions
`internal sealed`, file-scoped namespace, XML docs explaining why with SPEC/requirement ids, `ArgumentNullException.ThrowIfNull`, BannedApiAnalyzers (no `File.Delete`, `DateTime.Now`, registry, `MessageBox`).

## No Analog Found

| File / need | Role | Data Flow | Reason |
|---|---|---|---|
| Scaling test (125/150 %, popups) | test | n/a | No test applies any scale today; `SetRootDpi` technique is an `[ASSUMED]` spike in 08-01 (RESEARCH surface 10). Nearest fit-test shape: `AboutTests` "at the smallest window in both themes". |
| `ui:AutoSuggestBox` suggestions in a dialog | view | event-driven | No `AutoSuggestBox` exists in the codebase; spike first, fallback hand-made popup (v1 `AddGameDialogViewModel` is behaviour source only). |
| Drag overlay and `AllowDrop` handlers in `MainWindow.xaml(.cs)` | view | event-driven | `MainWindow` has no drag handlers; `DragEventArgs` cannot be built in tests, so test the decision logic in the VM. |
| Known-games ranking function (Core) | service | transform | `KnownGamesCatalog.Find` is substring only; new function sits beside it, `Find` stays untouched. |

## Metadata

**Analog search scope:** `src/SavegameBunker.App/ViewModels`, `Views`, `Infrastructure`, `src/SavegameBunker.Core/{Operations,Backup,Scan}`, `tests/SavegameBunker.App.Tests/{ViewModels,Views,Harness}`, `legacy/.../Services/DropFolder.cs` (behaviour only).
**Tracked check:** `git ls-files` confirmed for IShellEngine.cs, MenuAndShortcutTests.cs, legacy DropFolder.cs; all other analogs are under tracked `src/` and `tests/` trees (no capability mirrors involved).
**Files scanned:** about 30
**Pattern extraction date:** 2026-12-21
