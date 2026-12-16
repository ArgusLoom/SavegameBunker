using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// Cancel takes effect at each stage boundary before the swap and is ignored once <c>onSwapBegin</c> has run (RST-06, RST-13).
/// </summary>
public sealed class RestoreCancelTests : IDisposable
{
    private const string Move = nameof(IFileOperations.MoveDirectoryAsync);
    private const string Extract = nameof(IFileOperations.ExtractArchiveAsync);
    private const string Publish = nameof(IFileOperations.PublishNewAsync);

    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private sealed record Setup(CatalogLoad Load, StoredArchive Archive);

    private sealed record Indices(int FirstBackup, int Publish, int Extract, int MoveAside);

    private static async Task<Setup> ArrangeAsync(RestoreWorld world)
    {
        CatalogLoad load = await world.Backup.LoadAsync();
        world.Backup.WriteSave("slot.dat", "first");
        world.Backup.WriteSave("nested/deep.dat", "deep");
        StoredArchive archive = await world.BackUpAsync(load);
        world.Backup.WriteSave("slot.dat", "second");
        return new Setup(load, archive);
    }

    private static async Task<Indices> MeasureAsync()
    {
        using RestoreWorld dry = new();
        Setup setup = await ArrangeAsync(dry);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), setup.Load, setup.Archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        int firstBackup = files.CallLog.First(call => call.Paths[0].StartsWith(dry.Backup.BackupFolder, StringComparison.OrdinalIgnoreCase)).Index;
        int publish = files.CallLog.Single(call => call.Member == Publish && call.Paths[0].StartsWith(dry.JournalsFolder, StringComparison.OrdinalIgnoreCase)).Index;
        int extract = files.CallLog.Single(call => call.Member == Extract).Index;
        int aside = files.CallLog.Single(call => call.Member == Move && WindowsPathComparer.Instance.Equals(call.Paths[0], dry.SaveFolder)).Index;
        return new Indices(firstBackup, publish, extract, aside);
    }

    private FaultInjectingFileOperations Over(FaultPlan plan) => new(new PhysicalFileOperations(_world.Backup.Clock), plan);

    private void AssertUntouched(SortedDictionary<string, string?> before, string[] archives, bool safetyCopyAllowed)
    {
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
        string[] after = _world.ArchiveNames();
        Assert.Contains(archives[0], after);
        if (safetyCopyAllowed)
        {
            Assert.True(after.Length <= archives.Length + 1);
        }
        else
        {
            Assert.Equal(archives, after);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_while_the_question_is_open_writes_nothing()
    {
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            setup.Load,
            setup.Archive,
            ct: cts.Token,
            confirm: async (_, _) =>
            {
                await cts.CancelAsync();
                return true;
            });

        Assert.IsType<RestoreCancelled>(run.Outcome);
        AssertUntouched(before, archives, safetyCopyAllowed: false);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_from_the_walking_report_stops_before_the_probe()
    {
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            setup.Load,
            setup.Archive,
            ct: cts.Token,
            onReport: report =>
            {
                if (report.Phase == OperationPhase.Walking)
                {
                    Cancel(cts);
                }
            });

        Assert.IsType<RestoreCancelled>(run.Outcome);
        AssertUntouched(before, archives, safetyCopyAllowed: false);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_during_the_safety_copy_leaves_no_new_archive()
    {
        Indices indices = await MeasureAsync();
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(Over(FaultPlan.CancelAfter(indices.FirstBackup, cts))),
            setup.Load,
            setup.Archive,
            ct: cts.Token);

        Assert.IsType<RestoreCancelled>(run.Outcome);
        AssertUntouched(before, archives, safetyCopyAllowed: false);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_after_the_journal_is_published_removes_the_journal_and_writes_no_staging_folder()
    {
        Indices indices = await MeasureAsync();
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(Over(FaultPlan.CancelAfter(indices.Publish, cts))),
            setup.Load,
            setup.Archive,
            ct: cts.Token);

        Assert.IsType<RestoreCancelled>(run.Outcome);
        AssertUntouched(before, archives, safetyCopyAllowed: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_after_extraction_removes_the_staging_folder_and_the_journal()
    {
        Indices indices = await MeasureAsync();
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(Over(FaultPlan.CancelAfter(indices.Extract, cts))),
            setup.Load,
            setup.Archive,
            ct: cts.Token);

        Assert.False(Assert.IsType<RestoreCancelled>(run.Outcome).RecoveryPending);
        AssertUntouched(before, archives, safetyCopyAllowed: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_during_verification_stops_at_the_next_boundary_and_cleans_up()
    {
        Setup setup = await ArrangeAsync(_world);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        using CancellationTokenSource cts = new();
        FaultInjectingFileOperations files = Over(FaultPlan.OnRead(
            _world.SaveFolder + RestorePlan.StagingMarker,
            () => cts.Cancel()));

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(files),
            setup.Load,
            setup.Archive,
            ct: cts.Token);

        Assert.True(files.Triggered);
        Assert.IsType<RestoreCancelled>(run.Outcome);
        AssertUntouched(before, archives, safetyCopyAllowed: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-096")]
    public async Task A_cancel_after_the_swap_began_is_ignored_and_onSwapBegin_ran_once_before_the_move_aside()
    {
        Indices indices = await MeasureAsync();
        Setup setup = await ArrangeAsync(_world);
        using CancellationTokenSource cts = new();
        FaultInjectingFileOperations files = Over(FaultPlan.CancelAfter(indices.MoveAside, cts));
        int callsAtSwapBegin = -1;

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(files),
            setup.Load,
            setup.Archive,
            ct: cts.Token,
            onSwapBegin: () => callsAtSwapBegin = files.MutatingCalls);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(1, run.SwapBegins);
        Assert.True(cts.IsCancellationRequested);
        CallLogEntry aside = files.CallLog.Single(call => call.Index == callsAtSwapBegin + 1);
        Assert.Equal(Move, aside.Member);
        Assert.True(WindowsPathComparer.Instance.Equals(_world.SaveFolder, aside.Paths[0]));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-097")]
    public async Task A_cancel_during_the_swap_is_recorded_while_the_queue_phase_stays_Finishing()
    {
        Setup setup = await ArrangeAsync(_world);
        EngineServices engine = _world.Backup.Engine();
        OperationQueue queue = new(_world.Backup.Clock);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken bodyToken = default;
        RestoreOutcome? outcome = null;

        StartResult started = queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, token) =>
        {
            bodyToken = token;
            outcome = await engine.Restore.RestoreAsync(
                new RestoreRequest(setup.Load, setup.Archive.Game, setup.Archive, context.Id),
                (_, _) => ValueTask.FromResult(true),
                () =>
                {
                    context.EnterFinishing();
                    queue.CancelCurrent();
                    entered.TrySetResult();
                    release.Task.GetAwaiter().GetResult();
                },
                null,
                token);
        }));
        Assert.True(started.IsStarted);
        await entered.Task.WaitAsync(Ct);
        await WaitForAsync(() => queue.Current.Phase == QueuePhase.Finishing && queue.Current.CancelRequested);

        Assert.Equal(QueuePhase.Finishing, queue.Current.Phase);
        Assert.True(queue.Current.CancelRequested);
        Assert.False(bodyToken.IsCancellationRequested);
        release.TrySetResult();
        await queue.Drained;
        await WaitForAsync(() => queue.Current.Phase == QueuePhase.Idle);
        Assert.IsType<RestoreRestored>(outcome);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-097")]
    public async Task A_cancel_during_confirmation_ends_cancelled_and_the_queue_drains()
    {
        Setup setup = await ArrangeAsync(_world);
        EngineServices engine = _world.Backup.Engine();
        OperationQueue queue = new(_world.Backup.Clock);
        RestoreOutcome? outcome = null;

        StartResult started = queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, token) =>
        {
            outcome = await engine.Restore.RestoreAsync(
                new RestoreRequest(setup.Load, setup.Archive.Game, setup.Archive, context.Id),
                (prompt, ct) => context.AwaitConfirmationAsync(
                    prompt.Game,
                    _ =>
                    {
                        queue.CancelCurrent();
                        return ValueTask.FromResult(true);
                    },
                    ct),
                context.EnterFinishing,
                null,
                token);
        }));
        Assert.True(started.IsStarted);

        await queue.Drained;
        await WaitForAsync(() => queue.Current.Phase == QueuePhase.Idle);
        Assert.IsType<RestoreCancelled>(outcome);
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    private static void Cancel(CancellationTokenSource source) => source.Cancel();

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 2000 && !condition(); i++)
        {
            await Task.Delay(5);
        }

        Assert.True(condition(), "The condition was not met within 10 seconds.");
    }
}
