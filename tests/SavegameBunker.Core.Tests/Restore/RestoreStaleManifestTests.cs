using System.IO.Compression;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// A v1 backup that carries the stale list of files of a v2 archive (D-04): v1.0.2 restored a v2 archive, which left
/// <c>.savegamebunker/manifest.json</c> in the save folder, and later backed that folder up. The archives are the ones
/// v1.0.2 itself wrote (<c>Fixtures/v1-over-v2/</c>), each put into the game's archive folder under the name v1 gave it,
/// because the name is part of what the engine reads.
/// </summary>
public sealed class RestoreStaleManifestTests : IDisposable
{
    // The game id the manifests inside the fixtures name.
    private const string Game = "fixture-game";

    private const string FlatName = "2026-12-28_203846.zip";
    private const string TreeName = "2026-12-28_203847.zip";

    private readonly RestoreWorld _world = new();

    private string SaveFolder => _world.Backup.SaveFolder(Game);

    private string ArchiveFolder => _world.Backup.ArchiveFolder(Game);

    public void Dispose() => _world.Dispose();

    // ------------------------------------------------------------------ recognised: saves changed since (BHV-RESTORE-156)

    [Theory]
    [InlineData("changed-flat.zip", FlatName)]
    [InlineData("changed-tree.zip", TreeName)]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_v1_backup_of_changed_saves_is_asked_about_with_the_extra_line_and_restored(string fixture, string v1Name)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);
        StoredArchive archive = Place(engine, fixture, v1Name);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.True(prompt.ArchiveHasStaleManifest);
        Assert.Null(prompt.ArchiveIsComplete);
        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Null(restored.ArchiveIsComplete);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
        Assert.False(Directory.Exists(Path.Combine(SaveFolder, ".savegamebunker")));
        BackupArchiveRef safety = Assert.IsType<BackupArchiveRef>(restored.SafetyCopy);
        Assert.NotEqual(archive.FullPath, safety.FullPath);
        Assert.Equal(before, SavesOf(safety.FullPath));
        Assert.Null(restored.LeftoverPath);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_stale_archive_is_never_reused_as_the_safety_copy_even_when_the_saves_equal_its_files()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "changed-flat.zip", FlatName);
        foreach ((string name, string? text) in SavesOf(archive.FullPath))
        {
            _world.Backup.WriteSave(name, text!, Game);
        }

        File.Delete(Path.Combine(SaveFolder, "now-only.sav"));

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotEqual(archive.FullPath, Assert.IsType<BackupArchiveRef>(restored.SafetyCopy).FullPath);
        Assert.Equal(2, ArchiveNames().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_recognised_archive_whose_name_says_partial_also_says_that_files_are_missing()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "changed-flat.zip", "2026-12-28_203846-partial.zip");

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.True(prompt.ArchiveHasStaleManifest);
        Assert.False(prompt.ArchiveIsComplete);
        Assert.False(Assert.IsType<RestoreRestored>(run.Outcome).ArchiveIsComplete);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task Cancel_on_the_question_about_a_stale_archive_writes_nothing()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);
        StoredArchive archive = Place(engine, "changed-flat.zip", FlatName);
        string[] beside = Beside();

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive, answer: false);

        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.IsType<RestoreDeclined>(run.Outcome);
        Assert.Equal([FlatName], ArchiveNames());
        Assert.False(Directory.Exists(_world.JournalsFolder));
        Assert.Equal(beside, Beside());
        Assert.Equal(before, RestoreWorld.TreeOf(SaveFolder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_v2_archive_and_a_legacy_archive_get_no_extra_line(bool legacy)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = legacy
            ? Place(engine, Path.Combine("..", "v1", "plain.zip"), "2026-12-08_100341.zip")
            : await _world.BackUpAsync(load, Game);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive, answer: false);

        Assert.False(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
    }

    // ------------------------------------------------------------------ helpers

    // The saves on disk before the restore: other bytes under a name the fixtures also hold, and a file they lack.
    private async Task<(CatalogLoad Load, EngineServices Engine)> StartAsync()
    {
        CatalogLoad load = await _world.Backup.LoadAsync(Game);
        _world.Backup.WriteSave("slot1.sav", "the saves on disk now", Game);
        _world.Backup.WriteSave("now-only.sav", "a file the archive lacks", Game);
        return (load, _world.Backup.Engine());
    }

    // A copy of a fixture in the game's archive folder under the given name; the fixture itself is only read.
    private StoredArchive Place(EngineServices engine, string fixture, string fileName)
    {
        Directory.CreateDirectory(ArchiveFolder);
        string path = Path.Combine(ArchiveFolder, fileName);
        File.Copy(Fixture(fixture), path);
        return _world.ArchiveAt(engine, path, Game);
    }

    private static string Fixture(string name) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", name));

    private string[] ArchiveNames() =>
        [.. Directory.EnumerateFiles(ArchiveFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    private string[] Beside() =>
        [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(SaveFolder)!).Order(StringComparer.Ordinal)];

    // What the save folder holds after a restore of this archive: its files outside the app's own folder, in the shape of TreeOf.
    private static SortedDictionary<string, string?> SavesOf(string archivePath)
    {
        SortedDictionary<string, string?> tree = new(StringComparer.Ordinal);
        using ZipArchive zip = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (!RestoreArchiveInspector.IsInReservedArea(entry.FullName) && !entry.FullName.EndsWith('/'))
            {
                using StreamReader reader = new(entry.Open());
                tree[entry.FullName] = reader.ReadToEnd();
            }
        }

        return tree;
    }
}
