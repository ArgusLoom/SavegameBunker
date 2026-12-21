# Phase 8: Remaining UI - Research

**Researched:** 2026-12-21
**Domain:** WPF shell completion (WPF-UI 4.3.0 + CommunityToolkit.Mvvm 8.4.2): add game, find games, drop folder, remove from list, backup delete, theme switch, About guide link, shortcut and scaling tests
**Confidence:** MEDIUM-HIGH (code and wiki read directly; the scaling test technique and two WPF-UI behaviours are `[ASSUMED]` and need a spike)

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
- **D-01** Theme choice stays session-only, as in v1: it is not written to `settings.json`. A saved theme is a wishlist item (`.planning/WISHLIST.md`, the light-theme limitation). OD23 limits `settings.json` to window state, last catalog and `logLevel`.
- **D-02** The restore picker refuses to delete an archive while the game has an open restore journal: delete refuses and says why, nothing is deleted. Reason: the safety archive of an interrupted restore is used by recovery (`RestoreRecoveryTable`); `ArchiveStore.DeleteAsync` deletes exactly one file and checks no journals, so the rule belongs to the delete flow. Simplest safe form: the refusal covers every archive of that game, not only the one the journal names.

### Claude's Discretion
- Everything else follows v1 behaviour and `06-UI-SPEC.md`. New flows are their own classes in `App/ViewModels/` and do NOT widen `ShellStartup` (28 ctor params) or `ShellActions` (21).

### Deferred Ideas (OUT OF SCOPE)
- Saved theme choice (D-01).
- High Contrast, screen-reader support, Alt access keys.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| APP-13 | Add game (known-games type-ahead, PCGamingWiki search, drag and drop), scan and add several, restore picker with delete, change save folder, About, theme switch, "as in v1" | Per-surface sections below. Restore picker is superseded in v2 by the Backups card, so "restore picker with delete" becomes the delete button on each Backups-card row plus D-02. Remove from list is not named in APP-13 but is a Phase 8 placeholder (FI-007, UIA-010, SPEC line 610) and must be planned. |
| APP-14 | Every dialog usable at 125-150 % text scaling including menu popups; Ctrl+B / Ctrl+R act on the selection with a focused search box and after filtering, never on a stale selection | "Ctrl+B / Ctrl+R" and "Scaling" sections; gaps named; tests proposed |
</phase_requirements>

## Summary

Phase 8 turns every "Not available yet" placeholder of the v2 window into a working flow. The infrastructure is largely in place: one dialog host (`DialogRequest` + `IShellDialogs`), one catalog writer path (`CatalogChanges.ApplyAsync` with `CatalogEditKind.AddGame / AddGames / RemoveGame / ChangeSaveFolder` already defined and already worded in `CatalogChanges.Again`), a reusable folder field (`FolderChoiceViewModel`), the live folder probe (`IShellEngine.ProbeSaveFolderAsync`), and the theme token swap (`ThemeTokens`, which already reacts to `ApplicationThemeManager.Changed`). The work is mostly new view models and flows that sit on top of these, plus five engine-facing additions that do not exist yet.

What is genuinely missing, and not just UI: (1) `IShellEngine` has no member for the known-games table, the scan, an archive delete or a wiki URL; (2) `KnownGamesScanner.ScanAsync` has no progress sink and `ScanHit` has no last-played time, both of which UI-SPEC section 10 requires (G14/PA-06, ledger item "Phase 8, no test yet"); (3) `IShellPlatform` has no way to open an https URL or the guide (needed for PCGamingWiki and the user guide link); (4) the UI-SPEC type-ahead ranking (found on this PC first, prefix, article and punctuation ignored, "In your list" greying, "n of m matches") is richer than `KnownGamesCatalog.Find` (substring, earliest match, then name); (5) the delete flow needs the D-02 journal check, which `ArchiveStore.DeleteAsync` does not do.

Two items are open design questions that touch earlier owner decisions: whether Add game accepts a save folder that does not exist yet (v1 did, BHV-UI-040; v2 Change save folder refuses it, BHV-UI-203/204, a 07-11 decision listed for the owner), and how APP-14's "stale selection" relates to ticked-but-hidden games. Both are in Open Questions with a recommendation.

**Primary recommendation:** Plan nine strictly sequential plans, tracer first: 08-01 enables Add game end to end (footer button, dialog, `CatalogChanges` write, row appears, no type-ahead yet), then add layers one surface at a time, and close with a plan that rewrites the acceptance script, the deferred wiki entries, SPEC line 610 and the pitfall checklist. Each new flow is its own class built in `ShellViewModel` and exposed through a small new holder; no new constructor parameter goes on `ShellStartup` or `ShellActions`.

## Project Constraints (from CLAUDE.md)

- Exactly two shipped packages in `src/SavegameBunker.App` (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2); none in Core. No DI container, logging library, serialization library, auto-update framework. Trimming off. Build-only analyzers (`PrivateAssets="all"`) and test-only packages are allowed.
- Disk mutations only through `IFileOperations` (`PhysicalFileOperations`); BannedApiAnalyzers lists in `build/BannedSymbols.*.txt` also ban wall-clock reads (use `TimeProvider`), the registry, and `MessageBox` outside `StartupErrorBox`. The app does not touch the registry.
- Services return typed results and `ErrorCode`s with parameters, never sentences; text comes only from App `Strings.resx` (error codes through `Messages.cs`).
- `OperationQueue` is a single-slot runner; its current item is the UI state.
- The catalog file is the whole configuration; forward slashes valid; never overwrite a malformed or hand-edited catalog. v2 adds `settings.json` for machine-level preferences only (window state, last catalog, `logLevel`).
- Backup root, a game's archive folder and a save folder must not be equal, inside or contain one another (CAT-03, v2.0). Same volume is fine; no code path refuses based on volume.
- Everything written to disk is English. Classes `sealed` unless there is a reason; file-scoped namespaces; XML doc comments explain why and reference SPEC behaviour.
- A behaviour change updates its test and its `BHV` wiki entry in the same commit; every behaviour test carries `[Trait("Behavior", "BHV-...")]`; run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes.
- Tooling freeze (memory, from Phase 3): no new guards or lints; progress is passing `_V2` acceptance results. Red test first. `legacy/` is frozen. No interim previews. Start the real app on a real or empty catalog before any owner hand-off and say what is not usable.
- Test host has no `SynchronizationContext`: assert settled state with `WaitForAsync`/`UntilAsync`, not a snapshot.

## Architectural Responsibility Map

This is a desktop app, so the tiers are layers of the solution rather than web tiers.

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Known-games lookup, ranking data, wiki URL allowlist | Core (`KnownGames/`) | App view model (greying "In your list", display) | Table, matching and URL allowlist are platform-neutral and testable on Linux; "In your list" depends on the current catalog |
| Scan of known games, progress, last-played time | Core (`Scan/KnownGamesScanner`) | App `FindGamesFlow` (queue, dialogs) | Disk walking belongs in the engine; the dialog only shows hits |
| Catalog write (add, add several, remove) | Core `CatalogSession` through App `CatalogChanges` | App flows build the edit | One writer path already refuses changed-outside, damaged, read-only, overlap |
| Archive delete | Core `ArchiveStore.DeleteAsync` | App `DeleteBackupFlow` owns D-02 | Core deletes one file by design; the journal rule is a UI-flow rule per D-02 |
| Open-journal check for D-02 | App flow, asking `IShellEngine.ScanRecoveryAsync` | App `RowListViewModel.IsRestoreLocked` (session cache) | Disk truth first, session lock as a fast negative check |
| Open https URL / user guide | App `IShellPlatform` implementation (Windows) | Core `WikiUrl.IsAllowed` | Process start is Windows-only; allowlist is Core |
| Drag and drop of a folder | App view (code-behind of `MainWindow`) | App view model decides what a drop means | WPF drag events are view API; the "exactly one existing directory" rule is plain logic |
| Theme switch for the session | App (`ThemeTokens`, `MainWindow` watcher) | none | Pure presentation; D-01 keeps it out of `settings.json` |
| Dialog content | App view models + `Strings.resx` + DataTemplates in `ShellDialog.xaml` | none | All dialogs are `DialogRequest`s in the one `DialogHost` |
| Shortcut and scaling behaviour | App views + tests | none | Window-level `InputBindings`; popups are separate visual trees |

## Standard Stack

