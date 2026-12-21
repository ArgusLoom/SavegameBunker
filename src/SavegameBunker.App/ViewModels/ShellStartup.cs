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
/// The ordered start of the window and the Reopen of the last games list (UI-SPEC section 12.5): the steps the start flow awaits, the
/// reminder that closes it, and the Reopen offer with the marker of the open list. Split out of <see cref="ShellViewModel"/>, which keeps
/// the properties and commands the window binds; it hands this class the parts it works on and small callbacks for what only the shell
/// may set, so the class holds no reference back to the shell.
/// </summary>
internal sealed class ShellStartup
{
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly IShellPlatform _platform;
    private readonly IShellDialogs _dialogs;
    private readonly SettingsKeeper? _settings;
    private readonly FileLog? _log;
    private readonly RowListViewModel _rows;
    private readonly StatusBarViewModel _statusBar;
    private readonly SnackbarViewModel _snackbar;
    private readonly StatusSweep _sweep;
    private readonly CatalogChanges _changes;
    private readonly RecoveryFlow _recovery;
    private readonly Func<string> _catalogPath;
    private readonly Action<string> _setCatalogPath;
    private readonly Func<CancellationToken, Task<CatalogLoad>> _readCatalog;
    private readonly Func<CatalogLoad, CancellationToken, bool, bool, Task<GameId[]>> _showRows;
    private readonly Action<CatalogLoad, GameId[]> _startSweep;
    private readonly Func<RootInfo?> _rootInfo;
    private readonly Func<bool> _queueMayStart;
    private readonly Action _backUpGames;
    private readonly Action _beginLoading;
    private readonly Action _endLoadingAfterFault;
    private readonly Action<string, string> _showOffer;
    private readonly Action<string?> _openFolderAt;
    private readonly Action _openGamesList;
    private readonly Action<Exception, CrashActivity> _reportUnexpected;
    private readonly Func<Func<Task>, Task> _observe;
    private readonly Action<Task> _setFlowTask;
    private readonly StartupFlow _startup;
    private readonly StartupFlow _reopenFlow;
    private GameId[] _startGames = [];
    private string? _reopenPath;

    public ShellStartup(
        IShellEngine engine,
        IUiDispatcher ui,
        IShellPlatform platform,
        IShellDialogs dialogs,
        SettingsKeeper? settings,
        FileLog? log,
        RowListViewModel rows,
        StatusBarViewModel statusBar,
        SnackbarViewModel snackbar,
        StatusSweep sweep,
        CatalogChanges changes,
        RecoveryFlow recovery,
        Func<string> catalogPath,
        Action<string> setCatalogPath,
        Func<CancellationToken, Task<CatalogLoad>> readCatalog,
        Func<CatalogLoad, CancellationToken, bool, bool, Task<GameId[]>> showRows,
        Action<CatalogLoad, GameId[]> startSweep,
        Func<RootInfo?> rootInfo,
        Func<bool> queueMayStart,
        Action backUpGames,
        Action beginLoading,
        Action endLoadingAfterFault,
        Action<string, string> showOffer,
        Action<string?> openFolderAt,
        Action openGamesList,
        Action<Exception, CrashActivity> reportUnexpected,
        Func<Func<Task>, Task> observe,
        Action<Task> setFlowTask)
    {
        _engine = engine;
        _ui = ui;
        _platform = platform;
        _dialogs = dialogs;
        _settings = settings;
        _log = log;
        _rows = rows;
        _statusBar = statusBar;
        _snackbar = snackbar;
        _sweep = sweep;
        _changes = changes;
        _recovery = recovery;
        _catalogPath = catalogPath;
        _setCatalogPath = setCatalogPath;
        _readCatalog = readCatalog;
        _showRows = showRows;
        _startSweep = startSweep;
        _rootInfo = rootInfo;
        _queueMayStart = queueMayStart;
        _backUpGames = backUpGames;
        _beginLoading = beginLoading;
        _endLoadingAfterFault = endLoadingAfterFault;
        _showOffer = showOffer;
        _openFolderAt = openFolderAt;
        _openGamesList = openGamesList;
        _reportUnexpected = reportUnexpected;
        _observe = observe;
        _setFlowTask = setFlowTask;

        _startup = new StartupFlow(
            new StartupSteps(LoadStepAsync, RecoverStepAsync, LeftoversStepAsync, ReportStepAsync, SweepStepAsync, RemindStepAsync),
            OnStartupFault);

        // Reopen goes through the same steps without the ones that belong to the launch: no recovery (it ran at the start), no settings
        // snackbar and no reminder, which is asked once per launch (UI-SPEC section 12.5, BHV-UI-224).
        _reopenFlow = new StartupFlow(
            new StartupSteps(ReopenLoadStepAsync, _ => Task.FromResult(false), LeftoversStepAsync, ReportStepAsync, (load, _) => { _startSweep(load, _startGames); return Task.CompletedTask; }, (_, _, _) => Task.CompletedTask),
            OnStartupFault);
    }

