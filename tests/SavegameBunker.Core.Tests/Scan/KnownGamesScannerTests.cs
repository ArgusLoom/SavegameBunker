using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Scan;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Scan;

/// <summary>
/// The Core rules of the known-games scan that the acceptance contract cannot reach (BAK-13): what the walk
/// makes of a folder that cannot be read, that a hit counts the whole tree, and that the scan opens no file.
/// Traits BHV-SCAN-101 to 119 are reserved for it.
/// </summary>
public sealed class KnownGamesScannerTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private string Folder(string name)
    {
        string path = _world.Combine("known", name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static KnownGame Entry(string id, string path) => new()
    {
        Id = id,
        DisplayName = id,
        SaveDirTemplate = CatalogWorld.Slash(path),
    };

    private static Task<ScanResult> ScanAsync(EngineServices engine, params KnownGame[] table) =>
        engine.Scanner.ScanAsync(table, [], Ct);

    [Fact]
    [Trait("Behavior", "BHV-SCAN-101")]
    public async Task A_folder_whose_files_are_all_unreadable_is_not_a_hit()
    {
        string folder = Folder("denied");
        await File.WriteAllTextAsync(Path.Combine(folder, "save.dat"), "x", Ct);

        ScanResult result;
        using (SnapshotWalkerTests.DenyRead(folder))
        {
            result = await ScanAsync(_world.Engine(), Entry("denied-game", folder));
        }

        Assert.Empty(result.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-102")]
    public async Task A_folder_holding_only_an_unreadable_subfolder_is_not_a_hit()
    {
        string folder = Folder("only-locked");
        string locked = Path.Combine(folder, "locked");
        Directory.CreateDirectory(locked);
        await File.WriteAllTextAsync(Path.Combine(locked, "save.dat"), "x", Ct);

        ScanResult result;
        using (SnapshotWalkerTests.DenyRead(locked))
        {
            result = await ScanAsync(_world.Engine(), Entry("locked-game", folder));
        }

        Assert.Empty(result.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-103")]
    public async Task A_folder_with_a_readable_file_next_to_an_unreadable_subfolder_is_still_a_hit_for_what_was_read()
    {
        string folder = Folder("mixed");
        await File.WriteAllTextAsync(Path.Combine(folder, "slot.dat"), "abc", Ct);
        string locked = Path.Combine(folder, "locked");
        Directory.CreateDirectory(locked);
        await File.WriteAllTextAsync(Path.Combine(locked, "save.dat"), "hidden", Ct);

        ScanResult result;
        using (SnapshotWalkerTests.DenyRead(locked))
        {
            result = await ScanAsync(_world.Engine(), Entry("mixed-game", folder));
        }

        ScanHit hit = Assert.Single(result.Hits);
        Assert.Equal(1, hit.FileCount);
        Assert.Equal(3, hit.TotalBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-104")]
    public async Task A_hit_counts_every_file_of_the_whole_tree_and_their_bytes()
    {
        string folder = Folder("tree");
        await File.WriteAllTextAsync(Path.Combine(folder, "a.dat"), "123", Ct);
        Directory.CreateDirectory(Path.Combine(folder, "sub", "deeper"));
        await File.WriteAllTextAsync(Path.Combine(folder, "sub", "b.dat"), "12345", Ct);
        await File.WriteAllTextAsync(Path.Combine(folder, "sub", "deeper", "c.dat"), "1", Ct);

        ScanResult result = await ScanAsync(_world.Engine(), Entry("tree-game", folder));

        ScanHit hit = Assert.Single(result.Hits);
        Assert.Equal(3, hit.FileCount);
        Assert.Equal(9, hit.TotalBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-105")]
    public async Task The_scan_opens_no_file_and_changes_nothing()
    {
        string first = Folder("first");
        string second = Folder("second");
        await File.WriteAllTextAsync(Path.Combine(first, "save.dat"), "x", Ct);
        await File.WriteAllTextAsync(Path.Combine(second, "save.dat"), "y", Ct);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(TimeProvider.System), FaultPlan.None);

        ScanResult result = await ScanAsync(_world.Engine(files), Entry("first-game", first), Entry("second-game", second));

        Assert.Equal(2, result.Hits.Count);
        Assert.Empty(files.OpenedForRead);
        Assert.Empty(files.CallLog);
    }
}
