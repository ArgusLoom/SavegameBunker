using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

public sealed partial class RestoreRecoveryTests
{
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-142")]
    public async Task Recovery_skips_a_restore_that_is_still_running_in_this_process()
    {
        int extract = await ExtractIndexAsync();
        using RestoreWorld world = new();
        (CatalogLoad load, StoredArchive archive) = await ReadyAsync(world);
        EngineServices? running = null;
        FaultInjectingFileOperations? seam = null;
        bool checkedDuring = false;
        seam = new FaultInjectingFileOperations(
            new PhysicalFileOperations(world.Backup.Clock),
            FaultPlan.RunAfter(extract, () =>
            {
                RecoveryScan scan = running!.Recovery.ScanAsync(CancellationToken.None).GetAwaiter().GetResult();
                JournalEntry entry = Assert.Single(running.Journals.ListAsync(CancellationToken.None).GetAwaiter().GetResult().Entries);
                Assert.DoesNotContain(scan.Entries, item => item.Path == entry.Path);
                int calls = seam!.CallLog.Count;
                RecoveryAssessment assessment = running.Recovery.AssessAsync(entry, null, CancellationToken.None).GetAwaiter().GetResult();
                RecoveryOutcome outcome = running.Recovery.ExecuteAsync(assessment, null, null, CancellationToken.None).GetAwaiter().GetResult();
                Assert.IsType<RecoveryStateChanged>(outcome);
                Assert.Equal(calls, seam.CallLog.Count);
                checkedDuring = true;
            }));
        running = world.Backup.Engine(seam);

        RestoreRun run = await RestoreWorld.RestoreAsync(running, load, archive);

        Assert.True(checkedDuring);
        Assert.True(seam.Triggered);
        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Empty((await running.Recovery.ScanAsync(Ct)).Entries);
        Assert.Empty(world.JournalFiles());
        Assert.Empty(world.RestoreSiblings());
    }

    private static async Task<int> ExtractIndexAsync()
    {
        using RestoreWorld dry = new();
        (CatalogLoad load, StoredArchive archive) = await ReadyAsync(dry);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), load, archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        return files.CallLog.Single(call => call.Member == nameof(IFileOperations.ExtractArchiveAsync)).Index;
    }

    private static async Task<(CatalogLoad Load, StoredArchive Archive)> ReadyAsync(RestoreWorld world)
    {
        CatalogLoad load = await world.Backup.LoadAsync();
        world.Backup.WriteSave("slot.dat", "first");
        StoredArchive archive = await world.BackUpAsync(load);
        world.Backup.WriteSave("slot.dat", "second");
        return (load, archive);
    }
}