No new packages. Phase 8 uses what is already referenced.

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF-UI | 4.3.0 | `ui:FluentWindow`, `ui:ContentDialog` via the one `ui:ContentDialogHost`, `ui:Button`, `ui:InfoBar`, `ui:AutoSuggestBox` (named in UI-SPEC section 13 for the Add game suggestions), `ApplicationThemeManager`, `SystemThemeWatcher` | The project's only UI library `[VERIFIED: src/SavegameBunker.App/SavegameBunker.App.csproj, PackageReference Include="WPF-UI" Version="4.3.0"]` |
| CommunityToolkit.Mvvm | 8.4.2 | `ObservableObject`, source-generated properties and commands | The project's only MVVM library `[VERIFIED: src/SavegameBunker.App/SavegameBunker.App.csproj, PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2"]` |

### Supporting
None to add. Test-only packages already exist (xUnit v3 `xunit.v3.mtp-off` 4.0.4, Microsoft.NET.Test.Sdk 18.12.0 `[CITED: .planning/phases/07-app-shell/07-VALIDATION.md]`).

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `ui:AutoSuggestBox` for type-ahead | A `TextBox` plus a hand-made `Popup` list | v1 built the popup by hand (Next/Previous/Commit/Dismiss commands). UI-SPEC section 13 names `AutoSuggestBox`, and section 14 says its popup behaviour at the dialog edge is "to verify in the build". Decide in the type-ahead plan after a one-test spike; fall back to the hand-made popup only if the spike shows the popup is clipped by the `ContentDialog`. |

**Installation:** none.

**Version verification:** not applicable, nothing is installed. The WPF-UI XML documentation of the installed 4.3.0 package was read for `ApplicationThemeManager.Apply(ApplicationTheme, WindowBackdropType, bool updateAccent)`, `SystemThemeWatcher.Watch(Window, WindowBackdropType, bool updateAccents)` and `SystemThemeWatcher.UnWatch(Window)` `[VERIFIED: ~/.nuget/packages/wpf-ui/4.3.0/lib/net10.0-windows7.0/Wpf.Ui.xml lines 245-252 and 490-500]`.

## Package Legitimacy Audit

No external package is installed or added in this phase.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| (none) | - | - | - | - | - | No install |

**Packages removed due to [SLOP] verdict:** none
**Packages flagged as suspicious [SUS]:** none

## Architecture Patterns

### System Architecture Diagram

```
 entry points                          flows (new classes, App/ViewModels)                 engine / Core
 ------------                          -----------------------------------                 -------------
 footer "Add game", first-run Add,     AddGameFlow
 no-match "Add game...", Drop  ------>   AddGameViewModel (name, suggestions,        --->  KnownGamesCatalog (Find/rank)
 (MainWindow code-behind)                 FolderChoiceViewModel, wiki button)       --->  IShellEngine.ProbeNewFolderAsync (new)
                                          DialogRequest buttons "add" / "cancel"    --->  WikiUrl.IsAllowed / ForGame
                                                    |
                                                    v
                                          CatalogChanges.ApplyAsync(AddGame) ------>  Queue op CatalogWrite -> CatalogSession
                                                                                          (changed-outside, damaged, read-only, overlap refusals)
 footer "Find games", first-run Find ->  FindGamesFlow
                                          Queue op Scan (progress) ----------------->  KnownGamesScanner.ScanAsync(+progress, +last played)
                                          scanning dialog -> results dialog / nothing dialog
                                                    |  "Add n games"
                                                    v
                                          CatalogChanges.ApplyAsync(AddGames) ------>  CatalogSession

 game menu "Remove from list..." ------>  RemoveGameFlow (default Cancel) ----------->  CatalogChanges.ApplyAsync(RemoveGame)
 Backups-card delete icon ------------->  DeleteBackupFlow
                                          1 D-02 check: row lock set + fresh ScanRecoveryAsync --> refuse + say why, or
                                          2 confirm dialog (default Cancel) -------->  IShellEngine.DeleteArchiveAsync (new) -> ArchiveStore.DeleteAsync
                                          3 refresh Backups card + status check of the game
 Settings > Theme (3 entries) --------->  ThemeSwitcher (session only) ------------->  ApplicationThemeManager.Apply / SystemThemeWatcher Watch|UnWatch
 About > user guide link --------------->  AboutViewModel + HelpPath ---------------->  IShellPlatform.OpenGuide / OpenHttps (new)
 Ctrl+B / Ctrl+R ---------------------->  FluentWindow.InputBindings -> ShellActions.BackUpSelected / RestoreSelected (exists)
```

### Recommended Project Structure
```
src/SavegameBunker.App/
  ViewModels/
    AddGameFlow.cs, AddGameViewModel.cs, KnownGameSuggestion.cs   # new
    FindGamesFlow.cs, FindGamesViewModel.cs, ScanHitRowViewModel.cs # new
    RemoveGameFlow.cs                                              # new
    DeleteBackupFlow.cs                                            # new (D-02 lives here)
    ThemeSwitcher.cs                                               # new (session only)
    DropFolder.cs                                                  # port of legacy DropFolder.TrySingleExistingDirectory
    Phase8Flows.cs (name free)                                     # one small holder so ShellViewModel exposes the commands without ShellStartup/ShellActions growing
  Views/
    ShellDialog.xaml                                               # add DataTemplates for the new view models (same pattern as ChangeSaveFolderViewModel)
    MainWindow.xaml(.cs)                                           # enable placeholders, AllowDrop + drop overlay
    DetailView.xaml                                                # delete icon button per Backups-card row
    AboutView.xaml                                                 # user-guide link
tests/SavegameBunker.App.Tests/ViewModels|Views/                   # one test file per flow, as Phase 7
```

### Pattern 1: A flow is its own class that returns a dialog answer
**What:** `ChangeSaveFolderFlow.RunAsync(...)` builds a `FolderChoiceViewModel`, a content view model, a `DialogRequest` with buttons whose `State` is `choice.UseState`, shows it through `IShellDialogs.ShowAsync`, and on "use" calls `_changes.ApplyAsync(..., new CatalogEdit(CatalogEditKind.ChangeSaveFolder, name, 1))`. Copy this shape for Add game, Remove from list and the Find-games results dialog. `[VERIFIED: src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs, read this session]`
**When to use:** every Phase 8 dialog. A `DataTemplate` keyed on the content view model type in `Views/ShellDialog.xaml` renders it (existing templates: `AboutViewModel`, `RecoveryDialogViewModel`, `FolderChoiceViewModel`, `ChangeSaveFolderViewModel`, `CopyProgressViewModel`, `CopyOfferViewModel`).

### Pattern 2: Commands only through `CommandGate`
**What:** every new command is `Gate.MakeStart<T>(...)` (starts something, disabled while a queue operation runs or a dialog is open) or `Gate.MakeWindowAction(...)`. `ChangeSaveFolderCommand = Gate.MakeStart<RowViewModel>(ChangeSaveFolder, row => _catalog is { Fatal: null } && row is not null)` is the model. This gives UI-SPEC section 12.2 enablement and O-01 (nothing starts while a dialog is open) for free. `[VERIFIED: src/SavegameBunker.App/ViewModels/ShellViewModel.cs, read this session]`

### Pattern 3: Catalog change = pure function over `CatalogData`
**What:** `CatalogChanges.ApplyAsync(Func<CatalogData, CatalogData> change, CatalogEdit edit)` runs the change inside a `CatalogWrite` queue operation; the session refuses a changed-outside file, damaged entries, read-only files and overlap on an added or changed game (CAT-03). Add game builds `data with { Games = [.. data.Games, new CatalogGame(id, name, template)] }` and must itself refuse a duplicate id, because the session does not (see Pitfall 4). `[VERIFIED: src/SavegameBunker.App/ViewModels/CatalogChanges.cs, src/SavegameBunker.Core/Catalog/CatalogSession.cs, read this session]`

### Anti-Patterns to Avoid
- **Widening `ShellStartup` / `ShellActions`:** their constructors are at 28 and 21 parameters (interim review 2026-12-21, `.planning/STATE.md`). New flows are constructed in `ShellViewModel` and reached through one new small holder class.
- **A new `MessageBox` or modal child window:** forbidden by the ban list and by O-01; the gate flag only covers the one `DialogHost`. The `DialogHost` source says so itself: "A window that is itself modal (a child window) would not be covered by this flag; no flow of this plan opens one." `[VERIFIED: src/SavegameBunker.App/Views/DialogHost.cs, read this session]`
- **Sentences in code:** every new text is a `Strings.resx` key, errors go through `Messages.cs`. `ResxCoverageTests` and `ResourceKeyTests` fail a missing key.
- **Reading the registry for installed games:** the scan reads folders from templates only (CLAUDE.md hard constraint).

## Per-Surface Findings

### 1. Add game (BHV-UI-037 to 043, FI-013, FI-014, UIA-036, UIA-037)

