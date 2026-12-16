using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// The order of the restore's counted file calls, proven from the call log of the real seam (RST-06, D-01, OD13): the
/// journal before the first restore mutation, the aside before the move-in, the trash rename before the delete, no archive
/// deleted, and a save written after the safety copy put back or kept, never deleted (review finding 1, round 4).
/// </summary>
public sealed class RestoreJournalOrderTests : IDisposable
{
    private const string Create = nameof(IFileOperations.CreateDirectoryAsync);
    private const string WriteDurable = nameof(IFileOperations.WriteDurableAsync);
    private const string Publish = nameof(IFileOperations.PublishNewAsync);
    private const string Extract = nameof(IFileOperations.ExtractArchiveAsync);
    private const string Move = nameof(IFileOperations.MoveDirectoryAsync);
    private const string DeleteDirectory = nameof(IFileOperations.DeleteDirectoryAsync);
    private const string DeleteFile = nameof(IFileOperations.DeleteFileAsync);

    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    /// <summary>The state the saves are in when the restore starts.</summary>
    private enum Arrangement
    {
        /// <summary>A save changed after the archive was taken, so the restore owes a safety copy.</summary>
        Changed,

        /// <summary>No save folder at all.</summary>
        Missing,

        /// <summary>A save folder that holds nothing.</summary>
        Empty,
    }

    private sealed record Setup(CatalogLoad Load, StoredArchive Archive);

    // The archive holds these three files; "Changed" leaves the live slot.dat different from it.
    private static SortedDictionary<string, string?> ArchiveTree() =>
        new(StringComparer.Ordinal) { ["slot.dat"] = "first", ["nested/deep.dat"] = "deep", ["other.dat"] = "other" };

    private static async Task<Setup> ArrangeAsync(RestoreWorld world, Arrangement arrangement)
    {
        CatalogLoad load = await world.Backup.LoadAsync();
        world.Backup.WriteSave("slot.dat", "first");
        world.Backup.WriteSave("nested/deep.dat", "deep");
        world.Backup.WriteSave("other.dat", "other");
        StoredArchive archive = await world.BackUpAsync(load);
        switch (arrangement)
        {
            case Arrangement.Changed:
                world.Backup.WriteSave("slot.dat", "second");
                break;
            case Arrangement.Missing:
                Directory.Delete(world.SaveFolder, recursive: true);
                break;
            case Arrangement.Empty:
                Directory.Delete(world.SaveFolder, recursive: true);
                Directory.CreateDirectory(world.SaveFolder);
                break;
        }

        return new Setup(load, archive);
    }

