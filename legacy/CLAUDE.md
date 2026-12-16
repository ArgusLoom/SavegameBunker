# CLAUDE.md (legacy/)

## Architecture (v1, `legacy/`)

Frozen. It describes the shipped app that `V1Driver` drives.

Hand-rolled MVVM, no framework. Three layers, one direction of dependency:

**Startup** — `App.OnStartup` is the only composition root. It calls `GameCatalog.ResolvePath(e.Args)`,
awaits `LoadAsync`, constructs `MainWindow`, injects `MainViewModel(load, dialogService)` (a `DialogService` built from the window and WPF-UI's
content-dialog and snackbar services),
shows it, then calls `vm.ReportLoad()`. **Startup has no fatal path**: an absent catalog is seeded, a
malformed one is reported into the running window. The try/catch around the block is a last resort
for genuinely unexpected failures, not the normal error route.

**Services/** — stateless, no WPF references, instantiated directly as fields on `MainViewModel`.
`GameCatalog` loads, validates and writes the catalog. `BackupService` writes, verifies and lists
archives; `RestoreService` restores them. `PathResolver.TryResolve` expands
`%APPDATA%`/`%LOCALAPPDATA%`/`%USERPROFILE%` and the pseudo-variables `%DOCUMENTS%` and
`%SAVEDGAMES%`, which are not Windows environment variables — they are substituted from
`SpecialFolder.MyDocuments` and `SHGetKnownFolderPath(FOLDERID_SavedGames)` first, then the
rest is expanded normally. Both exist because OneDrive Known Folder Move relocates
Documents outside the user profile and Saved Games is relocatable too; a hardcoded
`%USERPROFILE%\Documents` is wrong on those machines, so prefer the pseudo-variables in every
template.

**Error contract:** services never throw across their boundary. They return `OperationResult`
(`Ok`/`Fail` + message) and `MainViewModel.Report()` pushes the message to both `StatusMessage` and a
dialog. `GameCatalog.LoadAsync` returns a `CatalogLoad` carrying the path, the valid entries, per-entry
problems, whether it seeded, and a fatal error — it does not throw either.

**UI boundary:** view models never touch `MessageBox`, folder pickers or any other dialog directly —
everything goes through `IDialogService` (`Info`/`Error`/`Confirm`, `PickFolder`, the Add Game /
Scan (`ShowFindGamesDialog`) / Change Save Folder / Restore Picker dialogs,
`OpenInEditor`/`OpenHttps`/`OpenHelpGuide`). `DialogService` is the only WPF-aware
implementation and marshals every call onto the UI thread itself, because services now call back into
it from background threads. Keep both properties so view models stay testable and thread-agnostic.

**Threading:** work that touches the filesystem runs off the UI thread. CommunityToolkit.Mvvm's
`AsyncRelayCommand` is the command type for it — it tracks its own in-flight state (`IsRunning`) and
raises `CanExecuteChanged` itself, so a busy guard bound to it actually disables the button.
An exception escaping a command's task surfaces on the UI thread, so handlers
passed to it must not throw — report through `OperationResult` instead.

**Destructive operations:** restore is the only one. Its order is load-bearing and must not be
reordered or short-circuited: **safety backup → extract to a temp sibling directory → remove the old
directory → rename the new one in.** Deleting the current save set is only defensible because the
step before it put that set on the backup volume.
