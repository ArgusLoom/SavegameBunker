using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// A legacy archive (v1, hand-renamed, no manifest) through the whole restore order, and what an archive that cannot be
/// restored leaves behind (RST-03, D-02).
/// </summary>
public sealed class RestoreLegacyArchiveTests : IDisposable
{
    private readonly RestoreWorld _world = new();

    public void Dispose() => _world.Dispose();

    private static string V1Plain => Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1", "plain.zip");

    // The fixture's entries as they restore: file name to text.
    private static SortedDictionary<string, string?> FixtureTree()
    {
        SortedDictionary<string, string?> tree = new(StringComparer.Ordinal);
        using ZipArchive zip = ZipFile.OpenRead(V1Plain);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            using StreamReader reader = new(entry.Open(), Encoding.UTF8);
            tree[entry.FullName] = reader.ReadToEnd();
        }

        return tree;
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-080")]
    public async Task A_v1_archive_is_inspected_asked_about_extracted_verified_and_swapped_in_and_leaves_nothing_behind()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, "2026-12-08_100341.zip");
        File.Copy(V1Plain, path);
        StoredArchive archive = _world.ArchiveAt(engine, path);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Single(run.Prompts);
        Assert.Equal(FixtureTree(), RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Null(restored.LeftoverPath);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.True(File.Exists(path));
        Assert.True(File.Exists(Assert.IsType<BackupArchiveRef>(restored.SafetyCopy).FullPath));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // A legacy archive written into the game's archive folder under a v1 name; a name ending in a slash is a folder entry.
    private StoredArchive PlaceLegacy(EngineServices engine, string fileName, (string Name, string Data)[] entries, CompressionLevel level = CompressionLevel.NoCompression)
    {
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, fileName);
        using (FileStream stream = File.Create(path))
        using (ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, new UTF8Encoding(false)))
        {
            foreach ((string name, string data) in entries)
            {
                ZipArchiveEntry entry = zip.CreateEntry(name, level);
                if (!name.EndsWith('/'))
                {
                    using Stream target = entry.Open();
                    target.Write(Encoding.UTF8.GetBytes(data));
                }
            }
        }

        return _world.ArchiveAt(engine, path);
    }

    private SortedDictionary<string, long> ArchiveFolderListing()
    {
        SortedDictionary<string, long> listing = new(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(_world.ArchiveFolder))
        {
            listing[Path.GetFileName(file)] = new FileInfo(file).Length;
        }

        return listing;
    }

    // ------------------------------------------------------------------ a refusal writes nothing (BHV-RESTORE-085)

    public static TheoryData<string> RefusedShapes => ["too-large", "hostile-names", "empty", "corrupt", "missing"];

    [Theory]
    [MemberData(nameof(RefusedShapes))]
    [Trait("Behavior", "BHV-RESTORE-085")]
    public async Task A_refused_archive_fails_before_the_question_and_leaves_the_folders_the_journals_and_the_saves_as_they_were(string shape)
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = shape switch
        {
            "too-large" => PlaceLegacy(engine, "2026-12-08_100341.zip", [.. Enumerable.Range(0, RestoreArchiveInspector.MaxEntries + 1).Select(index => ($"f{index}.dat", string.Empty))]),
            "hostile-names" => PlaceLegacy(engine, "2026-12-08_100341.zip", [("ok.dat", "ok"), ("../evil.dat", "evil")]),
            "empty" => PlaceLegacy(engine, "2026-12-08_100341.zip", []),
            "corrupt" => PlaceCorrupt(engine),
            _ => PlaceMissing(engine),
        };
        SortedDictionary<string, long> archivesBefore = ArchiveFolderListing();
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);
        string[] outside = [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(_world.SaveFolder)!).Order(StringComparer.Ordinal)];

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.False(failed.RecoveryPending);
        Assert.Empty(run.Prompts);
        Assert.Equal(0, run.SwapBegins);
        Assert.Equal(archivesBefore, ArchiveFolderListing());
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
        string[] outsideAfter = [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(_world.SaveFolder)!).Order(StringComparer.Ordinal)];
        Assert.Equal(outside, outsideAfter);
        Assert.Equal(
            shape switch
            {
                "too-large" => ErrorCode.ArchiveTooLarge,
                "hostile-names" => ErrorCode.ArchiveEntryTraversal,
                "empty" => ErrorCode.ArchiveEmpty,
                "corrupt" => ErrorCode.ArchiveCorrupt,
                _ => ErrorCode.ArchiveNotFound,
            },
            failed.Error.Code);
    }

    private StoredArchive PlaceCorrupt(EngineServices engine)
    {
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, "2026-12-08_100341.zip");
        File.WriteAllText(path, "text that someone renamed to .zip");
        return _world.ArchiveAt(engine, path);
    }

    // Listed first, deleted after: the caller holds a record of an archive that vanished.
    private StoredArchive PlaceMissing(EngineServices engine)
    {
        StoredArchive archive = PlaceLegacy(engine, "2026-12-08_100341.zip", [("a.dat", "a")]);
        File.Delete(archive.FullPath);
        File.WriteAllText(Path.Combine(_world.ArchiveFolder, "2026-12-08_100342.zip"), "keeps the folder from being empty");
        return archive;
    }

    // ------------------------------------------------------------------ a legacy archive round trip (BHV-RESTORE-085)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-085")]
    public async Task A_legacy_archive_with_a_zero_byte_file_and_an_empty_folder_restores_both()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = PlaceLegacy(engine, "2026-12-08_100341.zip", [("a.dat", "payload"), ("zero.bin", string.Empty), ("empty/", string.Empty), ("sub/", string.Empty), ("sub/file.dat", "inside")]);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        SortedDictionary<string, string?> expected = new(StringComparer.Ordinal)
        {
            ["a.dat"] = "payload",
            ["zero.bin"] = string.Empty,
            ["empty/"] = null,
            ["sub/file.dat"] = "inside",
        };
        Assert.Equal(expected, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    // ------------------------------------------------------------------ CRC-32 catches what the entry stream cannot (BHV-RESTORE-086)

    // The payload of the archive's first entry starts after its local header: 30 bytes, the name and the extra field.
    private static int FirstPayloadStart(byte[] zip) => 30 + BitConverter.ToUInt16(zip, 26) + BitConverter.ToUInt16(zip, 28);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-086")]
    public async Task A_stored_entry_with_one_flipped_payload_byte_fails_the_crc_check_after_extraction_and_nothing_is_swapped()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = PlaceLegacy(engine, "2026-12-08_100341.zip", [("slot.sav", new string('s', 40) + "-slot-one-payload"), ("other.dat", "other")]);
        byte[] bytes = await File.ReadAllBytesAsync(archive.FullPath, Ct);
        bytes[FirstPayloadStart(bytes) + 10] ^= 0xFF;
        await File.WriteAllBytesAsync(archive.FullPath, bytes, Ct);
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.Equal([archive.FullPath], failed.Error.Arguments);
        Assert.Contains("slot.sav", failed.Error.Detail, StringComparison.Ordinal);
        Assert.False(failed.RecoveryPending);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.Equal(0, run.SwapBegins);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-086")]
    public async Task A_deflated_entry_with_one_flipped_payload_byte_is_never_restored()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        string text = string.Concat(Enumerable.Range(0, 400).Select(index => $"line {index} of a save that compresses\n"));
        StoredArchive archive = PlaceLegacy(engine, "2026-12-08_100341.zip", [("slot.sav", text)], CompressionLevel.Optimal);
        byte[] bytes = await File.ReadAllBytesAsync(archive.FullPath, Ct);
        bytes[FirstPayloadStart(bytes) + 3] ^= 0xFF;
        await File.WriteAllBytesAsync(archive.FullPath, bytes, Ct);
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Contains(failed.Error.Code, new[] { ErrorCode.VerificationFailed, ErrorCode.ArchiveCorrupt });
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    // ------------------------------------------------------------------ twice (BHV-RESTORE-085)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-085")]
    public async Task Restoring_the_same_legacy_archive_twice_gives_two_Restored_outcomes_and_identical_contents()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, "2026-12-08_100341.zip");
        File.Copy(V1Plain, path);
        StoredArchive archive = _world.ArchiveAt(engine, path);

        RestoreRun first = await RestoreWorld.RestoreAsync(engine, load, archive);
        SortedDictionary<string, string?> afterFirst = RestoreWorld.TreeOf(_world.SaveFolder);
        _world.Backup.Clock.Advance(TimeSpan.FromMinutes(1));
        RestoreRun second = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.IsType<RestoreRestored>(first.Outcome);
        Assert.IsType<RestoreRestored>(second.Outcome);
        Assert.Equal(FixtureTree(), afterFirst);
        Assert.Equal(afterFirst, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }
}
