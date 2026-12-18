using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Operations;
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
    private readonly BackupActions _backup;
    private readonly RestoreActions _restore;
    private int _restoreVersion;
    private readonly StatusSweep _sweep;
    private readonly ITimer _minute;
    private readonly TimeProvider _clock;
    private readonly BackupFollowUps _followUps;
    private readonly CatalogChanges _changes;
    private readonly BackupFolderChooser _chooser;
    private readonly ChangeSaveFolderFlow _changeSaveFolder;
    private readonly RootChangeFlow _rootChange;
    private CatalogLoad? _catalog;
    private readonly StartupFlow _startup;
    private readonly RecoveryFlow _recovery;
    private GameId[] _startGames = [];
    private RootInfo? _rootInfo;
    private readonly FileLog? _log;
    private bool _usableLogged;
    private readonly RelayCommand _reopen;
    private readonly StartupFlow _reopenFlow;
    private string? _reopenPath;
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
        _backup = new BackupActions(engine, ui, _sweep, new ProgressSink(ui, OnProgress), OnBackupResult, (game, result) => Detail.RecordBackupResult(game, result));
        _restore = new RestoreActions(engine, dialogs, ui, _sweep, clock, new ProgressSink(ui, OnProgress), target =>
            {
                Rows.BeginRestore(target.Id, target.Archive);
                Band.SetRestore(target.Place, target.Total, target.Archive.TakenAt);
            },
            OnRestoreResult,
            (target, outcome) => Detail.RecordRestoreResult(target.Id, target.Name, outcome));
        var copyYield = new CopyDialogYield();
        Closing = new CloseCoordinator(engine.Queue, new YieldingDialogs(dialogs, copyYield), clock, CloseFactsNow);
        _followUps = new BackupFollowUps(ShowArchiveFolder, game => BackUpIfIdle(game, anyway: true), ChooseBackupFolder, CheckAgain);
        _changes = new CatalogChanges(engine, dialogs, catalogPath, load => ShowCatalogAsync(load, CancellationToken.None), OpenGamesList);
        _chooser = new BackupFolderChooser(engine, platform, dialogs, ui);
        _changeSaveFolder = new ChangeSaveFolderFlow(engine, platform, dialogs, ui, _changes);
        _rootChange = new RootChangeFlow(engine, _chooser, _changes, dialogs, ui, text => ui.Post(() => Snackbar.Show(text)), copyYield, clock);
        Gate = gate;
        ShowColumns = true;

        // A game that has not been checked has no Back up (UI-SPEC section 12.2); the gate adds the queue.
        BackUpCommand = Gate.MakeStart(BackUpSelected, () => _catalog is { Fatal: null } && Rows.SelectedRow is { CanBackUp: true });
        CancelCommand = Gate.MakeCancel(engine.Queue.CancelCurrent);

        // The menus act on the row they were opened from and take it as the parameter; a shortcut acts on the selection (APP-12).
        BackUpRowCommand = Gate.MakeStart<RowViewModel>(BackUpRow, row => _catalog is { Fatal: null } && row is { CanBackUp: true });
        BackUpAnywayRowCommand = Gate.MakeStart<RowViewModel>(BackUpAnywayRow, row => _catalog is { Fatal: null } && row is { CanBackUp: true });
        RefreshCommand = Gate.MakeStart(Refresh);
        ChooseBackupFolderCommand = Gate.MakeStart(ChooseBackupFolder);
        ChangeSaveFolderCommand = Gate.MakeStart<RowViewModel>(ChangeSaveFolder, row => _catalog is { Fatal: null } && row is not null);

        // Restore: Ctrl+R on the selection, the menu on its row, the button on one backup of the pane. The lock of an open interrupted
        // restore sits in the row's CanRestore, so all three read it (R-01).
        RestoreCommand = Gate.MakeStart(RestoreSelected, () => _catalog is { Fatal: null } && Rows.SelectedRow is { CanRestore: true });
        RestoreRowCommand = Gate.MakeStart<RowViewModel>(RestoreRow, row => _catalog is { Fatal: null } && row is { CanRestore: true });
        RestoreBackupCommand = Gate.MakeStart<BackupEntry>(RestoreEntry, entry => _catalog is { Fatal: null } && entry is not null && Rows.SelectedRow is { CanRestore: true });
        RestoreSelectedGamesCommand = Gate.MakeStart(RestoreSelectedGames, () => _catalog is { Fatal: null } && Rows.SelectedIds.Count > 0);
        OpenFolderCommand = Gate.MakeWindowAction<string>(OpenFolderAt, path => !string.IsNullOrEmpty(path));

        // The band's "Back up n games" and the several-games view's "Back up selected" start one bulk operation each, over the same rules as their labels.
        BackUpGamesCommand = Gate.MakeStart(BackUpGames, () => _catalog is { Fatal: null } && BackupActions.ChangedTargets(Rows.InListOrder).Count > 0);
        BackUpSelectedCommand = Gate.MakeStart(BackUpSelectedGames, () => _catalog is { Fatal: null } && SelectedTargets().Count > 0);
        _reopen = Gate.MakeStart(Reopen, () => _reopenPath is not null && !IsLoading);
        _openLog = Gate.MakeWindowAction<object>(_ => OpenLogFolder(), _ => _log is not null);
        _about = Gate.MakeWindowAction<object>(_ => ShowAbout());
        ShowBackupFolderCommand = Gate.MakeWindowAction<object>(_ => ShowBackupFolder());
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
            BackUpGamesCommand.NotifyCanExecuteChanged();
            BackUpSelectedCommand.NotifyCanExecuteChanged();
            RestoreSelectedGamesCommand.NotifyCanExecuteChanged();
        };
        engine.Queue.AttachObserver(new QueueBridge(ui, Rows, Gate, Band, text => StatusText = text, exception => ReportUnexpected(exception, CrashActivity.Background), log, clock));

        // Relative times move on without a sweep: once a minute, on the UI thread, from the injected clock.
        _minute = clock.CreateTimer(_ => ui.Post(OnMinute), null, MinuteTick, MinuteTick);

        _recovery = new RecoveryFlow(engine, dialogs, clock, new ProgressSink(ui, OnProgress), OpenFolderAt);
        _startup = new StartupFlow(
            new StartupSteps(LoadStepAsync, RecoverStepAsync, LeftoversStepAsync, ReportStepAsync, SweepStepAsync, RemindStepAsync),
            OnStartupFault);

        // Reopen goes through the same steps without the ones that belong to the launch: no recovery (it ran at the start), no settings
        // snackbar and no reminder, which is asked once per launch (UI-SPEC section 12.5, BHV-UI-224).
        _reopenFlow = new StartupFlow(
            new StartupSteps(ReopenLoadStepAsync, _ => Task.FromResult(false), LeftoversStepAsync, ReportStepAsync, (load, _) => { StartSweep(load, _startGames); return Task.CompletedTask; }, (_, _, _) => Task.CompletedTask),
            OnStartupFault);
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
    internal Task MarkerTask { get; set; } = Task.CompletedTask;

    /// <summary>The check of the Reopen offer in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ReopenTask { get; private set; } = Task.CompletedTask;

    /// <summary>Opens the folder of the log file (Settings menu and About).</summary>
    public RelayCommand<object> OpenLogFolderCommand => _openLog;

    /// <summary>Shows the About dialog.</summary>
    public RelayCommand<object> AboutCommand => _about;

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

    /// <summary>Opens the save folder of the row a menu or the Open link was used on; the row is the parameter.</summary>
    public RelayCommand<object> OpenSaveFolderCommand { get; }

    /// <summary>Opens the games list in the editor.</summary>
    public RelayCommand<object> OpenGamesListCommand { get; }

    /// <summary>The refresh in flight, for a test to wait for; completed when none runs.</summary>
    internal Task RefreshTask { get; private set; } = Task.CompletedTask;

    /// <summary>Completed while no check and no other operation runs, for a test to wait for.</summary>
    internal Task SweepSettled => _engine.Queue.Drained;

    /// <summary>The presentation of the last result in flight (a dialog that is open), for a test to wait for; completed when none is.</summary>
    internal Task ResultTask { get; private set; } = Task.CompletedTask;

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
    internal Task StartTask { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Runs the ordered start (UI-SPEC section 12.5): the games list is read and shown, recovery looks after an interrupted restore, leftover
    /// folders are reported, the damaged-list report is shown, the check of the games starts and the reminder asks. The window is
    /// shown already; it says it is checking until the games list was read. The task never throws: a failure reaches the window as its
    /// status text (WR-07), and a step that failed does not stop the ones after it.
    /// </summary>
    internal Task StartAsync()
    {
        Settings?.NoteCatalog(_catalogPath);
        _log?.Write(LogLevel.Info, $"start {AboutViewModel.VersionText(typeof(ShellViewModel).Assembly.GetName().Version)}, games list {_catalogPath}");
        ReopenTask = CheckReopenAsync();
        IsLoading = true;
        ShowColumns = false;
        ShowFirstRun = false;
        ShowListNotLoaded = false;
        StartTask = ObserveAsync(() => _startup.RunAsync(CancellationToken.None));
        return StartTask;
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
        if (load.Fatal is null)
        {
            (games, backupRoot) = await Task.Run(() => ReadGames(load), cancellationToken).ConfigureAwait(false);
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
            _catalog = load;
            StatusText = null;
            Rows.Load(games, load.Layout);
            Detail.SetCatalog(load, backupRoot);
            ListNotLoadedText = CatalogReport.NotLoadedText(load);
            ListNotLoadedHint = CatalogReport.NotLoadedHint(load);
            ShowListNotLoaded = load.Fatal is not null;
            ShowFirstRun = load.Fatal is null && games.Length == 0;
            ShowColumns = !ShowFirstRun && !ShowListNotLoaded;
            IsLoading = false;
            BackUpCommand.NotifyCanExecuteChanged();
            if (selectAtStart)
            {
                SelectAtStart(useLastGame);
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

    // The steps of the start. Each is a call the flow awaits; none holds the UI thread.
    private async Task<CatalogLoad> LoadStepAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await ReadCatalogAsync(cancellationToken).ConfigureAwait(false);
        _startGames = await ShowRowsAsync(load, cancellationToken, selectAtStart: Settings is not null).ConfigureAwait(false);
        return load;
    }

    // A Reopen shows the list without the game of the last run, which belongs to the list that was open then.
    private async Task<CatalogLoad> ReopenLoadStepAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await ReadCatalogAsync(cancellationToken).ConfigureAwait(false);
        _startGames = await ShowRowsAsync(load, cancellationToken, selectAtStart: true, useLastGame: false).ConfigureAwait(false);
        return load;
    }

    // UI-SPEC 12.1: the game that was selected when the app last closed, if it is still listed; else the first game of the list, which at
    // this moment is the first of "Needs you" because every game is still being checked. With no games, nothing. UI thread.
    private void SelectAtStart(bool useLastGame)
    {
        GameId? last = useLastGame && Settings?.LastGame is { } text ? GameId.Create(text) : null;
        RowViewModel? pick = last is { } id ? Rows.Find(id) : null;
        pick ??= Rows.InListOrder is [var first, ..] ? first : null;
        if (pick is not null)
        {
            Rows.SelectOnly(pick.Id);
        }
    }

    // An interrupted restore is looked after before anything else is checked, in one operation of the queue; true when it asked something.
    private async Task<bool> RecoverStepAsync(CancellationToken cancellationToken)
    {
        bool asked = await _recovery.RunAsync(cancellationToken).ConfigureAwait(false);
        _log?.Write(LogLevel.Info, $"recovery ended, a question was asked: {asked}");
        return asked;
    }

    // The folders earlier restores left behind are shown as a warning in the detail pane of their game, with no dialog (RST-10).
    private async Task LeftoversStepAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        if (load.Fatal is not null)
        {
            return;
        }

        IReadOnlyList<GameLeftover> found = await Task.Run(() => _engine.FindLeftoversAsync(load, cancellationToken), cancellationToken).ConfigureAwait(false);
        foreach (IGrouping<GameId, GameLeftover> game in found.GroupBy(leftover => leftover.Game))
        {
            LeftoverNotice[] notices = [.. game.Select(leftover => new LeftoverNotice(leftover.Folder.Path, FromThisRestore: false))];
            _ui.Post(() => Rows.SetLeftovers(game.Key, notices));
        }
    }


    // The report of damaged entries, or of a list that could not be loaded: one dialog, and the check waits for it to be answered.
    private async Task<bool> ReportStepAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        if (CatalogReport.For(load, _catalogPath, OpenGamesList) is not { } request)
        {
            return false;
        }

        await Dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);
        return true;
    }

    // The check of the games starts after the dialogs that hold it. A settings file that does not parse is reported here, once, as a
    // snackbar with the folder that holds it (G11): it is no reason to stop anything, and the file is left as it is.
    private Task SweepStepAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        StartSweep(load, _startGames);
        if (Settings is { Unparsable: true } settings)
        {
            _ui.Post(() => Snackbar.Show(Strings.Settings_Unparsable, Strings.Settings_OpenFolder, () => OpenFolderAt(settings.Folder)));
        }

        return Task.CompletedTask;
    }

    // The startup reminder (UI-SPEC 12.5, BHV-UI-194): last of the start, at most once per launch because the start runs once, and never when
    // an earlier step of it asked something. It waits until every game has a result, so the names are the games that are open now. A
    // reachable backup folder is required: with the drive away the band already says so. Yes runs what the band's button runs, after
    // the dialog is closed; nothing about the answer is stored (G1).
    private async Task RemindStepAsync(CatalogLoad load, bool dialogShown, CancellationToken cancellationToken)
    {
        if (dialogShown || load.Fatal is not null || _startGames.Length == 0)
        {
            return;
        }

        if (!await _sweep.WhenSettledAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (await OnUiAsync(ReminderNow).ConfigureAwait(false) is not { } reminder)
        {
            return;
        }

        if (await Dialogs.ShowAsync(reminder, cancellationToken).ConfigureAwait(false) == StartupReminder.BackUpId)
        {
            await OnUiAsync(() =>
            {
                if (QueueMayStart)
                {
                    BackUpGames();
                }

                return true;
            }).ConfigureAwait(false);
        }
    }

    // The dialog for the games that need a backup now, or null when there are none or the backup folder cannot be reached. UI thread.
    private DialogRequest? ReminderNow()
    {
        if (_rootInfo is { Presence: { } presence } && presence != BackupRootPresence.Available)
        {
            return null;
        }

        IReadOnlyList<RowViewModel> targets = BackupActions.ChangedTargets(Rows.InListOrder);
        if (targets.Count == 0)
        {
            return null;
        }

        ReminderGame[] games = [.. targets.Select(row => new ReminderGame(row.Name, row.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null))];
        string? drive = _rootInfo?.Path is { Length: > 0 } path ? VerdictBandViewModel.DriveOf(path) : null;
        return StartupReminder.For(games, drive, _rootInfo?.FreeBytes, System.Globalization.CultureInfo.CurrentCulture);
    }

    // Runs a read or an action on the UI thread and returns what it gave.
    private Task<T> OnUiAsync<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ui.Post(() =>
        {
            try
            {
                done.TrySetResult(work());
            }
#pragma warning disable CA1031 // The caller awaits the task, so the failure reaches it.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                done.TrySetException(exception);
            }
        });
        return done.Task;
    }

    /// <summary>The last report of an unexpected error in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ReportTask { get; private set; } = Task.CompletedTask;

    /// <summary>Reports a failure nobody expected: to the log, to the window as a dialog, never by closing the app. Callable from any thread.</summary>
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
        try
        {
            await Dialogs.ShowAsync(CrashReport.Request(exception, activity, OpenLogFolder)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Nothing more to say to the player.
        }
    }
