using System.Collections.Concurrent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Settings;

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
    private readonly IShellPlatform _platform;
    private string _catalogPath;
    private readonly StatusSweep _sweep;
    private readonly ITimer _minute;
    private readonly TimeProvider _clock;
    private readonly CatalogChanges _changes;
    private readonly BackupFolderChooser _chooser;
    private readonly ChangeSaveFolderFlow _changeSaveFolder;
    private readonly RootChangeFlow _rootChange;
    private readonly ShellActions _actions;
    private CatalogLoad? _catalog;
    private readonly ShellStartup _start;
    private RootInfo? _rootInfo;
    private readonly FileLog? _log;
    private bool _usableLogged;
    private readonly RelayCommand _reopen;

    // How many Refreshes still read the games list. Reopen waits for them: a read that ends late would put the list before into the
    // session, under the name of the one just opened. UI thread.
    private int _refreshing;

    // The games list the rows belong to; null before the first one was shown.
    private string? _shownPath;
    private readonly RelayCommand<object> _openLog;
    private readonly RelayCommand<object> _about;

    /// <summary>
    /// Creates the view model and attaches its bridge to the queue, which must happen before the first
    /// operation starts. <paramref name="catalogPath"/> is the catalog the window shows.
    /// </summary>
    public ShellViewModel(IShellEngine engine, IUiDispatcher ui, TimeProvider clock, string catalogPath, IShellPlatform platform, CommandGate gate, IShellDialogs dialogs, SettingsKeeper? settings = null, FileLog? log = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(catalogPath);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(dialogs);
        _engine = engine;
        _ui = ui;
        _platform = platform;
        Settings = settings;
        _log = log;
        Dialogs = dialogs;
        Snackbar = new SnackbarViewModel(clock, ui);
        _catalogPath = catalogPath;
        Rows = new RowListViewModel(clock);
        Band = new VerdictBandViewModel(Rows, clock);
        StatusBar = new StatusBarViewModel(catalogPath);
        Detail = new DetailViewModel(engine, ui, Rows, clock);
        _sweep = new StatusSweep(engine, ui, OnRoot);
        _clock = clock;
        var copyYield = new CopyDialogYield();
        Closing = new CloseCoordinator(engine.Queue, new YieldingDialogs(dialogs, copyYield), clock, CloseFactsNow);
        _changes = new CatalogChanges(engine, dialogs, catalogPath, load => ShowCatalogAsync(load, CancellationToken.None), OpenGamesList);
        _chooser = new BackupFolderChooser(engine, platform, dialogs, ui);
        _changeSaveFolder = new ChangeSaveFolderFlow(engine, platform, dialogs, ui, _changes);
        var context = new ShellContext(
            engine, ui, dialogs, platform, gate, _changes, Rows, Detail, _sweep, Snackbar, clock, () => _catalog, ObserveAsync, task => FlowTask = task);
        AddGame = new AddGameFlow(context);
        RemoveGame = new RemoveGameFlow(context);
        FindGames = new FindGamesFlow(context, AddGame);
        DeleteBackup = new DeleteBackupFlow(context);
        _rootChange = new RootChangeFlow(engine, _chooser, _changes, dialogs, ui, text => ui.Post(() => Snackbar.Show(text)), copyYield, clock);
        _actions = new ShellActions(
            engine, ui, clock, dialogs, gate, _sweep, Rows, Band, Detail, Snackbar, _chooser, _changes, _rootChange,
            () => _catalog, OnProgress, () => QueueMayStart, ShowArchiveFolder,
            folder => OpenTask = RunOpenAsync(() => _platform.OpenFolder(folder), folder, isFolder: false),
            Refresh, ObserveAsync, task => FlowTask = task);
        _start = new ShellStartup(
            engine, ui, platform, dialogs, settings, log, Rows, StatusBar, Snackbar, _sweep, _changes,
            new RecoveryFlow(engine, dialogs, clock, new ProgressSink(ui, OnProgress), OpenFolderAt),
            () => _catalogPath, path => _catalogPath = path, ReadCatalogAsync, ShowRowsAsync, StartSweep, () => _rootInfo,
            () => QueueMayStart, _actions.BackUpGames, BeginLoading, EndLoadingAfterFault, ShowOffer,
            OpenFolderAt, OpenGamesList, ReportUnexpected, ObserveAsync, task => FlowTask = task);
        Gate = gate;
        Theme = new ThemeSwitcher(gate);
        ShowColumns = true;

        // A game that has not been checked has no Back up (UI-SPEC section 12.2); the gate adds the queue.
        BackUpCommand = Gate.MakeStart(_actions.BackUpSelected, () => _catalog is { Fatal: null } && Rows.SelectedRow is { CanBackUp: true });
        CancelCommand = Gate.MakeCancel(engine.Queue.CancelCurrent);

        // The menus act on the row they were opened from and take it as the parameter; a shortcut acts on the selection (APP-12).
        BackUpRowCommand = Gate.MakeStart<RowViewModel>(_actions.BackUpRow, row => _catalog is { Fatal: null } && row is { CanBackUp: true });
        BackUpAnywayRowCommand = Gate.MakeStart<RowViewModel>(_actions.BackUpAnywayRow, row => _catalog is { Fatal: null } && row is { CanBackUp: true });
        RefreshCommand = Gate.MakeStart(Refresh);
        ChooseBackupFolderCommand = Gate.MakeStart(_actions.ChooseBackupFolder);
        ChangeSaveFolderCommand = Gate.MakeStart<RowViewModel>(ChangeSaveFolder, row => _catalog is { Fatal: null } && row is not null);

        // Restore: Ctrl+R on the selection, the menu on its row, the button on one backup of the pane. The lock of an open interrupted
        // restore sits in the row's CanRestore, so all three read it (R-01).
        RestoreCommand = Gate.MakeStart(_actions.RestoreSelected, () => _catalog is { Fatal: null } && Rows.SelectedRow is { CanRestore: true });
        RestoreRowCommand = Gate.MakeStart<RowViewModel>(_actions.RestoreRow, row => _catalog is { Fatal: null } && row is { CanRestore: true });
        RestoreBackupCommand = Gate.MakeStart<BackupEntry>(_actions.RestoreEntry, entry => _catalog is { Fatal: null } && entry is not null && Rows.SelectedRow is { CanRestore: true });
        RestoreSelectedGamesCommand = Gate.MakeStart(_actions.RestoreSelectedGames, () => _catalog is { Fatal: null } && Rows.SelectedIds.Count > 0);
        OpenFolderCommand = Gate.MakeWindowAction<string>(OpenFolderAt, path => !string.IsNullOrEmpty(path));

        // The band's "Back up n games" and the several-games view's "Back up selected" start one bulk operation each, over the same rules as their labels.
        BackUpGamesCommand = Gate.MakeStart(_actions.BackUpGames, () => _catalog is { Fatal: null } && BackupActions.ChangedTargets(Rows.InListOrder).Count > 0);
        BackUpSelectedCommand = Gate.MakeStart(_actions.BackUpSelectedGames, () => _catalog is { Fatal: null } && _actions.SelectedTargets().Count > 0);
        _reopen = Gate.MakeStart(_start.Reopen, () => _start.HasOffer && !IsLoading && _refreshing == 0);
        _openLog = Gate.MakeWindowAction<object>(_ => OpenLogFolder(), _ => _log is not null);
        _about = Gate.MakeWindowAction<object>(_ => ShowAbout());
        ShowBackupFolderCommand = Gate.MakeWindowAction<object>(_ => _actions.ShowBackupFolder());
        DismissRunResultCommand = Gate.MakeWindowAction<object>(_ => Band.DismissResult());
        OpenSaveFolderCommand = Gate.MakeWindowAction<RowViewModel>(OpenSaveFolder, row => row is not null);
        OpenGamesListCommand = Gate.MakeWindowAction<object>(_ => OpenGamesList());
        Rows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RowListViewModel.SelectedGameId))
            {
                BackUpCommand.NotifyCanExecuteChanged();
                RestoreCommand.NotifyCanExecuteChanged();
                RestoreBackupCommand.NotifyCanExecuteChanged();
            }

            if (e.PropertyName is nameof(RowListViewModel.SelectedIds) or nameof(RowListViewModel.SelectedGameId))
            {
                BackUpSelectedCommand.NotifyCanExecuteChanged();
                RestoreSelectedGamesCommand.NotifyCanExecuteChanged();
            }
        };
        Rows.StateApplied += (_, _) =>
        {
            BackUpCommand.NotifyCanExecuteChanged();
            BackUpRowCommand.NotifyCanExecuteChanged();
            RestoreCommand.NotifyCanExecuteChanged();
            RestoreRowCommand.NotifyCanExecuteChanged();
            RestoreBackupCommand.NotifyCanExecuteChanged();
            DeleteBackup.Command.NotifyCanExecuteChanged();
            BackUpGamesCommand.NotifyCanExecuteChanged();
            BackUpSelectedCommand.NotifyCanExecuteChanged();
            RestoreSelectedGamesCommand.NotifyCanExecuteChanged();
        };
        engine.Queue.AttachObserver(new QueueBridge(ui, Rows, Gate, Band, text => StatusText = text, exception => ReportUnexpected(exception, CrashActivity.Background), log, clock));

        // Relative times move on without a sweep: once a minute, on the UI thread, from the injected clock.
        _minute = clock.CreateTimer(_ => ui.Post(OnMinute), null, MinuteTick, MinuteTick);
    }

    /// <summary>The machine-level settings of this run (APP-09), or null when the window runs without a settings file.</summary>
    internal SettingsKeeper? Settings { get; }

    /// <summary>
    /// Records what the settings keep of this run once the window may close: where it stands and which game is selected. The game is
    /// only recorded when a list was shown, so a close during the start does not forget it. Nothing is read or written here; the save
    /// is made at exit, within its bound.
    /// </summary>
    internal void NoteClosing(WindowPlacement? placement)
    {
        _log?.Write(LogLevel.Info, "window closing");
        if (Settings is null)
        {
            return;
        }

        Settings.NoteWindow(placement);
        if (_catalog is not null && Rows.TotalCount > 0)
        {
            Settings.NoteGame(Rows.SelectedGameId?.Value);
        }
    }

    /// <summary>The file name of the games list the Settings menu offers to reopen; empty when there is none or it cannot be used.</summary>
    [ObservableProperty]
    public partial string ReopenName { get; private set; } = string.Empty;

    /// <summary>The path of the offered list, or why it is not offered.</summary>
    [ObservableProperty]
    public partial string ReopenToolTip { get; private set; } = string.Empty;

    /// <summary>Opens the games list the last run had open (Settings menu); disabled while it is the open one, unknown or gone.</summary>
    public RelayCommand ReopenCommand => _reopen;

    /// <summary>The marker of the games list that is open, in flight; the exit waits for it before it clears the marker.</summary>
    internal Task MarkerTask
    {
        get => _start.MarkerTask;
        set => _start.MarkerTask = value;
    }

    /// <summary>The check of the Reopen offer in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ReopenTask => _start.ReopenTask;

    /// <summary>Opens the folder of the log file (Settings menu and About).</summary>
    public RelayCommand<object> OpenLogFolderCommand => _openLog;

    /// <summary>Shows the About dialog.</summary>
    public RelayCommand<object> AboutCommand => _about;

    /// <summary>The theme choice of the Settings menu, for this run only (D-01).</summary>
    public ThemeSwitcher Theme { get; }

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

    /// <summary>The one way a flow asks the player a question (07-07).</summary>
    internal IShellDialogs Dialogs { get; }

    /// <summary>The one snackbar of the window.</summary>
    public SnackbarViewModel Snackbar { get; }

    /// <summary>Decides what closing the window does while something runs; the window's closing event asks it.</summary>
    internal CloseCoordinator Closing { get; }

    /// <summary>Backs up the selected game.</summary>
    public RelayCommand BackUpCommand { get; }

    /// <summary>Cancels the running operation.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>Backs up the game of the row a menu was opened from; the row is the parameter.</summary>
    public RelayCommand<object> BackUpRowCommand { get; }

    /// <summary>Backs up the game of the row a menu was opened from and writes a new archive although nothing changed.</summary>
    public RelayCommand<object> BackUpAnywayRowCommand { get; }

    /// <summary>Restores the newest backup of the selected game (Ctrl+R); it always asks first.</summary>
    public RelayCommand RestoreCommand { get; }

    /// <summary>Restores the newest backup of the game of the row a menu was opened from; the row is the parameter.</summary>
    public RelayCommand<object> RestoreRowCommand { get; }

    /// <summary>Restores one backup of the selected game; the <see cref="BackupEntry"/> of the pane is the parameter.</summary>
    public RelayCommand<object> RestoreBackupCommand { get; }

    /// <summary>Restores the newest backup of every selected game, one after the other, asking before each (the several-games view).</summary>
    public RelayCommand RestoreSelectedGamesCommand { get; }

    /// <summary>Opens a folder in Explorer, such as the one a leftover warning names; the path is the parameter.</summary>
    public RelayCommand<object> OpenFolderCommand { get; }

    /// <summary>Backs up every game that needs it, in list order.</summary>
    public RelayCommand BackUpGamesCommand { get; }

    /// <summary>Backs up the ticked games, whatever their state.</summary>
    public RelayCommand BackUpSelectedCommand { get; }

    /// <summary>Opens the backup folder, from the result of a bulk run.</summary>
    public RelayCommand<object> ShowBackupFolderCommand { get; }

    /// <summary>Closes the result of a bulk run.</summary>
    public RelayCommand<object> DismissRunResultCommand { get; }

    /// <summary>Reads the games list again and checks every game; the selection stays.</summary>
    public RelayCommand RefreshCommand { get; }

    /// <summary>The band's Choose backup folder button when the backup folder cannot be reached: the same folder dialog as the first backup (BHV-UI-195).</summary>
    public RelayCommand ChooseBackupFolderCommand { get; }

    /// <summary>Opens the Change save folder dialog of the game of the row a menu or a notice was used on; the row is the parameter (UI-SPEC section 9).</summary>
    public RelayCommand<object> ChangeSaveFolderCommand { get; }

    /// <summary>Add a game: its command opens the dialog (APP-13).</summary>
    public AddGameFlow AddGame { get; }

    /// <summary>Remove from list: its command asks first and takes the row as the parameter (APP-13).</summary>
    public RemoveGameFlow RemoveGame { get; }

    /// <summary>Find games on this PC: its command starts the scan (APP-13).</summary>
    public FindGamesFlow FindGames { get; }

    /// <summary>Delete one backup: its command takes the <see cref="BackupEntry"/> of the pane, asks first and never deletes while a restore of the game is unfinished (APP-13, D-02).</summary>
    public DeleteBackupFlow DeleteBackup { get; }

    /// <summary>Opens the save folder of the row a menu or the Open link was used on; the row is the parameter.</summary>
    public RelayCommand<object> OpenSaveFolderCommand { get; }

    /// <summary>Opens the games list in the editor.</summary>
    public RelayCommand<object> OpenGamesListCommand { get; }

    /// <summary>The refresh in flight, for a test to wait for; completed when none runs.</summary>
    internal Task RefreshTask { get; private set; } = Task.CompletedTask;

    /// <summary>Completed while no check and no other operation runs, for a test to wait for.</summary>
    internal Task SweepSettled => _engine.Queue.Drained;

    /// <summary>The presentation of the last result in flight (a dialog that is open), for a test to wait for; completed when none is.</summary>
    internal Task ResultTask => _actions.ResultTask;

    /// <summary>The folder flow in flight: the first-backup dialog, its write and the backup that follows; completed when none runs. For a test to wait for.</summary>
    internal Task FlowTask { get; private set; } = Task.CompletedTask;

    /// <summary>The last platform call in flight, for a test to wait for; completed when none runs.</summary>
    internal Task OpenTask { get; private set; } = Task.CompletedTask;

    /// <summary>True when the catalog loaded and holds no game: the window shows the first-run centre and no band (UI-SPEC section 11).</summary>
    [ObservableProperty]
    public partial bool ShowFirstRun { get; private set; }

    /// <summary>True while the list and the detail pane are shown; false for the first-run centre.</summary>
    [ObservableProperty]
    public partial bool ShowColumns { get; private set; }

    /// <summary>True from the start of the app until the games list was read: the window says it is checking the games.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>True when the games list could not be used at all: the window shows the reason and Refresh, not the first-run centre (G10).</summary>
    [ObservableProperty]
    public partial bool ShowListNotLoaded { get; private set; }

    /// <summary>The reason the games list could not be loaded, for the window message; null while it could.</summary>
    [ObservableProperty]
    public partial string? ListNotLoadedText { get; private set; }

    /// <summary>How to go on from a games list that could not be loaded, or null when its reason says it already.</summary>
    [ObservableProperty]
    public partial string? ListNotLoadedHint { get; private set; }

    /// <summary>The start in flight, for a test to wait for; completed when none runs.</summary>
    internal Task StartTask => _start.StartTask;

    /// <summary>
    /// Runs the ordered start (UI-SPEC section 12.5): the games list is read and shown, recovery looks after an interrupted restore, leftover
    /// folders are reported, the damaged-list report is shown, the check of the games starts and the reminder asks. The window is
    /// shown already; it says it is checking until the games list was read. The task never throws: a failure reaches the window as its
    /// status text (WR-07), and a step that failed does not stop the ones after it.
    /// </summary>
    internal Task StartAsync() => _start.StartAsync();

    // The start shows the "checking" state: the list and the centres are hidden until the games list was read.
    private void BeginLoading()
    {
        // The result of a bulk run belongs to the list it ran on.
        Band.DismissResult();
        IsLoading = true;
        ShowColumns = false;
        ShowFirstRun = false;
        ShowListNotLoaded = false;
    }

    // A step of the start that threw: a load that failed leaves the "checking" state. UI thread.
    private void EndLoadingAfterFault()
    {
        if (IsLoading && _catalog is not null)
        {
            // The list before is gone from the window and the one that was chosen could not be read: say so and leave Refresh.
            _catalog = null;
            _sweep.Invalidate();
            Rows.Clear();
            Detail.ForgetResults();
            Detail.SetCatalog(null, null);
            ListNotLoadedText = Messages.Describe(OperationError.Of(ErrorCode.CatalogUnreadable, _catalogPath));
            ListNotLoadedHint = Strings.NotLoaded_Hint;
            ShowListNotLoaded = true;
            IsLoading = false;
            return;
        }

        IsLoading = false;
        ShowColumns = _catalog is null || ShowColumns;
    }

    private void ShowOffer(string name, string toolTip)
    {
        ReopenName = name;
        ReopenToolTip = toolTip;
        _reopen.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Writes the one log line that says how long the window took from the first line of the start to its first rendered frame (APP-11).
    /// Once per start, whatever calls it again.
    /// </summary>
    /// <param name="startedAt">The <see cref="TimeProvider.GetTimestamp"/> value taken at the first line of the start.</param>
    internal void NoteWindowUsable(long startedAt)
    {
        if (_usableLogged)
        {
            return;
        }

        _usableLogged = true;
        _log?.Write(LogLevel.Info, $"window usable after {(long)_clock.GetElapsedTime(startedAt).TotalMilliseconds} ms");
    }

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
        CatalogLoad load = await ReadCatalogAsync(cancellationToken).ConfigureAwait(false);
        await ShowCatalogAsync(load, cancellationToken).ConfigureAwait(false);
    }

    // The file is read on the thread pool: opening a games list on a share that does not answer must not hold the window.
    private Task<CatalogLoad> ReadCatalogAsync(CancellationToken cancellationToken) =>
        Task.Run(() => _engine.LoadCatalogAsync(_catalogPath, cancellationToken), cancellationToken);

    // Shows a load in the window and starts the background check of its games. A load of its own (Refresh) and the list the session
    // holds after a change both come through here, so the rows never come from two places.
    private async Task ShowCatalogAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        GameId[] games = await ShowRowsAsync(load, cancellationToken).ConfigureAwait(false);
        StartSweep(load, games);
    }

    // Puts the games of a load in the window, every one as Checking until its check arrives, and returns their ids.
    private async Task<GameId[]> ShowRowsAsync(CatalogLoad load, CancellationToken cancellationToken, bool selectAtStart = false, bool useLastGame = true)
    {
        (GameId Id, string Name, DateTime? NewestBackupAt)[] games = [];
        string? backupRoot = null;
        RootInfo? root = null;
        if (load.Fatal is null)
        {
            (games, root) = await Task.Run(() => ReadGames(load), cancellationToken).ConfigureAwait(false);
            backupRoot = root.Path;
        }

        if (load.Fatal is { } fatal)
        {
            _log?.Write(LogLevel.Warning, $"games list not loaded: {fatal.Code}");
        }
        else
        {
            _log?.Write(LogLevel.Info, $"games list loaded: {games.Length} games, {load.Problems.Count} problems");
        }

        _ui.Post(() =>
        {
            if (_shownPath is { } shown && !SettingsKeeper.SamePath(shown, _catalogPath))
            {
                Rows.Clear();
                Detail.ForgetResults();
            }

            _shownPath = _catalogPath;
            _catalog = load;
            StatusText = null;
            Rows.Load(games, load.Layout);
            Detail.SetCatalog(load, backupRoot);
            if (root is not null)
            {
                // The status bar names the folder now; the check of the games, which recovery holds back, adds the free space.
                StatusBar.SetRoot(root);
            }

            ListNotLoadedText = CatalogReport.NotLoadedText(load);
            ListNotLoadedHint = CatalogReport.NotLoadedHint(load);
            ShowListNotLoaded = load.Fatal is not null;
            ShowFirstRun = load.Fatal is null && games.Length == 0;
            ShowColumns = !ShowFirstRun && !ShowListNotLoaded;
            IsLoading = false;
            BackUpCommand.NotifyCanExecuteChanged();
            AddGame.Command.NotifyCanExecuteChanged();
            FindGames.Command.NotifyCanExecuteChanged();
            if (selectAtStart)
            {
                _start.SelectAtStart(useLastGame);
            }
        });

        return [.. games.Select(game => game.Id)];
    }

    // The list is posted first, so no result can arrive for a row that does not exist yet.
    private void StartSweep(CatalogLoad load, GameId[] games)
    {
        _sweep.Invalidate();
        if (load.Fatal is null)
        {
            _sweep.Start(load, games);
        }
    }

    /// <summary>The last report of an unexpected error in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ReportTask { get; private set; } = Task.CompletedTask;

    // The texts of the reports that are open or wait for their turn.
    private readonly ConcurrentDictionary<string, bool> _openReports = new(StringComparer.Ordinal);

    /// <summary>
    /// Reports a failure nobody expected: to the log, to the window as a dialog, never by closing the app. Callable from any thread. The
    /// same report again, while the first is open or waits behind another dialog, goes to the log only.
    /// </summary>
    internal void ReportUnexpected(Exception exception, CrashActivity activity)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // The whole exception goes to the log, which is where the details belong; the dialog shows only the report.
        _log?.Write(LogLevel.Error, $"unexpected error ({activity}): {exception}");
        _ui.Post(() =>
        {
            StatusText = Strings.Shell_OperationFaulted;
            ReportTask = Task.WhenAll(ReportTask, ShowReportAsync(exception, activity));
        });
    }

    // A failure while the report is shown is swallowed: it was logged already, and a report must never fail in turn.
