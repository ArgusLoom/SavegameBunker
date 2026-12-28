using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The backup and restore commands of the window and the backup folder step that comes before a first backup (UI-SPEC sections 9 and
/// 12), with the one place each result becomes words. Split out of <see cref="ShellViewModel"/>, which keeps the properties and commands
/// the window binds; it hands this class the parts it works on and small callbacks for what only the shell may set, so the class holds
/// no reference back to the shell.
/// </summary>
internal sealed class ShellActions
{
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly TimeProvider _clock;
    private readonly IShellDialogs _dialogs;
    private readonly CommandGate _gate;
    private readonly RowListViewModel _rows;
    private readonly VerdictBandViewModel _band;
    private readonly DetailViewModel _detail;
    private readonly SnackbarViewModel _snackbar;
    private readonly BackupFolderChooser _chooser;
    private readonly CatalogChanges _changes;
    private readonly RootChangeFlow _rootChange;
    private readonly Func<CatalogLoad?> _catalog;
    private readonly Func<bool> _queueMayStart;
    private readonly Action<string> _showArchiveFolder;
    private readonly Action<string> _openFolder;
    private readonly Action _refresh;
    private readonly Func<Func<Task>, Task> _observe;
    private readonly Action<Task> _setFlowTask;
    private readonly BackupActions _backup;
    private readonly RestoreActions _restore;
    private readonly BackupFollowUps _followUps;
    private int _restoreVersion;

    public ShellActions(
        IShellEngine engine,
        IUiDispatcher ui,
        TimeProvider clock,
        IShellDialogs dialogs,
        CommandGate gate,
        StatusSweep sweep,
        RowListViewModel rows,
        VerdictBandViewModel band,
        DetailViewModel detail,
        SnackbarViewModel snackbar,
        BackupFolderChooser chooser,
        CatalogChanges changes,
        RootChangeFlow rootChange,
        Func<CatalogLoad?> catalog,
        Action<OperationProgress> onProgress,
        Func<bool> queueMayStart,
        Action<string> showArchiveFolder,
        Action<string> openFolder,
        Action refresh,
        Func<Func<Task>, Task> observe,
        Action<Task> setFlowTask)
    {
        _engine = engine;
        _ui = ui;
        _clock = clock;
        _dialogs = dialogs;
        _gate = gate;
        _rows = rows;
        _band = band;
        _detail = detail;
        _snackbar = snackbar;
        _chooser = chooser;
        _changes = changes;
        _rootChange = rootChange;
        _catalog = catalog;
        _queueMayStart = queueMayStart;
        _showArchiveFolder = showArchiveFolder;
        _openFolder = openFolder;
        _refresh = refresh;
        _observe = observe;
        _setFlowTask = setFlowTask;
        _backup = new BackupActions(engine, ui, sweep, new ProgressSink(ui, onProgress), OnBackupResult, (game, result) => _detail.RecordBackupResult(game, result));
        _restore = new RestoreActions(engine, dialogs, ui, sweep, clock, new ProgressSink(ui, onProgress), target =>
            {
                _rows.BeginRestore(target.Id, target.Archive);
                _band.SetRestore(target.Place, target.Total, target.Archive.TakenAt);
            },
            OnRestoreResult,
            (target, outcome) => _detail.RecordRestoreResult(target.Id, target.Name, outcome));
        _followUps = new BackupFollowUps(_showArchiveFolder, game => BackUpIfIdle(game, anyway: true), ChooseBackupFolder, CheckAgain);
    }

    /// <summary>The presentation of the last result in flight (a dialog that is open), for a test to wait for; completed when none is.</summary>
    internal Task ResultTask { get; private set; } = Task.CompletedTask;

    /// <summary>The read of the backup lists that the last Restore started with; for a test that waits for it.</summary>
    internal Task RestoreListTask { get; private set; } = Task.CompletedTask;

    internal void RestoreSelected()
    {
        if (_rows.SelectedRow is { } row)
        {
            RestoreNewest(row);
        }
    }

    // Every selected game, in list order, with its newest backup that a restore without a picker takes.
    internal void RestoreSelectedGames()
    {
        HashSet<GameId> selected = [.. _rows.SelectedIds];
        ListThen([.. _rows.InListOrder.Where(row => selected.Contains(row.Id))], (catalog, plan) => _restore.StartBulk(catalog, plan, ShowRestoreLine));
    }

    // Reads the backups of the games on the thread pool, because a share that does not answer must not hold the window (T-07-19), and
    // starts in one turn of the UI thread after that. What was asked for is dropped when a newer Restore was pressed, the games list was
    // read again, or something else runs or asks by then; the question of a restore names its game, so a late start surprises nobody.
    private void ListThen(IReadOnlyList<RowViewModel> rows, Action<CatalogLoad, BulkRestorePlan> start)
    {
        if (_catalog() is not { } catalog)
        {
            return;
        }

        int version = ++_restoreVersion;
        RestoreListTask = _observe(async () =>
        {
            ArchiveListing[] listings = await Task.Run(() =>
            {
                string? root = BackupRootOf(catalog);
                return rows.Select(row => root is null ? new ArchiveListing(false, []) : _engine.ListArchives(root, row.Id)).ToArray();
            }).ConfigureAwait(false);
            _ui.Post(() =>
            {
                if (version != _restoreVersion || !ReferenceEquals(_catalog(), catalog) || !_gate.CanStart)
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
            _snackbar.Show(line);
        }
    }

    internal void RestoreRow(RowViewModel? row)
    {
        if (row is not null)
        {
            RestoreNewest(row);
        }
    }

    internal void RestoreEntry(BackupEntry? entry)
    {
        if (entry is not null && _rows.SelectedRow is { } row)
        {
            StartRestore(row, entry.Archive);
        }
    }

    // The newest backup that is neither partial nor a v1 safety copy.
    private void RestoreNewest(RowViewModel row) => ListThen([row], (_, plan) => StartRestore(row, plan.Targets[0].Archive));

    private void StartRestore(RowViewModel row, StoredArchive archive)
    {
        if (_catalog() is { } catalog)
        {
            _ = _restore.Start(catalog, new RestoreTarget(row.Id, row.Name, archive));
        }
    }

    private string? BackupRootOf(CatalogLoad catalog) =>
        _engine.ResolveBackupRoot(catalog) is { IsSuccess: true, Value: { } folder } ? folder : null;

    // The one place a restore outcome becomes words, on the UI thread: a snackbar, a dialog, or nothing.
    private void OnRestoreResult(RestoreTarget target, RestoreOutcome outcome) =>
        Show(RestoreActions.Present(target, outcome, System.Globalization.CultureInfo.CurrentCulture, _showArchiveFolder));

    // The focused game in view, as BackUpCommand reads it: a game the search hides is never the target (D-04).
    internal void BackUpSelected() => BackUpRow(_rows.SelectedRow);

    internal void BackUpRow(RowViewModel? row)
    {
        if (row is not null)
        {
            BackUp(row.Id);
        }
    }

    internal void BackUpAnywayRow(RowViewModel? row)
    {
        if (row is not null)
        {
            BackUp(row.Id, anyway: true);
        }
    }

    private void BackUp(GameId game, bool anyway = false)
    {
        if (_catalog() is not { } catalog)
        {
            return;
        }

        // With no backup folder in the games list the player is asked first (the entry step of every backup, single or bulk).
        if (!HasBackupFolder(catalog))
        {
            _setFlowTask(_observe(() => FirstBackupAsync(catalog, game, anyway)));
            return;
        }

        // A busy queue answers "not started" and nothing is shown: the gate disabled the command already.
        _backup.Start(catalog, game, anyway);
    }

    internal void BackUpGames() => BackUpMany(BackupActions.ChangedTargets(_rows.InListOrder));

    internal void BackUpSelectedGames() => BackUpMany(SelectedTargets());

    // The ticked games (or the focused one) that are free, in list order, whatever their state.
    internal IReadOnlyList<RowViewModel> SelectedTargets() =>
        BackupActions.SelectedTargets([.. _rows.SelectedIds.Select(_rows.Find).OfType<RowViewModel>()]);

    // One bulk backup. Like a single one it starts with the first-backup question when the games list names no backup folder.
    private void BackUpMany(IReadOnlyList<RowViewModel> rows)
    {
        if (_catalog() is not { } catalog || rows.Count == 0)
        {
            return;
        }

        BulkTarget[] targets = [.. rows.Select(row => new BulkTarget(row.Id, row.Name, row.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null))];
        if (!HasBackupFolder(catalog))
        {
            _setFlowTask(_observe(() => FirstBulkAsync(catalog, targets)));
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
            _band.BeginRun(targets);
            _rows.ExpectBulk([.. targets.Select(target => target.Id)]);
        });
        StartResult result = _backup.StartBulk(catalog, targets);
        if (!result.IsStarted)
        {
            _ui.Post(() =>
            {
                _band.AbandonRun();
                _rows.ExpectBulk([]);
            });
        }

        return result;
    }

    // The backup folder is where the run's archives are; the folder opens like any other, on the pool.
    internal void ShowBackupFolder()
    {
        if (_catalog() is { } catalog && _engine.ResolveBackupRoot(catalog) is { IsSuccess: true, Value: { } folder })
        {
            _openFolder(folder);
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
            _ui.Post(() => _snackbar.Show(Strings.Backup_NoFolderCancelled));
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

    // The write that stored the folder may still be ending when the dialog is gone, so one start that finds the queue busy waits for it to end.
    private async Task StartWhenIdleAsync(Func<StartResult> start)
    {
        if (!start().IsStarted)
        {
            await _engine.Queue.UserWorkEnded.ConfigureAwait(false);
            start();
        }
    }

    // A follow-up of a snackbar or of a dialog button may run while the dialog that carries it is still open, so it asks the queue, not
    // the gate: the gate also refuses while a dialog is open.
    private void BackUpIfIdle(GameId game, bool anyway)
    {
        if (_queueMayStart())
        {
            BackUp(game, anyway);
        }
    }

    private void CheckAgain()
    {
        if (_queueMayStart())
        {
            _refresh();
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

    // The fix of a failure that names the backup folder: the same dialog as the first backup, then the list shows the new folder.
    internal void ChooseBackupFolder()
    {
        if (_catalog() is { } catalog && _queueMayStart())
        {
            // A list that has a folder already gets the full change: compare, offer a copy, switch. The first folder is stored as before.
            _setFlowTask(_observe(() => ChooseOrChangeFolderAsync(catalog)));
        }
    }

    // The one place a backup result becomes words, on the UI thread: a failure is remembered for the detail pane, then a snackbar or a dialog.
    private void OnBackupResult(GameId game, EnsureBackupResult result)
    {
        _detail.RecordBackupResult(game, result);
        RowViewModel? row = _rows.Find(game);
        long? bytes = row?.Report is { Save.State: SaveFolderState.Found } report ? report.Save.TotalBytes : null;
        Show(BackupActions.Present(game, row?.Name ?? game.Value, bytes, result, _clock.GetLocalNow().DateTime, System.Globalization.CultureInfo.CurrentCulture, _followUps));
    }

    private void Show(BackupPresentation presentation)
    {
        switch (presentation)
        {
            case SnackbarPresentation snackbar:
                _snackbar.Show(snackbar.Text, snackbar.ActionText, snackbar.Action);
                break;
            case DialogPresentation dialog:
                ResultTask = _observe(() => _dialogs.ShowAsync(dialog.Request));
                break;
            default:
                break;
        }
    }
}
