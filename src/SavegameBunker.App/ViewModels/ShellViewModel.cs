using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The window's view model: it holds the list, the detail pane, the verdict band, the status bar, the command gate and the
/// queue bridge, loads the catalog, and starts the backup of the selected game. It owns no operation state: whether a command may run and
/// what a row says come from the queue through the bridge (APP-01, APP-02).
/// </summary>
internal sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan MinuteTick = TimeSpan.FromMinutes(1);

    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly string _catalogPath;
    private readonly BackupActions _backup;
    private readonly StatusSweep _sweep;
    private readonly ITimer _minute;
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
        Rows = new RowListViewModel(clock);
        Band = new VerdictBandViewModel(Rows, clock);
        StatusBar = new StatusBarViewModel(catalogPath);
        _sweep = new StatusSweep(engine, ui, OnRoot);
        _backup = new BackupActions(engine, _sweep, new ProgressSink(ui, OnProgress));
        Detail = new DetailViewModel(engine, ui, Rows, clock);
        Gate = new CommandGate();
        ShowColumns = true;

        // A game that has not been checked has no Back up (UI-SPEC section 12.2); the gate adds the queue.
        BackUpCommand = Gate.MakeStart(BackUpSelected, () => _catalog is { Fatal: null } && Rows.SelectedRow is { CanBackUp: true });
        CancelCommand = Gate.MakeCancel(engine.Queue.CancelCurrent);
        Rows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RowListViewModel.SelectedGameId))
            {
                BackUpCommand.NotifyCanExecuteChanged();
            }
        };
        Rows.StateApplied += (_, _) => BackUpCommand.NotifyCanExecuteChanged();
        engine.Queue.AttachObserver(new QueueBridge(ui, Rows, Gate, Band, text => StatusText = text));

        // Relative times move on without a sweep: once a minute, on the UI thread, from the injected clock.
        _minute = clock.CreateTimer(_ => ui.Post(OnMinute), null, MinuteTick, MinuteTick);
    }

    /// <summary>The games and the selection.</summary>
    public RowListViewModel Rows { get; }

    /// <summary>The detail pane of the selected game or games.</summary>
    public DetailViewModel Detail { get; }

    /// <summary>What the window says about all the games, or about the operation that runs.</summary>
    public VerdictBandViewModel Band { get; }

    /// <summary>The backup folder, its free space and the games list.</summary>
    public StatusBarViewModel StatusBar { get; }

    /// <summary>The one factory of commands and the one raise point of their state.</summary>
    internal CommandGate Gate { get; }

    /// <summary>Backs up the selected game.</summary>
    public RelayCommand BackUpCommand { get; }

    /// <summary>Cancels the running operation.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>True when the catalog loaded and holds no game: the window shows the first-run centre and no band (UI-SPEC section 11).</summary>
    [ObservableProperty]
    public partial bool ShowFirstRun { get; private set; }

    /// <summary>True while the list and the detail pane are shown; false for the first-run centre.</summary>
    [ObservableProperty]
    public partial bool ShowColumns { get; private set; }

    /// <summary>A plain sentence about the last failure, or null when there is none.</summary>
    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    /// <summary>
    /// Reads the catalog, posts the list to the UI thread and starts the background check of every game; it returns when
    /// the post is queued and the sweep is started, not when either ran. A catalog that cannot be used shows its reason in
    /// <see cref="StatusText"/> and leaves the list empty.
    /// </summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await _engine.LoadCatalogAsync(_catalogPath, cancellationToken).ConfigureAwait(false);
        (GameId Id, string Name, DateTime? NewestBackupAt)[] games = [];
        string? backupRoot = null;
        if (load.Fatal is null)
        {
            (games, backupRoot) = await Task.Run(() => ReadGames(load), cancellationToken).ConfigureAwait(false);
        }

        _ui.Post(() =>
        {
            _catalog = load;
            StatusText = load.Fatal is { } fatal ? Messages.Describe(fatal) : null;
            Rows.Load(games, load.Layout);
            Detail.SetCatalog(load, backupRoot);
            ShowFirstRun = load.Fatal is null && games.Length == 0;
            ShowColumns = !ShowFirstRun;
            BackUpCommand.NotifyCanExecuteChanged();
        });

        // The list is posted first, so no result can arrive for a row that does not exist yet.
        _sweep.Invalidate();
        if (load.Fatal is null)
        {
            _sweep.Start(load, [.. games.Select(game => game.Id)]);
        }
    }

    // The newest backup of each game seeds its row until the check arrives; the folder and the listing are read here, off the UI thread.
    private ((GameId Id, string Name, DateTime? NewestBackupAt)[] Games, string? BackupRoot) ReadGames(CatalogLoad load)
    {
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

        return ([.. games], backupRoot);
    }

    /// <summary>Stops the minute timer.</summary>
    public void Dispose() => _minute.Dispose();

    // The probe the sweep made at its start: rows, band and status bar all read it, none of them probes.
    private void OnRoot(RootInfo info)
    {
        if (info.Presence is { } presence)
        {
            Rows.SetRoot(presence);
        }

        Band.SetRoot(info);
        StatusBar.SetRoot(info);
    }

    // Only a report of the operation that runs now moves anything.
    private void OnProgress(OperationProgress progress)
    {
        if (Band.Report(progress))
        {
            Rows.SetPercent(Band.Percent is { } percent ? (int)Math.Floor(percent) : null);
        }
    }

    private void OnMinute()
    {
        Rows.RefreshTimes();
        Detail.Reword();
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
