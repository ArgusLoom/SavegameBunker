using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Catalog;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The shell services a flow of Phase 8 works with, in one bundle, so that no new flow widens the constructor of
/// <see cref="ShellStartup"/> or <see cref="ShellActions"/>. <see cref="ShellViewModel"/> builds it once. A member is added when a flow
/// first needs it.
/// </summary>
/// <param name="Engine">The engine.</param>
/// <param name="Ui">The way back to the UI thread.</param>
/// <param name="Dialogs">The one dialog host.</param>
/// <param name="Platform">The folder picker and Explorer.</param>
/// <param name="Gate">The one factory of commands.</param>
/// <param name="Changes">The one writer path of the games list.</param>
/// <param name="Rows">The games and the selection.</param>
/// <param name="Detail">The detail pane.</param>
/// <param name="Sweep">The background check of the games.</param>
/// <param name="Snackbar">The one snackbar.</param>
/// <param name="Clock">The clock the window words its times against.</param>
/// <param name="Catalog">The games list as it is shown, or null before the first load. UI thread.</param>
/// <param name="Observe">Runs a flow nobody awaits, so its failure reaches the player.</param>
/// <param name="Track">Takes the flow in flight as <see cref="ShellViewModel.FlowTask"/>, for a test to wait for.</param>
internal sealed record ShellContext(
    IShellEngine Engine,
    IUiDispatcher Ui,
    IShellDialogs Dialogs,
    IShellPlatform Platform,
    CommandGate Gate,
    CatalogChanges Changes,
    RowListViewModel Rows,
    DetailViewModel Detail,
    StatusSweep Sweep,
    SnackbarViewModel Snackbar,
    TimeProvider Clock,
    Func<CatalogLoad?> Catalog,
    Func<Func<Task>, Task> Observe,
    Action<Task> Track);
