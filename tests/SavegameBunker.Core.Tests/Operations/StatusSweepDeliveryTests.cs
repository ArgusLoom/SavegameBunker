using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Tests.Backup;

namespace SavegameBunker.Core.Tests.Operations;

/// <summary>
/// A status sweep reaches the queue's observer as one <see cref="StatusChecked"/> per game (PA-12, APP-01): the
/// observer is the only road into row state, so a sweep result has to be a <c>GameOutcome</c>. The sweep body in
/// these tests has the shape the App will use: set the current game, check it, report it.
/// </summary>
public sealed class StatusSweepDeliveryTests : IDisposable
{
    private static readonly GameId Alpha = GameId.Create("alpha")!;
    private static readonly GameId Beta = GameId.Create("beta")!;
    private static readonly GameId Gamma = GameId.Create("gamma")!;

    private readonly BackupWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Dispose() => _world.Dispose();

    private async Task<(EngineServices Engine, CatalogLoad Load, RecordingObserver Observer)> StartAsync()
    {
        EngineServices engine = _world.Engine();
        CatalogLoad load = await _world.LoadAsync("alpha", "beta", "gamma");
        foreach (string id in new[] { "alpha", "beta", "gamma" })
        {
            _world.WriteSave("slot.dat", id, id);
        }

        var observer = new RecordingObserver();
        engine.Queue.AttachObserver(observer);
        return (engine, load, observer);
    }

    // The body the App runs: the same loop for every game, the held-open step only where a test asks for it.
    private static OperationRequest Sweep(
        EngineServices engine,
        CatalogLoad load,
        List<StatusReport> reports,
        Func<GameId, CancellationToken, Task>? beforeCheck = null) =>
        new(OperationKind.StatusSweep, async (context, ct) =>
        {
            foreach (GameId game in new[] { Alpha, Beta, Gamma })
            {
                context.SetCurrentGame(game);
                if (beforeCheck is not null)
                {
                    await beforeCheck(game, ct);
                }

                StatusReport report = await engine.Status.CheckAsync(load, game, null, ct);
                reports.Add(report);
                context.ReportGameCompleted(game, StatusChecked.Of(report));
            }

            context.SetCurrentGame(null);
        });

    [Fact]
    [Trait("Behavior", "BHV-STATUS-148")]
    public async Task A_sweep_over_three_games_delivers_three_StatusChecked_in_catalog_order_each_holding_the_report_CheckAsync_returned()
    {
        (EngineServices engine, CatalogLoad load, RecordingObserver observer) = await StartAsync();
        List<StatusReport> reports = [];

        StartResult started = engine.Queue.TryStart(Sweep(engine, load, reports));
        await engine.Queue.Drained;

        Assert.True(started.IsStarted);
        GameCompletedEvent[] completed = [.. observer.Events.OfType<GameCompletedEvent>()];
        Assert.Equal([Alpha, Beta, Gamma], completed.Select(item => item.Game));
        Assert.All(completed, item => Assert.Equal(started.Id, item.Id));
        Assert.Equal(3, reports.Count);
        for (int index = 0; index < 3; index++)
        {
            StatusChecked outcome = Assert.IsType<StatusChecked>(completed[index].Outcome);
            Assert.Same(reports[index], outcome.Report);
        }

        Assert.Empty(observer.Violations);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-149")]
    public async Task A_user_operation_that_pre_empts_the_sweep_keeps_the_results_already_delivered_and_the_sweep_runs_again_without_an_idle_state()
    {
        (EngineServices engine, CatalogLoad load, RecordingObserver observer) = await StartAsync();
        List<StatusReport> reports = [];
        TaskCompletionSource betaHeld = NewGate();
        int sweepRuns = 0;
        OperationRequest sweep = Sweep(
            engine,
            load,
            reports,
            async (game, ct) =>
            {
                if (game == Beta && Interlocked.Increment(ref sweepRuns) == 1)
                {
                    betaHeld.SetResult();
                    await NewGate().Task.WaitAsync(ct);
                }
            });
        TaskCompletionSource backupEntered = NewGate();
        TaskCompletionSource backupRelease = NewGate();
        OperationRequest backup = new(OperationKind.Backup, async (_, _) =>
        {
            backupEntered.SetResult();
            await backupRelease.Task;
        });

        StartResult first = engine.Queue.TryStart(sweep);
        await betaHeld.Task;
        StartResult user = engine.Queue.TryStart(backup);
        await backupEntered.Task;
        Assert.Equal(OperationKind.Backup, engine.Queue.Current.Kind);
        backupRelease.SetResult();
        await engine.Queue.Drained;

        Assert.True(user.IsStarted);
        GameCompletedEvent[] completed = [.. observer.Events.OfType<GameCompletedEvent>()];

        // Alpha of the cancelled run stays delivered; the rerun, a new operation id, reports all three again.
        Assert.Equal([Alpha, Alpha, Beta, Gamma], completed.Select(item => item.Game));
        Assert.Equal(first.Id, completed[0].Id);
        Assert.Same(reports[0], Assert.IsType<StatusChecked>(completed[0].Outcome).Report);
        OperationId rerun = completed[1].Id;
        Assert.NotEqual(first.Id, rerun);
        Assert.NotEqual(user.Id, rerun);
        Assert.All(completed.Skip(1), item => Assert.Equal(rerun, item.Id));
        Assert.All(completed, item => Assert.IsType<StatusChecked>(item.Outcome));

        OperationState[] states = [.. observer.States];
        Assert.Equal(QueuePhase.Idle, states[^1].Phase);
        Assert.DoesNotContain(states[..^1], state => state.Phase == QueuePhase.Idle);
        Assert.Equal(
            [OperationKind.StatusSweep, OperationKind.Backup, OperationKind.StatusSweep],
            states[..^1].DistinctBy(state => state.Id).Select(state => state.Kind!.Value));
        Assert.Empty(observer.Violations);
    }
}