    /// <summary>The marker of the games list that is open, in flight; the exit waits for it before it clears the marker.</summary>
    internal Task MarkerTask { get; set; } = Task.CompletedTask;

    /// <summary>The check of the Reopen offer in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ReopenTask { get; private set; } = Task.CompletedTask;

    /// <summary>The start in flight, for a test to wait for; completed when none runs.</summary>
    internal Task StartTask { get; private set; } = Task.CompletedTask;

    /// <summary>True while a games list is offered to Reopen.</summary>
    internal bool HasOffer => _reopenPath is not null;

    /// <summary>
    /// Runs the ordered start (UI-SPEC section 12.5): the games list is read and shown, recovery looks after an interrupted restore, leftover
    /// folders are reported, the damaged-list report is shown, the check of the games starts and the reminder asks. The window is
    /// shown already; it says it is checking until the games list was read. The task never throws: a failure reaches the window as its
    /// status text (WR-07), and a step that failed does not stop the ones after it.
    /// </summary>
    internal Task StartAsync()
    {
        _settings?.NoteCatalog(_catalogPath());
        _log?.Write(LogLevel.Info, $"start {AboutViewModel.VersionText(typeof(ShellViewModel).Assembly.GetName().Version)}, games list {_catalogPath()}");
        ReopenTask = CheckReopenAsync();
        _beginLoading();
        StartTask = _observe(() => _startup.RunAsync(CancellationToken.None));
        return StartTask;
    }

