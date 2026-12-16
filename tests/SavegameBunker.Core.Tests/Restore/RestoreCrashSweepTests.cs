using System.IO.Compression;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// A copy of a whole test world, put back before each run of a sweep, so every fault and every recovery choice starts
/// from the same disk. It goes back to the same path, because journals hold absolute paths.
/// </summary>
internal sealed class WorldSnapshot : IDisposable
{
    private readonly TempFolder _copy = new();
    private readonly string _root;

    public WorldSnapshot(string root)
    {
        _root = root;
        Copy(root, _copy.Combine("world"));
    }

    public void Restore()
    {
        Directory.Delete(_root, recursive: true);
        Copy(_copy.Combine("world"), _root);
    }

    public void Dispose() => _copy.Dispose();

    private static void Copy(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string directory in Directory.EnumerateDirectories(source))
        {
            Copy(directory, Path.Combine(target, Path.GetFileName(directory)));
        }

        foreach (string file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }
    }
}

/// <summary>What both crash sweeps check: no save is lost, no archive changes, and one recovery settles every landing.</summary>
internal static class Sweep
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static FaultPlan Plan(FaultMode mode, int index, CancellationTokenSource cancel) => mode switch
    {
        FaultMode.FailBefore => FaultPlan.FailBefore(index),
        FaultMode.CrashAfter => FaultPlan.CrashAfter(index),
        FaultMode.Tear => FaultPlan.Tear(index),
        FaultMode.CancelAfter => FaultPlan.CancelAfter(index, cancel),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "The sweeps inject four fault modes."),
    };

    public static Dictionary<string, byte[]> Archives(string backupRoot) =>
        Directory.Exists(backupRoot)
            ? Directory.GetFiles(backupRoot, "*.zip", SearchOption.AllDirectories).ToDictionary(path => path, File.ReadAllBytes)
            : [];

    public static void AssertUnchanged(Dictionary<string, byte[]> archives)
    {
        foreach ((string path, byte[] bytes) in archives)
        {
            Assert.True(File.Exists(path), $"the archive {path} is gone");
            Assert.True(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)), $"the archive {path} changed");
        }
    }

    public static string[] Siblings(string saveFolder, string marker) =>
        Directory.GetDirectories(Path.GetDirectoryName(saveFolder)!, Path.GetFileName(saveFolder) + marker + "*");

    /// <summary>
    /// True when <paramref name="saves"/> exist in full in the save folder, an old folder, or an archive that verifies.
    /// A trash folder counts only when the caller says so, and an archive only when the caller gives its folder.
    /// </summary>
    public static async Task<bool> HeldAsync(
        SortedDictionary<string, string?> saves,
        string saveFolder,
        string? archiveFolder,
        bool countTrash = false)
    {
        List<string> folders = [saveFolder, .. Siblings(saveFolder, RestorePlan.OldMarker)];
        if (countTrash)
        {
            folders.AddRange(Siblings(saveFolder, RestorePlan.TrashMarker));
        }

        if (folders.Any(folder => Directory.Exists(folder) && Same(saves, RestoreWorld.TreeOf(folder))))
        {
            return true;
        }

        if (archiveFolder is null || !Directory.Exists(archiveFolder))
        {
            return false;
        }

        ArchiveVerifier verifier = new(new PhysicalFileOperations(TimeProvider.System), TimeProvider.System);
        foreach (string archive in Directory.GetFiles(archiveFolder, "*.zip"))
        {
            if ((await verifier.VerifyAsync(archive, null, Ct)).IsSuccess && Same(saves, ContentOf(archive)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The next start over the disk as it is: assesses the one journal, if any, and runs the silent action or every
    /// offered choice, each from the same state. Every run has to complete, leave no journal and pass
    /// <paramref name="check"/>. Returns the landing as the table's row, with <c>(tmp)</c> for a lone tmp journal.
    /// </summary>
    public static async Task<string?> RecoverAsync(
        string root,
        Func<EngineServices> engine,
        Func<RecoveryAssessment, Task> check)
    {
        EngineServices first = engine();
        RecoveryScan scan = await first.Recovery.ScanAsync(Ct);
        Assert.True(scan.Readable);
        if (scan.Entries.Count == 0)
        {
            return null;
        }

        JournalEntry entry = Assert.Single(scan.Entries);
        RecoveryAssessment assessment = await first.Recovery.AssessAsync(entry, null, Ct);
        using WorldSnapshot landed = new(root);
        IReadOnlyList<RecoveryChoice?> choices = assessment.Decision.IsSilent
            ? [null]
            : [.. assessment.Decision.Choices.Select(choice => (RecoveryChoice?)choice)];
        foreach (RecoveryChoice? choice in choices)
        {
            landed.Restore();
            EngineServices next = engine();
            RecoveryAssessment again = await next.Recovery.AssessAsync(entry, null, Ct);
            RecoveryOutcome outcome = await next.Recovery.ExecuteAsync(again, choice, null, Ct);
            Assert.IsType<RecoveryCompleted>(outcome);
            Assert.Empty((await next.Recovery.ScanAsync(Ct)).Entries);
            await check(again);
        }

        bool tmp = entry.Path.EndsWith(".tmp", StringComparison.Ordinal);
        return assessment.Decision.Row + (tmp ? " (tmp)" : string.Empty);
    }

    private static bool Same(SortedDictionary<string, string?> left, SortedDictionary<string, string?> right) =>
        left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out string? value) && value == pair.Value);

    private static SortedDictionary<string, string?> ContentOf(string archive)
    {
        SortedDictionary<string, string?> tree = new(StringComparer.Ordinal);
        using ZipArchive zip = ZipFile.OpenRead(archive);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (!entry.FullName.StartsWith(".savegamebunker/", StringComparison.Ordinal) && !entry.FullName.EndsWith('/'))
            {
                using StreamReader reader = new(entry.Open());
                tree[entry.FullName] = reader.ReadToEnd();
            }
        }

        return tree;
    }
}