**v1 behaviour to keep** `[VERIFIED: legacy/SavegameBunker/ViewModels/AddGameDialogViewModel.cs, read this session; docs/wiki/behaviors/ui-dialogs.md]`:
- Id derived from the name; the table's stored id when a suggestion is applied; unusable name and similar-name messages; Add disabled while name, id or folder is blank or a message shows (BHV-UI-039).
- Live folder check with file count and size (BHV-UI-040); Browse (BHV-UI-041).
- PCGamingWiki button (BHV-UI-043): disabled while the name is blank, tooltip "Find game on PCGamingWiki"; an exact table match fills the form and replaces a typed folder, no browser; otherwise opens the wiki search; any non-PCGamingWiki URL is refused; no message.
- The note field and the shared-folder note are gone (BHV-UI-042 dropped by owner 2026-12-10; UI-SPEC section 12.9).

**v2 already has:** `FolderChoiceViewModel` (folder text, Browse command, generation-guarded live check, `UseState`), `IShellEngine.ProbeSaveFolderAsync`, `CatalogChanges` with `CatalogEditKind.AddGame`, `GameId.Derive(displayName)` and `GameId.IsValid` `[VERIFIED: src/SavegameBunker.Core/Domain/GameId.cs lines 35-90]`, `KnownGamesCatalog.Find(query, max)` and `FindExact(query)`, `WikiUrl.ForGame` and `WikiUrl.IsAllowed`, `IShellEngine.ToSaveTemplate`, strings `Edit_Again_AddGame`, `Shell_AddGame`, `List_AddGameEllipsis`, `FirstRun_*`, `FolderChoice_*`.

**Missing:**
- `IShellEngine` members for known-games lookup (or call the static `KnownGamesCatalog` directly from the view model, which is acceptable because it is pure Core; the fake engine then needs nothing) and a probe for a folder that is not yet a game. `ProbeSaveFolderAsync` takes a `GameId` for the overlap check; a new game is not in the catalog, so a variant that takes the candidate folder and "no game" (overlap against backup root and every existing save folder and archive folder) is needed.
- UI-SPEC section 10 ranking: found on this PC first, then prefix, leading articles and punctuation ignored, aliases with "also known as", games already in the list greyed with "In your list", at most 6-8 rows, "n of m matches - keep typing to narrow it down", second line resolved path and whether it exists. `KnownGamesCatalog.Find` only does case-insensitive substring ordered by earliest match then name. Add a Core ranking function (portable, testable on Linux) and keep `Find` untouched for v1 and the acceptance contract.
- Zero-match popup row: "No known game matches. You can still add it by choosing its save folder." (UI-SPEC section 10, UI Considerations).
- Entry points: footer `AddGameButton`, first-run `FirstRunAddButton`, no-match `Add game...` in `GameListView.xaml`, and the drop (surface 3). All four currently carry `Phase8_NotAvailable`.
- A PCGamingWiki link in Change save folder (UI-SPEC section 9 table) that Phase 7 left unowned.

**Risks / pitfalls:**
- Duplicate id: `CatalogSession.SaveCoreAsync` does not refuse a duplicate id (a duplicate is a parse-time problem only). The flow must compare ids case-insensitively against `CatalogData.Games` before writing, as v1 `Revalidate` did.
- Folder that does not exist: see Open Question 1.
- `AutoSuggestBox` popup inside a `ContentDialog` may be clipped or steal Esc/Enter. Spike first (UI-SPEC section 14).
- Applying a known game must not overwrite a folder the user typed while typing (v1 `TryApplyExactKnownGame(whileTyping)` rule); only the wiki button always applies.
- The probe races with typing; reuse the generation guard from `FolderChoiceViewModel`.

**Tests that prove it:** `AddGameFlowTests` (red first: dialog opens from the footer, Add disabled until valid, write goes through `CatalogChanges`, row appears and is selected, duplicate id refused, overlap refused, changed-outside refused with the "Please ... again" wording), `KnownGamesRankingTests` (Core.Tests, portable), `AddGameSuggestionsTests` (popup count, "n of m", "In your list" greyed, zero-match row), `WikiButtonTests` (exact match fills, otherwise `OpenHttps` with an allowed URL, disallowed URL refused), `MainWindowBindingTests` update (the BHV-UI-142 test `The_Phase_8_entry_points_are_visible_disabled_and_say_not_available_yet_and_a_dropped_folder_is_refused` is rewritten as entry points are enabled; do it per plan, not at the end).

### 2. Find games / scan (BHV-UI-044 to 046, FI-017, UIA-040 to 043)

**v1 behaviour to keep** `[VERIFIED: legacy/SavegameBunker/ViewModels/ScanWindowViewModel.cs, read this session; docs/wiki/behaviors/ui-dialogs.md]`: header text for 0, 1, many hits; Select all / Select none; the add label with a count; shared-skipped games shown with a details toggle; "already known" count; a hit whose id was taken meanwhile is handled (BHV-UI-046).

**UI-SPEC target** (section 9 and 10): scanning dialog "n of m known games checked - k found so far", current game, Cancel; results dialog "n games with save data found", all ticked, most recently played first, row = tick, monogram, name, "played ... - size - ...\path", **Add n games** and Cancel, collapsed rows "Already in your list n" and "Left out n"; nothing found: "No new games found", how many were checked, "Add a game manually..." and Close (default).

**v2 already has:** `KnownGamesScanner.ScanAsync(IReadOnlyList<KnownGame> table, IReadOnlyList<CatalogGame> catalog, CancellationToken)` returning `ScanResult(Hits, SkippedSharedIds, SkippedAlreadyKnown)`, `ScanHit(GameId, DisplayName, ResolvedPath, FileCount, TotalBytes)`, `OperationKind.Scan`, `CatalogEditKind.AddGames`, `CloseFlow` treating `Scan` like a background operation. `[VERIFIED: src/SavegameBunker.Core/Scan/KnownGamesScanner.cs and src/SavegameBunker.Core/Operations/OperationContracts.cs, read this session]`

Verbatim from `OperationKind`: `/// <summary>A scan for installed games.</summary> Scan,`

**Missing (Core):**
- A progress sink on `ScanAsync` (checked n of m, current game name, hits so far).
- A last-played time on `ScanHit` (UI-SPEC ledger G14/PA-06; "needs administrator rights" reason is dropped). The walk already produces `FileEntry(RelativePath, Length, LastWriteUtc, Sha256Hex)` in `Backup/Snapshot.cs`, so the maximum `LastWriteUtc` is available without a second walk `[VERIFIED: summary of Snapshot.cs read earlier; confirm line numbers when planning]`.
- Names for "Already in your list" (today only a count, `SkippedAlreadyKnown`) if the collapsed row is to list them. Decide: UI-SPEC says a collapsed row with a count, expandable; names require a result change. Smallest option: count only plus names of left-out shared games (already `SkippedSharedIds`).
- Blast radius: `tests/SavegameBunker.Acceptance/Driver/IScanDriver.cs` and `tests/SavegameBunker.Acceptance/V2/V2Driver.Scan.cs` call `_engine.Scanner.ScanAsync(table, catalog, CancellationToken.None)` and build `ScanHitData(string GameId, string ResolvedPath, int FileCount, long TotalBytes)`; `docs/wiki/behaviors/known-games-scan.md` holds BHV-SCAN-001 to 022 and 101 to 105. Keep the existing three-argument overload (add an optional parameter, default null) so the acceptance contract and V1 driver stay unchanged, and add new BHV-SCAN entries for progress and last-played.

**Missing (App):** `IShellEngine` scan member, `FindGamesFlow`, `FindGamesViewModel`, row view model, results/scanning/nothing templates, queue integration. The scan is a user operation of kind `Scan`; note `CommandGate` and `CloseFlow` treat `Scan` like `StatusSweep` in `CloseFlow` (a scan never asks "Stop ... and close?"). Decide whether the footer buttons are disabled while a scan runs (UI-SPEC section 12.2: Add game and Find games are disabled while something runs; a scan counts).

**Risks:** progress callbacks arrive on the thread pool, so marshal through `IUiDispatcher` and assert settled state with `UntilAsync` (ui-progress-on-the-thread-pool pitfall, BHV-UI-232 to 234); scan results go stale if the catalog changed in between, so `AddGames` must re-check ids and the changed-outside refusal; scan parallelism is 4 in Core, unchanged.

**Tests:** Core.Tests for progress and last-played (new BHV-SCAN ids), `FindGamesFlowTests` (cancel leaves the catalog untouched, hits ticked and ordered by last played, Select all/none, Add n games writes one `AddGames` edit, nothing-found dialog, id taken meanwhile), `Views` test that renders the results dialog at the smallest window in both themes, and the V2 acceptance run must stay at 354 of 357.