    // The steps of the start. Each is a call the flow awaits; none holds the UI thread.
    private async Task<CatalogLoad> LoadStepAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await _readCatalog(cancellationToken).ConfigureAwait(false);
        _startGames = await _showRows(load, cancellationToken, _settings is not null, true).ConfigureAwait(false);
        return load;
    }

    // A Reopen shows the list without the game of the last run, which belongs to the list that was open then.
    private async Task<CatalogLoad> ReopenLoadStepAsync(CancellationToken cancellationToken)
    {
        CatalogLoad load = await _readCatalog(cancellationToken).ConfigureAwait(false);
        _startGames = await _showRows(load, cancellationToken, true, false).ConfigureAwait(false);
        return load;
    }

    // UI-SPEC 12.1: the game that was selected when the app last closed, if it is still listed; else the first game of the list, which at
    // this moment is the first of "Needs you" because every game is still being checked. With no games, nothing. UI thread.
    internal void SelectAtStart(bool useLastGame)
    {
        GameId? last = useLastGame && _settings?.LastGame is { } text ? GameId.Create(text) : null;
        RowViewModel? pick = last is { } id ? _rows.Find(id) : null;
        pick ??= _rows.InListOrder is [var first, ..] ? first : null;
        if (pick is not null)
        {
            _rows.SelectOnly(pick.Id);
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
            _ui.Post(() => _rows.SetLeftovers(game.Key, notices));
        }
    }


    // The report of damaged entries, or of a list that could not be loaded: one dialog, and the check waits for it to be answered.
    private async Task<bool> ReportStepAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        if (CatalogReport.For(load, _catalogPath(), _openGamesList) is not { } request)
        {
            return false;
        }

        await _dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);
        return true;
    }

    // The check of the games starts after the dialogs that hold it. A settings file that does not parse is reported here, once, as a
    // snackbar with the folder that holds it (G11): it is no reason to stop anything, and the file is left as it is.
    private Task SweepStepAsync(CatalogLoad load, CancellationToken cancellationToken)
    {
        _startSweep(load, _startGames);
        if (_settings is { Unparsable: true } settings)
        {
            _ui.Post(() => _snackbar.Show(Strings.Settings_Unparsable, Strings.Settings_OpenFolder, () => _openFolderAt(settings.Folder)));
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

        if (await _dialogs.ShowAsync(reminder, cancellationToken).ConfigureAwait(false) == StartupReminder.BackUpId)
        {
            await OnUiAsync(() =>
            {
                if (_queueMayStart())
                {
                    _backUpGames();
                }

                return true;
            }).ConfigureAwait(false);
        }
    }

    // The dialog for the games that need a backup now, or null when there are none or the backup folder cannot be reached. UI thread.
    private DialogRequest? ReminderNow()
    {
        RootInfo? rootInfo = _rootInfo();
        if (rootInfo is { Presence: { } presence } && presence != BackupRootPresence.Available)
        {
            return null;
        }

        IReadOnlyList<RowViewModel> targets = BackupActions.ChangedTargets(_rows.InListOrder);
        if (targets.Count == 0)
        {
            return null;
        }

        ReminderGame[] games = [.. targets.Select(row => new ReminderGame(row.Name, row.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null))];
        string? drive = rootInfo?.Path is { Length: > 0 } path ? VerdictBandViewModel.DriveOf(path) : null;
        return StartupReminder.For(games, drive, rootInfo?.FreeBytes, System.Globalization.CultureInfo.CurrentCulture);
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

    // A step of the start that threw: the window says so, and a load that failed leaves the "checking" state.
    private void OnStartupFault(Exception exception)
    {
        _ui.Post(_endLoadingAfterFault);
        _reportUnexpected(exception, CrashActivity.Background);
    }

    // The offer is a plain entry of the Settings menu and is never loaded by itself (OD2). Whether its file is still there is asked off the UI
    // thread, once at the start and once after each Reopen; the entry is off while it is unknown, the open list, gone, or the list loads.
    private async Task CheckReopenAsync()
    {
        string? offer = _settings?.ReopenOffer;
        if (offer is null)
        {
            _ui.Post(() => SetOffer(null, string.Empty, Strings.Reopen_NoOffer));
            return;
        }

        if (SettingsKeeper.SamePath(offer, _catalogPath()))
        {
            _ui.Post(() => SetOffer(null, string.Empty, Strings.Reopen_SameList));
            return;
        }

        bool exists = await Task.Run(() => _platform.FileExists(offer)).ConfigureAwait(false);
        _ui.Post(() => SetOffer(exists ? offer : null, exists ? System.IO.Path.GetFileName(offer) : string.Empty, exists ? offer : ShellViewModel.Format(Strings.Reopen_Gone, offer)));
    }

    private void SetOffer(string? path, string name, string toolTip)
    {
        _reopenPath = path;
        _showOffer(name, toolTip);
    }

    internal void Reopen()
    {
        if (_reopenPath is { } path)
        {
            _setFlowTask(_observe(() => ReopenAsync(path)));
        }
    }

    private async Task ReopenAsync(string path)
    {
        _setCatalogPath(path);
        _statusBar.SetCatalog(path);
        _changes.SetCatalogPath(path);
        _settings?.NoteCatalog(path);
        _log?.Write(LogLevel.Info, $"games list reopened: {path}");
        Task previous = MarkerTask;
        MarkerTask = RecordMarkerAsync(previous, path);
        SetOffer(null, string.Empty, string.Empty);
        _beginLoading();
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
}