#pragma warning disable CA1031
    private async Task ShowReportAsync(Exception exception, CrashActivity activity)
    {
        DialogRequest request = CrashReport.Request(exception, activity, OpenLogFolder);
        string text = string.Join('\n', request.Body);
        if (!_openReports.TryAdd(text, true))
        {
            return;
        }

        try
        {
            await Dialogs.ShowAsync(request).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Nothing more to say to the player.
        }
        finally
        {
            _openReports.TryRemove(text, out _);
        }
    }
#pragma warning restore CA1031


    // The newest backup of each game seeds its row until the check arrives; the folder and the listing are read here, off the UI thread.
    private ((GameId Id, string Name, DateTime? NewestBackupAt)[] Games, RootInfo Root) ReadGames(CatalogLoad load)
    {
        var root = _engine.ResolveBackupRoot(load);
        string? backupRoot = root.IsSuccess ? root.Value : null;

        // One probe instead of one wait per game: on a share that does not answer every listing would run into its timeout.
        BackupRootPresence presence = _engine.ProbeRoot(backupRoot);
        bool reachable = presence == BackupRootPresence.Available;
        List<(GameId, string, DateTime?)> games = [];
        foreach (CatalogGame game in load.Data.Games)
        {
            GameId? id = GameId.Create(game.Id);
            if (id is null)
            {
                continue;
            }

            // The listing is newest first.
            DateTime? newest = reachable && _engine.ListArchives(backupRoot, id).Archives is [var latest, ..] ? latest.TakenAt : null;
            games.Add((id, game.DisplayName, newest));
        }

        return ([.. games], new RootInfo(backupRoot, presence, null));
    }

    /// <summary>Stops the minute timer.</summary>
    public void Dispose()
    {
        _minute.Dispose();
        Snackbar.Dispose();
    }

    // The probe the sweep made at its start: rows, band and status bar all read it, none of them probes.
    private void OnRoot(RootInfo info)
    {
        if (info.Presence is { } presence)
        {
            Rows.SetRoot(presence);
        }

        _rootInfo = info;
        Band.SetRoot(info);
        StatusBar.SetRoot(info);
    }

    // Only a report of the operation that runs now moves anything.
    private void OnProgress(OperationProgress progress)
    {
        if (Band.Report(progress))
        {
            Rows.SetPercent(Band.GamePercent is { } percent ? (int)Math.Floor(percent) : null);
        }
    }

    private void OnMinute()
    {
        Rows.RefreshTimes();
        Detail.Reword();
    }

    // What the questions of the close flow name: the game, the backup, the place in a run. Read on the UI thread when the window is closed.
    private CloseFacts CloseFactsNow()
    {
        OperationState state = _engine.Queue.Current;
        RowViewModel? row = state.CurrentGame is { } game ? Rows.Find(game) : null;
        DateTime? archive = state.CurrentGame is { } restoring ? Rows.RestoringArchive(restoring)?.TakenAt : null;
        (int place, int total, int finished) = Band.RunProgress(state);

        // The copy to a new backup folder names its folders in the question; any other operation has none.
        (string From, string To)? copy = _rootChange.ActiveCopy;
        return new CloseFacts(row?.Name, archive, place, total, finished, copy?.From, copy?.To);
    }

    /// <summary>The read of the backup lists that the last Restore started with; for a test that waits for it.</summary>
    internal Task RestoreListTask => _actions.RestoreListTask;

    private void OpenFolderAt(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            OpenTask = RunOpenAsync(() => _platform.OpenFolder(path), path, isFolder: false);
        }
    }

    private bool QueueMayStart => CommandGate.CanStartIn(_engine.Queue.Current);

    private void ShowArchiveFolder(string archivePath)
    {
        string? folder = System.IO.Path.GetDirectoryName(archivePath);
        if (folder is not null)
        {
            OpenTask = RunOpenAsync(() => _platform.OpenFolder(folder), folder, isFolder: false);
        }
    }

    // One load at a time is enough: the gate disables Refresh while anything but a sweep runs, and a second load invalidates the first sweep.
    private void Refresh()
    {
        Band.DismissResult();
        _refreshing++;
        _reopen.NotifyCanExecuteChanged();
        RefreshTask = ObserveAsync(async () =>
        {
            try
            {
                await LoadAsync(CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                _ui.Post(() =>
                {
                    _refreshing--;
                    _reopen.NotifyCanExecuteChanged();
                });
            }
        });
    }

    private void OpenSaveFolder(RowViewModel? row)
    {
        if (row is null || _catalog is not { } catalog)
        {
            return;
        }

        string? template = catalog.Data.Games.FirstOrDefault(game => game.Id == row.Id.Value)?.SaveDirTemplate;
        string? folder = template is null ? null : _engine.ResolveSaveFolder(template);
        if (folder is null)
        {
            StatusText = Strings.Open_NoSaveFolder;
            return;
        }

        OpenTask = RunOpenAsync(() => _platform.OpenFolder(folder), folder, isFolder: true);
    }

    // The dialog of the one guided fix of a blocked game. Its words and the folder it shows are taken here, on the UI thread, before the first await.
    private void ChangeSaveFolder(RowViewModel? row)
    {
        if (row is null || _catalog is not { } catalog)
        {
            return;
        }

        string? template = catalog.Data.Games.FirstOrDefault(game => game.Id == row.Id.Value)?.SaveDirTemplate;
        string current = template is null ? string.Empty : _engine.ResolveSaveFolder(template) ?? template;
        string? problem = BlockedNotice.For(row.State, row.Name)?.Message;
        GameId game = row.Id;
        string name = row.Name;
        FlowTask = ObserveAsync(async () =>
        {
            CatalogChangeResult? result = await _changeSaveFolder.RunAsync(catalog, game, name, current, problem, CancellationToken.None).ConfigureAwait(false);
            if (result is { Outcome: CatalogChangeOutcome.Saved })
            {
                _ui.Post(() => Snackbar.Show(Format(Strings.ChangeSave_Saved, name)));
            }
        });
    }

    partial void OnIsLoadingChanged(bool value) => _reopen.NotifyCanExecuteChanged();

    // The log folder may not exist before the first entry, so it is made first; Explorer then has something to open.
    private void OpenLogFolder() => OpenTask = OpenLogFolderAsync();

    private async Task OpenLogFolderAsync()
    {
        if (_log is not { } log)
        {
            return;
        }

        await log.EnsureFolderAsync().ConfigureAwait(false);
        string folder = log.Folder;
        await RunOpenAsync(() => _platform.OpenFolder(folder), folder, isFolder: false).ConfigureAwait(false);
    }

    // About is one dialog with one default Close; its links leave the dialog open (UI-SPEC section 9).
    private void ShowAbout()
    {
        var about = AboutViewModel.FromAssembly(typeof(ShellViewModel).Assembly, OpenLogFolder, _platform.OpenGuide, _platform.CopyText);
        var request = new DialogRequest(
            Strings.About_Name,
            DialogSeverity.Info,
            [],
            [new DialogButton("close", Strings.About_Close, IsDefault: true, IsDismiss: true)],
            Content: about);
        FlowTask = ObserveAsync(() => Dialogs.ShowAsync(request));
    }

    private void OpenGamesList() => OpenTask = RunOpenAsync(() => _platform.OpenInEditor(_catalogPath), _catalogPath, isFolder: false);

    // The platform call runs on the pool: a dead share must not freeze the window. The words are chosen here, on the UI thread.
    private async Task RunOpenAsync(Func<OpenResult> open, string path, bool isFolder)
    {
        OpenResult result = await Task.Run(open).ConfigureAwait(false);
        _ui.Post(() => ReportOpen(result, path, isFolder));
    }

    // A failure is never silent (BHV-UI-006, BHV-UI-028). Success needs no words yet: Explorer or the editor is the answer.
    private void ReportOpen(OpenResult result, string path, bool isFolder)
    {
        if (result.Outcome == OpenOutcome.OpenedInExplorer)
        {
            // Worth a word but not a failure, so not in the red text of the status bar.
            Snackbar.Show(Format(Strings.Open_OpenedInExplorer, path));
        }

        StatusText = result.Outcome switch
        {
            OpenOutcome.Opened or OpenOutcome.OpenedInExplorer => null,
            OpenOutcome.NotFound => isFolder ? Strings.Open_NoSaveFolder : Strings.Open_NotFound,
            _ => Format(Strings.Open_Failed, path, result.Detail ?? string.Empty),
        };
    }

    internal static string Format(string template, params object[] arguments) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, System.Text.CompositeFormat.Parse(template), arguments);

    // A task that nobody awaits must not lose its failure: it becomes the status text, as a body that throws does.
#pragma warning disable CA1031 // Whatever a reload throws must reach the player as a sentence, not vanish in an unobserved task.
    private async Task ObserveAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            ReportUnexpected(exception, CrashActivity.Action);
        }
    }
#pragma warning restore CA1031
}