### 3. Drop a folder onto the window (BHV-UI-029, FI-015, UIA-039)

**v1 behaviour:** exactly one existing directory is accepted; anything else is refused; a 3 px accent border shows on drag-over; `DropFolder.TrySingleExistingDirectory(string[]? paths, out string)` never throws `[VERIFIED: legacy/SavegameBunker/Services/DropFolder.cs, read this session]`.

**UI-SPEC target** (section 5): window tint with a dashed accent border and a card "Drop to add this save folder as a game" showing the path; the drop opens Add a game with the folder filled in.

**v2 has:** nothing. `MainWindow.xaml` has no `AllowDrop`, `DragOver` or `Drop`. The existing test `The_Phase_8_entry_points_are_visible_disabled_and_say_not_available_yet_and_a_dropped_folder_is_refused` (BHV-UI-142) names the dropped-folder refusal.

**Plan:** port `DropFolder` into `App/ViewModels/DropFolder.cs` (plain logic, testable without WPF); handle `DragEnter/DragOver/DragLeave/Drop` in `MainWindow.xaml.cs` (view code may use WPF); the overlay is a named element in `MainWindow.xaml`; a drop calls the Add game command with the folder as parameter. The drop must be ignored (no overlay, `DragDropEffects.None`) while something runs or a dialog is open (O-01, section 12.2).

**Risks:** a drag from an elevated Explorer to a non-elevated app is silently refused by Windows (not testable here; mention in the acceptance script); `DragEventArgs` cannot be constructed freely in tests, so test the decision logic (`DropFolder`, "is dropping allowed") in a view model and verify the overlay with the raised routed event only if the harness can build `DragEventArgs` (WPF has no public constructor; use a thin interface on the view model and test that, then check the visual state through a property). Mark the real drag as manual-only in UIA-039.

### 4. Remove from list (BHV-UI-008, FI-007, UIA-010)

Not named in APP-13's text, but `MainWindow.xaml` GameMenu has `Remove from list...` disabled with `Phase8_NotAvailable`, SPEC line 610 lists it, and UIA-010 is marked Phase 8. Plan it.

**v1:** "Remove {0} from the list? Saves and backups stay on disk." **UI-SPEC section 9:** buttons "Remove from list" and "Cancel" (default Cancel); nothing is deleted and the dialog says where saves and backups stay. **v2 has:** `CatalogEditKind.RemoveGame`, `Edit_Again_RemoveGame`, the successor-selection rule (BHV-UI-123: next game of the same group, else previous, else nobody; `RowListViewModel.Remove` implements it `[VERIFIED: src/SavegameBunker.App/ViewModels/RowListViewModel.cs lines 631-659]`).

**Pitfalls:** an open restore journal of the removed game (`RowListViewModel` keeps a restore-lock set "for games with no row", so a removed game with an open journal stays locked and is still found by recovery at the next start; check that Remove does not delete anything on disk); a running operation on that game; removing the last game returns to the first-run panel.

**Tests:** `RemoveGameFlowTests` (default is Cancel, nothing written on Cancel, catalog edit and selection on Remove, no file under the backup folder is touched).

### 5. Restore picker and delete one backup (BHV-UI-048, 049, 233; FI-004; UIA-035; D-02)

**The picker window does not exist in v2.** BHV-UI-048 is "superseded": the Backups card in the detail pane lists each backup with a **Restore...** button (`RestoreBackupCommand`, `BackupRestoreButton`). `DetailView.xaml` rows (about lines 344-401) hold only the Restore button and no delete button. What Phase 8 adds is the **delete icon button per Backups-card row** (UI-SPEC section 6) and the confirmation dialog (section 9): "Delete the backup from <date>?", size/game/folder, "It can't be undone", **Delete backup** (danger) and **Cancel** (default).

**v1 behaviour to keep** (BHV-UI-049): text "Delete this archive permanently?..." became the v2 text above; failures ArchiveNotFound and a locked archive are reported; while a delete is pending every delete and Restore button is disabled; the list refreshes after.

**v2 has:** `ArchiveStore.DeleteAsync(string? archivePath, ct)` returning `Result<string>`: `ArchiveNotFound` for missing, non-`.zip` or a folder; `ArchiveUnreadable` (UnauthorizedAccess); `ArchiveLocked` (IOException); `Cancelled`; it deletes through `_files.DeleteFileAsync` and checks no journal `[VERIFIED: src/SavegameBunker.Core/Backup/ArchiveStore.cs lines 313-341]`. It is exposed as `EngineServices.Archives` but is **not in `IShellEngine`** (members are added "when a view model first calls them").

