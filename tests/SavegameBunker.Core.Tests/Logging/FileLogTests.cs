using System.Text.RegularExpressions;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Logging;

/// <summary>
/// The file log of APP-10: a line per entry, a level, rotation at 1 MB with five files kept, whole lines from many
/// threads, and a log that never stops the work it describes. Each test works in a temp folder.
/// </summary>
public sealed partial class FileLogTests : IDisposable
{
    private const string ActiveName = "savegamebunker.log";

    private readonly TempFolder _temp = new();
    private readonly PhysicalFileOperations _real = new(TimeProvider.System);
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));

    private AppLocations Locations => new(_temp.Combine("app"), _temp.Combine("local"));

    private string Folder => Path.Combine(Locations.LocalDataRoot, "logs");

    private string Active => Path.Combine(Folder, ActiveName);

    public void Dispose() => _temp.Dispose();

    private FileLog Log(LogLevel level = LogLevel.Info, IFileOperations? files = null) => new(files ?? _real, Locations, _clock, level);

    [GeneratedRegex(@"^savegamebunker-(\d{8}T\d{9})(?:-(\d+))?\.log$")]
    private static partial Regex RotatedName();

    /// <summary>Every log file in the order it was written: the rotated ones by timestamp and counter, then the active one.</summary>
    private IEnumerable<string> FilesInOrder()
    {
        if (!Directory.Exists(Folder))
        {
            return [];
        }

        var rotated = Directory.EnumerateFiles(Folder)
            .Select(f => (Path: f, Match: RotatedName().Match(Path.GetFileName(f))))
            .Where(x => x.Match.Success)
            .OrderBy(x => x.Match.Groups[1].Value, StringComparer.Ordinal)
            .ThenBy(x => x.Match.Groups[2].Success ? int.Parse(x.Match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : 0)
            .Select(x => x.Path);
        return File.Exists(Active) ? rotated.Append(Active) : rotated;
    }

    private IEnumerable<string> AllLines() => FilesInOrder().SelectMany(File.ReadAllLines);

    [Fact]
    [Trait("Behavior", "BHV-LOG-001")]
    public async Task A_line_is_a_utc_timestamp_a_level_and_a_message_and_line_breaks_become_spaces()
    {
        var log = Log();

        log.Write(LogLevel.Warning, "first\r\nsecond\tthird\u0007fourth\u2028fifth");
        log.Write(LogLevel.Error, "plain");
        await log.FlushAsync();

        Assert.Equal(
            ["2026-12-17T10:00:00.000Z warning first  second third fourth fifth", "2026-12-17T10:00:00.000Z error plain"],
            await File.ReadAllLinesAsync(Active, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-010")]
    public async Task The_log_folder_is_created_without_an_entry_so_it_can_be_opened_before_the_first_one()
    {
        var log = Log(LogLevel.Error);
        Assert.False(Directory.Exists(Folder));

        await log.EnsureFolderAsync();

        Assert.True(Directory.Exists(Folder));
        Assert.False(File.Exists(Active));
        log.Write(LogLevel.Error, "after");
        await log.FlushAsync();
        Assert.Single(await File.ReadAllLinesAsync(Active, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-002")]
    public async Task A_level_lets_through_itself_and_the_levels_above_and_a_change_applies_to_the_next_entry()
    {
        var log = Log(LogLevel.Info);

        log.Write(LogLevel.Debug, "dropped");
        log.Write(LogLevel.Info, "info");
        log.Write(LogLevel.Warning, "warning");
        log.Write(LogLevel.Error, "error");
        log.Level = LogLevel.Debug;
        log.Write(LogLevel.Debug, "now written");
        log.Level = LogLevel.Error;
        log.Write(LogLevel.Warning, "dropped again");
        log.Write(LogLevel.Error, "still written");
        await log.FlushAsync();

        Assert.Equal(
            ["info info", "warning warning", "error error", "debug now written", "error still written"],
            AllLines().Select(l => l[(l.IndexOf(' ', StringComparison.Ordinal) + 1)..]));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-002")]
    public async Task An_entry_below_the_level_creates_no_folder_and_no_file()
    {
        var log = Log(LogLevel.Error);

        log.Write(LogLevel.Info, "dropped");
        await log.FlushAsync();

        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-003")]
    public async Task Eight_threads_write_whole_lines_each_in_its_own_order_across_a_rotation()
    {
        var log = Log();
        var padding = new string('x', 1500);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(
            () =>
            {
                for (var i = 0; i < 200; i++)
                {
                    log.Write(LogLevel.Info, $"T{thread}-{i} {padding}");
                }
            },
            TestContext.Current.CancellationToken)));
        await log.FlushAsync();

        Assert.True(FilesInOrder().Count() >= 2, "the run must pass 1 MB so a rotation is inside it");
        var lines = AllLines().ToList();
        Assert.Equal(1600, lines.Count);
        var whole = new Regex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z info T(\d)-(\d+) x{1500}$");
        var last = new int[8];
        Array.Fill(last, -1);
        foreach (var line in lines)
        {
            var m = whole.Match(line);
            Assert.True(m.Success, "not a whole line: " + line[..Math.Min(line.Length, 80)]);
            var thread = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var number = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(last[thread] + 1, number);
            last[thread] = number;
        }

        Assert.All(last, n => Assert.Equal(199, n));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-004")]
    public async Task Passing_one_megabyte_rotates_and_seven_rotations_leave_the_active_file_and_the_four_newest()
    {
        var log = Log();
        var padding = new string('x', 100_000);

        for (var n = 1; n <= 80; n++)
        {
            log.Write(LogLevel.Info, $"n={n:D3} {padding}");
            await log.FlushAsync();
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        var files = FilesInOrder().ToList();
        Assert.Equal(5, files.Count);
        Assert.Equal(ActiveName, Path.GetFileName(files[^1]));
        Assert.All(files[..^1], f => Assert.Matches(RotatedName(), Path.GetFileName(f)));
        Assert.Equal(5, Directory.EnumerateFileSystemEntries(Folder).Count());

        // Eleven lines pass 1 MB, so rotation k holds 11(k-1)+1 to 11k: the newest four are rotations 4 to 7, then 78 to 80 are active.
        var numbers = AllLines().Select(l => int.Parse(l.Split("n=")[1][..3], System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(Enumerable.Range(34, 47), numbers);
        Assert.All(files[..^1], f => Assert.Equal(11, File.ReadAllLines(f).Length));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-005")]
    public async Task Two_rotations_inside_one_second_get_two_names_and_lose_nothing()
    {
        var log = Log();
        var padding = new string('x', 100_000);

        for (var n = 1; n <= 22; n++)
        {
            log.Write(LogLevel.Info, $"n={n:D3} {padding}");
            await log.FlushAsync();
        }

        var rotated = FilesInOrder().Where(f => Path.GetFileName(f) != ActiveName).ToList();
        Assert.Equal(2, rotated.Count);
        Assert.Equal(2, rotated.Select(Path.GetFileName).Distinct().Count());
        Assert.Equal(["savegamebunker-20261217T100000000.log", "savegamebunker-20261217T100000000-1.log"], rotated.Select(Path.GetFileName));
        Assert.Equal(
            Enumerable.Range(1, 22),
            AllLines().Select(l => int.Parse(l.Split("n=")[1][..3], System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-006")]
    public async Task A_folder_that_cannot_be_created_never_throws_and_the_next_entry_after_the_cause_is_gone_is_written()
    {
        Directory.CreateDirectory(Locations.LocalDataRoot);
        await File.WriteAllTextAsync(Folder, "a file where the folder should be", TestContext.Current.CancellationToken);
        var log = Log();

        log.Write(LogLevel.Info, "lost");
        await log.FlushAsync();
        File.Delete(Folder);
        log.Write(LogLevel.Info, "kept");
        await log.FlushAsync();

        Assert.Equal(["kept"], AllLines().Select(l => l[(l.LastIndexOf(' ') + 1)..]));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-006")]
    public async Task A_log_file_that_cannot_be_opened_never_throws_and_the_next_entry_after_the_cause_is_gone_is_written()
    {
        // A folder in the place of the file stops the open on every platform, as a lock held by another program does on Windows.
        Directory.CreateDirectory(Active);
        var log = Log();

        log.Write(LogLevel.Info, "lost");
        await log.FlushAsync();
        Directory.Delete(Active);
        log.Write(LogLevel.Info, "kept");
        await log.FlushAsync();

        Assert.Equal(["kept"], AllLines().Select(l => l[(l.LastIndexOf(' ') + 1)..]));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-006")]
    public async Task A_full_disk_loses_that_entry_only()
    {
        // Counted calls: 1 creates the folder, 2 is the first append, which fails like a full disk does.
        var log = Log(files: new FaultInjectingFileOperations(_real, FaultPlan.FailBefore(2)));

        log.Write(LogLevel.Info, "lost");
        await log.FlushAsync();
        log.Write(LogLevel.Info, "kept");
        await log.FlushAsync();

        Assert.Equal(["kept"], AllLines().Select(l => l[(l.LastIndexOf(' ') + 1)..]));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-007")]
    public async Task A_file_the_log_did_not_write_is_never_deleted()
    {
        Directory.CreateDirectory(Folder);
        string[] foreign = ["notes.txt", "other.log", "savegamebunker-notes.log", "savegamebunker-20261217.log", "savegamebunker.log.bak"];
        foreach (var name in foreign)
        {
            await File.WriteAllTextAsync(Path.Combine(Folder, name), "mine", TestContext.Current.CancellationToken);
        }

        var log = Log();
        var padding = new string('x', 100_000);
        for (var n = 1; n <= 80; n++)
        {
            log.Write(LogLevel.Info, $"n={n:D3} {padding}");
            await log.FlushAsync();
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.All(foreign, name => Assert.Equal("mine", File.ReadAllText(Path.Combine(Folder, name))));
        Assert.Equal(5, FilesInOrder().Count());
    }
}
