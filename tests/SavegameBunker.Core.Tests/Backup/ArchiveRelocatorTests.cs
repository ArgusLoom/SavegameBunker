using System.IO.Compression;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// The archive relocator (BAK-15): each game's archives are copied to a new backup folder through a staging
/// file, verified like a fresh backup, compared with their source and published without overwriting; the
/// originals are never touched. Traits BHV-BACKUP-320 to 339 are reserved for it.
/// </summary>
public sealed class ArchiveRelocatorTests : IDisposable
{
    private const string Alpha = "alpha";
    private const string Beta = "beta";

    // The shape the engine names its staging files in ("." + 32 hex + ".zip.tmp"): the sweep removes only that.
    private const string StaleStagingName = ".00000000000000000000000000000001.zip.tmp";

    private readonly BackupWorld _world = new();
    private readonly PhysicalFileOperations _real;

    public ArchiveRelocatorTests() => _real = new PhysicalFileOperations(_world.Clock);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string OldRoot => _world.BackupFolder;

    private string NewRoot => _world.Combine("moved");

    private string TargetFolder => Path.Combine(NewRoot, Alpha);

    public void Dispose() => _world.Dispose();

    private static GameId Id(string value) => GameId.Create(value)!;

    /// <summary>Takes <paramref name="count"/> real backups of the game alpha, a minute apart, and returns their paths oldest first.</summary>
    private async Task<string[]> SeedAlphaAsync(int count = 3)
    {
        CatalogLoad load = await _world.LoadAsync(Alpha, Beta);
        EngineServices engine = _world.Engine();
        List<string> paths = [];
        for (int i = 0; i < count; i++)
        {
            _world.WriteSave("slot.dat", "generation " + i);
            EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, Alpha, ct: Ct));
            paths.Add(created.Archive.FullPath);
            _world.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        return [.. paths];
    }

    /// <summary>Two backups of the game alpha and one of the game beta: three archives of two games.</summary>
    private async Task SeedTwoGamesAsync()
    {
        CatalogLoad load = await _world.LoadAsync(Alpha, Beta);
        EngineServices engine = _world.Engine();
        for (int i = 0; i < 2; i++)
        {
            _world.WriteSave("slot.dat", "generation " + i);
            Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, Alpha, ct: Ct));
            _world.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        _world.WriteSave("slot.dat", "beta", Beta);
        Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, Beta, ct: Ct));
    }

    private static Task<Result<RelocationReport>> RelocateAsync(EngineServices engine, string from, string to, params string[] games) =>
        engine.Relocator.RelocateAsync(from, to, [.. games.Select(Id)], null, new OperationId(7), Ct);

    private async Task<bool> VerifiesAsync(string archive) =>
        (await new ArchiveVerifier(_real, _world.Clock).VerifyAsync(archive, null, Ct)).IsSuccess;

    private static Dictionary<string, byte[]> ReadAll(string root) =>
        Directory.Exists(root)
            ? Directory.GetFiles(root, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.ReadAllBytes)
            : [];

    private static void AssertSame(Dictionary<string, byte[]> before, string root)
    {
        Dictionary<string, byte[]> after = ReadAll(root);
        Assert.Equal(before.Keys.Order(StringComparer.Ordinal), after.Keys.Order(StringComparer.Ordinal));
        foreach ((string path, byte[] bytes) in before)
        {
            Assert.Equal(bytes, after[path]);
        }
    }

    private string[] TargetArchives() =>
        Directory.Exists(TargetFolder) ? Directory.GetFiles(TargetFolder, "*.zip") : [];

    private static string[] StagingFiles(string folder) =>
        Directory.Exists(folder)
            ? [.. Directory.GetFiles(folder, "*.tmp").Where(path => Path.GetFileName(path) != StaleStagingName)]
            : [];

    // ------------------------------------------------------------------ the copy

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-320")]
    public async Task Each_games_archives_are_copied_with_identical_bytes_and_a_game_without_archives_creates_no_folder()
    {
        string[] sources = await SeedAlphaAsync();
        Dictionary<string, byte[]> originals = ReadAll(OldRoot);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(), OldRoot, NewRoot, Alpha, Beta);

        Assert.True(result.IsSuccess);
        RelocationReport report = result.Value!;
        Assert.Equal([Alpha, Beta], report.Games.Select(game => game.Game.Value));
        Assert.Equal(3, report.Games[0].Copied);
        Assert.Equal(0, report.Games[0].AlreadyPresent);
        Assert.Empty(report.Games[0].Problems);
        Assert.Equal(0, report.Games[1].Copied);
        Assert.Empty(report.Games[1].Problems);
        foreach (string source in sources)
        {
            string target = Path.Combine(TargetFolder, Path.GetFileName(source));
            Assert.Equal(await File.ReadAllBytesAsync(source, Ct), await File.ReadAllBytesAsync(target, Ct));
            Assert.True(await VerifiesAsync(target));
        }

        Assert.False(Directory.Exists(Path.Combine(NewRoot, Beta)));
        Assert.Empty(StagingFiles(TargetFolder));
        AssertSame(originals, OldRoot);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-321")]
    public async Task A_same_named_archive_with_identical_bytes_counts_as_already_present_and_is_not_copied_again()
    {
        string[] sources = await SeedAlphaAsync();
        Directory.CreateDirectory(TargetFolder);
        File.Copy(sources[1], Path.Combine(TargetFolder, Path.GetFileName(sources[1])));
        FaultInjectingFileOperations files = new(_real, FaultPlan.None);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), OldRoot, NewRoot, Alpha);

        GameRelocation game = Assert.Single(result.Value!.Games);
        Assert.Equal(2, game.Copied);
        Assert.Equal(1, game.AlreadyPresent);
        Assert.Empty(game.Problems);
        Assert.Equal(2, files.CallLog.Count(call => call.Member == "CopyNewAsync"));
        Assert.Equal(3, TargetArchives().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-322")]
    public async Task A_same_named_archive_with_other_bytes_is_a_reported_conflict_and_both_files_stay_as_they_are()
    {
        string[] sources = await SeedAlphaAsync();
        Directory.CreateDirectory(TargetFolder);
        string clash = Path.Combine(TargetFolder, Path.GetFileName(sources[1]));
        byte[] other = [1, 2, 3, 4];
        await File.WriteAllBytesAsync(clash, other, Ct);
        byte[] original = await File.ReadAllBytesAsync(sources[1], Ct);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(), OldRoot, NewRoot, Alpha);

        GameRelocation game = Assert.Single(result.Value!.Games);
        OperationError problem = Assert.Single(game.Problems);
        Assert.Equal(ErrorCode.RelocationConflict, problem.Code);
        Assert.Equal([clash], problem.Arguments);
        Assert.Equal(2, game.Copied);
        Assert.Equal(other, await File.ReadAllBytesAsync(clash, Ct));
        Assert.Equal(original, await File.ReadAllBytesAsync(sources[1], Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-323")]
    public async Task A_second_run_copies_nothing_and_the_target_lists_exactly_like_the_source()
    {
        await SeedAlphaAsync();
        EngineServices engine = _world.Engine();
        await RelocateAsync(engine, OldRoot, NewRoot, Alpha, Beta);
        string[] afterFirst = TargetArchives();
        FaultInjectingFileOperations files = new(_real, FaultPlan.None);

        Result<RelocationReport> second = await RelocateAsync(_world.Engine(files), OldRoot, NewRoot, Alpha, Beta);

        GameRelocation game = second.Value!.Games[0];
        Assert.Equal(0, game.Copied);
        Assert.Equal(3, game.AlreadyPresent);
        Assert.DoesNotContain(files.CallLog, call => call.Member is "CopyNewAsync" or "PublishNewAsync");
        Assert.Equal(afterFirst.Order(StringComparer.Ordinal), TargetArchives().Order(StringComparer.Ordinal));
        Assert.Equal(
            engine.Archives.List(OldRoot, Id(Alpha)).Archives.Select(archive => archive.FileName),
            engine.Archives.List(NewRoot, Id(Alpha)).Archives.Select(archive => archive.FileName));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-332")]
    public async Task Progress_counts_the_bytes_of_every_archive_handled_and_ends_with_one_final_report()
    {
        string[] sources = await SeedAlphaAsync();
        long total = sources.Sum(path => new FileInfo(path).Length);
        ReportList reports = new();

        await _world.Engine().Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha), Id(Beta)], reports, new OperationId(7), Ct);

        Assert.All(reports.Items, report => Assert.Equal(new OperationId(7), report.Id));
        Assert.All(reports.Items, report => Assert.Equal(total, report.BytesTotal));
        Assert.Equal(reports.Items.Select(report => report.BytesDone).Order(), reports.Items.Select(report => report.BytesDone));
        Assert.Equal(total, reports.Items[^1].BytesDone);
        Assert.Single(reports.Items, report => report.IsFinal);
        Assert.True(reports.Items[^1].IsFinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-349")]
    public async Task Progress_says_how_many_archives_are_done_of_how_many_and_an_archive_already_present_counts_as_done()
    {
        await SeedTwoGamesAsync();
        ReportList first = new();

        await _world.Engine().Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha), Id(Beta)], first, new OperationId(7), Ct);

        Assert.All(first.Items, report => Assert.Equal(3, report.ItemsTotal));
        Assert.Equal([0, 1, 2, 3], first.Items.Select(report => report.ItemsDone!.Value).Distinct());
        Assert.Equal(first.Items.Select(report => report.ItemsDone!.Value).Order(), first.Items.Select(report => report.ItemsDone!.Value));
        Assert.Single(first.Items, report => report.IsFinal);
        Assert.Equal(3, first.Items[^1].ItemsDone);

        // The same run again finds every archive at the new folder: present counts as done and adds its size once.
        ReportList again = new();
        await _world.Engine().Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha), Id(Beta)], again, new OperationId(8), Ct);

        Assert.Equal([0, 1, 2, 3], again.Items.Select(report => report.ItemsDone!.Value).Distinct());
        Assert.Equal(again.Items[^1].BytesTotal, again.Items[^1].BytesDone);
        Assert.Equal(first.Items[^1].BytesTotal, again.Items[^1].BytesTotal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-350")]
    public async Task Bytes_move_inside_one_archive_larger_than_the_copy_buffer_and_never_fall()
    {
        CatalogLoad load = await _world.LoadAsync(Alpha, Beta);
        byte[] big = new byte[400_000];
        System.Security.Cryptography.RandomNumberGenerator.Fill(big);
        Directory.CreateDirectory(_world.SaveFolder());
        BackupWorld.PutBytes(Path.Combine(_world.SaveFolder(), "big.dat"), big);
        Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(_world.Engine(), load, Alpha, ct: Ct));
        ReportList reports = new();

        await _world.Engine().Relocator.RelocateAsync(OldRoot, NewRoot, [Id(Alpha)], reports, new OperationId(7), Ct);

        long total = reports.Items[0].BytesTotal;
        long[] inside = [.. reports.Items.Where(report => report.ItemsDone == 0 && report.BytesDone > 0).Select(report => report.BytesDone)];
        Assert.True(inside.Count(done => done < total) >= 2, "More than one report arrives before the copy has written its last byte.");
        Assert.All(inside, done => Assert.InRange(done, 1, total));
        Assert.Equal(reports.Items.Select(report => report.BytesDone).Order(), reports.Items.Select(report => report.BytesDone));
        Assert.Equal(total, reports.Items[^1].BytesDone);
        Assert.Single(reports.Items, report => report.IsFinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-358")]
    public async Task An_original_that_another_program_holds_is_named_and_not_called_a_failed_write()
    {
        await SeedAlphaAsync();
        string held = Directory.GetFiles(OldRoot, "*.zip", SearchOption.AllDirectories)[0];
        using FileStream lockOnIt = new(held, FileMode.Open, FileAccess.Read, FileShare.None);

        // The archive opener waits on the injected clock between its tries, so the clock has to run.
        Task<Result<RelocationReport>> running = RelocateAsync(_world.Engine(), OldRoot, NewRoot, Alpha);
        for (int tick = 0; tick < 500 && !running.IsCompleted; tick++)
        {
            _world.Clock.Advance(PhysicalFileOperations.RetryDelay);
            await Task.Delay(10, Ct);
        }

        Result<RelocationReport> result = await running.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        OperationError error = Assert.Single(result.Value!.Games.SelectMany(game => game.Problems));
        Assert.Equal([held], error.Arguments);
        Assert.Contains(error.Code, (ErrorCode[])[ErrorCode.ArchiveLocked, ErrorCode.ArchiveUnreadable]);
    }

    // ------------------------------------------------------------------ the roots

    [Theory]
    [InlineData("same")]
    [InlineData("same-other-case-and-trailing-separator")]
    [InlineData("inside")]
    [InlineData("around")]
    [Trait("Behavior", "BHV-BACKUP-324")]
    public async Task A_new_root_that_is_the_old_root_or_inside_or_around_it_is_refused_before_any_write(string kind)
    {
        await SeedAlphaAsync();
        string target = kind switch
        {
            "same" => OldRoot,
            "same-other-case-and-trailing-separator" => OldRoot.ToUpperInvariant() + Path.DirectorySeparatorChar,
            "inside" => Path.Combine(OldRoot, "inner"),
            _ => Path.GetDirectoryName(OldRoot)!,
        };
        FaultInjectingFileOperations files = new(_real, FaultPlan.None);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), OldRoot, target, Alpha);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.RelocationSameRoot, result.Error!.Code);
        Assert.Equal([target], result.Error.Arguments);
        Assert.Empty(files.CallLog);
        Assert.False(Directory.Exists(Path.Combine(OldRoot, "inner")));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-333")]
    public async Task An_old_root_that_cannot_be_reached_is_refused_instead_of_reporting_nothing_to_copy()
    {
        await SeedAlphaAsync();
        string unplugged = _world.Combine("unplugged-drive", "backups");
        FaultInjectingFileOperations files = new(_real, FaultPlan.None);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), unplugged, NewRoot, Alpha);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.BackupRootUnavailable, result.Error!.Code);
        Assert.Equal([unplugged], result.Error.Arguments);
        Assert.Empty(files.CallLog);
        Assert.False(Directory.Exists(NewRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-325")]
    public async Task A_new_root_that_only_shares_a_name_prefix_with_the_old_one_is_a_different_folder()
    {
        string[] sources = await SeedAlphaAsync(1);
        string sibling = OldRoot + "-new";

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(), OldRoot, sibling, Alpha);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.Games[0].Copied);
        Assert.True(File.Exists(Path.Combine(sibling, Alpha, Path.GetFileName(sources[0]))));
    }

    // ------------------------------------------------------------------ what is copied

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-326")]
    public async Task A_legacy_archive_with_no_manifest_is_copied_and_verified_by_its_names_and_lengths()
    {
        string folder = Path.Combine(OldRoot, Alpha);
        Directory.CreateDirectory(folder);
        string legacy = Path.Combine(folder, "2026-01-01_120000.zip");
        await using (ZipArchive zip = await ZipFile.OpenAsync(legacy, ZipArchiveMode.Create, Ct))
        {
            await WriteEntryAsync(zip, "slot.dat", "legacy slot");
            await WriteEntryAsync(zip, "nested/deep.dat", "legacy deep");
        }

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(), OldRoot, NewRoot, Alpha);

        Assert.Equal(1, result.Value!.Games[0].Copied);
        string target = Path.Combine(TargetFolder, "2026-01-01_120000.zip");
        Assert.Equal(await File.ReadAllBytesAsync(legacy, Ct), await File.ReadAllBytesAsync(target, Ct));
        Assert.True(await VerifiesAsync(target));
    }

    // ------------------------------------------------------------------ a copy that is not the original

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-327")]
    public async Task A_torn_copy_fails_that_archive_with_VerificationFailed_and_is_never_published()
    {
        string[] sources = await SeedAlphaAsync();
        string victim = Path.GetFileName(sources[1]);
        DamagingCopyFiles files = new(_real, victim, TruncateToHalf);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), OldRoot, NewRoot, Alpha);

        GameRelocation game = Assert.Single(result.Value!.Games);
        OperationError problem = Assert.Single(game.Problems);
        Assert.Equal(ErrorCode.VerificationFailed, problem.Code);
        Assert.Equal(ErrorCode.ArchiveCorrupt, problem.Cause);
        Assert.Equal(2, game.Copied);
        Assert.False(File.Exists(Path.Combine(TargetFolder, victim)));
        Assert.Empty(StagingFiles(TargetFolder));
        Assert.Equal(2, TargetArchives().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-342")]
    public async Task A_read_only_source_whose_copy_fails_leaves_no_staging_file_behind()
    {
        string[] sources = await SeedAlphaAsync();
        string victim = Path.GetFileName(sources[1]);
        File.SetAttributes(sources[1], FileAttributes.ReadOnly);
        try
        {
            // The copy carries the read-only flag, so the damage lifts it for the write and puts it back.
            DamagingCopyFiles files = new(_real, victim, path =>
            {
                FileAttributes attributes = File.GetAttributes(path);
                File.SetAttributes(path, FileAttributes.Normal);
                TruncateToHalf(path);
                File.SetAttributes(path, attributes);
            });

            Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), OldRoot, NewRoot, Alpha);

            GameRelocation game = Assert.Single(result.Value!.Games);
            Assert.Equal(ErrorCode.VerificationFailed, Assert.Single(game.Problems).Code);
            Assert.Equal(2, game.Copied);
            Assert.Empty(StagingFiles(TargetFolder));
        }
        finally
        {
            File.SetAttributes(sources[1], FileAttributes.Normal);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-328")]
    public async Task A_copy_that_still_verifies_but_differs_from_its_source_is_never_published()
    {
        string[] sources = await SeedAlphaAsync(1);
        string tampered = _world.Combine("tampered.zip");
        File.Copy(sources[0], tampered);
        AppendOneByte(tampered);
        Assert.True(await VerifiesAsync(tampered), "the precondition of this row: one trailing byte does not break verification");
        DamagingCopyFiles files = new(_real, Path.GetFileName(sources[0]), AppendOneByte);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(files), OldRoot, NewRoot, Alpha);

        GameRelocation game = Assert.Single(result.Value!.Games);
        Assert.Equal(ErrorCode.VerificationFailed, Assert.Single(game.Problems).Code);
        Assert.Equal(0, game.Copied);
        Assert.Empty(TargetArchives());
        Assert.Empty(StagingFiles(TargetFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-360")]
    public async Task A_v1_backup_with_a_stale_list_is_not_copied_stays_where_it_is_and_the_others_are_copied()
    {
        const string Listed = "fixture-game";
        string source = Path.Combine(OldRoot, Listed);
        Directory.CreateDirectory(source);
        string stale = Path.Combine(source, "2026-12-28_203846.zip");
        string fits = Path.Combine(source, "2026-12-28_203847.zip");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", "changed-flat.zip"), stale);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", "unchanged.zip"), fits);
        Dictionary<string, byte[]> originals = ReadAll(OldRoot);

        Result<RelocationReport> result = await RelocateAsync(_world.Engine(), OldRoot, NewRoot, Listed);

        GameRelocation game = Assert.Single(result.Value!.Games);
        OperationError problem = Assert.Single(game.Problems);
        Assert.Equal(ErrorCode.VerificationFailed, problem.Code);
        Assert.Equal(ErrorCode.ArchiveCorrupt, problem.Cause);
        Assert.Equal(1, game.Copied);
        Assert.Equal([Path.Combine(NewRoot, Listed, Path.GetFileName(fits))], Directory.GetFiles(Path.Combine(NewRoot, Listed)));
        AssertSame(originals, OldRoot);
    }

    // ------------------------------------------------------------------ faults at every counted call

    // One stale staging file at the target, as a killed run leaves; the sweep must remove it.
    private void ResetTarget()
    {
        if (Directory.Exists(NewRoot))
        {
            Directory.Delete(NewRoot, recursive: true);
        }

        Directory.CreateDirectory(TargetFolder);
        File.WriteAllText(Path.Combine(TargetFolder, StaleStagingName), "leftover from a killed run");
    }

    private async Task AssertSafeAsync(int n, string[] sources, Dictionary<string, byte[]> originals)
    {
        AssertSame(originals, OldRoot);
        foreach (string archive in TargetArchives())
        {
            string source = sources.Single(path => Path.GetFileName(path) == Path.GetFileName(archive));
            Assert.True(await VerifiesAsync(archive), $"after a fault at call {n} the archive '{Path.GetFileName(archive)}' does not verify");
            Assert.Equal(await File.ReadAllBytesAsync(source, Ct), await File.ReadAllBytesAsync(archive, Ct));
        }
    }

    private async Task AssertNextRunCompletesAsync(int n)
    {
        Result<RelocationReport> next = await RelocateAsync(_world.Engine(), OldRoot, NewRoot, Alpha);
        GameRelocation game = Assert.Single(next.Value!.Games);
        Assert.True(game.Problems.Count == 0, $"the run after a fault at call {n} reported a problem");
        Assert.Equal(3, game.Copied + game.AlreadyPresent);
        Assert.Equal(3, TargetArchives().Length);
        Assert.Empty(Directory.GetFiles(TargetFolder, "*.tmp"));
    }

    private async Task<int> DryRunAsync()
    {
        ResetTarget();
        FaultInjectingFileOperations wrapper = new(_real, FaultPlan.None);
        await RelocateAsync(_world.Engine(wrapper), OldRoot, NewRoot, Alpha);
        Assert.Equal(
            ["CreateDirectoryAsync", "DeleteFileAsync", "CopyNewAsync", "PublishNewAsync", "CopyNewAsync", "PublishNewAsync", "CopyNewAsync", "PublishNewAsync"],
            wrapper.CallLog.Select(call => call.Member));
        return wrapper.MutatingCalls;
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-329")]
    public async Task A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_completes()
    {
        string[] sources = await SeedAlphaAsync();
        Dictionary<string, byte[]> originals = ReadAll(OldRoot);
        int expected = await DryRunAsync();

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                ResetTarget();
                return FaultPlan.CrashAfter(n);
            },
            runOnce: async wrapper => await RelocateAsync(_world.Engine(wrapper), OldRoot, NewRoot, Alpha),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n, sources, originals);
                await AssertNextRunCompletesAsync(n);
            },
            _real,
            maxCalls: 200);

        Assert.Equal(expected, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-330")]
    public async Task An_io_error_at_any_counted_call_publishes_nothing_unverified_and_the_next_run_completes()
    {
        string[] sources = await SeedAlphaAsync();
        Dictionary<string, byte[]> originals = ReadAll(OldRoot);
        int expected = await DryRunAsync();
        Result<RelocationReport>? result = null;

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                ResetTarget();
                result = null;
                return FaultPlan.FailBefore(n);
            },
            runOnce: async wrapper => result = await RelocateAsync(_world.Engine(wrapper), OldRoot, NewRoot, Alpha),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n, sources, originals);
                Assert.Empty(StagingFiles(TargetFolder));
                Assert.True(result!.IsSuccess, "an I/O error is a problem in the report, never a failed relocation");
                if (wrapper.Triggered && wrapper.CallLog.Single(call => call.Index == n).Member != "DeleteFileAsync")
                {
                    Assert.NotEmpty(result.Value!.Games[0].Problems);
                }

                await AssertNextRunCompletesAsync(n);
            },
            _real,
            maxCalls: 200);

        Assert.Equal(expected, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-331")]
    public async Task A_cancel_after_any_counted_call_returns_cancelled_with_no_staging_file_and_nothing_unverified()
    {
        string[] sources = await SeedAlphaAsync();
        Dictionary<string, byte[]> originals = ReadAll(OldRoot);
        int expected = await DryRunAsync();
        Result<RelocationReport>? result = null;
        CancellationTokenSource cancel = new();

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                ResetTarget();
                result = null;
                cancel.Dispose();
                cancel = new CancellationTokenSource();
                return FaultPlan.CancelAfter(n, cancel);
            },
            runOnce: async wrapper => result = await _world.Engine(wrapper).Relocator.RelocateAsync(
                OldRoot, NewRoot, [Id(Alpha)], null, new OperationId(7), cancel.Token),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n, sources, originals);
                Assert.Empty(StagingFiles(TargetFolder));
                if (!result!.IsCancelled)
                {
                    Assert.True(result.IsSuccess);
                    Assert.Equal(3, TargetArchives().Length);
                }
            },
            _real,
            maxCalls: 200);

        cancel.Dispose();
        Assert.Equal(expected, total);
    }

    // ------------------------------------------------------------------ damage helpers

    private static async Task WriteEntryAsync(ZipArchive zip, string name, string content)
    {
        ZipArchiveEntry entry = zip.CreateEntry(name);
        Stream stream = await entry.OpenAsync(Ct);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(content), Ct);
        }
    }

    private static void TruncateToHalf(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Write, FileShare.None);
        stream.SetLength(stream.Length / 2);
    }

    private static void AppendOneByte(string path)
    {
        using FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.None);
        stream.WriteByte(0);
    }

    // Progress<T> posts to the thread pool; the relocator's reports must be seen in order and at once.
    private sealed class ReportList : IProgress<OperationProgress>
    {
        public List<OperationProgress> Items { get; } = [];

        public void Report(OperationProgress value) => Items.Add(value);
    }

    /// <summary>
    /// Forwards everything and, after a copy of the one named archive, damages the copy and goes on, so the
    /// relocator is the one that has to notice (a wrapper that kills the process could not show the cleanup).
    /// </summary>
    private sealed class DamagingCopyFiles(IFileOperations inner, string victimFileName, Action<string> damage) : IFileOperations
    {
        public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) => inner.CreateDirectoryAsync(path, cancellationToken);

        public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => inner.WriteNewAsync(path, content, cancellationToken);

        public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => inner.WriteDurableAsync(path, content, cancellationToken);

        public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.ReplaceFileAsync(sourcePath, targetPath, cancellationToken);

        public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.PublishNewAsync(sourcePath, targetPath, cancellationToken);

        public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.MoveDirectoryAsync(sourcePath, targetPath, cancellationToken);

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken) => inner.DeleteFileAsync(path, cancellationToken);

        public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) => inner.DeleteDirectoryAsync(path, cancellationToken);

        public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.CreateArchiveAsync(stagingPath, payload, progress, cancellationToken);

        public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.ExtractArchiveAsync(archivePath, destinationDirectory, plan, progress, cancellationToken);

        public async Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            await inner.CopyNewAsync(sourcePath, targetPath, progress, cancellationToken).ConfigureAwait(false);
            if (Path.GetFileName(sourcePath) == victimFileName)
            {
                damage(targetPath);
            }
        }

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) => inner.AppendLineAsync(path, line, cancellationToken);

        public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken) => inner.OpenSharedReadAsync(path, cancellationToken);
    }
}
