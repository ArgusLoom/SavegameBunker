using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// <see cref="RestoreEngine"/> up to the swap and the swap's happy path (RST-01 to RST-06): the round trip, the front gate
/// (question, probe, safety copy, open journal, progress) and the extraction check. The order of the calls is pinned in
/// <see cref="RestoreJournalOrderTests"/>.
/// </summary>
public sealed class RestoreEngineTests : IDisposable
{
    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private void SetTimes(DateTime stamp)
    {
        foreach (string file in Directory.EnumerateFiles(_world.SaveFolder, "*", SearchOption.AllDirectories))
        {
            File.SetLastWriteTimeUtc(file, stamp);
        }
    }

    // ------------------------------------------------------------------ the tracer

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-070")]
    public async Task A_backed_up_tree_with_a_zero_byte_file_and_an_empty_folder_is_restored_with_its_times_and_leaves_nothing_behind()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first");
        _world.Backup.WriteSave("nested/deep.dat", "deep");
        _world.Backup.WriteSave("zero.bin", string.Empty);
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder, "emptydir"));
        DateTime stamp = new(2026, 11, 2, 9, 30, 10, DateTimeKind.Utc);
        SetTimes(stamp);
        SortedDictionary<string, string?> original = RestoreWorld.TreeOf(_world.SaveFolder);
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = await _world.BackUpAsync(load);

        _world.Backup.WriteSave("slot.dat", "second");
        _world.Backup.WriteSave("extra.dat", "extra");
        File.Delete(Path.Combine(_world.SaveFolder, "nested", "deep.dat"));
        Directory.Delete(Path.Combine(_world.SaveFolder, "emptydir"));

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(original, RestoreWorld.TreeOf(_world.SaveFolder));
        foreach (string file in Directory.EnumerateFiles(_world.SaveFolder, "*", SearchOption.AllDirectories))
        {
            Assert.Equal(stamp, File.GetLastWriteTimeUtc(file));
        }

        BackupArchiveRef safety = Assert.IsType<BackupArchiveRef>(restored.SafetyCopy);
        Assert.True(File.Exists(safety.FullPath));
        Assert.NotEqual(archive.FullPath, safety.FullPath);
        Assert.Null(restored.LeftoverPath);
        Assert.Empty(restored.FoundLeftovers);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.False(Directory.Exists(Path.Combine(_world.SaveFolder, ".savegamebunker")));
        Assert.Equal(1, run.SwapBegins);
    }

    // ------------------------------------------------------------------ the extraction check

    private async Task<(ExtractionVerifier Verifier, Manifest Manifest, string Staging)> StageAsync()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first-bytes");
        _world.Backup.WriteSave("nested/deep.dat", "deep-bytes");
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder, "emptydir"));
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = await _world.BackUpAsync(load);
        Manifest manifest = (await engine.Archives.ReadManifestAsync(archive, Ct)).Value!;

        string staging = _world.Backup.Combine("staging");
        foreach (ManifestFile file in manifest.Files)
        {
            string path = Path.Combine(staging, file.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(Path.Combine(_world.SaveFolder, file.Path.Replace('/', Path.DirectorySeparatorChar)), path);
            File.SetLastWriteTimeUtc(path, file.LastWriteUtc);
        }

        foreach (string directory in manifest.EmptyDirectories)
        {
            Directory.CreateDirectory(Path.Combine(staging, directory));
        }

        ExtractionVerifier verifier = new(engine.SaveFolders, new Hasher(new PhysicalFileOperations(_world.Backup.Clock)));
        return (verifier, manifest, staging);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-134")]
    public async Task A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails()
    {
        (ExtractionVerifier verifier, Manifest manifest, string staging) = await StageAsync();
        string slot = Path.Combine(staging, "slot.dat");
        DateTime slotTime = manifest.Files.Single(file => file.Path == "slot.dat").LastWriteUtc;

        Assert.True((await verifier.VerifyAsync(staging, manifest, Ct)).IsSuccess);

        File.SetLastWriteTimeUtc(slot, slotTime.AddSeconds(1));
        Assert.True((await verifier.VerifyAsync(staging, manifest, Ct)).IsSuccess);

        File.SetLastWriteTimeUtc(slot, slotTime.AddSeconds(-3));
        Result<bool> late = await verifier.VerifyAsync(staging, manifest, Ct);
        Assert.Equal(ErrorCode.VerificationFailed, late.Error!.Code);
        Assert.Contains("slot.dat", late.Error.Detail, StringComparison.Ordinal);

        // One flipped byte of equal length and an unchanged time: only the hash can tell.
        await File.WriteAllTextAsync(slot, "first-bytez", Ct);
        File.SetLastWriteTimeUtc(slot, slotTime);
        Result<bool> flipped = await verifier.VerifyAsync(staging, manifest, Ct);
        Assert.Equal(ErrorCode.VerificationFailed, flipped.Error!.Code);
        Assert.Contains("SHA-256", flipped.Error.Detail, StringComparison.Ordinal);
    }
}
