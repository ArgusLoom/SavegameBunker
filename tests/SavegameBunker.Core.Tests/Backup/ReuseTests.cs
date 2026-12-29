using System.IO.Compression;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// The reuse decision of <see cref="BackupEngine"/> (BAK-06, BAK-07, BAK-10; OD8, OD18, OD24; decision D-R1): an
/// unchanged game is "already backed up" only on full SHA-256 equality with the newest complete v2 archive whose
/// payload was read back, and every doubt ends in a new archive, never in a wrong "up to date".
/// </summary>
public sealed class ReuseTests : IDisposable
{
    private readonly BackupWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private async Task<(EngineServices Engine, CatalogLoad Load)> StartAsync(params string[] ids) =>
        (_world.Engine(), await _world.LoadAsync(ids));

    private static Task<EnsureBackupResult> ButtonAsync(
        EngineServices engine,
        CatalogLoad load,
        string id = BackupWorld.Game,
        IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        BackupWorld.BackupAsync(engine, load, id, EnsureBackupOptions.ForBackupButton, progress, ct);

    /// <summary>An engine over a seam that records which files it opens for reading.</summary>
    private (EngineServices Engine, FaultInjectingFileOperations Files) Counting()
    {
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);
        return (_world.Engine(files), files);
    }

    private int LiveOpens(FaultInjectingFileOperations files) =>
        files.OpenedForRead.Count(path => path.StartsWith(_world.SaveFolder(), StringComparison.OrdinalIgnoreCase));

    private string[] Archives() => [.. Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Order(StringComparer.Ordinal)];

    private void Later() => _world.Clock.Advance(TimeSpan.FromMinutes(1));

