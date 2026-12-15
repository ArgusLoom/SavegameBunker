using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// Every failure inside a running restore, mapped through <see cref="RestoreRecoveryTable.Decide"/> (RST-07, RST-12).
/// The old saves are never deleted on a failure path.
/// </summary>
public sealed class RestoreFailureTests : IDisposable
{
    private const string Move = nameof(IFileOperations.MoveDirectoryAsync);

    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private sealed record Setup(CatalogLoad Load, StoredArchive Archive);

    private sealed record Indices(int MoveAside, int MoveIn);

    private static async Task<Setup> ArrangeAsync(RestoreWorld world, bool live)
    {
        CatalogLoad load = await world.Backup.LoadAsync();
        world.Backup.WriteSave("slot.dat", "first");
        world.Backup.WriteSave("nested/deep.dat", "deep");
        StoredArchive archive = await world.BackUpAsync(load);
        if (live)
        {
            world.Backup.WriteSave("slot.dat", "second");
        }
        else
        {
            Directory.Delete(world.SaveFolder, recursive: true);
        }

        return new Setup(load, archive);
    }

    private static async Task<Indices> MeasureAsync(bool live)
    {
        using RestoreWorld dry = new();
        Setup setup = await ArrangeAsync(dry, live);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), setup.Load, setup.Archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        int aside = files.CallLog.Single(call => call.Member == Move && Same(call.Paths[0], dry.SaveFolder)).Index;
        int moveIn = files.CallLog.Single(call => call.Member == Move && call.Paths[0].Contains(RestorePlan.StagingMarker, StringComparison.Ordinal)).Index;
        return new Indices(aside, moveIn);
    }

    private static bool Same(string left, string right) => WindowsPathComparer.Instance.Equals(left, right);

    private FaultInjectingFileOperations Over(FaultPlan plan) => new(new PhysicalFileOperations(_world.Backup.Clock), plan);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-090")]
    public async Task A_move_in_that_fails_because_the_game_recreated_the_folder_ends_in_row_R7_and_touches_nothing()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(indices.MoveAside, () =>
        {
            Directory.CreateDirectory(_world.SaveFolder);
            File.WriteAllText(Path.Combine(_world.SaveFolder, "recreated.txt"), "recreated");
        }));
        EngineServices engine = _world.Backup.Engine(files);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.True(failed.RecoveryPending);
        Assert.Equal(ErrorCode.SwapFailed, failed.Error.Code);
        Assert.Equal("recreated", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "recreated.txt"), Ct));
        string id = Path.GetFileNameWithoutExtension(Assert.Single(_world.JournalFiles()));
        Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder + RestorePlan.OldMarker + id, "slot.dat"), Ct));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder + RestorePlan.StagingMarker + id, "slot.dat"), Ct));
        JournalEntry journal = Assert.Single((await engine.Journals.ListAsync(Ct)).Entries);
        Assert.Equal(JournalCondition.Valid, journal.Condition);
    }
}
