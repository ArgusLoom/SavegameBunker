using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// What a new backup folder lacks (G17): the comparison that decides whether a copy is offered, and the rule that the
/// offer and the copy refuse the same pairs of roots on resolved paths. Traits BHV-BACKUP-351 to 354.
/// </summary>
public sealed class RootComparisonTests : IDisposable
{
    private const string Alpha = "alpha";
    private const string Beta = "beta";

    private readonly BackupWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string OldRoot => _world.BackupFolder;

    private string NewRoot => _world.Combine("moved");

    public void Dispose() => _world.Dispose();

    private static GameId Id(string value) => GameId.Create(value)!;

    private static IReadOnlyList<GameId> Both => [Id(Alpha), Id(Beta)];

    /// <summary>Two backups of the game alpha and one of the game beta; returns every archive's path, alpha's first.</summary>
    private async Task<List<string>> SeedAsync()
    {
        CatalogLoad load = await _world.LoadAsync(Alpha, Beta);
        EngineServices engine = _world.Engine();
        List<string> paths = [];
        for (int i = 0; i < 2; i++)
        {
            _world.WriteSave("slot.dat", "generation " + i);
            EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, Alpha, ct: Ct));
            paths.Add(created.Archive.FullPath);
            _world.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        _world.WriteSave("slot.dat", "beta", Beta);
        paths.Add(Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, Beta, ct: Ct)).Archive.FullPath);
        return paths;
    }

    private async Task<RootComparison> CompareAsync(string from, string to, EngineServices? engine = null)
    {
        Result<RootComparison> result = await (engine ?? _world.Engine()).Relocator.CompareRootsAsync(from, to, Both, Ct);
        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        return result.Value!;
    }

    private static string AtNewRoot(string newRoot, string archive) =>
        Path.Combine(newRoot, Path.GetFileName(Path.GetDirectoryName(archive)!), Path.GetFileName(archive));

    private static void PlaceAtNewRoot(string newRoot, string archive, byte[]? content = null)
    {
        string target = AtNewRoot(newRoot, archive);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (content is null)
        {
            File.Copy(archive, target);
        }
        else
        {
            File.WriteAllBytes(target, content);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-351")]
    public async Task An_empty_or_missing_new_root_lacks_every_archive_with_the_totals_of_the_old_root()
    {
        List<string> archives = await SeedAsync();
        long bytes = archives.Sum(path => new FileInfo(path).Length);
        Directory.CreateDirectory(NewRoot);

        RootComparison empty = await CompareAsync(OldRoot, NewRoot);
        Directory.Delete(NewRoot);
        RootComparison missing = await CompareAsync(OldRoot, NewRoot);

        foreach (RootComparison comparison in new[] { empty, missing })
        {
            Assert.Equal(BackupRootPresence.Available, comparison.From);
            Assert.Equal(3, comparison.TotalArchives);
            Assert.Equal(bytes, comparison.TotalBytes);
            Assert.Equal(2, comparison.GamesWithArchives);
            Assert.Equal(3, comparison.MissingArchives);
            Assert.Equal(bytes, comparison.MissingBytes);
            Assert.Empty(comparison.Unreadable);
        }

        Assert.False(Directory.Exists(NewRoot), "Comparing creates nothing.");
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-351")]
    public async Task An_archive_the_new_root_holds_by_game_and_file_name_is_not_missing_and_all_present_means_no_offer()
    {
        List<string> archives = await SeedAsync();
        PlaceAtNewRoot(NewRoot, archives[0]);

        RootComparison one = await CompareAsync(OldRoot, NewRoot);

        Assert.Equal(3, one.TotalArchives);
        Assert.Equal(2, one.MissingArchives);
        Assert.Equal(archives.Skip(1).Sum(path => new FileInfo(path).Length), one.MissingBytes);

        PlaceAtNewRoot(NewRoot, archives[1]);
        PlaceAtNewRoot(NewRoot, archives[2]);

        RootComparison all = await CompareAsync(OldRoot, NewRoot);

        Assert.Equal(0, all.MissingArchives);
        Assert.Equal(0, all.MissingBytes);
        Assert.Equal(3, all.TotalArchives);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-352")]
    public async Task A_same_named_archive_with_other_bytes_counts_as_present_and_is_never_overwritten_by_the_copy()
    {
        List<string> archives = await SeedAsync();
        byte[] other = [1, 2, 3];
        PlaceAtNewRoot(NewRoot, archives[0], other);

        RootComparison comparison = await CompareAsync(OldRoot, NewRoot);
        Result<RelocationReport> copied = await _world.Engine().Relocator.RelocateAsync(OldRoot, NewRoot, Both, null, new OperationId(1), Ct);

        Assert.Equal(2, comparison.MissingArchives);
        Assert.Equal(other, await File.ReadAllBytesAsync(AtNewRoot(NewRoot, archives[0]), Ct));
        GameRelocation game = Assert.Single(copied.Value!.Games, g => g.Game == Id(Alpha));
        Assert.Equal(1, game.Copied);
        Assert.Equal(ErrorCode.RelocationConflict, Assert.Single(game.Problems).Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-352")]
    public async Task A_case_difference_in_the_file_name_is_the_same_archive()
    {
        List<string> archives = await SeedAsync();
        string upper = AtNewRoot(NewRoot, archives[0]);
        upper = Path.Combine(Path.GetDirectoryName(upper)!, Path.GetFileName(upper).ToUpperInvariant());
        Directory.CreateDirectory(Path.GetDirectoryName(upper)!);
        File.Copy(archives[0], upper);

        RootComparison comparison = await CompareAsync(OldRoot, NewRoot);

        Assert.Equal(2, comparison.MissingArchives);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-353")]
    public async Task A_missing_old_root_says_so_and_nothing_is_missing()
    {
        RootComparison comparison = await CompareAsync(_world.Combine("never-made"), NewRoot);

        Assert.Equal(BackupRootPresence.FolderMissing, comparison.From);
        Assert.Equal(0, comparison.TotalArchives);
        Assert.Equal(0, comparison.MissingArchives);
        Assert.Equal(0, comparison.TotalBytes);
        Assert.Equal(0, comparison.GamesWithArchives);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-353")]
    public async Task An_old_root_on_a_volume_that_is_not_connected_says_so_and_nothing_is_missing()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: windows-paths a drive letter that is not connected exists only on Windows");
        }

        char free = Enumerable.Range('D', 'Z' - 'D' + 1).Select(letter => (char)letter).FirstOrDefault(letter => !Directory.Exists(letter + @":\"));
        if (free == '\0')
        {
            Assert.Skip("platform: windows-paths no free drive letter");
        }

        RootComparison comparison = await CompareAsync(free + @":\backups", NewRoot);

        Assert.Equal(BackupRootPresence.VolumeOffline, comparison.From);
        Assert.Equal(0, comparison.MissingArchives);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-353")]
    public async Task An_old_game_folder_that_cannot_be_listed_is_named_and_not_counted_as_empty()
    {
        await SeedAsync();

        using (SnapshotWalkerTests.DenyRead(Path.Combine(OldRoot, Alpha)))
        {
            RootComparison comparison = await CompareAsync(OldRoot, NewRoot);

            Assert.Equal([Id(Alpha)], comparison.Unreadable);
            Assert.Equal(1, comparison.TotalArchives);
            Assert.Equal(1, comparison.GamesWithArchives);
            Assert.Equal(1, comparison.MissingArchives);
        }
    }

    [Theory]
    [InlineData("symlink-same")]
    [InlineData("symlink-inside")]
    [InlineData("junction-same")]
    [InlineData("trailing-separator")]
    [Trait("Behavior", "BHV-BACKUP-354")]
    public async Task One_folder_under_two_spellings_is_refused_as_the_same_root_by_the_comparison_and_the_copy(string spelling)
    {
        await SeedAsync();
        Directory.CreateDirectory(Path.Combine(OldRoot, "inner"));
        string link = _world.Combine("link");
        string toRoot = spelling switch
        {
            "symlink-same" => LinkOrSkip(link, OldRoot, junction: false),
            "symlink-inside" => LinkOrSkip(link, Path.Combine(OldRoot, "inner"), junction: false),
            "junction-same" => LinkOrSkip(link, OldRoot, junction: true),
            _ => OldRoot + Path.DirectorySeparatorChar,
        };
        FaultInjectingFileOperations files = new(new SavegameBunker.Core.IO.PhysicalFileOperations(_world.Clock), FaultPlan.None);
        EngineServices engine = _world.Engine(files);

        Result<RootComparison> compared = await engine.Relocator.CompareRootsAsync(OldRoot, toRoot, Both, Ct);
        Result<RelocationReport> copied = await engine.Relocator.RelocateAsync(OldRoot, toRoot, Both, null, new OperationId(1), Ct);

        Assert.False(compared.IsSuccess);
        Assert.Equal(ErrorCode.RelocationSameRoot, compared.Error!.Code);
        Assert.False(copied.IsSuccess);
        Assert.Equal(ErrorCode.RelocationSameRoot, copied.Error!.Code);
        Assert.Empty(files.CallLog);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-354")]
    public async Task A_root_that_does_not_resolve_in_time_is_unknown_and_names_that_root()
    {
        using CatalogWorld world = new();
        string oldRoot = world.Combine("old");
        string slow = world.Combine("slow");
        Directory.CreateDirectory(oldRoot);
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        ScriptedCanonicalizer canonicalizer = new((path, _) =>
        {
            if (path.StartsWith(slow, StringComparison.Ordinal))
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return path;
        });
        FakeTimeProvider clock = new();
        try
        {
            Task<Result<RootComparison>> compare = world.Engine(clock: clock, canonicalizer: canonicalizer).Relocator.CompareRootsAsync(oldRoot, slow, [], Ct);

            // The clock moves only once the slow resolve is held open, so the old root's quick resolve is never the one that times out.
            Assert.True(await Task.Run(() => entered.Wait(TimeSpan.FromSeconds(30), Ct), Ct), "The slow resolve was never entered.");
            await CatalogWorld.AdvanceUntilCompletedAsync(clock, compare, Ct);

            Result<RootComparison> result = await compare;
            Assert.False(release.IsSet, "The answer must come while the resolve is still blocked.");
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCode.LayoutUnknown, result.Error!.Code);
            Assert.Equal([slow], result.Error.Arguments);
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-351")]
    public async Task After_a_copy_cancelled_behind_the_first_archive_the_comparison_names_the_others_and_choosing_again_resumes()
    {
        CatalogLoad load = await _world.LoadAsync(Alpha, Beta);
        for (int i = 0; i < 3; i++)
        {
            _world.WriteSave("slot.dat", "generation " + i);
            Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(_world.Engine(), load, Alpha, ct: Ct));
            _world.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        FaultInjectingFileOperations files = new(new SavegameBunker.Core.IO.PhysicalFileOperations(_world.Clock), FaultPlan.None);
        EngineServices engine = _world.Engine(files);
        RootComparison before = await CompareAsync(OldRoot, NewRoot, engine);
        Assert.Empty(files.CallLog);

        using CancellationTokenSource cts = new();
        CancelAfterFirstArchive progress = new(cts);
        Result<RelocationReport> cancelled = await engine.Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha)], progress, new OperationId(1), cts.Token);
        int callsAfterCopy = files.CallLog.Count;
        RootComparison afterCancel = await CompareAsync(OldRoot, NewRoot, engine);
        Assert.Equal(callsAfterCopy, files.CallLog.Count);

        Result<RelocationReport> full = await engine.Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha)], null, new OperationId(2), Ct);
        RootComparison afterFull = await CompareAsync(OldRoot, NewRoot, engine);

        Assert.Equal(3, before.MissingArchives);
        Assert.True(cancelled.IsCancelled);
        Assert.Equal(2, afterCancel.MissingArchives);
        Assert.True(afterCancel.MissingBytes < afterCancel.TotalBytes);
        Assert.True(full.IsSuccess);
        Assert.Equal(0, afterFull.MissingArchives);
        Assert.Equal(0, afterFull.MissingBytes);
    }

    private static string LinkOrSkip(string link, string target, bool junction)
    {
        if (junction)
        {
            if (!OperatingSystem.IsWindows())
            {
                Assert.Skip("platform: junction NTFS junctions exist only on Windows");
            }

            ProcessStartInfo start = new("cmd.exe")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add("mklink");
            start.ArgumentList.Add("/J");
            start.ArgumentList.Add(link);
            start.ArgumentList.Add(target);
            using Process? process = Process.Start(start);
            process?.StandardOutput.ReadToEnd();
            process?.StandardError.ReadToEnd();
            process?.WaitForExit();
            if (process is not { ExitCode: 0 } || !Directory.Exists(link))
            {
                Assert.Skip("platform: junction could not be created (mklink failed)");
            }

            return link;
        }

        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }

        return link;
    }

    // Cancels as soon as one archive is done, so the run stops between two archives.
    private sealed class CancelAfterFirstArchive(CancellationTokenSource source) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value)
        {
            if (value.ItemsDone >= 1)
            {
                source.Cancel();
            }
        }
    }
}
