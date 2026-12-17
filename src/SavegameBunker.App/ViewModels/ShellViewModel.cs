using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The window's view model: it holds the list, the command gate and the queue bridge, loads the catalog,
/// and starts the backup of the selected game. It owns no operation state: whether a command may run and
/// what a row says come from the queue through the bridge (APP-01, APP-02).
/// </summary>
internal sealed partial class ShellViewModel : ObservableObject
{
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly string _catalogPath;
    private readonly BackupActions _backup;
    private CatalogLoad? _catalog;

    /// <summary>
    /// Creates the view model and attaches its bridge to the queue, which must happen before the first
    /// operation starts. <paramref name="catalogPath"/> is the catalog the window shows.
    /// </summary>
    public ShellViewModel(IShellEngine engine, IUiDispatcher ui, TimeProvider clock, string catalogPath)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(catalogPath);
        _engine = engine;
        _ui = ui;
        _catalogPath = catalogPath;
        _backup = new BackupActions(engine);
        Rows = new RowListViewModel(clock);
        Gate = new CommandGate();
        BackUpCommand = Gate.MakeStart(BackUpSelected, () => _catalog is { Fatal: null } && Rows.SelectedGameId is not null);
        CancelCommand = Gate.MakeCancel(engine.Queue.CancelCurrent);
        Rows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RowListViewModel.SelectedGameId))
            {
                BackUpCommand.NotifyCanExecuteChanged();
            }
        };
        engine.Queue.AttachObserver(new QueueBridge(ui, Rows, Gate, text => StatusText = text));
    }

    /// <summary>The games and the selection.</summary>
    public RowListViewModel Rows { get; }

    /// <summary>The one factory of commands and the one raise point of their state.</summary>
    internal CommandGate Gate { get; }

    /// <summary>Backs up the selected game.</summary>
    public RelayCommand BackUpCommand { get; }

    /// <summary>Cancels the running operation.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>A plain sentence about the last failure, or null when there is none.</summary>
    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    /// <summary>
    /// Reads the catalog and posts the list to the UI thread; it returns when the post is queued, not when it
    /// ran. A catalog that cannot be used shows its reason in <see cref="StatusText"/> and leaves the list empty.
    /// </summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await _engine.LoadCatalogAsync(_catalogPath, cancellationToken).ConfigureAwait(false);
        (GameId Id, string Name, DateTime? NewestBackupAt)[] games = await Task.Run(() => ReadGames(load), cancellationToken).ConfigureAwait(false);
        _ui.Post(() =>
        {
            _catalog = load;
            StatusText = load.Fatal is { } fatal ? Messages.Describe(fatal) : null;
            Rows.Load(games);
            BackUpCommand.NotifyCanExecuteChanged();
        });
    }

    private (GameId Id, string Name, DateTime? NewestBackupAt)[] ReadGames(CatalogLoad load)
    {
        if (load.Fatal is not null)
        {
            return [];
        }

        var root = _engine.ResolveBackupRoot(load);
        string? backupRoot = root.IsSuccess ? root.Value : null;
        List<(GameId, string, DateTime?)> games = [];
        foreach (CatalogGame game in load.Data.Games)
        {
            GameId? id = GameId.Create(game.Id);
            if (id is null)
            {
                continue;
            }

            // The listing is newest first.
            DateTime? newest = _engine.ListArchives(backupRoot, id).Archives is [var latest, ..] ? latest.TakenAt : null;
            games.Add((id, game.DisplayName, newest));
        }

        return [.. games];
    }

    private void BackUpSelected()
    {
        if (_catalog is not { } catalog || Rows.SelectedGameId is not { } game)
        {
            return;
        }

        // A busy queue answers "not started" and nothing is shown: the gate disabled the command already.
        _backup.Start(catalog, game);
    }
}