    // The 1-based index of the extraction call, found by a clean run in a world of its own that is arranged the same way.
    private static async Task<int> ExtractIndexAsync(Arrangement arrangement)
    {
        using RestoreWorld dry = new();
        Setup setup = await ArrangeAsync(dry, arrangement);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), setup.Load, setup.Archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        return files.CallLog.Single(call => call.Member == Extract).Index;
    }

    private FaultInjectingFileOperations Over(FaultPlan plan) => new(new PhysicalFileOperations(_world.Backup.Clock), plan);

    private static bool Same(string left, string right) => WindowsPathComparer.Instance.Equals(left, right);

    // What the restore itself did: from the creation of the journals folder on. Everything before it is EnsureBackup's.
    private IReadOnlyList<CallLogEntry> RestoreCalls(FaultInjectingFileOperations files) =>
        [.. files.CallLog.SkipWhile(call => !(call.Member == Create && Same(call.Paths[0], _world.JournalsFolder)))];

    private IReadOnlyList<CallLogEntry> EnsureBackupCalls(FaultInjectingFileOperations files) =>
        [.. files.CallLog.TakeWhile(call => !(call.Member == Create && Same(call.Paths[0], _world.JournalsFolder)))];

    // The calls after the move-aside of the live folder.
    private IReadOnlyList<CallLogEntry> AfterAside(FaultInjectingFileOperations files) =>
        [.. RestoreCalls(files).SkipWhile(call => !(call.Member == Move && Same(call.Paths[0], _world.SaveFolder))).Skip(1)];

    private static string[] Members(IEnumerable<CallLogEntry> calls) => [.. calls.Select(call => call.Member)];

    private string JournalId() => Path.GetFileNameWithoutExtension(Directory.GetFiles(_world.JournalsFolder, "*.json").Single());

    private string Folder(string marker, string id) => _world.SaveFolder + marker + id;

    private void AssertNoArchiveDeleted(FaultInjectingFileOperations files)
    {
        foreach (CallLogEntry call in files.CallLog.Where(call => call.Member is DeleteFile or DeleteDirectory))
        {
            bool underBackupRoot = call.Paths[0].StartsWith(_world.Backup.BackupFolder, StringComparison.OrdinalIgnoreCase);
            Assert.True(
                !underBackupRoot || call.Paths[0].EndsWith(".zip.tmp", StringComparison.OrdinalIgnoreCase),
                $"{call.Member} touched {call.Paths[0]} under the backup root");
        }
    }

    // ------------------------------------------------------------------ the order (BHV-RESTORE-077, 078, 079)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-077")]
    [Trait("Behavior", "BHV-RESTORE-078")]
    public async Task With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order()
    {
        Setup setup = await ArrangeAsync(_world, Arrangement.Changed);
        FaultInjectingFileOperations files = Over(FaultPlan.None);
        int mutatingAtQuestion = -1;

        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(files),
            setup.Load,
            setup.Archive,
            whileAsking: _ => mutatingAtQuestion = files.MutatingCalls);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(0, mutatingAtQuestion);
        Assert.NotEmpty(EnsureBackupCalls(files));
        Assert.All(EnsureBackupCalls(files), call => Assert.StartsWith(_world.Backup.BackupFolder, call.Paths[0], StringComparison.OrdinalIgnoreCase));

        IReadOnlyList<CallLogEntry> own = RestoreCalls(files);
        Assert.Equal([Create, WriteDurable, Publish, Extract, Move, Move, Move, DeleteDirectory, DeleteFile], Members(own));
        string id = Path.GetFileNameWithoutExtension(own[2].Paths[1]);
        string json = Path.Combine(_world.JournalsFolder, id + ".json");
        Assert.Equal([json + ".tmp"], own[1].Paths);
        Assert.Equal([json + ".tmp", json], own[2].Paths);
        Assert.Equal(setup.Archive.FullPath, own[3].Paths[0]);
        Assert.Equal(Folder(RestorePlan.StagingMarker, id), own[3].Paths[1]);
        Assert.True(Same(_world.SaveFolder, own[4].Paths[0]));
        Assert.Equal(Folder(RestorePlan.OldMarker, id), own[4].Paths[1]);
        Assert.Equal(Folder(RestorePlan.StagingMarker, id), own[5].Paths[0]);
        Assert.True(Same(_world.SaveFolder, own[5].Paths[1]));
        Assert.Equal([Folder(RestorePlan.OldMarker, id), Folder(RestorePlan.TrashMarker, id)], own[6].Paths);
        Assert.Equal([Folder(RestorePlan.TrashMarker, id)], own[7].Paths);
        Assert.Equal([json], own[8].Paths);
        AssertNoArchiveDeleted(files);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-077")]
    [Trait("Behavior", "BHV-RESTORE-078")]
    public async Task Without_a_live_folder_the_same_order_runs_without_the_aside_the_trash_rename_and_the_trash_delete()
    {
        Setup setup = await ArrangeAsync(_world, Arrangement.Missing);
        FaultInjectingFileOperations files = Over(FaultPlan.None);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Empty(EnsureBackupCalls(files));
        Assert.Equal([Create, WriteDurable, Publish, Extract, Move, DeleteFile], Members(RestoreCalls(files)));
        AssertNoArchiveDeleted(files);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-079")]
    public async Task Restoring_the_same_archive_twice_succeeds_twice_names_a_safety_copy_each_time_and_deletes_no_archive()
    {
        Setup setup = await ArrangeAsync(_world, Arrangement.Changed);
        FaultInjectingFileOperations files = Over(FaultPlan.None);
        EngineServices engine = _world.Backup.Engine(files);

        BackupArchiveRef first = Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive)).Outcome).SafetyCopy!;
        string[] afterFirst = _world.ArchiveNames();
        Assert.Equal(ArchiveTree(), RestoreWorld.TreeOf(_world.SaveFolder));

        _world.Backup.Clock.Advance(TimeSpan.FromMinutes(1));
        BackupArchiveRef second = Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive)).Outcome).SafetyCopy!;

        Assert.Equal(ArchiveTree(), RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.True(File.Exists(first.FullPath));
        Assert.True(File.Exists(second.FullPath));
        Assert.Subset(_world.ArchiveNames().ToHashSet(StringComparer.Ordinal), afterFirst.ToHashSet(StringComparer.Ordinal));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        AssertNoArchiveDeleted(files);
    }

    // ------------------------------------------------------------------ saves written after the safety copy (BHV-RESTORE-131)

    // Runs a restore whose side effect fires right after the extraction, which is after the safety copy and the journal.
    private async Task<(RestoreRun Run, FaultInjectingFileOperations Files, SortedDictionary<string, string?> Before)> LateWriteAsync(
        Arrangement arrangement,
        Action sideEffect)
    {
        int extractIndex = await ExtractIndexAsync(arrangement);
        Setup setup = await ArrangeAsync(_world, arrangement);
        SortedDictionary<string, string?> before = Directory.Exists(_world.SaveFolder) ? RestoreWorld.TreeOf(_world.SaveFolder) : [];
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extractIndex, sideEffect));
        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);
        Assert.True(files.Triggered);
        return (run, files, before);
    }

    private void AssertPutBack(RestoreRun run, FaultInjectingFileOperations files, string changedPath)
    {
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.SavesChangedDuringRestore, failed.Error.Code);
        Assert.False(failed.RecoveryPending);
        Assert.True(Same(_world.SaveFolder, failed.Error.Arguments[0]));
        Assert.Equal(changedPath, failed.Error.Detail);
        Assert.Equal([Move, DeleteDirectory, DeleteFile], Members(AfterAside(files)));
        string id = Path.GetFileNameWithoutExtension(RestoreCalls(files)[2].Paths[1]);
        IReadOnlyList<CallLogEntry> after = AfterAside(files);
        Assert.Equal(Folder(RestorePlan.OldMarker, id), after[0].Paths[0]);
        Assert.True(Same(_world.SaveFolder, after[0].Paths[1]));
        Assert.Equal([Folder(RestorePlan.StagingMarker, id)], after[1].Paths);
        Assert.Equal([Path.Combine(_world.JournalsFolder, id + ".json")], after[2].Paths);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.Equal(1, run.SwapBegins);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task A_file_added_after_the_safety_copy_is_put_back_with_the_old_folder_and_never_deleted()
    {
        (RestoreRun run, FaultInjectingFileOperations files, SortedDictionary<string, string?> before) = await LateWriteAsync(
            Arrangement.Changed,
            () => File.WriteAllText(Path.Combine(_world.SaveFolder, "late.dat"), "late"));

        AssertPutBack(run, files, "late.dat");
        before["late.dat"] = "late";
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task A_file_changed_after_the_safety_copy_is_put_back_with_the_bytes_it_has_now()
    {
        (RestoreRun run, FaultInjectingFileOperations files, SortedDictionary<string, string?> before) = await LateWriteAsync(
            Arrangement.Changed,
            () =>
            {
                string path = Path.Combine(_world.SaveFolder, "other.dat");
                File.WriteAllText(path, "rewritten and longer");
                File.SetLastWriteTimeUtc(path, new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            });

        AssertPutBack(run, files, "other.dat");
        before["other.dat"] = "rewritten and longer";
        Assert.Equal(before, RestoreWorld.TreeOf(_world.SaveFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task A_file_written_into_a_save_folder_that_held_nothing_survives_the_restore_that_owed_no_safety_copy()
    {
        (RestoreRun run, FaultInjectingFileOperations files, _) = await LateWriteAsync(
            Arrangement.Empty,
            () => File.WriteAllText(Path.Combine(_world.SaveFolder, "late.dat"), "late"));

        AssertPutBack(run, files, "late.dat");
        Assert.Equal(new SortedDictionary<string, string?>(StringComparer.Ordinal) { ["late.dat"] = "late" }, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(EnsureBackupCalls(files));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task A_save_deleted_after_the_safety_copy_does_not_stop_the_restore_because_the_safety_copy_holds_it()
    {
        (RestoreRun run, FaultInjectingFileOperations files, _) = await LateWriteAsync(
            Arrangement.Changed,
            () => File.Delete(Path.Combine(_world.SaveFolder, "other.dat")));

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotNull(restored.SafetyCopy);
        Assert.Null(restored.LeftoverPath);
        Assert.Equal(ArchiveTree(), RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Equal([Move, Move, DeleteDirectory, DeleteFile], Members(AfterAside(files)));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-131")]
    public async Task An_empty_folder_created_after_the_safety_copy_is_no_save_and_does_not_stop_the_restore()
    {
        (RestoreRun run, FaultInjectingFileOperations files, _) = await LateWriteAsync(
            Arrangement.Changed,
            () => Directory.CreateDirectory(Path.Combine(_world.SaveFolder, "late-folder")));

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Null(restored.LeftoverPath);
        Assert.Equal(ArchiveTree(), RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.False(Directory.Exists(Path.Combine(_world.SaveFolder, "late-folder")));
        Assert.Equal([Move, Move, DeleteDirectory, DeleteFile], Members(AfterAside(files)));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    // ------------------------------------------------------------------ the old folder is deleted only when proven (BHV-RESTORE-147)

    // The old folder is kept: the restore succeeded, its saves are live, and the old folder is named as the leftover.
    private void AssertOldFolderKept(RestoreRun run, FaultInjectingFileOperations files, SortedDictionary<string, string?> oldContent)
    {
        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotNull(restored.SafetyCopy);
        string leftover = Assert.IsType<string>(restored.LeftoverPath);
        Assert.StartsWith(_world.SaveFolder + RestorePlan.OldMarker, leftover, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(oldContent, RestoreWorld.TreeOf(leftover));
        Assert.Equal(ArchiveTree(), RestoreWorld.TreeOf(_world.SaveFolder));
        string sibling = Assert.Single(_world.RestoreSiblings());
        Assert.True(Same(leftover, Path.Combine(Path.GetDirectoryName(_world.SaveFolder)!, sibling)));
        Assert.Empty(_world.JournalFiles());
        Assert.Equal([Move, DeleteFile], Members(AfterAside(files)));
        Assert.Equal(0, files.CallLog.Count(call => call.Member == DeleteDirectory && call.Paths[0].Contains(RestorePlan.TrashMarker, StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-147")]
    public async Task A_late_write_that_keeps_length_and_time_keeps_the_old_folder_as_a_leftover_with_the_rewritten_bytes()
    {
        (RestoreRun run, FaultInjectingFileOperations files, SortedDictionary<string, string?> before) = await LateWriteAsync(
            Arrangement.Changed,
            () =>
            {
                string path = Path.Combine(_world.SaveFolder, "other.dat");
                DateTime time = File.GetLastWriteTimeUtc(path);
                File.WriteAllText(path, "OTHER");
                File.SetLastWriteTimeUtc(path, time);
            });

        before["other.dat"] = "OTHER";
        AssertOldFolderKept(run, files, before);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-147")]
    public async Task An_old_folder_that_cannot_be_read_back_is_kept_as_a_leftover()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }

        int extractIndex = await ExtractIndexAsync(Arrangement.Changed);
        Setup setup = await ArrangeAsync(_world, Arrangement.Changed);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        FileStream? hold = null;
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extractIndex + 2, () =>
        {
            // Right after the move-in: the old folder is complete and one of its files is held without sharing.
            string old = Folder(RestorePlan.OldMarker, JournalId());
            hold = new FileStream(Path.Combine(old, "other.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }));

        RestoreRun run;
        try
        {
            run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);
        }
        finally
        {
            if (hold is not null)
            {
                await hold.DisposeAsync();
            }
        }

        Assert.True(files.Triggered);
        AssertOldFolderKept(run, files, before);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-147")]
    public async Task An_old_folder_is_kept_when_the_safety_archive_is_gone_by_the_time_it_is_checked()
    {
        int extractIndex = await ExtractIndexAsync(Arrangement.Changed);
        Setup setup = await ArrangeAsync(_world, Arrangement.Changed);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(_world.SaveFolder);
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extractIndex + 2, () =>
        {
            string safety = Directory.GetFiles(_world.ArchiveFolder, "*.zip").Single(path => !Same(path, setup.Archive.FullPath));
            File.Delete(safety);
        }));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.True(files.Triggered);
        AssertOldFolderKept(run, files, before);
    }

    // ------------------------------------------------------------------ a running restore is registered (BHV-RESTORE-133)

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-RESTORE-133")]
    public async Task A_running_restore_is_registered_from_before_its_journal_until_it_ends_whatever_the_outcome(bool lateWrite)
    {
        int extractIndex = await ExtractIndexAsync(Arrangement.Changed);
        Setup setup = await ArrangeAsync(_world, Arrangement.Changed);
        EngineServices? engine = null;
        string? idOnDisk = null;
        bool registeredWhileRunning = false;
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extractIndex, () =>
        {
            idOnDisk = JournalId();
            registeredWhileRunning = engine!.ActiveRestores.Contains(idOnDisk);
            if (lateWrite)
            {
                File.WriteAllText(Path.Combine(_world.SaveFolder, "late.dat"), "late");
            }
        }));
        engine = _world.Backup.Engine(files);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive);

        Assert.True(registeredWhileRunning);
        Assert.NotNull(idOnDisk);
        Assert.False(engine.ActiveRestores.Contains(idOnDisk));
        if (lateWrite)
        {
            Assert.IsType<RestoreFailed>(run.Outcome);
        }
        else
        {
            Assert.IsType<RestoreRestored>(run.Outcome);
        }
    }
}