**D-02 design (recommended):**
1. `DeleteBackupFlow` first asks whether the game's restore is locked. Fast path: `RowListViewModel.IsRestoreLocked(GameId)` (session set; also covers games without a row `[VERIFIED: RowListViewModel.cs lines 120-365, read this session]`).
2. Then a **fresh disk check** through `IShellEngine.ScanRecoveryAsync` (already exposed by `ShellEngine`): any `JournalEntry` whose `Plan.Game` equals the game refuses the delete for **every** archive of that game (D-02's "simplest safe form"). The scan omits restores that are active in this process, so also refuse while the queue runs a `Restore`/`BulkRestore`/`Recovery` of that game (the gate already disables the button while something runs).
3. Fail closed: if `RecoveryScan.Readable` is false or an entry is `Unreadable` and cannot be attributed to a game, refuse and say the journals could not be read. This is a recommendation (A3 in the Assumptions Log); D-02 does not say.
4. The refusal is a normal `DialogRequest` with a `Strings.resx` text that names the cause and the fix (finish or roll back the interrupted restore, which the app offers at start). It writes nothing and the dialog default is its only button.
5. After a delete, refresh the `DetailViewModel` listing off the UI thread (BHV-UI-130) and re-check the game's status, because deleting the newest archive changes "Backed up" and the Ctrl+R target. Use a queued operation so nothing else starts meanwhile; there is no `Delete` kind in `OperationKind`, and adding one is a Core change (see Open Question 3). The smallest option that keeps "one runner is UI state" honest is `OperationKind.CatalogWrite`-like reuse, which would mislabel the log and `CloseFlow`; prefer adding a dedicated kind only if the plan owner accepts the Core change.

**Pitfall-file closure:** `docs/wiki/pitfalls/ui-dialog-thread-marshalling.md` line 3 of its checklist ("modal window with own dialog host and a real click") was deferred on 2026-12-16 to Phase 8 "which builds the restore picker as a modal child window". There is no picker window, so close the item as **dismissed with reason** (all dialogs are `ContentDialog`s in the one `DialogHost`; no flow opens a modal child window), dated, and give the delete dialog a real-click test in the style of `DialogHostTests`. Update BHV-UI-049/233 `verified_by`.

**Tests:** `DeleteBackupFlowTests` (Cancel default, nothing deleted on Cancel, delete removes exactly one file, refusal with an open journal for any archive of that game with the file still present, unreadable journals folder refuses, locked/not-found failures worded, listing refreshed, Restore buttons disabled while pending), a Core test if a `Delete` kind is added, and a `DetailView` binding test for the new button's `AutomationId` and tooltip.

### 6. Change save folder remainder (BHV-UI-047, 203, 204; APP-07)

Done in Phase 7 except the **PCGamingWiki link** of the dialog (UI-SPEC section 9 table). Add it to `ChangeSaveFolderFlow`/`ChangeSaveFolderViewModel` once the wiki command from surface 1 exists, reusing the same `OpenWiki` logic and `IShellPlatform.OpenHttps`. Note the existing behaviour: a folder that does not exist is refused (`SaveFolder_Missing`, kind `Invalid`). `[VERIFIED: ChangeSaveFolderFlow.cs read this session]`

### 7. About remainder (BHV-UI-051, 052, 226; UIA-049)

**Missing:** the **user guide link** ("Open the user guide"): offline guide beside the exe in the Windows UI language, else the online guide; the message when neither can be opened is shown inside About. `Platform/HelpPath.cs` already resolves the offline `index.html` or the online URL (`FallbackLanguage = "en"`, only `en` or `de` ever reaches a path or URL) `[VERIFIED: src/SavegameBunker.App/Platform/HelpPath.cs lines 1-30]`. `AboutViewModel(string? version, string? buildDate, Action openLogFolder)` has no guide member, and `IShellPlatform` has no "open guide or https" member. Add `OpenGuide` to `IShellPlatform` and the fake (`FakePlatform`). BHV-UI-226 says the link is not shown until Phase 8, so its test (`AboutTests.About_shows_the_icon_at_88_the_texts_and_the_link_and_fits_the_smallest_window_in_both_themes`) is extended, not replaced.

**Tests:** `AboutTests` for the link text, the command calling the platform with the right target (offline vs online), failure text in the dialog, and still no binding errors.

### 8. Theme switch, session only (BHV-UI-030, FI-022, UIA-053; D-01)

**Behaviour:** Settings menu has Follow Windows (default), Light, Dark; the choice lives for the session only; it is not written to `settings.json`. **Present state:** the three `MenuItem`s plus the `Menu_Theme` caption are disabled with `Phase8_NotAvailable`, no `Command`. `ThemeTokens` already swaps `Tokens.Light/Dark.xaml` when `ApplicationThemeManager.Changed` fires and re-applies the indigo accent for all four shades `[VERIFIED: Infrastructure/ThemeTokens.cs read this session]`. `MainWindow` calls `SystemThemeWatcher.Watch(this, WindowBackdropType.Mica, updateAccents: false)` on Loaded.

**Design:** a `ThemeSwitcher` with a three-state choice. Light/Dark: `SystemThemeWatcher.UnWatch(window)` then `ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: false)`. Follow Windows: `SystemThemeWatcher.Watch(window, WindowBackdropType.Mica, updateAccents: false)` again, which applies the system theme immediately. The signatures are in the installed package documentation `[VERIFIED: Wpf.Ui.xml lines 245-252, 490-500]`; the **behaviour** (that `UnWatch` really stops Windows changes from overriding a session choice, and that `Watch` re-applies at once) is `[ASSUMED]` and needs one test on the real window.

**Menu state:** the three entries are mutually exclusive checkable items bound to the switcher (checked mark = current choice); they are enabled even while something runs (a theme change starts nothing), but not while a dialog is open (O-01 covers "no menu command of the window").

**Tests:** `ThemeSwitchTests` (choosing Dark applies `ApplicationTheme.Dark` and the `ThemeTokens` dictionary swaps; Follow Windows watches again; **`settings.json` is byte-identical before and after**, with the `SettingsKeeper` rig; no binding errors in both themes), update `ThemeTokensTests`, rewrite `AboutTests.The_Settings_menu_holds_every_entry_of_the_spec_and_only_the_theme_is_off` (BHV-UI-225) because the theme entries are no longer off. Wishlist: add the saved-theme item if it is not there yet (`.planning/WISHLIST.md`, read before editing).

### 9. Ctrl+B and Ctrl+R (APP-14, P-21, BHV-UI-144 to 146, UIA-065/066)

**What exists:** `FluentWindow.InputBindings` bind Ctrl+B to `BackUpCommand` and Ctrl+R to `RestoreCommand`; both read `Rows.SelectedRow` / `SelectedGameId` at execution time (`ShellActions.BackUpSelected` uses `_rows.SelectedGameId`, `RestoreSelected` uses `_rows.SelectedRow`) `[VERIFIED: src/SavegameBunker.App/ViewModels/ShellActions.cs lines 103-109 and 198-204]`. `RowListViewModel.SelectedRow` returns the row only when it is still in `Rows` `[VERIFIED: RowListViewModel.cs lines 114-119]`, and `ApplyFilter` sets `SelectedGameId = null` when the selected game is filtered out `[VERIFIED: RowListViewModel.cs lines 661-674]`. So the stale-selection case is already handled in code for Restore; but **Back up** reads `SelectedGameId` and so relies on `ApplyFilter` having cleared it.

**Existing tests:** `MenuAndShortcutTests.Ctrl_B_works_with_the_focus_in_the_list_the_detail_pane_and_the_search_box` (BHV-UI-145) covers Ctrl+B in the list, the detail pane and the search box, and no Ctrl means no start `[VERIFIED: tests/SavegameBunker.App.Tests/Views/MenuAndShortcutTests.cs lines 210-235]`. `RestoreWindowTests` has a `CtrlR(target)` helper and Ctrl+R tests with the focus on `GameList` only.

**Gaps = the APP-14 work:**
1. Ctrl+R with the focus in the **search box** and in the detail pane (no test).
2. Ctrl+B and Ctrl+R **after filtering**, with the previously selected game now hidden: nothing must start; with the selected game still visible, it must act on that game (no test).
3. Search text changed while a game is ticked in a multi-select: ticked hidden games stay part of the selection (BHV-UI-124/232, `SetSelection` comment: "a hidden ticked game keeps its tick"). Then Ctrl+B means "back up selected" for multi (`BackUpSelectedGames`) or the single focused game. Define "stale" precisely before writing the tests (Open Question 2). Recommended definition: a shortcut acts on `SelectedGameId` only when its row is visible; a ticked-but-hidden set never starts through a keyboard shortcut (the keyboard shortcut does not act on rows the user cannot see), and the pane's "Back up selected" button keeps acting on the ticks as BHV-UI-124 says.
4. Does the search `TextBox` consume Ctrl+B or Ctrl+R? BHV-UI-145 already proves Ctrl+B works from the search box; Ctrl+R needs its own proof (some text boxes treat Ctrl+R as "right-to-left", a WPF `EditingCommands.AlignRight` is Ctrl+R in `TextBox` rich text editing only when `AcceptsReturn`/rich; verify `[ASSUMED]`).
5. Shortcuts are blocked behind an open dialog (O-01, BHV-UI-235 already tested) and UIA-065 asks for Ctrl+B/R behind a dialog; reuse that test shape.

**Tests (red first):** add to `MenuAndShortcutTests`: `Ctrl_R_works_from_the_search_box_...`, `Ctrl_B_after_a_filter_that_hides_the_selected_game_starts_nothing`, `Ctrl_R_after_...`, `Ctrl_B_and_Ctrl_R_act_on_the_visible_selected_game_after_a_filter_that_keeps_it`. Use `Press(element, Key.B, ctrl: true)` helper already in the file.

### 10. Scaling at 125-150 % (APP-14, BHV-UI-031, FI-043, UIA-051, P-21)

**Facts:** the only existing size checks render dialogs "at the smallest window" (`MinWidth`/`MinHeight`, 1000x500 per Phase 7 notes) in both themes and assert the dialog and its buttons stay inside the window (`AboutTests`, BHV-UI-226/227, lines 195-266). No test applies any scale factor. The v2 App project has **no** `app.manifest` (`ls src/SavegameBunker.App/*.manifest` found none), so WPF runs system-DPI aware by default; v1 had a manifest declaring asInvoker and Windows 10/11 support only `[VERIFIED: legacy/SavegameBunker/app.manifest]`.

**What APP-14 means in practice:** every dialog and every popup (context menus `GameMenu`, Settings menu, the new suggestion popup, tooltips are not in scope) must remain usable: buttons visible and reachable, no text cut off, at 125 % and 150 %. P-21: popups are separate visual trees and do not inherit a window-level layout transform, so a test that only scales the window root proves nothing about popups.

**Recommended test technique (needs a one-test spike in the tracer plan, `[ASSUMED]`):** `VisualTreeHelper.SetRootDpi(window, new DpiScale(1.25, 1.25))` and `(1.5, 1.5)` on the shown test window, then re-run the layout asserts of the existing dialog fit tests; for popups, open the `ContextMenu`/Settings menu, take `Popup.Child` as its own root and call `SetRootDpi` on it (or measure at a scaled `FontSize`) and assert its items are inside `SystemParameters.WorkArea`-independent bounds. If `SetRootDpi` turns out not to propagate to dialog content, fall back to a `LayoutTransform = new ScaleTransform(s, s)` on the window content plus the same transform on the popup content, and say so in the test comments. In either case write **one parameterised test per dialog** (`[Theory]` with 1.0, 1.25, 1.5) driven from a list of dialog factories so every new dialog of this phase is added in the plan that builds it, not at the end.

**Dialogs to cover:** About (with guide link), Add game (with the suggestion popup open, longest known-game name), Find games (scanning, results with many rows, nothing found), Remove from list, Delete backup, Delete refused, Change save folder (with wiki link), the unexpected-error dialog (existing), recovery dialog, copy offer. Popups: game menu (row and `...` button), Settings menu, suggestion popup, search no-match panel.

**Risk:** the CI runner screen is narrower than the window (`WindowRig.StartSize` comment: "Windows cuts a shown window to the screen, and the CI screen is narrower than 1200"); assert against the window's `MinWidth`/`MinHeight`, not the start size. Real text scaling (Windows "Text size" setting) is not honoured by WPF; the owner's acceptance run on a 125-150 % display (UIA-051) stays a manual step in the acceptance script and the plan should say so.

### 11. Acceptance script and wiki closure (ROADMAP success criteria 4 and 5)

- **UIA items to rewrite and run** (each currently marked Phase 8 and "not run" `[VERIFIED: docs/wiki/behaviors/ui-acceptance-script.md, read this session]`): UIA-010 (Remove from list), UIA-035 (delete one backup), UIA-036 (add game), UIA-037 (suggestions), UIA-038 (PCGamingWiki), UIA-039 (drop folder), UIA-040 to 043 (Find games: list, cancel, left-out, none), UIA-049 (user guide link), UIA-051 (scaling 125/150 %), UIA-053 (theme switch). UIA-050 mentions that a disabled button of Phase 8 says "Not available yet"; revise. UIA-047 still needs a diagnostic hook (owner question, unchanged).
- **Placeholder inventory** to remove (all use `Strings.Phase8_NotAvailable`): `MainWindow.xaml` GameMenu `Remove from list...`; the three theme entries (`Menu_ThemeFollow`, `Menu_ThemeLight`, `Menu_ThemeDark`) and the `Menu_Theme` caption; `AddGameButton` and `FindGamesButton` footer; `FirstRunFindButton` and `FirstRunAddButton`; `GameListView.xaml` no-match `Add game...`; the detail pane's missing delete button; `VerdictBandView.xaml` default button style (kept as the fallback for an unknown `BandAction`; leave it, since every defined band action is enabled by trigger, or remove the tooltip text if the owner prefers; do not leave a user-visible "Not available yet" reachable). After the phase, grep must find `Phase8_NotAvailable` only where deliberate, and `SPEC.md` line 610 (Theme paragraph) is rewritten.
- **Wiki:** BHV-UI-008, 029, 030, 031, 038 to 049, 052 move from "deferred (Phase 8)" to tested entries; new entries continue from **BHV-UI-254** (highest id seen was 253; re-check with a grep when planning). BHV-SCAN gets new ids for progress and last-played. Run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before every commit that touches wiki or tests.
- **Pitfalls checklist (ROADMAP criterion 5, closing what APP-12 opened):** `docs/wiki/pitfalls/ui-dialog-thread-marshalling.md` (line 3 as above), `ui-busy-gating.md`, `ui-readonly-grid-bindings.md` (dismissed PA-20), `ui-silent-resource-failures.md`, `ui-progress-on-the-thread-pool.md`. Each has a "v2 coverage" section; the closing plan checks every line has an App test name or a dated deferral and adds the new flows (scan progress on the thread pool; delete refresh).
- **Process:** the phase closes with `/gsd-ui-review` against `06-UI-SPEC.md`, then the owner runs the window on Windows and accepts it (07-14 Tasks 2-3, owner acceptance, run after Phase 8 per `.planning/STATE.md`).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Catalog writes | A new file writer | `CatalogChanges.ApplyAsync` + `CatalogSession` | Refuses changed-outside, damaged, read-only and overlap; keeps the `.bak` safety copy |
| Dialog buttons, default, Esc, enabled-by-content | A new window or `MessageBox` | `DialogRequest` + `DialogButton.State` | One host, one O-01 gate flag, ban list |
| Command enablement | Ad hoc `CanExecute` | `CommandGate.MakeStart` / `MakeWindowAction` | Disabled while something runs or a dialog is open |
| Folder text + Browse + live check | A second copy | `FolderChoiceViewModel` | Generation guard against races is already there |
| Game id from a name | A regex | `GameId.Derive` + `GameId.IsValid` `[VERIFIED: GameId.cs]` | Same rule as the catalog parser |
| Wiki URL | String concatenation | `WikiUrl.ForGame` + `WikiUrl.IsAllowed` | Allowlist host prefix `https://www.pcgamingwiki.com/` and escaping already tested |
| Save-folder overlap | A path compare | `IShellEngine.ProbeSaveFolderAsync` / CAT-03 in `CatalogSession` | Resolved-path compare with the platform canonicalizer |
| Archive delete | `File.Delete` | `IFileOperations` through `ArchiveStore.DeleteAsync` | Ban list forbids direct deletes |
| Time | `DateTime.Now` | `TimeProvider` | Ban list |
| Scan progress marshalling | Direct UI access from the callback | `IUiDispatcher` post | Progress arrives on the thread pool |

**Key insight:** Phase 8 adds almost no new infrastructure; every temptation to create a second dialog system, command factory or writer is a place the ban list or an existing test will fail.

## Runtime State Inventory

Not a rename or migration phase. Omitted deliberately. One note: theme choice is deliberately **not** persisted (D-01), so there is no stored state to migrate.

## Common Pitfalls

### Pitfall 1: Dialog-open gate not covering a new surface
**What goes wrong:** the drop overlay or a menu item starts a flow while a dialog is open or while a backup runs.
**Why:** drag events and menu items bypass `CommandGate` if they call a method directly.
**How to avoid:** every entry point is a `Gate.MakeStart` command; the `Drop` handler calls the command's `CanExecute` first.
**Warning signs:** a test that opens a dialog and then raises the entry point still sees a second dialog (BHV-UI-235 shape).

### Pitfall 2: Scan progress arriving late or on the wrong thread
**What goes wrong:** the "n of m checked" line is stale or throws `InvalidOperationException` from a worker thread.
**Why:** the test host has no `SynchronizationContext`; `Progress<T>` posts to the thread pool.
**How to avoid:** a thread-safe sink that posts through `IUiDispatcher`; tests wait with `UntilAsync`.

### Pitfall 3: Deleting the newest backup leaves a stale state
**What goes wrong:** the row still says "Backed up"; Ctrl+R targets a deleted file.
**How to avoid:** refresh the listing and re-run the game's status check after every successful delete; test it.

### Pitfall 4: Duplicate id on add
**What goes wrong:** two games with the same id write into the same archive folder.
**Why:** `CatalogSession.SaveCoreAsync` validates ids with `GameId.IsValid` but does not refuse a duplicate; a duplicate is only a parse-time problem.
**How to avoid:** the flow refuses a duplicate id (case-insensitive) with the "similar name" message before writing; add a Core guard test only if the owner wants the session to refuse too (outside the tooling freeze, so default to the flow-level check).

### Pitfall 5: Popups ignore the window's scale
**What goes wrong:** a menu or suggestion list is fine at 100 % and cut off at 150 %.
**How to avoid:** test popups as their own roots (surface 10); never rely on a window-level transform in a test.

### Pitfall 6: `AutoSuggestBox` popup clipped by the dialog
**What goes wrong:** the suggestion list is cut at the dialog edge or Esc closes the dialog instead of the list.
**How to avoid:** spike with one real-window test in the type-ahead plan; fall back to a hand-made list inside the dialog content if needed.

### Pitfall 7: A wiki button that opens a non-allowed URL
**What goes wrong:** a crafted table entry opens an arbitrary site.
**How to avoid:** the only way to open a URL is `OpenHttps` after `WikiUrl.IsAllowed`; a test feeds a disallowed URL and expects no platform call.

### Pitfall 8: Silent resource failures
**What goes wrong:** a new string or template key is missing and WPF shows nothing.
**How to avoid:** every plan runs `ResourceKeyTests`, `ResxCoverageTests` and a `BindingErrorTrace` assertion (`Assert.Empty(host.Binding.Errors)`) in each window test.

## Code Examples

### Add a game through the one writer path
```csharp
// Shape follows ChangeSaveFolderFlow (src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs)
// and CatalogChanges.ApplyAsync (src/SavegameBunker.App/ViewModels/CatalogChanges.cs).
// Names of the new members are proposals, not existing API.
string template = _engine.ToSaveTemplate(chosenFolder);
await _changes.ApplyAsync(
    data => data.Games.Any(g => string.Equals(g.Id, id.Value, StringComparison.OrdinalIgnoreCase))
        ? data // the flow refuses before this point; keep the function pure
        : data with { Games = [.. data.Games, new CatalogGame(id.Value, displayName, template)] },
    new CatalogEdit(CatalogEditKind.AddGame, displayName, 1));
```
Note: confirm whether `CatalogGame.Id` is a `string` or a `GameId` before using this; it was read as `CatalogGame(Id, DisplayName, SaveDirTemplate)` and `CatalogSession` calls `GameId.IsValid(game.Id)`, which suggests a string `[VERIFIED: CatalogFile.cs line 115]`.

### Session-only theme switch
```csharp
// Source: Wpf.Ui.xml (WPF-UI 4.3.0 package documentation); behaviour of UnWatch/Watch is [ASSUMED], verify with one window test.
void Choose(ThemeChoice choice, Window window)
{
    if (choice == ThemeChoice.FollowWindows)
    {
        SystemThemeWatcher.Watch(window, WindowBackdropType.Mica, updateAccents: false);
        return;
    }

    SystemThemeWatcher.UnWatch(window);
    ApplicationThemeManager.Apply(
        choice == ThemeChoice.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light,
        WindowBackdropType.Mica,
        updateAccent: false);
}
```

### D-02 check
```csharp
// RecoveryScan(bool Readable, IReadOnlyList<JournalEntry> Entries); JournalEntry carries Plan.Game (GameId).
RecoveryScan scan = await _engine.ScanRecoveryAsync(ct);
bool refuse = !scan.Readable
    || scan.Entries.Any(e => e.Unreadable || e.Plan?.Game == game)
    || _rows.IsRestoreLocked(game);
```
Names are from the files read this session; confirm member nullability when planning (`JournalEntry(Path, Condition, Plan, Problem, Unreadable)`).

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| v1: modal child windows (AddGame, Scan, RestorePicker, About) | v2: one `ContentDialogHost`, `DialogRequest`s | Phase 6/7 | No new modal window; restore picker is the Backups card |
| v1: `MessageBox` | v2: `MessageBox` banned outside `StartupErrorBox` | Phase 7 | All confirmations are dialogs |
| v1: scan hit without time | v2: `ScanHit` plus last-played and progress | Phase 8 | Core change with acceptance fallout |
| v1: theme choice lives and dies with the process | v2: same (D-01) | - | No persistence |

**Deprecated/outdated:** `Phase8_NotAvailable` and every placeholder it labels.

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `VisualTreeHelper.SetRootDpi` (or a `ScaleTransform` fallback) is a workable way to test 125/150 % in the App test host, including popups | Surface 10 | The scaling tests need another technique; the spike in the tracer plan decides |
| A2 | `SystemThemeWatcher.UnWatch` stops system theme changes from overriding a Light/Dark session choice, and `Watch` re-applies the system theme at once | Surface 8 | Theme switch would be overridden by Windows; needs one window test |
| A3 | D-02 should fail closed when the journals folder or a journal is unreadable | Surface 5 | Owner may prefer to allow a delete when the journal cannot be read; the refusal would then be too strict |
| A4 | A new `OperationKind` for delete (or a reuse of `CatalogWrite`) is acceptable for the delete flow | Surface 5, Open Question 3 | Core change versus mislabelled operation |
| A5 | `ScanHit` last-played = max `LastWriteUtc` of the walked files | Surface 2 | Different definition of "played" than the owner intends |
| A6 | `ui:AutoSuggestBox` works inside a `ContentDialog` without clipping | Surface 1 | Hand-made popup needed |
| A7 | The Ctrl+R key is not swallowed by the search `TextBox` | Surface 9 | Shortcut dead in the search box; needs a binding on the box |
| A8 | `CatalogGame.Id` is a string at the catalog layer | Code Examples | Compile error only; trivial |
| A9 | Last used highest BHV-UI id is 253 | Surface 11 | Id clash; lint catches it |

## Open Questions

1. **Does Add game accept a save folder that does not exist yet?**
   - Known: v1 did (BHV-UI-040); v2 Change save folder refuses it (BHV-UI-203/204, a 07-11 decision marked for the owner); known-games suggestions carry a template for games that are not installed.
   - Unclear: whether the owner wants the same rule in Add game.
   - Recommendation: accept it in Add game when the folder comes from a known-game suggestion (greyed note "folder does not exist yet"), refuse a hand-typed missing folder, and put it on the owner question list. Autonomous-run default: follow the Change save folder rule (refuse a missing folder), because the owner already decided that for the sibling dialog.

2. **What is a "stale selection" for APP-14?**
   - Known: `SelectedRow` is null when the focused game is filtered out; ticked hidden games stay ticked.
   - Recommendation: as in surface 9, point 3. Record the decision in the BHV entry.

3. **Which operation kind runs a backup delete?**
   - Known: `OperationKind` has no Delete (list read this session); `ArchiveStore.DeleteAsync` is cancellable.
   - Recommendation: add `OperationKind.Delete` only if the plan wants the queue to carry it; otherwise run the delete inside `CatalogWrite`-free direct engine call guarded by the gate and a flow-owned busy flag. Pick the first if "one runner is UI state" must hold; it is a small Core change with a `CloseFlow` entry.

4. **Names under "Already in your list" in Find games.** Count only (no Core change) or names (Core change in `ScanResult`)? Recommendation: count only plus names of shared-skipped games, as v1 did.

5. **UIA-047 (diagnostic hook)** remains an owner question carried from Phase 7; not part of Phase 8 scope.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK pinned by `global.json` (.NET 10 LTS) | Build and tests | yes (this repo builds on this host per `.planning/codebase/TESTING.md`: 3246 passed on the Windows dev host) | 10.x | none |
| Windows + WPF runtime | App tests, App run | yes (Windows 11 host) | - | App tests cannot run on Linux; Core tests and V2 acceptance run in `scripts/test-linux-leg.ps1` |
| `pwsh` | `scripts/lint-wiki.ps1`, `scripts/test-linux-leg.ps1` | not probed this session | - | run lint in Windows PowerShell if absent |
| Real display at 125 %/150 % | UIA-051 manual check | not probed | - | owner acceptance run |

**Missing dependencies with no fallback:** none found.
**Missing dependencies with fallback:** manual scaling check stays with the owner.

## Validation Architecture

`workflow.nyquist_validation` is `true` in `.planning/config.json`, so this section applies.

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with Microsoft.NET.Test.Sdk 18.12.0 `[CITED: .planning/phases/07-app-shell/07-VALIDATION.md]` |
| Config file | none beyond per-project `.csproj` |
| Projects | `tests/SavegameBunker.App.Tests` (net10.0-windows), `tests/SavegameBunker.Core.Tests` (net10.0), `tests/SavegameBunker.Acceptance` (net10.0, V2 contracts), `tests/SavegameBunker.Acceptance.V1` (frozen) |
| Quick run command | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~<Area>"` (and the Core equivalent) |
| Full suite command | `dotnet test SavegameBunker.sln -c Release` plus `pwsh -NoProfile -File scripts/lint-wiki.ps1` |
| Portable leg | `pwsh -NoProfile -File scripts/test-linux-leg.ps1` |

Use Release while the owner has the app open (a Debug build fails on the locked output) `[CITED: .planning/codebase/TESTING.md]`.

### Phase Requirements -> Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| APP-13 | Add game dialog, write, row appears, duplicate/overlap refused | App integration, STA window | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "FullyQualifiedName~AddGameFlowTests"` | Wave 0 (new) |
| APP-13 | Known-games ranking and "In your list" | Core unit (portable) + App | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~KnownGamesRankingTests"` | Wave 0 (new) |
| APP-13 | PCGamingWiki button and allowlist | App unit | `... --filter "FullyQualifiedName~WikiButtonTests"` | Wave 0 (new) |
| APP-13 | Drop a folder (decision logic and overlay) | App unit + window | `... --filter "FullyQualifiedName~DropFolderTests"` | Wave 0 (new) |
| APP-13 | Find games: progress, last-played, results, add n | Core unit + App integration | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~KnownGamesScanner"` and App `FindGamesFlowTests` | Core scanner tests exist (extend), flow tests new |
| APP-13 | Remove from list | App integration | `... --filter "FullyQualifiedName~RemoveGameFlowTests"` | Wave 0 (new) |
| APP-13 | Delete one backup incl. D-02 refusal | App integration | `... --filter "FullyQualifiedName~DeleteBackupFlowTests"` | Wave 0 (new) |
| APP-13 | Change save folder wiki link | App unit | `... --filter "FullyQualifiedName~ChangeSaveFolderFlowTests"` | exists, extend |
| APP-13 | About guide link | App unit | `... --filter "FullyQualifiedName~AboutTests"` | exists, extend |
| APP-13 | Theme switch, session only, `settings.json` unchanged | App window | `... --filter "FullyQualifiedName~ThemeSwitchTests\|FullyQualifiedName~ThemeTokensTests"` | `ThemeTokensTests` exists; switch tests new |
| APP-14 | Ctrl+B / Ctrl+R with search box focus and after a filter | App window | `... --filter "FullyQualifiedName~MenuAndShortcutTests\|FullyQualifiedName~RestoreWindowTests"` | exist, extend |
| APP-14 | 125 / 150 % scaling of every dialog and popup | App window | `... --filter "FullyQualifiedName~ScalingTests"` | Wave 0 (new, after spike) |
| Criteria 4-5 | Script and pitfalls closed | wiki lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | exists |
| Guard | V2 acceptance progress not below 354 | Acceptance | `dotnet test tests/SavegameBunker.Acceptance -c Release` | exists |

### Sampling Rate
- **Per task commit:** the narrow `--filter` above plus `dotnet build SavegameBunker.sln -c Release`
- **Per plan merge:** `dotnet test tests/SavegameBunker.App.Tests -c Release` and `dotnet test tests/SavegameBunker.Core.Tests -c Release`
- **Phase gate:** `dotnet test SavegameBunker.sln -c Release` green, `scripts/lint-wiki.ps1` clean, V2 acceptance not below 354 of 357, then `/gsd-ui-review`, then the owner run

### Wave 0 Gaps
- [ ] New App test files listed above (one per flow), each with `[Trait("Behavior", "BHV-UI-...")]` and the wiki entry in the same commit
- [ ] `FakeEngine` (`tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs`, 508 lines) and `HoldingEngine.cs`: members for the new `IShellEngine` methods (known-games, scan with progress, delete archive, new-folder probe)
- [ ] `FakePlatform`: `OpenHttps` / `OpenGuide` recorders
- [ ] Core: scan progress and last-played tests; ranking tests
- [ ] A scaling spike test (surface 10) deciding the technique before the other plans reference it
- [ ] `WindowRig`/`Visuals` helper for opening a popup root and measuring it

## Security Domain

`security_enforcement` is not set to false in `.planning/config.json` (absent = enabled).

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | single-user desktop app |
| V3 Session Management | no | no sessions |
| V4 Access Control | no (OS file permissions only) | the app only touches files the user can reach (asInvoker in the v1 manifest `[VERIFIED: legacy/SavegameBunker/app.manifest]`) |
| V5 Input Validation | yes | `GameId.Derive` / `GameId.IsValid` for ids; `WikiUrl.IsAllowed` for URLs; resolved-path overlap checks (CAT-03); drop accepts exactly one existing directory; names never act as format strings (BHV-UI-... `T-07-01`) |
| V6 Cryptography | no | archives hash through existing Core code; nothing new |
| V12 Files and Resources | yes | deletes only through `IFileOperations`; a delete is refused for any archive of a game with an open journal (D-02); `DeleteAsync` refuses non-`.zip` paths and folders |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Crafted known-games entry opens an arbitrary URL | Tampering | Open only URLs for which `WikiUrl.IsAllowed` is true (host prefix `https://www.pcgamingwiki.com/`) and never pass user text unescaped (`Uri.EscapeDataString`) |
| Display name used as a format string | Tampering | Names are arguments to a fixed `Strings.resx` format, never the format |
| Path traversal through a hand-typed folder or id | Tampering | `GameId.IsValid` accepts only `a-z`, `0-9`, `-`; folders go through the canonicalizer and overlap check |
| Deleting the only safety copy of an interrupted restore | Denial of service (data loss) | D-02 check before delete, fail closed (A3) |
| Dropped file instead of folder, or several items | Tampering | `DropFolder.TrySingleExistingDirectory` semantics: exactly one existing directory, else refuse |
| Scan reads a huge or hostile folder | Denial of service | existing scanner limits (parallelism 4, cancel token); scan is cancellable from the dialog |
| User guide path outside the install | Tampering | `HelpPath` only ever builds `en`/`de` paths and URLs (T-02-30) |

## Recommended Plan Breakdown (sequential, tracer first)

Phase 7 plans ran strictly in sequence because they share `docs/wiki/log.md`, `Strings.resx`, `ShellDialog.xaml` and `FakeEngine`. Do the same here (execute-phase degrades to sequential on `dev/refactoring`, see memory).

| Plan | Scope | Verify |
|------|-------|--------|
| 08-01 (tracer) | Add game end to end: `IShellEngine` additions (new-folder probe), `AddGameFlow` + `AddGameViewModel` (name, folder via `FolderChoiceViewModel`, id derivation, duplicate refusal), template in `ShellDialog.xaml`, footer and first-run buttons enabled, row appears and is selected, `FakeEngine` members, BHV entries, SPEC note; also the **scaling spike** (one test: About at 1.0/1.25/1.5) to fix the technique for later plans | `AddGameFlowTests`, spike test, binding trace empty |
| 08-02 | Known-games type-ahead (Core ranking + `AutoSuggestBox` spike and view), PCGamingWiki button, `IShellPlatform.OpenHttps`, wiki link in Change save folder | Core ranking tests, `WikiButtonTests`, `ChangeSaveFolderFlowTests` |
| 08-03 | Drop folder: `DropFolder` port, overlay, `AllowDrop` handlers, gate rules; no-match "Add game..." enabled | `DropFolderTests`, `MainWindowBindingTests` |
| 08-04 | Core: scan progress sink and last-played on `ScanHit` (optional overload), new BHV-SCAN ids, acceptance driver kept green | Core scanner tests, V2 acceptance count unchanged |
| 08-05 | Find games flow: scanning, results, nothing found, `AddGames` write | `FindGamesFlowTests`, scaling entries for the three dialogs |
| 08-06 | Remove from list | `RemoveGameFlowTests` |
| 08-07 | Delete one backup with D-02 (button on Backups-card rows, dialog, refusal, refresh, kind decision) | `DeleteBackupFlowTests`, real-click dialog test, pitfall line 3 closed |
| 08-08 | Theme switch (session only) and About user-guide link (`IShellPlatform.OpenGuide`) | `ThemeSwitchTests`, `AboutTests` |
| 08-09 | APP-14 closure: Ctrl+B/Ctrl+R gap tests, scaling theory over every dialog and popup of the phase, acceptance script rewrite (UIA list above), wiki "deferred" entries, pitfall checklist, SPEC line 610, remove `Phase8_NotAvailable` leftovers, `/gsd-ui-review`, owner hand-off note (real app started on an empty and a real catalog, state what is not usable) | full suite, lint, V2 progress |

Each plan: red test first, `[Trait("Behavior", ...)]`, wiki entry in the same commit, `Strings.resx` + `Messages.cs` for every sentence, `BindingErrorTrace` assert, `scripts/lint-wiki.ps1` before commit.

## Sources

### Primary (HIGH confidence, read this session)
- `.planning/phases/08-remaining-ui/08-CONTEXT.md`, `.planning/REQUIREMENTS.md`, `.planning/STATE.md`, `.planning/ROADMAP.md` (Phase 7 and 8), `.planning/phases/06-design/06-UI-SPEC.md`, `.planning/research/PITFALLS.md` (P-21), `.planning/phases/07-app-shell/07-13-SUMMARY.md`, `.planning/codebase/*.md`
- `docs/wiki/behaviors/ui-dialogs.md`, `ui-main-window.md`, `ui-shell.md`, `feature-inventory.md`, `ui-acceptance-script.md`, `known-games-scan.md` (headings), `docs/wiki/pitfalls/*`
- `src/SavegameBunker.App/Views/{MainWindow,DetailView,GameListView,VerdictBandView,AboutView,DialogHost,ShellDialog}.*`, `ViewModels/{DialogRequest,ChangeSaveFolderFlow,FolderChoiceViewModel,IShellEngine,CatalogChanges,ShellViewModel,RowListViewModel,ShellActions,AboutViewModel}.cs`, `Infrastructure/{ShellEngine,ThemeTokens}.cs`, `Platform/HelpPath.cs`
- `src/SavegameBunker.Core/{KnownGames,Scan,Backup/ArchiveStore,Restore,Catalog,Operations,Domain/GameId}.cs`
- `legacy/SavegameBunker/{ViewModels/AddGameDialogViewModel,ViewModels/ScanWindowViewModel,Services/DropFolder}.cs`, `legacy/SavegameBunker/app.manifest`
- `tests/SavegameBunker.App.Tests/{Views/MenuAndShortcutTests,ViewModels/AboutTests,Harness/WindowRig,Harness/Visuals}.cs`, `tests/SavegameBunker.Acceptance/{Driver/IScanDriver,V2/V2Driver.Scan}.cs`
- WPF-UI 4.3.0 package documentation `~/.nuget/packages/wpf-ui/4.3.0/lib/net10.0-windows7.0/Wpf.Ui.xml` (theme and watcher signatures)

### Secondary (MEDIUM confidence)
- `SPEC.md` lines 590-625 (v2 UI paragraph, theme sentence), `CLAUDE.md`

### Tertiary (LOW confidence, marked `[ASSUMED]` above)
- Scaling test technique, `UnWatch`/`Watch` runtime behaviour, `AutoSuggestBox` in `ContentDialog`, Ctrl+R in `TextBox`

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, no new package, both versions read from the csproj
- Architecture: HIGH for flows, dialogs, writer path (read from code); MEDIUM for the new engine members (proposed)
- Pitfalls: MEDIUM-HIGH, taken from wiki pitfall pages and the code read
- Scaling technique: LOW until the spike runs

**Research date:** 2026-12-21
**Valid until:** 2027-01-20 (stable repo; re-check BHV id numbering and `IShellEngine` members when planning starts)