#pragma warning restore CA1031

    // A step of the start that threw: the window says so, and a load that failed leaves the "checking" state.
    private void OnStartupFault(Exception exception)
    {
        _ui.Post(() =>
        {
            IsLoading = false;
            ShowColumns = _catalog is null || ShowColumns;
        });
        ReportUnexpected(exception, CrashActivity.Background);
    }

    // The newest backup of each game seeds its row until the check arrives; the folder and the listing are read here, off the UI thread.
    private ((GameId Id, string Name, DateTime? NewestBackupAt)[] Games, string? BackupRoot) ReadGames(CatalogLoad load)
    {
        var root = _engine.ResolveBackupRoot(load);
        string? backupRoot = root.IsSuccess ? root.Value : null;

        // One probe instead of one wait per game: on a share that does not answer every listing would run into its timeout.
        bool reachable = _engine.ProbeRoot(backupRoot) == BackupRootPresence.Available;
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

        return ([.. games], backupRoot);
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
    internal Task RestoreListTask { get; private set; } = Task.CompletedTask;

    private void RestoreSelected()
    {
        if (Rows.SelectedRow is { } row)
        {
            RestoreNewest(row);
        }
    }

    // Every selected game, in list order, with its newest backup that a restore without a picker takes.
    private void RestoreSelectedGames()
    {
        HashSet<GameId> selected = [.. Rows.SelectedIds];
        ListThen([.. Rows.InListOrder.Where(row => selected.Contains(row.Id))], (catalog, plan) => _restore.StartBulk(catalog, plan, ShowRestoreLine));
    }

    // Reads the backups of the games on the thread pool, because a share that does not answer must not hold the window (T-07-19), and
    // starts in one turn of the UI thread after that. What was asked for is dropped when a newer Restore was pressed, the games list was
    // read again, or something else runs or asks by then; the question of a restore names its game, so a late start surprises nobody.
    private void ListThen(IReadOnlyList<RowViewModel> rows, Action<CatalogLoad, BulkRestorePlan> start)
    {
        if (_catalog is not { } catalog)
        {
            return;
        }

        int version = ++_restoreVersion;
        RestoreListTask = ObserveAsync(async () =>
        {
            ArchiveListing[] listings = await Task.Run(() =>
            {
                string? root = BackupRootOf(catalog);
                return rows.Select(row => root is null ? new ArchiveListing(false, []) : _engine.ListArchives(root, row.Id)).ToArray();
            }).ConfigureAwait(false);
            _ui.Post(() =>
            {
                if (version != _restoreVersion || !ReferenceEquals(_catalog, catalog) || !Gate.CanStart)
                {
                    return;
                }

                BulkRestorePlan plan = RestoreActions.Plan([.. rows.Zip(listings)]);
                if (plan.Targets.Count == 0)
                {
                    // Nothing to restore: no operation starts and the line says why each game was left out.
                    ShowRestoreLine(RestoreActions.ResultText(plan, 0, [], []));
                    return;
                }

                start(catalog, plan);
            });
        });
    }

    private void ShowRestoreLine(string line)
    {
        if (!string.IsNullOrEmpty(line))
        {
            Snackbar.Show(line);
        }
    }

    private void RestoreRow(RowViewModel? row)
    {
        if (row is not null)
        {
            RestoreNewest(row);
        }
    }

    private void RestoreEntry(BackupEntry? entry)
    {
        if (entry is not null && Rows.SelectedRow is { } row)
        {
            StartRestore(row, entry.Archive);
        }
    }

    // The newest backup that is neither partial nor a v1 safety copy.
    private void RestoreNewest(RowViewModel row) => ListThen([row], (_, plan) => StartRestore(row, plan.Targets[0].Archive));

    private void StartRestore(RowViewModel row, StoredArchive archive)
    {
        if (_catalog is { } catalog)
        {
            _ = _restore.Start(catalog, new RestoreTarget(row.Id, row.Name, archive));
        }
    }

    private string? BackupRootOf(CatalogLoad catalog) =>
        _engine.ResolveBackupRoot(catalog) is { IsSuccess: true, Value: { } folder } ? folder : null;

    private void OpenFolderAt(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            OpenTask = RunOpenAsync(() => _platform.OpenFolder(path), path, isFolder: false);
        }
    }

    // The one place a restore outcome becomes words, on the UI thread: a snackbar, a dialog, or nothing.
    private void OnRestoreResult(RestoreTarget target, RestoreOutcome outcome) =>
        Show(RestoreActions.Present(target, outcome, System.Globalization.CultureInfo.CurrentCulture, ShowArchiveFolder));

    private void BackUpSelected()
    {
        if (Rows.SelectedGameId is { } game)
        {
            BackUp(game);
        }
    }

    private void BackUpRow(RowViewModel? row)
    {
        if (row is not null)
        {
            BackUp(row.Id);
        }
    }

    private void BackUpAnywayRow(RowViewModel? row)
    {
        if (row is not null)
        {
            BackUp(row.Id, anyway: true);
        }
    }

    private void BackUp(GameId game, bool anyway = false)
    {
        if (_catalog is not { } catalog)
        {
            return;
        }

        // With no backup folder in the games list the player is asked first (the entry step of every backup, single or bulk).
        if (!HasBackupFolder(catalog))
        {
            FlowTask = ObserveAsync(() => FirstBackupAsync(catalog, game, anyway));
            return;
        }

        // A busy queue answers "not started" and nothing is shown: the gate disabled the command already.
        _backup.Start(catalog, game, anyway);
    }

    private void BackUpGames() => BackUpMany(BackupActions.ChangedTargets(Rows.InListOrder));

    private void BackUpSelectedGames() => BackUpMany(SelectedTargets());

    // The ticked games (or the focused one) that are free, in list order, whatever their state.
    private IReadOnlyList<RowViewModel> SelectedTargets() =>
        BackupActions.SelectedTargets([.. Rows.SelectedIds.Select(Rows.Find).OfType<RowViewModel>()]);

    // One bulk backup. Like a single one it starts with the first-backup question when the games list names no backup folder.
    private void BackUpMany(IReadOnlyList<RowViewModel> rows)
    {
        if (_catalog is not { } catalog || rows.Count == 0)
        {
            return;
        }

        BulkTarget[] targets = [.. rows.Select(row => new BulkTarget(row.Id, row.Name, row.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null))];
        if (!HasBackupFolder(catalog))
        {
            FlowTask = ObserveAsync(() => FirstBulkAsync(catalog, targets));
            return;
        }

        StartBulk(catalog, targets);
    }

    private async Task FirstBulkAsync(CatalogLoad catalog, BulkTarget[] targets)
    {
        if (await EnsureBackupFolderAsync(catalog).ConfigureAwait(false) is { } withFolder)
        {
            await StartWhenIdleAsync(() => StartBulk(withFolder, targets)).ConfigureAwait(false);
        }
    }

    // The band and the rows learn the games before the queue reports the start; both are posted, so this may run on any thread and
    // the order stays the queue's: the post of the names, then the posts of the states.
    private StartResult StartBulk(CatalogLoad catalog, BulkTarget[] targets)
    {
        _ui.Post(() =>
        {
            Band.BeginRun(targets);
            Rows.ExpectBulk([.. targets.Select(target => target.Id)]);
        });
        StartResult result = _backup.StartBulk(catalog, targets);
        if (!result.IsStarted)
        {
            _ui.Post(() =>
            {
                Band.AbandonRun();
                Rows.ExpectBulk([]);
            });
        }

        return result;
    }

    // The backup folder is where the run's archives are; the folder opens like any other, on the pool.
    private void ShowBackupFolder()
    {
        if (_catalog is { } catalog && _engine.ResolveBackupRoot(catalog) is { IsSuccess: true, Value: { } folder })
        {
            OpenTask = RunOpenAsync(() => _platform.OpenFolder(folder), folder, isFolder: false);
        }
    }

    private static bool HasBackupFolder(CatalogLoad catalog) => !string.IsNullOrWhiteSpace(catalog.Data.BackupRootTemplate);

    // The entry step shared by single and bulk backups: the catalog to back up with, which holds a backup folder, or null when the
    // player cancelled or the writer refused (the player has been told which).
    private async Task<CatalogLoad?> EnsureBackupFolderAsync(CatalogLoad catalog) =>
        HasBackupFolder(catalog) ? catalog : await ChooseFolderAsync(catalog).ConfigureAwait(false);

    // Asks for the folder, writes it through the one catalog writer and returns what the session holds afterwards.
    private async Task<CatalogLoad?> ChooseFolderAsync(CatalogLoad catalog)
    {
        string? folder = await _chooser.ChooseAsync(catalog, CancellationToken.None).ConfigureAwait(false);
        if (folder is null)
        {
            _ui.Post(() => Snackbar.Show(Strings.Backup_NoFolderCancelled));
            return null;
        }

        CatalogChangeResult result = await _changes
            .ApplyAsync(data => data with { BackupRootTemplate = folder }, new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0))
            .ConfigureAwait(false);
        return result.Outcome == CatalogChangeOutcome.Saved ? _engine.CurrentCatalog : null;
    }

    private async Task FirstBackupAsync(CatalogLoad catalog, GameId game, bool anyway)
    {
        if (await EnsureBackupFolderAsync(catalog).ConfigureAwait(false) is { } withFolder)
        {
            await StartWhenIdleAsync(() => _backup.Start(withFolder, game, anyway)).ConfigureAwait(false);
        }
    }

    // The write that stored the folder may still be ending when the dialog is gone, so one start that finds the queue busy waits for it to be idle.
    private async Task StartWhenIdleAsync(Func<StartResult> start)
    {
        if (!start().IsStarted)
        {
            await _engine.Queue.Drained.ConfigureAwait(false);
            start();
        }
    }

    // A follow-up of a snackbar or of a dialog button may run while the dialog that carries it is still open, so it asks the queue, not
    // the gate: the gate also refuses while a dialog is open.
    private void BackUpIfIdle(GameId game, bool anyway)
    {
        if (QueueMayStart)
        {
            BackUp(game, anyway);
        }
    }

    private void CheckAgain()
    {
        if (QueueMayStart)
        {
            Refresh();
        }
    }

    private async Task ChooseOrChangeFolderAsync(CatalogLoad catalog)
    {
        if (HasBackupFolder(catalog))
        {
            await _rootChange.RunAsync(catalog, CancellationToken.None).ConfigureAwait(false);
        }
        else
        {
            await ChooseFolderAsync(catalog).ConfigureAwait(false);
        }
    }

    private bool QueueMayStart => CommandGate.CanStartIn(_engine.Queue.Current);

    // The fix of a failure that names the backup folder: the same dialog as the first backup, then the list shows the new folder.
    private void ChooseBackupFolder()
    {
        if (_catalog is { } catalog && QueueMayStart)
        {
            // A list that has a folder already gets the full change: compare, offer a copy, switch. The first folder is stored as before.
            FlowTask = ObserveAsync(() => ChooseOrChangeFolderAsync(catalog));
        }
    }

    // The one place a backup result becomes words, on the UI thread: a failure is remembered for the detail pane, then a snackbar or a dialog.
    private void OnBackupResult(GameId game, EnsureBackupResult result)
    {
        Detail.RecordBackupResult(game, result);
        RowViewModel? row = Rows.Find(game);
        long? bytes = row?.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null;
        Show(BackupActions.Present(game, row?.Name ?? game.Value, bytes, result, _clock.GetLocalNow().DateTime, System.Globalization.CultureInfo.CurrentCulture, _followUps));
    }

    private void Show(BackupPresentation presentation)
    {
        switch (presentation)
        {
            case SnackbarPresentation snackbar:
                Snackbar.Show(snackbar.Text, snackbar.ActionText, snackbar.Action);
                break;
            case DialogPresentation dialog:
                ResultTask = ObserveAsync(() => Dialogs.ShowAsync(dialog.Request));
                break;
            default:
                break;
        }
    }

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
        RefreshTask = ObserveAsync(() => LoadAsync(CancellationToken.None));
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

    // The offer is a plain entry of the Settings menu and is never loaded by itself (OD2). Whether its file is still there is asked off the UI
    // thread, once at the start and once after each Reopen; the entry is off while it is unknown, the open list, gone, or the list loads.
    private async Task CheckReopenAsync()
    {
        string? offer = Settings?.ReopenOffer;
        if (offer is null)
        {
            _ui.Post(() => SetOffer(null, string.Empty, Strings.Reopen_NoOffer));
            return;
        }

        if (SettingsKeeper.SamePath(offer, _catalogPath))
        {
            _ui.Post(() => SetOffer(null, string.Empty, Strings.Reopen_SameList));
            return;
        }

        bool exists = await Task.Run(() => _platform.FileExists(offer)).ConfigureAwait(false);
        _ui.Post(() => SetOffer(exists ? offer : null, exists ? System.IO.Path.GetFileName(offer) : string.Empty, exists ? offer : Format(Strings.Reopen_Gone, offer)));
    }

    private void SetOffer(string? path, string name, string toolTip)
    {
        _reopenPath = path;
        ReopenName = name;
        ReopenToolTip = toolTip;
        _reopen.NotifyCanExecuteChanged();
    }

    partial void OnIsLoadingChanged(bool value) => _reopen.NotifyCanExecuteChanged();

    private void Reopen()
    {
        if (_reopenPath is { } path)
        {
            FlowTask = ObserveAsync(() => ReopenAsync(path));
        }
    }

    private async Task ReopenAsync(string path)
    {
        _catalogPath = path;
        StatusBar.SetCatalog(path);
        _changes.SetCatalogPath(path);
        Settings?.NoteCatalog(path);
        _log?.Write(LogLevel.Info, $"games list reopened: {path}");
        Task previous = MarkerTask;
        MarkerTask = RecordMarkerAsync(previous, path);
        SetOffer(null, string.Empty, string.Empty);
        IsLoading = true;
        ShowColumns = false;
        ShowFirstRun = false;
        ShowListNotLoaded = false;
        await _reopenFlow.RunAsync(CancellationToken.None).ConfigureAwait(false);
        ReopenTask = CheckReopenAsync();
        await ReopenTask.ConfigureAwait(false);
    }

    // The marker names the open list for a second copy (CAT-06); a failure only drops the path from that notice.
#pragma warning disable CA1031
    private async Task RecordMarkerAsync(Task previous, string path)
    {
        try
        {
            await previous.ConfigureAwait(false);
            await Task.Run(() => _engine.RecordOpenCatalogAsync(path, CancellationToken.None)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Nothing to do: the notice of a second copy then has no path.
        }
    }
#pragma warning restore CA1031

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

    // About is one dialog with one default Close; its link opens the log folder and leaves the dialog open (UI-SPEC section 9).
    private void ShowAbout()
    {
        var about = AboutViewModel.FromAssembly(typeof(ShellViewModel).Assembly, OpenLogFolder);
        var request = new DialogRequest(
            Strings.About_Title,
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

    private static string Format(string template, params object[] arguments) =>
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