/// <summary>
/// The crash sweep of the restore (RST-11): every mutating call of a restore, under every fault mode, leaves a disk that
/// startup recovery names a row for and settles without losing a save. The recovery actions themselves are swept in
/// <see cref="RecoveryCrashSweepTests"/>.
/// </summary>
public sealed class RestoreCrashSweepTests : IDisposable
{
    private const int RestoreCallsOverALiveFolder = 9;

    private readonly RestoreWorld _world = new();

    // Retries on a transient lock wait on the real clock: nobody advances a fake one during a sweep.
    private readonly PhysicalFileOperations _real = new(TimeProvider.System);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private string Root => _world.Backup.Combine();

    private sealed record Start(
        CatalogLoad Load,
        StoredArchive Archive,
        SortedDictionary<string, string?> Saves,
        Dictionary<string, byte[]> Archives);

    private async Task<Start> ArrangeAsync(bool live)
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first");
        _world.Backup.WriteSave("nested/deep.dat", "deep");
        _world.Backup.WriteSave("other.dat", "other");
        StoredArchive archive = await _world.BackUpAsync(load);
        SortedDictionary<string, string?> saves = new(StringComparer.Ordinal);
        if (live)
        {
            _world.Backup.WriteSave("slot.dat", "second");
            saves = RestoreWorld.TreeOf(_world.SaveFolder);
        }
        else
        {
            Directory.Delete(_world.SaveFolder, recursive: true);
        }

