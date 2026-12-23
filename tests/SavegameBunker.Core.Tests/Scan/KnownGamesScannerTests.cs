using System.Collections.Concurrent;
using SavegameBunker.Core.Catalog;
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

    [Fact]
    [Trait("Behavior", "BHV-SCAN-109")]
    public async Task Progress_counts_the_folders_it_walks_and_the_games_it_found()
    {
        string full = Folder("full");
        await File.WriteAllTextAsync(Path.Combine(full, "save.dat"), "x", Ct);
        string known = Folder("known-already");
        await File.WriteAllTextAsync(Path.Combine(known, "save.dat"), "y", Ct);
        KnownGame[] table = [Entry("full-game", full), Entry("empty-game", Folder("empty")), Entry("known-game", known)];
        CatalogGame[] catalog = [new("known-game", "Known", "%DOCUMENTS%/elsewhere")];
        Recorder progress = new();

        ScanResult result = await _world.Engine().Scanner.ScanAsync(table, catalog, progress, Ct);

        ScanProgress[] reports = [.. progress.Reports];
        Assert.Equal(4, reports.Length);
        Assert.All(reports, report => Assert.Equal(2, report.Total));
        Assert.Equal(2, reports[^1].Checked);
        Assert.Equal(result.Hits.Count, reports[^1].Found);
        Assert.Equal(1, reports[^1].Found);
        Assert.Equal(["empty-game", "full-game"], reports.Select(report => report.Current).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-109")]
    public async Task Reports_never_go_backwards_while_folders_are_walked_at_the_same_time()
    {
        KnownGame[] table = await ManyGamesAsync(40);
        Recorder progress = new();

        await _world.Engine().Scanner.ScanAsync(table, [], progress, Ct);

        ScanProgress[] reports = [.. progress.Reports];
        Assert.Equal(80, reports.Length);
        Assert.Equal(reports.Select(report => report.Checked).Order(), reports.Select(report => report.Checked));
        Assert.Equal(reports.Select(report => report.Found).Order(), reports.Select(report => report.Found));
        Assert.Equal(40, reports[^1].Checked);
        Assert.Equal(40, reports[^1].Total);
        Assert.Equal(40, reports[^1].Found);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-109")]
    public async Task A_cancelled_scan_stops_and_reports_nothing_more()
    {
        KnownGame[] table = await ManyGamesAsync(40);
        using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        Recorder progress = new(report =>
        {
            if (report.Checked == 1)
            {
                cancel.Cancel();
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _world.Engine().Scanner.ScanAsync(table, [], progress, cancel.Token));

        Assert.Single(progress.Reports, report => report.Checked >= 1);
        Assert.Equal(1, progress.Reports.Last().Checked);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-109")]
    public async Task A_scan_without_a_progress_sink_gives_the_same_result()
    {
        string first = Folder("zulu");
        await File.WriteAllTextAsync(Path.Combine(first, "save.dat"), "x", Ct);
        string second = Folder("alpha");
        await File.WriteAllTextAsync(Path.Combine(second, "save.dat"), "yy", Ct);
        string shared = Folder("shared");
        KnownGame[] table = [Entry("zulu", first), Entry("alpha", second), Entry("one", shared), Entry("two", shared), Entry("held", Folder("held"))];
        CatalogGame[] catalog = [new("held", "Held", "%DOCUMENTS%/elsewhere")];
        EngineServices engine = _world.Engine();

        ScanResult three = await engine.Scanner.ScanAsync(table, catalog, Ct);
        ScanResult four = await engine.Scanner.ScanAsync(table, catalog, null, Ct);

        Assert.Equal(["alpha", "zulu"], three.Hits.Select(hit => hit.GameId));
        Assert.Equal(three.Hits, four.Hits);
        Assert.Equal(three.SkippedSharedIds, four.SkippedSharedIds);
        Assert.Equal(three.SkippedAlreadyKnown, four.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-110")]
    public async Task A_hit_was_last_played_when_its_newest_file_was_written()
    {
        string folder = Folder("played");
        Directory.CreateDirectory(Path.Combine(folder, "sub"));
        DateTime newest = new(2025, 3, 2, 18, 30, 0, DateTimeKind.Utc);
        (string Name, DateTime Written)[] files =
        [
            ("a.dat", new(2024, 1, 5, 9, 0, 0, DateTimeKind.Utc)),
            (Path.Combine("sub", "b.dat"), newest),
            ("c.dat", new(2023, 7, 1, 12, 0, 0, DateTimeKind.Utc)),
        ];
        foreach ((string name, DateTime written) in files)
        {
            string path = Path.Combine(folder, name);
            await File.WriteAllTextAsync(path, "x", Ct);
            File.SetLastWriteTimeUtc(path, written);
        }

        ScanResult result = await ScanAsync(_world.Engine(), Entry("played-game", folder));

        ScanHit hit = Assert.Single(result.Hits);
        Assert.Equal(newest, hit.LastPlayedUtc);
    }

    private async Task<KnownGame[]> ManyGamesAsync(int count)
    {
        List<KnownGame> table = [];
        for (int number = 0; number < count; number++)
        {
            string folder = Folder($"many-{number}");
            await File.WriteAllTextAsync(Path.Combine(folder, "save.dat"), "x", Ct);
            table.Add(Entry($"many-{number}", folder));
        }

        return [.. table];
    }

    // Progress<T> would post each report to the thread pool; this one records them in the order they were made.
    private sealed class Recorder(Action<ScanProgress>? onReport = null) : IProgress<ScanProgress>
    {
        public ConcurrentQueue<ScanProgress> Reports { get; } = new();

        public void Report(ScanProgress value)
        {
            Reports.Enqueue(value);
            onReport?.Invoke(value);
        }
    }
}
