using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The background check of every game (APP-03, PA-12): one queued operation of kind
/// <see cref="OperationKind.StatusSweep"/> that checks the games one by one and reports each as
/// <see cref="StatusChecked"/>, which the queue bridge turns into the row's state. It also makes the one status check
/// that a single-game operation owes its game when its work is done, so a row never needs a sweep after a backup.
/// </summary>
/// <remarks>
/// The queue runs a pre-empted sweep request again from its start, so the same body runs a second time. The body
/// therefore remembers which games it has a result for and skips them; <see cref="Invalidate"/> forgets them
/// when the catalog is loaded again. The body asks for the next game before every check, so a catalog that is loaded while
/// it runs takes over at once: the rest of the old list is not checked, and a result of the old catalog is dropped. A game's result is remembered after it was reported and only then, so a cancel
/// in the middle of a check leaves that game for the next run. The backup root is probed once at the start of each
/// run and posted to the list ahead of the first result, because the root decides what a verdict means (PA-14). Both
/// the probe and the checks run inside the operation, off the UI thread, so a share that does not answer cannot
/// freeze the window (T-07-19).
/// </remarks>
internal sealed class StatusSweep
{
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly Action<RootInfo> _onRoot;
    private readonly Lock _gate = new();
    private readonly HashSet<GameId> _checked = [];
    private Work? _work;

    /// <summary>
    /// Creates the sweep over <paramref name="engine"/>. Results reach the rows through the queue bridge; what the probe found
    /// is handed to <paramref name="onRoot"/> on the UI thread, ahead of the result that follows it.
    /// </summary>
    public StatusSweep(IShellEngine engine, IUiDispatcher ui, Action<RootInfo> onRoot)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(onRoot);
        _engine = engine;
        _ui = ui;
        _onRoot = onRoot;
    }

    /// <summary>Forgets every result and the list of the last load, so the next sweep checks all games again (a new catalog load).</summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            _checked.Clear();
            _work = null;
        }
    }

    /// <summary>
    /// Sweeps the games without a result since the last <see cref="Invalidate"/>. A sweep that runs already goes on with
    /// this list. On any other busy queue the result is not started, and the sweep starts once the queue is idle, so no
    /// game stays on Checking; a user operation that arrives during the sweep pre-empts it and the queue starts it again.
    /// </summary>
    public StartResult Start(CatalogLoad catalog, IReadOnlyList<GameId> games)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(games);
        var work = new Work(catalog, games);
        lock (_gate)
        {
            _work = work;
        }

        StartResult result = TryStart();
        if (!result.IsStarted)
        {
            _ = StartWhenIdleAsync(work);
        }

        return result;
    }

    private StartResult TryStart() => _engine.Queue.TryStart(new OperationRequest(OperationKind.StatusSweep, SweepAsync));

    // The busy operation may be a sweep that has just looked for its last game, so the list is checked again when the queue is idle.
    private async Task StartWhenIdleAsync(Work work)
    {
        do
        {
            await _engine.Queue.Drained.ConfigureAwait(false);
            if (Next() is not { } next || next.Work != work)
            {
                return;
            }
        }
        while (!TryStart().IsStarted);
    }

    private async Task SweepAsync(OperationContext context, CancellationToken cancellationToken)
    {
        Work? probed = null;
        while (Next() is var (work, game))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (work != probed)
            {
                PostRoot(work.Catalog);
                probed = work;
            }

            context.SetCurrentGame(game);
            StatusReport report = await _engine.CheckStatusAsync(work.Catalog, game, cancellationToken).ConfigureAwait(false);
            if (IsCurrent(work.Catalog))
            {
                Report(context, work.Catalog, game, report);
            }
        }

        context.SetCurrentGame(null);
    }

    /// <summary>
    /// The check a single-game operation does after its work: the root is probed again, because a first backup may have
    /// created it, and the game's status is reported as a second completion of the same operation, with the same id the
    /// operation gave <c>SetCurrentGame</c> (R-04).
    /// </summary>
    public async Task CheckAfterWorkAsync(OperationContext context, CatalogLoad catalog, GameId game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        PostRoot(catalog);
        Report(context, catalog, game, await _engine.CheckStatusAsync(catalog, game, cancellationToken).ConfigureAwait(false));
    }

    // Reported first, remembered second: a cancel in between leaves the game for the next run.
    private void Report(OperationContext context, CatalogLoad catalog, GameId game, StatusReport report)
    {
        context.ReportGameCompleted(game, StatusChecked.Of(report));
        lock (_gate)
        {
            if (ReferenceEquals(_work?.Catalog, catalog))
            {
                _checked.Add(game);
            }
        }
    }

    private bool IsCurrent(CatalogLoad catalog)
    {
        lock (_gate)
        {
            return ReferenceEquals(_work?.Catalog, catalog);
        }
    }

    // The next game without a result and the load it belongs to, or null when every game has one.
    private (Work Work, GameId Game)? Next()
    {
        lock (_gate)
        {
            return _work is { } work && work.Games.FirstOrDefault(game => !_checked.Contains(game)) is { } game ? (work, game) : null;
        }
    }

    private void PostRoot(CatalogLoad catalog)
    {
        Result<string> resolved = _engine.ResolveBackupRoot(catalog);
        string? root = resolved.IsSuccess ? resolved.Value : null;
        BackupRootPresence presence = _engine.ProbeRoot(root);
        var info = new RootInfo(root, presence, presence == BackupRootPresence.Available ? _engine.FreeSpaceOf(root) : null);
        _ui.Post(() => _onRoot(info));
    }

    // One catalog load and its games; compared by reference, so two loads of the same file stay apart.
    private sealed class Work(CatalogLoad catalog, IReadOnlyList<GameId> games)
    {
        public CatalogLoad Catalog { get; } = catalog;

        public IReadOnlyList<GameId> Games { get; } = games;
    }
}