        return new Start(load, archive, saves, Sweep.Archives(_world.Backup.BackupFolder));
    }

    private Task<RestoreRun> RestoreAsync(
        Start start,
        FaultInjectingFileOperations files,
        CancellationToken? ct = null,
        Action? onSwapBegin = null) =>
        RestoreWorld.RestoreAsync(_world.Backup.Engine(files), start.Load, start.Archive, ct: ct, onSwapBegin: onSwapBegin);

    private FaultInjectingFileOperations Over(FaultPlan plan) => new(_real, plan);

    private bool IsJournalFolderCreation(CallLogEntry call) =>
        call.Member == nameof(IFileOperations.CreateDirectoryAsync) && call.Paths[0] == _world.JournalsFolder;

    // The clean run's calls: those EnsureBackup made, and those the restore made from its journals folder on.
    private async Task<(int Backup, IReadOnlyList<CallLogEntry> Restore)> DryRunAsync(Start start, WorldSnapshot snapshot, Action? onSwapBegin = null)
    {
        FaultInjectingFileOperations files = Over(FaultPlan.None);
        Assert.IsType<RestoreRestored>((await RestoreAsync(start, files, onSwapBegin: onSwapBegin)).Outcome);
        snapshot.Restore();
        IReadOnlyList<CallLogEntry> log = files.CallLog;
        int before = log.TakeWhile(call => !IsJournalFolderCreation(call)).Count();
        return (before, [.. log.Skip(before)]);
    }

    private string RoleOf(string path, string archive) => path switch
    {
        _ when path == _world.JournalsFolder => "journals",
        _ when path == archive => "archive",
        _ when path.EndsWith(".json.tmp", StringComparison.Ordinal) => "journal-tmp",
        _ when path.EndsWith(".json", StringComparison.Ordinal) => "journal",
        _ when path.Contains(RestorePlan.StagingMarker, StringComparison.Ordinal) => "staging",
        _ when path.Contains(RestorePlan.OldMarker, StringComparison.Ordinal) => "old",
        _ when path.Contains(RestorePlan.TrashMarker, StringComparison.Ordinal) => "trash",
        _ when string.Equals(path, _world.SaveFolder, StringComparison.OrdinalIgnoreCase) => "target",
        _ => path,
    };

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-123")]
    public async Task The_restore_makes_exactly_these_nine_mutating_calls_after_the_safety_copy()
    {
        Start start = await ArrangeAsync(live: true);
        using WorldSnapshot snapshot = new(Root);

        (int backup, IReadOnlyList<CallLogEntry> own) = await DryRunAsync(start, snapshot);

        Assert.True(backup > 0);
        Assert.Equal(
            [
                "CreateDirectoryAsync journals",
                "WriteDurableAsync journal-tmp",
                "PublishNewAsync journal-tmp journal",
                "ExtractArchiveAsync archive staging",
                "MoveDirectoryAsync target old",
                "MoveDirectoryAsync staging target",
                "MoveDirectoryAsync old trash",
                "DeleteDirectoryAsync trash",
                "DeleteFileAsync journal",
            ],
            own.Select(call => $"{call.Member} {string.Join(' ', call.Paths.Select(path => RoleOf(path, start.Archive.FullPath)))}"));
    }

    // Sweeps every counted call of one restore and returns, per call index, where the disk landed.
    private async Task<List<string?>> SweepAsync(Start start, WorldSnapshot snapshot, FaultMode mode, int calls, Func<RecoveryAssessment?, Task> check)
    {
        List<string?> landed = [];
        using CancellationTokenSource idle = new();
        CancellationTokenSource cancel = idle;
        List<CancellationTokenSource> sources = [];
        try
        {
            int total = await FaultHarness.ForEachCallIndexAsync(
                planFor: n =>
                {
                    snapshot.Restore();
                    cancel = new CancellationTokenSource();
                    sources.Add(cancel);
                    return Sweep.Plan(mode, n, cancel);
                },
                runOnce: async wrapper => await RestoreAsync(start, wrapper, cancel.Token),
                assertAfter: async (n, wrapper) =>
                {
                    await check(null);
                    string? landing = await Sweep.RecoverAsync(Root, () => _world.Backup.Engine(_real), check);
                    if (wrapper.Triggered)
                    {
                        landed.Add(landing);
                    }
                },
                _real,
                maxCalls: 50);
            Assert.Equal(calls, total);
        }
        finally
        {
            sources.ForEach(source => source.Dispose());
        }

        return landed;
    }

    [Theory]
    [InlineData(FaultMode.FailBefore)]
    [InlineData(FaultMode.CrashAfter)]
    [InlineData(FaultMode.Tear)]
    [InlineData(FaultMode.CancelAfter)]
    [Trait("Behavior", "BHV-RESTORE-121")]
    public async Task Every_fault_of_a_restore_over_a_live_folder_recovers_without_losing_a_save(FaultMode mode)
    {
        Start start = await ArrangeAsync(live: true);
        using WorldSnapshot snapshot = new(Root);
        (int backup, IReadOnlyList<CallLogEntry> own) = await DryRunAsync(start, snapshot);
        Assert.Equal(RestoreCallsOverALiveFolder, own.Count);

        List<string?> landed = await SweepAsync(start, snapshot, mode, backup + RestoreCallsOverALiveFolder, async assessment =>
        {
            Sweep.AssertUnchanged(start.Archives);
            Assert.True(
                await Sweep.HeldAsync(start.Saves, _world.SaveFolder, _world.ArchiveFolder),
                "the saves from before the restore are in neither the save folder, the old folder nor a verified archive");
            if (assessment?.Decision.Row == RecoveryRow.StagingBesideLive)
            {
                Assert.Equal(SilentAction.CleanStaging, assessment.Decision.Silent);
                Assert.Empty(Sweep.Siblings(_world.SaveFolder, RestorePlan.StagingMarker));
            }
        });

        // A fault during the safety copy leaves no journal; the restore had written none yet.
        Assert.All(landed.Take(backup), Assert.Null);
        IEnumerable<string?> own9 = landed.Skip(backup);
        if (mode == FaultMode.CrashAfter)
        {
            Assert.Equal(
                [null, "JournalLeft (tmp)", "JournalLeft", "StagingBesideLive", "MidSwap", "OldLeftAfterSwap", "TrashLeftAfterSwap", "JournalLeft", null],
                own9);
        }
        else if (mode == FaultMode.Tear)
        {
            Assert.Equal(
                [null, "JournalNotPublished (tmp)", "JournalUnreadable", "StagingBesideLive", "MidSwap", "OldLeftAfterSwap", "TrashLeftAfterSwap", "JournalLeft", null],
                own9);
        }
        else
        {
            string[] named = ["JournalLeft", "JournalLeft (tmp)", "StagingBesideLive", "MidSwap", "OldLeftAfterSwap", "TrashLeftAfterSwap"];
            Assert.All(own9, landing => Assert.True(landing is null || named.Contains(landing), $"landed in {landing}"));
        }
    }

    [Theory]
    [InlineData(FaultMode.FailBefore)]
    [InlineData(FaultMode.CrashAfter)]
    [InlineData(FaultMode.Tear)]
    [InlineData(FaultMode.CancelAfter)]
    [Trait("Behavior", "BHV-RESTORE-121")]
    public async Task Every_fault_of_a_restore_with_no_live_folder_is_settled_silently_except_a_torn_publish(FaultMode mode)
    {
        Start start = await ArrangeAsync(live: false);
        using WorldSnapshot snapshot = new(Root);
        (int backup, IReadOnlyList<CallLogEntry> own) = await DryRunAsync(start, snapshot);
        Assert.Equal(0, backup);
        Assert.Equal(6, own.Count);

        List<string?> landed = await SweepAsync(start, snapshot, mode, own.Count, assessment =>
        {
            Sweep.AssertUnchanged(start.Archives);
            if (assessment is not null)
            {
                if (assessment.Decision.Row == RecoveryRow.JournalUnreadable)
                {
                    Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
                }
                else
                {
                    Assert.True(assessment.Decision.IsSilent, $"row {assessment.Decision.Row} asks although there were no saves");
                    Assert.False(assessment.Facts.LiveExistedBefore);
                }
            }

            return Task.CompletedTask;
        });

        if (mode == FaultMode.CrashAfter)
        {
            Assert.Equal([null, "NothingFound (tmp)", "NothingFound", "StagingAlone", "JournalLeft", null], landed);
        }
        else if (mode == FaultMode.Tear)
        {
            Assert.Equal([null, "JournalNotPublished (tmp)", "JournalUnreadable", "StagingAlone", "JournalLeft", null], landed);
        }
        else
        {
            string[] named = ["JournalLeft", "StagingAlone", "NothingFound", "NothingFound (tmp)"];
            Assert.All(landed, landing => Assert.True(landing is null || named.Contains(landing), $"landed in {landing}"));
        }
    }

    // ------------------------------------------------------------------ saves written after the safety copy (BHV-RESTORE-129)

    private async Task<int> ExtractIndexAsync(Start start, WorldSnapshot snapshot)
    {
        (int backup, IReadOnlyList<CallLogEntry> own) = await DryRunAsync(start, snapshot);
        return backup + 1 + own.TakeWhile(call => call.Member != nameof(IFileOperations.ExtractArchiveAsync)).Count();
    }

    // Other bytes of the same length under the old last-write time: nothing but the content shows the write.
    private void RewriteUnnoticed()
    {
        string path = Path.Combine(_world.SaveFolder, "other.dat");
        DateTime written = File.GetLastWriteTimeUtc(path);
        File.WriteAllText(path, "OTHER");
        File.SetLastWriteTimeUtc(path, written);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-129")]
    public async Task A_file_written_during_the_extraction_stays_in_the_live_folder()
    {
        Start start = await ArrangeAsync(live: true);
        using WorldSnapshot snapshot = new(Root);
        int extract = await ExtractIndexAsync(start, snapshot);
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extract, () => File.WriteAllText(Path.Combine(_world.SaveFolder, "late.dat"), "late")));

        RestoreRun run = await RestoreAsync(start, files);

        Assert.True(files.Triggered);
        Assert.Equal(ErrorCode.SavesChangedDuringRestore, Assert.IsType<RestoreFailed>(run.Outcome).Error.Code);
        Assert.Equal("late", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "late.dat"), Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-129")]
    public async Task A_same_length_rewrite_with_its_old_time_ends_Restored_with_the_new_bytes_in_the_old_folder()
    {
        Start start = await ArrangeAsync(live: true);
        using WorldSnapshot snapshot = new(Root);
        int extract = await ExtractIndexAsync(start, snapshot);
        FaultInjectingFileOperations files = Over(FaultPlan.RunAfter(extract, RewriteUnnoticed));

        RestoreRun run = await RestoreAsync(start, files);

        Assert.True(files.Triggered);
        string leftover = Assert.IsType<string>(Assert.IsType<RestoreRestored>(run.Outcome).LeftoverPath);
        Assert.Contains(RestorePlan.OldMarker, leftover, StringComparison.Ordinal);
        Assert.Equal("OTHER", await File.ReadAllTextAsync(Path.Combine(leftover, "other.dat"), Ct));
    }

    [Theory]
    [InlineData(FaultMode.FailBefore)]
    [InlineData(FaultMode.CrashAfter)]
    [InlineData(FaultMode.Tear)]
    [InlineData(FaultMode.CancelAfter)]
    [Trait("Behavior", "BHV-RESTORE-129")]
    public async Task A_same_length_rewrite_survives_every_fault_after_the_extraction_and_every_choice(FaultMode mode)
    {
        Start start = await ArrangeAsync(live: true);
        using WorldSnapshot snapshot = new(Root);
        int extract = await ExtractIndexAsync(start, snapshot);

        // onSwapBegin is after the safety copy, the extraction and its check, and before the first move.
        (int backup, IReadOnlyList<CallLogEntry> own) = await DryRunAsync(start, snapshot, RewriteUnnoticed);
        int later = backup + own.Count - extract;
        Assert.Equal(3, later);

        Task CheckAsync()
        {
            Sweep.AssertUnchanged(start.Archives);
            string[] folders = [_world.SaveFolder, .. Sweep.Siblings(_world.SaveFolder, RestorePlan.OldMarker)];
            Assert.Contains(folders, folder =>
                File.Exists(Path.Combine(folder, "other.dat")) && File.ReadAllText(Path.Combine(folder, "other.dat")) == "OTHER");
            return Task.CompletedTask;
        }

        List<CancellationTokenSource> sources = [];
        try
        {
            int total = await FaultHarness.ForEachCallIndexAsync(
                planFor: n =>
                {
                    snapshot.Restore();
                    sources.Add(new CancellationTokenSource());
                    return Sweep.Plan(mode, extract + n, sources[^1]);
                },
                runOnce: async wrapper => await RestoreAsync(start, wrapper, sources[^1].Token, RewriteUnnoticed),
                assertAfter: async (_, _) =>
                {
                    await CheckAsync();
                    await Sweep.RecoverAsync(Root, () => _world.Backup.Engine(_real), _ => CheckAsync());
                },
                _real,
                maxCalls: 20);
            Assert.Equal(later, total);
        }
        finally
        {
            sources.ForEach(source => source.Dispose());
        }
    }
}
