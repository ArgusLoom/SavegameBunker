using System.Runtime.ExceptionServices;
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
    // What a check that threw is reported as: no verdict, worded "Can't check right now".
    private static readonly StatusReport CannotCheck = new(
        new SaveSummary(SaveFolderState.Found, 0, 0, null, false, [], []),
        new StatusVerdict(StatusVerdictKind.BackupFolderNotAvailable, null, null),
        null);

    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly Action<RootInfo> _onRoot;
    private readonly Lock _gate = new();
    private readonly HashSet<GameId> _checked = [];
    private Work? _work;
    private BackupRootPresence? _presence;
    private readonly List<(Work Work, TaskCompletionSource<bool> Waiter)> _waiters = [];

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
            _presence = null;
            ReleaseWaiters();
        }
    }

    /// <summary>
    /// Completes with true when every game of the current load has a result, and with false when that load is replaced first (a Refresh
    /// or a change of the list). A sweep that a user operation pre-empts is run again, so the wait goes on through it; the startup
    /// reminder waits here, so it never asks about a game the check has not looked at yet (BHV-UI-194).
    /// </summary>
    public Task<bool> WhenSettledAsync(CancellationToken cancellationToken)
    {
        var waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_work is not { } work)
            {
                return Task.FromResult(false);
            }

            if (work.Games.All(_checked.Contains))
            {
                return Task.FromResult(true);
            }

            _waiters.Add((work, waiter));
        }

        _ = cancellationToken.Register(() => waiter.TrySetCanceled(cancellationToken));
        return waiter.Task;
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
            ReleaseWaiters();
        }

        StartResult result = TryStart();
        if (!result.IsStarted)
        {
            _ = StartWhenIdleAsync(work);
        }

        return result;
    }

    /// <summary>Forgets the result of <paramref name="game"/> and checks it again as soon as the queue is idle.</summary>
    public void CheckAgain(GameId game)
    {
        ArgumentNullException.ThrowIfNull(game);
        Work? work;
        lock (_gate)
        {
            _checked.Remove(game);
            work = _work;
        }

        if (work is not null)
        {
            _ = StartWhenIdleAsync(work);
        }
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
        ExceptionDispatchInfo? fault = null;
        while (Next() is var (work, game))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (work != probed)
            {
                PostRoot(work.Catalog);
                probed = work;
            }

            context.SetCurrentGame(game);
            StatusReport report;
            try
            {
                report = await _engine.CheckStatusAsync(work.Catalog, game, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The engine promises not to throw. If it does, this game can't be checked and the others still are; the fault is
                // thrown at the end, so the queue reports it.
                fault ??= ExceptionDispatchInfo.Capture(exception);
                report = CannotCheck;
            }

            if (IsCurrent(work.Catalog))
            {
                Report(context, work.Catalog, game, report);
            }
        }

        // A list without games has no game to probe the root for, but the status bar still names the folder the list holds.
        if (probed is null && CurrentWork() is { } empty)
        {
            PostRoot(empty.Catalog);
        }

        context.SetCurrentGame(null);
        fault?.Throw();
    }

    /// <summary>
    /// The check a single-game operation does after its work: the root is probed again, because a first backup may have
    /// created it, and the game's status is reported as a second completion of the same operation, with the same id the
    /// operation gave <c>SetCurrentGame</c> (R-04). When the root changed, what the sweep found under the old one is void, and
    /// the other games are checked again as soon as the operation has ended.
    /// </summary>
    public Task CheckAfterWorkAsync(OperationContext context, CatalogLoad catalog, GameId game, CancellationToken cancellationToken) =>
        CheckAfterWorkAsync(context, catalog, game, null, cancellationToken);

    /// <summary>
    /// The same check after a restore: <paramref name="restoredArchiveTakenAt"/> is the time of the backup whose content is now on disk,
    /// or null for a check after any other work.
    /// </summary>
    public async Task CheckAfterWorkAsync(OperationContext context, CatalogLoad catalog, GameId game, DateTime? restoredArchiveTakenAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        if (PostRoot(catalog) && CurrentWork() is { } work)
        {
            _ = StartWhenIdleAsync(work);
        }

        // After a restore the check is told which backup the saves now equal, so its answer is "backed up" and not "changed" (D-04).
        StatusReport report = restoredArchiveTakenAt is { } restored
            ? await _engine.CheckStatusAfterRestoreAsync(catalog, game, restored, cancellationToken).ConfigureAwait(false)
            : await _engine.CheckStatusAsync(catalog, game, cancellationToken).ConfigureAwait(false);
        Report(context, catalog, game, report);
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
                ReleaseWaiters();
            }
        }
    }

    // Called under the gate: a wait ends when its load is settled (true) or no longer the current one (false).
    private void ReleaseWaiters()
    {
        for (int index = _waiters.Count - 1; index >= 0; index--)
        {
            (Work work, TaskCompletionSource<bool> waiter) = _waiters[index];
            if (!ReferenceEquals(_work, work))
            {
                _ = waiter.TrySetResult(false);
                _waiters.RemoveAt(index);
            }
            else if (work.Games.All(_checked.Contains))
            {
                _ = waiter.TrySetResult(true);
                _waiters.RemoveAt(index);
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

    private Work? CurrentWork()
    {
        lock (_gate)
        {
            return _work;
        }
    }

    // True when the root is no longer what the last probe since the load found; every result is forgotten then.
    private bool PostRoot(CatalogLoad catalog)
    {
        Result<string> resolved = _engine.ResolveBackupRoot(catalog);
        string? root = resolved.IsSuccess ? resolved.Value : null;
        BackupRootPresence presence = _engine.ProbeRoot(root);
        var info = new RootInfo(root, presence, presence == BackupRootPresence.Available ? _engine.FreeSpaceOf(root) : null);
        _ui.Post(() => _onRoot(info));
        lock (_gate)
        {
            bool changed = _presence is { } before && before != presence;
            _presence = presence;
            if (changed)
            {
                _checked.Clear();
            }

            return changed;
        }
    }

    // One catalog load and its games; compared by reference, so two loads of the same file stay apart.
    private sealed class Work(CatalogLoad catalog, IReadOnlyList<GameId> games)
    {
        public CatalogLoad Catalog { get; } = catalog;

        public IReadOnlyList<GameId> Games { get; } = games;
    }
}
