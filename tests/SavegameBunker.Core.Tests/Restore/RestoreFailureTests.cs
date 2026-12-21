using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// Every failure inside a running restore, mapped through <see cref="RestoreRecoveryTable.Decide"/> (RST-07, RST-12).
/// The old saves are never deleted on a failure path.
/// </summary>
public sealed class RestoreFailureTests : IDisposable
{
    private const string Move = nameof(IFileOperations.MoveDirectoryAsync);
    private const string Extract = nameof(IFileOperations.ExtractArchiveAsync);
    private const string DeleteDirectory = nameof(IFileOperations.DeleteDirectoryAsync);
    private const string DeleteFile = nameof(IFileOperations.DeleteFileAsync);

    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private sealed record Setup(CatalogLoad Load, StoredArchive Archive);

    private sealed record Indices(int Extract, int MoveAside, int MoveIn, int TrashRename, int TrashDelete, int JournalDelete);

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
        int aside = files.CallLog.SingleOrDefault(call => call.Member == Move && Same(call.Paths[0], dry.SaveFolder))?.Index ?? 0;
        int moveIn = files.CallLog.Single(call => call.Member == Move && call.Paths[0].Contains(RestorePlan.StagingMarker, StringComparison.Ordinal)).Index;
        int trashRename = files.CallLog.SingleOrDefault(call => call.Member == Move && call.Paths[0].Contains(RestorePlan.OldMarker, StringComparison.Ordinal))?.Index ?? 0;
        int trashDelete = files.CallLog.SingleOrDefault(call => call.Member == DeleteDirectory && call.Paths[0].Contains(RestorePlan.TrashMarker, StringComparison.Ordinal))?.Index ?? 0;
        int journalDelete = files.CallLog.Last(call => call.Member == DeleteFile && call.Paths[0].StartsWith(dry.JournalsFolder, StringComparison.OrdinalIgnoreCase)).Index;
        int extract = files.CallLog.Single(call => call.Member == Extract).Index;
        return new Indices(extract, aside, moveIn, trashRename, trashDelete, journalDelete);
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

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-091")]
    public async Task A_failed_move_aside_leaves_the_live_folder_and_removes_the_staging_folder_and_the_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.MoveAside));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SaveFolderInUse, pending: false);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-091")]
    public async Task A_held_file_blocks_the_move_aside_the_same_way()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock a held file blocks a folder move only on Windows");
        }

        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        PhysicalFileOperations files = new(TimeProvider.System);
        await using FileStream hold = new(
            Path.Combine(_world.SaveFolder, "slot.dat"),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        AssertFailed(run, ErrorCode.SaveFolderInUse, pending: false);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-092")]
    public async Task A_failed_move_in_puts_the_old_folder_back_and_keeps_no_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.MoveIn));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SwapFailed, pending: false);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-092")]
    public async Task A_failed_move_in_whose_put_back_also_fails_keeps_the_old_folder_and_the_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        BlockingFiles blocking = new(new PhysicalFileOperations(_world.Backup.Clock), BlockOldMove, null);
        FaultInjectingFileOperations files = new(blocking, FaultPlan.FailBefore(indices.MoveIn));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SwapFailed, pending: true);
        string id = Path.GetFileNameWithoutExtension(Assert.Single(_world.JournalFiles()));
        Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(Marked(RestorePlan.OldMarker, id), "slot.dat"), Ct));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(Marked(RestorePlan.StagingMarker, id), "slot.dat"), Ct));
        Assert.False(Directory.Exists(_world.SaveFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-098")]
    public async Task A_failed_move_in_with_no_live_folder_before_cleans_the_staging_folder_silently()
    {
        Indices indices = await MeasureAsync(live: false);
        Setup setup = await ArrangeAsync(_world, live: false);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.MoveIn));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SwapFailed, pending: false);
        Assert.False(Directory.Exists(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-098")]
    public async Task A_folder_created_before_the_move_in_when_none_existed_is_left_unchanged()
    {
        Setup setup = await ArrangeAsync(_world, live: false);

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            setup.Load,
            setup.Archive,
            onSwapBegin: () =>
            {
                Directory.CreateDirectory(_world.SaveFolder);
                File.WriteAllText(Path.Combine(_world.SaveFolder, "born.txt"), "born");
            });

        AssertFailed(run, ErrorCode.SwapFailed, pending: false);
        Assert.Equal("born", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "born.txt"), Ct));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-098")]
    public async Task A_failed_staging_delete_after_a_move_in_with_no_live_folder_keeps_the_journal()
    {
        Indices indices = await MeasureAsync(live: false);
        Setup setup = await ArrangeAsync(_world, live: false);
        BlockingFiles blocking = new(new PhysicalFileOperations(_world.Backup.Clock), null, BlockStagingDelete);
        FaultInjectingFileOperations files = new(blocking, FaultPlan.FailBefore(indices.MoveIn));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SwapFailed, pending: true);
        Assert.Single(_world.JournalFiles());
        Assert.Contains(RestorePlan.StagingMarker, Assert.Single(_world.RestoreSiblings()), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-093")]
    public async Task A_failed_rename_to_trash_is_restored_with_the_old_folder_named_and_the_journal_deleted()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.TrashRename));

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive)).Outcome);

        Assert.True(files.Triggered);
        Assert.Contains(RestorePlan.OldMarker, restored.LeftoverPath, StringComparison.Ordinal);
        Assert.True(Directory.Exists(restored.LeftoverPath));
        Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(restored.LeftoverPath, "slot.dat"), Ct));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "slot.dat"), Ct));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-093")]
    public async Task A_failed_trash_delete_is_restored_with_the_trash_folder_named_and_the_journal_deleted()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.TrashDelete));

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive)).Outcome);

        Assert.True(files.Triggered);
        Assert.Contains(RestorePlan.TrashMarker, restored.LeftoverPath, StringComparison.Ordinal);
        Assert.True(Directory.Exists(restored.LeftoverPath));
        Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(restored.LeftoverPath, "slot.dat"), Ct));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-135")]
    public async Task A_failed_extraction_leaves_the_live_folder_and_removes_the_staging_folder_and_the_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.Extract));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.WriteFailed, pending: false);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-135")]
    public async Task A_failed_extraction_whose_staging_delete_also_fails_keeps_the_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        BlockingFiles blocking = new(new PhysicalFileOperations(_world.Backup.Clock), null, BlockStagingDelete);
        FaultInjectingFileOperations files = new(blocking, FaultPlan.FailBefore(indices.Extract));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.WriteFailed, pending: true);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Single(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-135")]
    public async Task A_staging_delete_that_fails_after_verification_fails_keeps_the_journal()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        BlockingFiles blocking = new(new PhysicalFileOperations(_world.Backup.Clock), null, BlockStagingDelete);
        FaultInjectingFileOperations files = new(blocking, FaultPlan.RunAfter(indices.Extract, () =>
        {
            string staging = Directory.EnumerateDirectories(Path.GetDirectoryName(_world.SaveFolder)!)
                .Single(path => Path.GetFileName(path).Contains(RestorePlan.StagingMarker, StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(staging, "slot.dat"), "corrupt");
        }));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.True(failed.RecoveryPending);
        Assert.True(Same(setup.Archive.FullPath, failed.Error.Arguments[0]));
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Single(_world.JournalFiles());
        Assert.Contains(RestorePlan.StagingMarker, Assert.Single(_world.RestoreSiblings()), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-136")]
    public async Task A_failed_final_journal_delete_still_returns_restored_and_blocks_the_next_restore()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        FaultInjectingFileOperations files = Over(FaultPlan.FailBefore(indices.JournalDelete));
        EngineServices engine = _world.Backup.Engine(files);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive)).Outcome);

        Assert.True(files.Triggered);
        Assert.NotNull(restored.SafetyCopy);
        Assert.True(File.Exists(restored.SafetyCopy.FullPath));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "slot.dat"), Ct));
        JournalEntry journal = Assert.Single((await engine.Journals.ListAsync(Ct)).Entries);
        Assert.Equal(JournalCondition.Valid, journal.Condition);

        RestoreRun again = await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive);

        AssertFailed(again, ErrorCode.RestoreInterrupted, pending: true);
        Assert.Empty(again.Prompts);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-137")]
    public async Task A_throwing_confirm_callback_propagates_and_writes_nothing()
    {
        Setup setup = await ArrangeAsync(_world, live: true);
        string[] archives = _world.ArchiveNames();
        EngineServices engine = _world.Backup.Engine();

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive, confirm: (_, _) => throw new InvalidOperationException("caller")));

        Assert.Equal("caller", ex.Message);
        Assert.Equal(archives, _world.ArchiveNames());
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-137")]
    public async Task A_throwing_onSwapBegin_is_rethrown_after_the_staging_folder_and_the_journal_are_deleted()
    {
        Setup setup = await ArrangeAsync(_world, live: true);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] archives = _world.ArchiveNames();
        EngineServices engine = _world.Backup.Engine();

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive, onSwapBegin: () => throw new InvalidOperationException("caller")));

        Assert.Equal("caller", ex.Message);
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
        Assert.Contains(archives[0], _world.ArchiveNames());
        Assert.True(_world.ArchiveNames().Length > archives.Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-094")]
    public async Task Siblings_already_beside_the_save_folder_are_reported_and_never_swept()
    {
        Setup setup = await ArrangeAsync(_world, live: true);
        string parent = Path.GetDirectoryName(_world.SaveFolder)!;
        string leaf = Path.GetFileName(_world.SaveFolder);
        string tmp = Path.Combine(parent, leaf + RestorePlan.StagingMarker + "aaa");
        string old = Path.Combine(parent, leaf + RestorePlan.OldMarker + "bbb");
        string trash = Path.Combine(parent, leaf + RestorePlan.TrashMarker + "ccc");
        string other = Path.Combine(parent, "other-game" + RestorePlan.StagingMarker + "ddd");
        string doomed = Path.Combine(parent, leaf + RestorePlan.StagingMarker + "eee");
        Directory.CreateDirectory(tmp);
        Directory.CreateDirectory(old);
        Directory.CreateDirectory(trash);
        Directory.CreateDirectory(other);
        Directory.CreateDirectory(doomed);
        Put(Path.Combine(tmp, "a.txt"), "a");
        Put(Path.Combine(old, "b.txt"), "b");
        Put(Path.Combine(trash, "c.txt"), "c");
        Put(Path.Combine(other, "d.txt"), "d");
        Put(Path.Combine(doomed, "e.txt"), "e");

        RestoreRestored restored = Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            setup.Load,
            setup.Archive,
            onSwapBegin: () => Directory.Delete(doomed, recursive: true))).Outcome);

        Assert.Equal(3, restored.FoundLeftovers.Count);
        Assert.Contains(restored.FoundLeftovers, folder => Same(folder.Path, tmp) && folder.Kind == LeftoverKind.Staging);
        Assert.Contains(restored.FoundLeftovers, folder => Same(folder.Path, old) && folder.Kind == LeftoverKind.Old);
        Assert.Contains(restored.FoundLeftovers, folder => Same(folder.Path, trash) && folder.Kind == LeftoverKind.Trash);
        Assert.DoesNotContain(restored.FoundLeftovers, folder => Same(folder.Path, other));
        Assert.DoesNotContain(restored.FoundLeftovers, folder => Same(folder.Path, doomed));
        Assert.Equal("a", await File.ReadAllTextAsync(Path.Combine(tmp, "a.txt"), Ct));
        Assert.Equal("b", await File.ReadAllTextAsync(Path.Combine(old, "b.txt"), Ct));
        Assert.Equal("c", await File.ReadAllTextAsync(Path.Combine(trash, "c.txt"), Ct));
        Assert.Equal("d", await File.ReadAllTextAsync(Path.Combine(other, "d.txt"), Ct));
        Assert.False(Directory.Exists(doomed));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-094")]
    public async Task A_sibling_with_read_denied_does_not_stop_the_restore()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: deny-acl a deny-list ACE exists only on Windows");
        }

        Setup setup = await ArrangeAsync(_world, live: true);
        string parent = Path.GetDirectoryName(_world.SaveFolder)!;
        string sibling = Path.Combine(parent, Path.GetFileName(_world.SaveFolder) + RestorePlan.OldMarker + "denied");
        Directory.CreateDirectory(sibling);
        using IDisposable _ = SnapshotWalkerTests.DenyRead(sibling);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(_world.Backup.Engine(), setup.Load, setup.Archive)).Outcome);

        Assert.Contains(restored.FoundLeftovers, folder => Same(folder.Path, sibling) && folder.Kind == LeftoverKind.Old);
        Assert.True(Directory.Exists(sibling));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "slot.dat"), Ct));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-147")]
    [InlineData(".savegamebunker")]
    [InlineData(".SaveGameBunker")]
    public async Task A_folder_the_walk_leaves_out_is_not_covered_so_the_old_folder_is_kept(string reserved)
    {
        Setup setup = await ArrangeAsync(_world, live: true);
        string leftOut = Path.Combine(_world.SaveFolder, reserved);
        Directory.CreateDirectory(leftOut);
        Put(Path.Combine(leftOut, "x.dat"), "only copy");

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(_world.Backup.Engine(), setup.Load, setup.Archive)).Outcome);

        Assert.Contains(RestorePlan.OldMarker, restored.LeftoverPath, StringComparison.Ordinal);
        Assert.Equal("only copy", await File.ReadAllTextAsync(Path.Combine(restored.LeftoverPath!, reserved, "x.dat"), Ct));
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "slot.dat"), Ct));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task A_late_write_that_cannot_be_put_back_does_not_claim_the_saves_were_put_back()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        FaultInjectingFileOperations lateWrite = Over(FaultPlan.RunAfter(
            indices.Extract,
            () => Put(Path.Combine(_world.SaveFolder, "late.dat"), "late")));
        FaultInjectingFileOperations files = new(lateWrite, FaultPlan.RunAfter(indices.MoveAside, () =>
        {
            Directory.CreateDirectory(_world.SaveFolder);
            Put(Path.Combine(_world.SaveFolder, "recreated.txt"), "recreated");
        }));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(lateWrite.Triggered);
        Assert.True(files.Triggered);
        AssertFailed(run, ErrorCode.SwapFailed, pending: true);
        Assert.Equal("late.dat", Assert.IsType<RestoreFailed>(run.Outcome).Error.Detail);
        string id = Path.GetFileNameWithoutExtension(Assert.Single(_world.JournalFiles()));
        Assert.Equal("late", await File.ReadAllTextAsync(Path.Combine(Marked(RestorePlan.OldMarker, id), "late.dat"), Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-091")]
    public async Task A_save_folder_that_vanished_before_the_move_aside_is_not_reported_as_in_use()
    {
        Setup setup = await ArrangeAsync(_world, live: true);

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            setup.Load,
            setup.Archive,
            onSwapBegin: () => Directory.Delete(_world.SaveFolder, recursive: true));

        AssertFailed(run, ErrorCode.SwapFailed, pending: true);
        Assert.Single(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-095")]
    public async Task A_cancel_whose_cleanup_fails_says_that_recovery_is_pending()
    {
        Indices indices = await MeasureAsync(live: true);
        Setup setup = await ArrangeAsync(_world, live: true);
        using CancellationTokenSource source = new();
        BlockingFiles blocking = new(new PhysicalFileOperations(_world.Backup.Clock), null, BlockStagingDelete);
        FaultInjectingFileOperations files = new(blocking, FaultPlan.CancelAfter(indices.Extract, source));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive, ct: source.Token);

        Assert.True(files.Triggered);
        Assert.True(Assert.IsType<RestoreCancelled>(run.Outcome).RecoveryPending);
        Assert.Single(_world.JournalFiles());
    }

    private void AssertFailed(RestoreRun run, ErrorCode code, bool pending)
    {
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(code, failed.Error.Code);
        Assert.Equal(pending, failed.RecoveryPending);
        Assert.True(Same(_world.SaveFolder, failed.Error.Arguments[0]));
    }

    private string Marked(string marker, string id) => _world.SaveFolder + marker + id;

    private static void Put(string path, string text) => File.WriteAllText(path, text);

    private static bool BlockOldMove(string source, string _) =>
        source.Contains(RestorePlan.OldMarker, StringComparison.Ordinal);

    private static bool BlockStagingDelete(string path) =>
        path.Contains(RestorePlan.StagingMarker, StringComparison.Ordinal);

    /// <summary>Forwards every call, and throws before a move or a directory delete the test named.</summary>
    private sealed class BlockingFiles(
        IFileOperations inner,
        Func<string, string, bool>? blockMove,
        Func<string, bool>? blockDeleteDirectory) : IFileOperations
    {
        public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) =>
            inner.CreateDirectoryAsync(path, cancellationToken);

        public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
            inner.WriteNewAsync(path, content, cancellationToken);

        public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
            inner.WriteDurableAsync(path, content, cancellationToken);

        public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
            inner.ReplaceFileAsync(sourcePath, targetPath, cancellationToken);

        public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
            inner.PublishNewAsync(sourcePath, targetPath, cancellationToken);

        public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken)
        {
            if (blockMove?.Invoke(sourcePath, targetPath) == true)
            {
                throw new IOException("Injected move failure");
            }

            return inner.MoveDirectoryAsync(sourcePath, targetPath, cancellationToken);
        }

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
            inner.DeleteFileAsync(path, cancellationToken);

        public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken)
        {
            if (blockDeleteDirectory?.Invoke(path) == true)
            {
                throw new IOException("Injected delete failure");
            }

            return inner.DeleteDirectoryAsync(path, cancellationToken);
        }

        public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.CreateArchiveAsync(stagingPath, payload, progress, cancellationToken);

        public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.ExtractArchiveAsync(archivePath, destinationDirectory, plan, progress, cancellationToken);

        public Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.CopyNewAsync(sourcePath, targetPath, progress, cancellationToken);

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) =>
            inner.AppendLineAsync(path, line, cancellationToken);

        public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken) =>
            inner.OpenSharedReadAsync(path, cancellationToken);
    }
}
