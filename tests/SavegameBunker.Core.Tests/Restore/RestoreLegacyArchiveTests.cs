using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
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
}