    private async Task<EnsureBackupCreated> FirstBackupAsync(EngineServices engine, CatalogLoad load)
    {
        EnsureBackupCreated first = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load, ct: Ct));
        Later();
        return first;
    }

    // ------------------------------------------------------------------ the decision

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-300")]
    public async Task An_unchanged_game_is_reused_with_the_same_archive_and_nothing_is_written()
    {
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);
        EngineServices engine = _world.Engine(files);
        CatalogLoad load = await _world.LoadAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("nested/deep.dat", "deep");
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        byte[] before = await File.ReadAllBytesAsync(first.Archive.FullPath, Ct);
        int mutationsAfterFirst = files.MutatingCalls;

        EnsureBackupReused reused = Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));

        Assert.Equal(first.Archive.FullPath, reused.Archive.FullPath);
        Assert.Equal(first.Archive.Name, reused.Archive.Name);
        Assert.Empty(reused.Notes);
        Assert.Equal([first.Archive.FullPath], Archives());
        Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.tmp"));
        Assert.Equal(before, await File.ReadAllBytesAsync(first.Archive.FullPath, Ct));
        Assert.Equal(mutationsAfterFirst, files.MutatingCalls);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-301")]
    public async Task A_file_with_the_same_length_and_time_but_other_content_is_a_new_archive_and_hashing_stops_at_the_first_mismatch()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string first = _world.WriteSave("a.dat", "AAAAA");
        _world.WriteSave("b.dat", "BBBBB");
        string last = _world.WriteSave("c.dat", "CCCCC");
        await FirstBackupAsync(engine, load);

        // The first file in path order differs: only it is read.
        DateTime time = File.GetLastWriteTimeUtc(first);
        await File.WriteAllTextAsync(first, "XXXXX", Ct);
        File.SetLastWriteTimeUtc(first, time);
        (EngineServices counted, FaultInjectingFileOperations files) = Counting();
        Assert.IsType<EnsureBackupCreated>(await ButtonAsync(counted, load, ct: Ct));
        int firstMismatch = LiveOpens(files);
        Later();

        // The last file in path order differs: all three are read.
        time = File.GetLastWriteTimeUtc(last);
        await File.WriteAllTextAsync(last, "YYYYY", Ct);
        File.SetLastWriteTimeUtc(last, time);
        (counted, files) = Counting();
        Assert.IsType<EnsureBackupCreated>(await ButtonAsync(counted, load, ct: Ct));

        Assert.Equal(1, firstMismatch);
        Assert.Equal(3, LiveOpens(files));
        Assert.Equal(3, Archives().Length);
    }

    [Theory]
    [InlineData("added file")]
    [InlineData("removed file")]
    [InlineData("resized file")]
    [InlineData("added folder")]
    [InlineData("removed folder")]
    [Trait("Behavior", "BHV-BACKUP-302")]
    public async Task A_structural_change_is_a_new_archive_and_no_live_file_is_read_to_prove_it(string change)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("a.dat");
        _world.WriteSave("b.dat");
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder(), "empty"));
        await FirstBackupAsync(engine, load);
        switch (change)
        {
            case "added file":
                _world.WriteSave("c.dat");
                break;
            case "removed file":
                File.Delete(Path.Combine(_world.SaveFolder(), "b.dat"));
                break;
            case "resized file":
                _world.WriteSave("b.dat", "longer than it was");
                break;
            case "added folder":
                Directory.CreateDirectory(Path.Combine(_world.SaveFolder(), "more"));
                break;
            default:
                Directory.Delete(Path.Combine(_world.SaveFolder(), "empty"));
                break;
        }

        (EngineServices counted, FaultInjectingFileOperations files) = Counting();
        Assert.IsType<EnsureBackupCreated>(await ButtonAsync(counted, load, ct: Ct));

        Assert.Equal(0, LiveOpens(files));
        Assert.Equal(2, Archives().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-303")]
    public async Task A_file_with_a_new_time_and_the_same_content_is_reused_and_the_proof_is_remembered_for_the_session()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string touched = _world.WriteSave("a.dat");
        _world.WriteSave("b.dat");
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        WalkResult before = await engine.SaveFolders.WalkAsync(_world.SaveFolder(), Ct);
        File.SetLastWriteTimeUtc(touched, File.GetLastWriteTimeUtc(touched).AddHours(3));
        (EngineServices counted, FaultInjectingFileOperations files) = Counting();

        EnsureBackupReused reused = Assert.IsType<EnsureBackupReused>(await ButtonAsync(counted, load, ct: Ct));

        Assert.Equal(first.Archive.FullPath, reused.Archive.FullPath);
        Assert.True(LiveOpens(files) >= 2, "metadata alone never proves 'unchanged': every live file was hashed");
        StoredArchive stored = Assert.Single(counted.Archives.List(_world.BackupFolder, first.Archive.Game).Archives);
        WalkResult after = await counted.SaveFolders.WalkAsync(_world.SaveFolder(), Ct);
        Assert.True(counted.ProvenEqual.IsProvenEqual(first.Archive.Game, stored, after.Snapshot));
        Assert.False(counted.ProvenEqual.IsProvenEqual(first.Archive.Game, stored, before.Snapshot), "the old time is a different key");
    }

    [Theory]
    [InlineData("partial")]
    [InlineData("legacy")]
    [InlineData("broken manifest")]
    [InlineData("renamed")]
    [InlineData("safety copy")]
    [Trait("Behavior", "BHV-BACKUP-304")]
    public async Task Only_the_newest_complete_v2_archive_is_a_candidate_so_any_other_newest_archive_leads_to_a_new_one(string newest)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        EnsureBackupCreated equal = await FirstBackupAsync(engine, load);
        Later();
        string newer = Path.Combine(_world.ArchiveFolder(), newest switch
        {
            "renamed" => "renamed.zip",
            "partial" => "2026-12-11_090000-partial.zip",
            "safety copy" => "2026-12-11_090000-pre-restore.zip",
            _ => "2026-12-11_090000.zip",
        });
        switch (newest)
        {
            case "legacy":
                await using (ZipArchive zip = await ZipFile.OpenAsync(newer, ZipArchiveMode.Create, Ct))
                {
                    zip.CreateEntry("slot.dat");
                }

                break;
            case "broken manifest":
                await using (ZipArchive zip = await ZipFile.OpenAsync(newer, ZipArchiveMode.Create, Ct))
                {
                    await using StreamWriter writer = new(await zip.CreateEntry(".savegamebunker/manifest.json").OpenAsync(Ct));
                    await writer.WriteAsync("this is not a manifest");
                }

                break;
            default:
                File.Copy(equal.Archive.FullPath, newer);
                if (newest == "renamed")
                {
                    // Both times on the test's clock: a file dated after it would count as made with a wrong clock (BHV-BACKUP-356).
                    File.SetLastWriteTimeUtc(equal.Archive.FullPath, _world.Clock.GetUtcNow().UtcDateTime);
                    File.SetLastWriteTimeUtc(newer, _world.Clock.GetUtcNow().UtcDateTime.AddMinutes(1));
                }

                break;
        }

        byte[] kept = await File.ReadAllBytesAsync(newer, Ct);
        _world.Clock.Advance(TimeSpan.FromHours(2));

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load, ct: Ct));

        Assert.NotEqual(equal.Archive.FullPath, created.Archive.FullPath);
        Assert.NotEqual(newer, created.Archive.FullPath);
        Assert.Equal(3, Archives().Length);
        Assert.Equal(kept, await File.ReadAllBytesAsync(newer, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-305")]
    public async Task A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat", "important payload that will be damaged");
        _world.WriteSave("other.dat", "second file");
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        FlipOnePayloadByte(first.Archive.FullPath);
        byte[] damaged = await File.ReadAllBytesAsync(first.Archive.FullPath, Ct);
        Manifest manifest = (await engine.Archives.ReadManifestAsync(Assert.Single(engine.Archives.List(_world.BackupFolder, first.Archive.Game).Archives), Ct)).Value!;
        Assert.True(manifest.IsComplete, "the manifest still describes the live saves");

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load, ct: Ct));

        Assert.NotEqual(first.Archive.FullPath, created.Archive.FullPath);
        Assert.True(File.Exists(first.Archive.FullPath), "the engine never deletes an archive it distrusts");
        Assert.Equal(damaged, await File.ReadAllBytesAsync(first.Archive.FullPath, Ct));
        Assert.Equal(0, engine.ProvenEqual.Count);
    }

    // ------------------------------------------------------------------ a v1 backup with a stale list (D-04)

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-359")]
    public async Task A_v1_backup_with_a_stale_list_never_stands_in_for_the_saves()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        File.SetLastWriteTimeUtc(_world.WriteSave("options.ini"), _world.Clock.GetUtcNow().UtcDateTime.AddDays(-1));
        _world.WriteSave("slot.dat", "the saved game");
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        // Every file equals the list by content, so only the stale-list rule can refuse this archive.
        string stale = BackupWorld.V1BackupOfARewrittenSave(first.Archive.FullPath, "options.ini");
        File.Delete(first.Archive.FullPath);
        _world.Clock.Advance(TimeSpan.FromHours(3));
        File.SetLastWriteTimeUtc(stale, _world.Clock.GetUtcNow().UtcDateTime);
        byte[] original = await File.ReadAllBytesAsync(stale, Ct);
        _world.Clock.Advance(TimeSpan.FromDays(1));

        StatusReport before = await engine.Status.CheckAsync(load, GameId.Create(BackupWorld.Game)!, null, Ct);
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load, ct: Ct));
        StatusReport after = await engine.Status.CheckAsync(load, GameId.Create(BackupWorld.Game)!, null, Ct);
        Later();
        EnsureBackupReused again = Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));

        Assert.Equal(StatusVerdictKind.NotFullyChecked, before.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.UpToDate, after.Verdict.Kind);
        Assert.Equal(created.Archive.FullPath, again.Archive.FullPath);
        Assert.Equal(original, await File.ReadAllBytesAsync(stale, Ct));
    }

    // A v2 archive of files at the top of the save folder has the shape of a v1 one: no folder entry, the files of a folder
    // first. Only the times of its files keep it from being taken for one, whatever they say.
    [Theory]
    [InlineData(-3600)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1800)]
    [InlineData(365 * 24 * 3600)]
    [Trait("Behavior", "BHV-BACKUP-363")]
    public async Task A_v2_archive_is_reused_whatever_the_times_of_its_saves_say(int secondsFromTheBackup)
    {
        // Names and entry times in one zone, as on a real PC; an odd second, so a time of two-second granularity is below it.
        _world.Clock.SetLocalTimeZone(TimeZoneInfo.Local);
        _world.Clock.Advance(TimeSpan.FromSeconds(1));
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        DateTime time = _world.Clock.GetUtcNow().UtcDateTime.AddSeconds(secondsFromTheBackup);
        File.SetLastWriteTimeUtc(_world.WriteSave("options.ini"), time);
        File.SetLastWriteTimeUtc(_world.WriteSave("slot.dat"), time);
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);

        EnsureBackupReused reused = Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));

        Assert.Equal(first.Archive.FullPath, reused.Archive.FullPath);
    }

    // Rewrites the archive stored, with one payload byte changed and the manifest entry untouched.
    private static void FlipOnePayloadByte(string archive)
    {
        List<(string Name, byte[] Bytes)> entries = [];
        using (ZipArchive read = ZipFile.OpenRead(archive))
        {
            foreach (ZipArchiveEntry entry in read.Entries)
            {
                using MemoryStream buffer = new();
                using Stream stream = entry.Open();
                stream.CopyTo(buffer);
                entries.Add((entry.FullName, buffer.ToArray()));
            }
        }

        File.Delete(archive);
        using ZipArchive write = ZipFile.Open(archive, ZipArchiveMode.Create);
        bool flipped = false;
        foreach ((string name, byte[] bytes) in entries)
        {
            if (!flipped && !name.StartsWith(".savegamebunker/", StringComparison.Ordinal) && bytes.Length > 0)
            {
                bytes[0] ^= 0x01;
                flipped = true;
            }

            using Stream target = write.CreateEntry(name, CompressionLevel.NoCompression).Open();
            target.Write(bytes);
        }

        Assert.True(flipped);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-306")]
    public async Task A_live_file_that_cannot_be_read_is_never_reused_and_the_new_archive_is_partial()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }

        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string held = _world.WriteSave("held.dat");
        _world.WriteSave("other.dat");
        await FirstBackupAsync(engine, load);

        EnsureBackupResult result;
        using (FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await ButtonAsync(engine, load, ct: Ct);
        }

        EnsureBackupPartial partial = Assert.IsType<EnsureBackupPartial>(result);
        Assert.Equal("held.dat", Assert.Single(partial.Unreadable).RelativePath);
        Assert.Equal(2, Archives().Length);
        Assert.Equal(0, engine.ProvenEqual.Count);
    }

    // ------------------------------------------------------------------ BAK-07: back up anyway

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-307")]
    public async Task Back_up_anyway_writes_a_new_archive_for_an_unchanged_game()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);

        EnsureBackupCreated again = Assert.IsType<EnsureBackupCreated>(
            await BackupWorld.BackupAsync(engine, load, options: EnsureBackupOptions.ForBackupAnyway, ct: Ct));

        Assert.NotEqual(first.Archive.FullPath, again.Archive.FullPath);
        Assert.Equal(2, Archives().Length);
        Assert.Equal(0, engine.ProvenEqual.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-307")]
    public async Task Back_up_anyway_still_verifies_the_new_archive_before_publishing_it()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat", new string('x', 4000));
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        EngineServices corrupting = _world.Engine(new BackupEngineTests.CorruptingFileOperations(new PhysicalFileOperations(_world.Clock)));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(
            await BackupWorld.BackupAsync(corrupting, load, options: EnsureBackupOptions.ForBackupAnyway, ct: Ct));

        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.Equal([first.Archive.FullPath], Archives());
        Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.tmp"));
    }

    // ------------------------------------------------------------------ cancel and progress

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-308")]
    public async Task A_cancel_while_hashing_returns_cancelled_and_writes_nothing()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        Directory.CreateDirectory(_world.SaveFolder());
        BackupWorld.PutBytes(Path.Combine(_world.SaveFolder(), "big.dat"), RandomBytes(300 * 1024));
        EnsureBackupCreated first = await FirstBackupAsync(engine, load);
        using CancellationTokenSource source = new();
        ActionProgress<OperationProgress> cancelling = new(report =>
        {
            if (report.Phase == OperationPhase.Hashing && report.BytesDone > 0)
            {
                source.Cancel();
            }
        });

        EnsureBackupResult result = await ButtonAsync(engine, load, progress: cancelling, ct: source.Token);

        Assert.IsType<EnsureBackupCancelled>(result);
        Assert.Equal([first.Archive.FullPath], Archives());
        Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.tmp"));
        Assert.Equal(0, engine.ProvenEqual.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-309")]
    public async Task Reuse_reports_hashing_and_then_verifying_progress_that_ends_at_the_totals_and_no_packing()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        const int Size = 300 * 1024;
        Directory.CreateDirectory(_world.SaveFolder());
        BackupWorld.PutBytes(Path.Combine(_world.SaveFolder(), "big.dat"), RandomBytes(Size));
        await FirstBackupAsync(engine, load);
        RecordingProgress<OperationProgress> progress = new();

        Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, progress: progress, ct: Ct));

        IReadOnlyList<OperationProgress> reports = progress.Values;
        OperationPhase[] phases = [.. reports.Select(report => report.Phase).Distinct()];
        Assert.Equal([OperationPhase.Walking, OperationPhase.Hashing, OperationPhase.Verifying], phases);
        foreach (OperationPhase phase in new[] { OperationPhase.Hashing, OperationPhase.Verifying })
        {
            long[] done = [.. reports.Where(report => report.Phase == phase).Select(report => report.BytesDone)];
            Assert.Equal(done.Order(), done);
            Assert.Equal(Size, done[^1]);
        }

        Assert.DoesNotContain(reports, report => report.IsFinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-310")]
    public async Task A_reused_result_carries_the_notes_of_the_walk()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave(".savegamebunker/stray.dat", "stray");
        await FirstBackupAsync(engine, load);

        EnsureBackupReused reused = Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));

        Assert.Equal(new BackupNote(BackupNoteKind.LeftOutFolder, ".savegamebunker"), Assert.Single(reused.Notes));
    }

    // ------------------------------------------------------------------ BAK-10: what is remembered

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-311")]
    public async Task Only_a_reuse_by_content_is_remembered_and_no_other_result_enters_the_cache()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync(BackupWorld.Game, "beta");
        string slot = _world.WriteSave("slot.dat", "one");

        await FirstBackupAsync(engine, load);
        Assert.Equal(0, engine.ProvenEqual.Count);

        // A game with no save folder: nothing to protect.
        Assert.IsType<EnsureBackupNothingToProtect>(await ButtonAsync(engine, load, "beta", ct: Ct));
        Assert.Equal(0, engine.ProvenEqual.Count);

        // A catalog with no backup root: a failure.
        CatalogLoad rootless = await _world.LoadTextAsync(BackupWorld.CatalogText(null, _world.SaveFolder()));
        Assert.IsType<EnsureBackupFailed>(await ButtonAsync(engine, rootless, ct: Ct));
        Assert.Equal(0, engine.ProvenEqual.Count);

        // A changed game: a new archive.
        load = await _world.LoadAsync(BackupWorld.Game, "beta");
        await File.WriteAllTextAsync(slot, "two plus", Ct);
        Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load, ct: Ct));
        Assert.Equal(0, engine.ProvenEqual.Count);
        Later();

        // Nothing touched: status needs no proof to call it up to date.
        Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));
        Assert.Equal(0, engine.ProvenEqual.Count);
        File.SetLastWriteTimeUtc(slot, File.GetLastWriteTimeUtc(slot).AddHours(3));

        // A cancel after the content was proven equal, while the archive is verified: not remembered.
        using CancellationTokenSource source = new();
        ActionProgress<OperationProgress> cancelling = new(report =>
        {
            if (report.Phase == OperationPhase.Verifying)
            {
                source.Cancel();
            }
        });
        Assert.IsType<EnsureBackupCancelled>(await ButtonAsync(engine, load, progress: cancelling, ct: source.Token));
        Assert.Equal(0, engine.ProvenEqual.Count);

        Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load, ct: Ct));
        Assert.Equal(1, engine.ProvenEqual.Count);
    }

    private static byte[] RandomBytes(int length)
    {
        return System.Security.Cryptography.RandomNumberGenerator.GetBytes(length);
    }

    private sealed class ActionProgress<T>(Action<T> action) : IProgress<T>
    {
        public void Report(T value) => action(value);
    }
}
