using System.Text;
using System.Text.Json.Nodes;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Settings;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Settings;

/// <summary>
/// <c>settings.json</c> under every rule of APP-09: every entry optional, an invalid entry falling back alone, an
/// unparsable file never written, unknown entries surviving, and a save that is atomic. Each test works in a temp
/// folder and never touches the real local data folder.
/// </summary>
public sealed class SettingsStoreTests : IDisposable
{
    private const string Full =
        """
        {
          "windowState": { "left": 10, "top": 20, "width": 800, "height": 600, "maximized": true, "lastGame": "ember" },
          "lastCatalog": "C:/games/games.json",
          "logLevel": "debug"
        }
        """;

    private static readonly SettingsData FullData = new(
        new WindowPlacement(10, 20, 800, 600, true),
        "ember",
        "C:/games/games.json",
        LogLevel.Debug);

    private readonly TempFolder _temp = new();
    private readonly PhysicalFileOperations _real = new(TimeProvider.System);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AppLocations Locations => new(_temp.Combine("app"), _temp.Combine("local"));

    private SettingsStore Store(IFileOperations? files = null) => new(files ?? _real, Locations);

    public void Dispose() => _temp.Dispose();

    private string Write(string text) => Write(Encoding.UTF8.GetBytes(text));

    private string Write(byte[] bytes)
    {
        var path = Store().FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static JsonObject Parse(string path) => (JsonObject)JsonNode.Parse(File.ReadAllBytes(path))!;

    /// <summary><see cref="Full"/> with the value at <paramref name="entry"/> replaced by the raw JSON <paramref name="rawValue"/>.</summary>
    private static string FullWith(string entry, string rawValue)
    {
        var root = (JsonObject)JsonNode.Parse(Full)!;
        var parts = entry.Split('.');
        var holder = parts.Length == 1 ? root : (JsonObject)root[parts[0]]!;
        holder[parts[^1]] = JsonNode.Parse(rawValue);
        return root.ToJsonString();
    }

    [Theory]
    [Trait("Behavior", "BHV-SETTINGS-001")]
    [InlineData("none")]
    [InlineData("{}")]
    [InlineData("""{ "futureEntry": { "a": 1 }, "another": [1, 2] }""")]
    [InlineData("""{ "windowState": {} }""")]
    [InlineData("bom")]
    public async Task A_missing_file_an_empty_object_and_unknown_entries_give_the_defaults(string content)
    {
        if (content == "bom")
        {
            Write([.. Encoding.UTF8.GetPreamble(), .. "{}"u8.ToArray()]);
        }
        else if (content != "none")
        {
            Write(content);
        }

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(SettingsData.Default, load.Data);
        Assert.False(load.Unparsable);
        Assert.Empty(load.InvalidEntries);
        Assert.Equal(LogLevel.Info, load.Data.LogLevel);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-001")]
    public async Task A_complete_file_loads_every_entry()
    {
        Write(Full);

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(FullData, load.Data);
        Assert.False(load.Unparsable);
        Assert.Empty(load.InvalidEntries);
    }

    private static SettingsData Expected(string entry) => entry switch
    {
        "windowState.left" or "windowState.top" or "windowState.width" or "windowState.height" => FullData with { Window = null },
        "windowState.maximized" => FullData with { Window = FullData.Window! with { Maximized = false } },
        "windowState.lastGame" => FullData with { LastGame = null },
        "windowState" => FullData with { Window = null, LastGame = null },
        "lastCatalog" => FullData with { LastCatalog = null },
        "logLevel" => FullData with { LogLevel = LogLevel.Info },
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    [Theory]
    [Trait("Behavior", "BHV-SETTINGS-002")]
    [InlineData("windowState.left", "\"left\"")]
    [InlineData("windowState.top", "true")]
    [InlineData("windowState.width", "0")]
    [InlineData("windowState.width", "-5")]
    [InlineData("windowState.height", "0")]
    [InlineData("windowState.height", "null")]
    [InlineData("windowState.left", "1e999")]
    [InlineData("windowState.top", "1e7")]
    [InlineData("windowState.maximized", "\"yes\"")]
    [InlineData("windowState.maximized", "1")]
    [InlineData("windowState.lastGame", "\"   \"")]
    [InlineData("windowState.lastGame", "5")]
    [InlineData("windowState", "[1, 2]")]
    [InlineData("lastCatalog", "\"\"")]
    [InlineData("lastCatalog", "7")]
    [InlineData("logLevel", "\"verbose\"")]
    [InlineData("logLevel", "3")]
    public async Task An_invalid_entry_falls_back_alone_and_is_named(string entry, string rawValue)
    {
        Write(FullWith(entry, rawValue));

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(Expected(entry), load.Data);
        Assert.False(load.Unparsable);
        Assert.Equal([entry], load.InvalidEntries);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-002")]
    public async Task Two_invalid_entries_are_both_named_and_the_rest_is_kept()
    {
        Write(FullWith("logLevel", "\"loud\"").Replace("\"C:/games/games.json\"", "42", StringComparison.Ordinal));

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(FullData with { LastCatalog = null, LogLevel = LogLevel.Info }, load.Data);
        Assert.Equal(["lastCatalog", "logLevel"], load.InvalidEntries.Order(StringComparer.Ordinal));
    }

    [Theory]
    [Trait("Behavior", "BHV-SETTINGS-003")]
    [InlineData("""{ "logLevel": "debug" """)]
    [InlineData("")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("{ // a comment\n \"logLevel\": \"debug\" }")]
    [InlineData("/* a comment */ { \"logLevel\": \"debug\" }")]
    [InlineData("""{ "logLevel": "debug", }""")]
    [InlineData("""{ "windowState": { "left": 1, }, "logLevel": "debug" }""")]
    [InlineData("""{ "logLevel": "debug", "logLevel": "info" }""")]
    [InlineData("""{ "windowState": { "left": 1, "left": 2 } }""")]
    public async Task A_file_that_does_not_parse_is_reported_and_stays_byte_identical(string content)
    {
        var path = Write(content);
        var before = await File.ReadAllBytesAsync(path, Ct);
        var store = Store();

        var load = await store.LoadAsync(Ct);
        var wrote = await store.SaveAsync(FullData, Ct);

        Assert.True(load.Unparsable);
        Assert.Equal(SettingsData.Default, load.Data);
        Assert.Empty(load.InvalidEntries);
        Assert.False(wrote);
        Assert.Equal(before, await File.ReadAllBytesAsync(path, Ct));
        Assert.Equal([path], Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(path)!));
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-004")]
    public async Task Unknown_entries_survive_a_save_with_their_values_and_their_order()
    {
        var path = Write(
            """
            {
              "zeta": 1,
              "windowState": { "extra": [1, 2], "left": 1, "top": 2, "width": 3, "height": 4, "maximized": false, "lastGame": "a", "other": "x" },
              "alpha": { "k": "v" },
              "lastCatalog": "old",
              "logLevel": "info",
              "omega": true
            }
            """);
        var store = Store();

        var wrote = await store.SaveAsync(FullData, Ct);

        Assert.True(wrote);
        var root = Parse(path);
        Assert.Equal(["zeta", "windowState", "alpha", "lastCatalog", "logLevel", "omega"], root.Select(p => p.Key));
        Assert.Equal(1, (int)root["zeta"]!);
        Assert.Equal("""{"k":"v"}""", root["alpha"]!.ToJsonString());
        Assert.True((bool)root["omega"]!);
        var window = (JsonObject)root["windowState"]!;
        Assert.Equal(["extra", "left", "top", "width", "height", "maximized", "lastGame", "other"], window.Select(p => p.Key));
        Assert.Equal("[1,2]", window["extra"]!.ToJsonString());
        Assert.Equal("x", (string)window["other"]!);
        Assert.Equal(FullData, (await store.LoadAsync(Ct)).Data);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-004")]
    public async Task A_value_that_is_null_removes_its_entry_and_keeps_the_unknown_ones()
    {
        var path = Write(
            """{ "windowState": { "left": 1, "top": 2, "width": 3, "height": 4, "lastGame": "a", "other": 9 }, "lastCatalog": "old", "keep": 1 }""");

        Assert.True(await Store().SaveAsync(new SettingsData(), Ct));

        var root = Parse(path);
        Assert.False(root.ContainsKey("lastCatalog"));
        Assert.Equal(["other"], ((JsonObject)root["windowState"]!).Select(p => p.Key));
        Assert.Equal(1, (int)root["keep"]!);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-004")]
    public async Task A_save_of_nothing_into_a_file_without_unknown_entries_drops_the_window_entry()
    {
        var path = Write(Full);

        Assert.True(await Store().SaveAsync(new SettingsData(), Ct));

        Assert.False(Parse(path).ContainsKey("windowState"));
        Assert.Equal(new SettingsData(), (await Store().LoadAsync(Ct)).Data);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-005")]
    public async Task Saving_and_loading_gives_equal_data_and_saving_twice_gives_equal_bytes()
    {
        var store = Store();

        Assert.True(await store.SaveAsync(FullData, Ct));
        var first = await File.ReadAllBytesAsync(store.FilePath, Ct);
        Assert.Equal(FullData, (await store.LoadAsync(Ct)).Data);
        Assert.True(await store.SaveAsync(FullData, Ct));

        Assert.Equal(first, await File.ReadAllBytesAsync(store.FilePath, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-006")]
    public async Task Twenty_saves_started_together_end_with_the_last_one_complete_and_no_temp_file_behind()
    {
        var store = Store();

        var saves = Enumerable.Range(0, 20)
            .Select(i => store.SaveAsync(FullData with { LastGame = "game" + i }, Ct))
            .ToList();
        var results = await Task.WhenAll(saves);

        Assert.All(results, r => Assert.True(r));
        Assert.Equal("game19", (await store.LoadAsync(Ct)).Data.LastGame);
        Assert.Equal([store.FilePath], Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(store.FilePath)!));
    }

    [Theory]
    [Trait("Behavior", "BHV-SETTINGS-007")]
    [InlineData(1, 1, true)]
    [InlineData(100_000, 100_000, true)]
    [InlineData(0, 100, false)]
    [InlineData(100, 0, false)]
    [InlineData(0.5, 100, false)]
    [InlineData(100_000.5, 100, false)]
    public async Task A_size_at_the_limit_is_valid_and_one_beside_it_is_not(double width, double height, bool valid)
    {
        Write(FullWith("windowState.width", width.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
            .Replace("\"height\":600", "\"height\":" + height.ToString("R", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(valid, load.Data.Window is not null);
        if (valid)
        {
            Assert.Equal(width, load.Data.Window!.Width);
            Assert.Equal(height, load.Data.Window.Height);
            Assert.Empty(load.InvalidEntries);
        }
        else
        {
            Assert.Single(load.InvalidEntries);
        }
    }

    [Theory]
    [Trait("Behavior", "BHV-SETTINGS-007")]
    [InlineData(-1920, -100_000, true)]
    [InlineData(0, 0, true)]
    [InlineData(100_000, 100_000, true)]
    [InlineData(-100_000.5, 0, false)]
    [InlineData(0, 100_000.5, false)]
    public async Task A_negative_position_is_valid_and_one_out_of_range_is_not(double left, double top, bool valid)
    {
        Write(FullWith("windowState.left", left.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
            .Replace("\"top\":20", "\"top\":" + top.ToString("R", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

        var load = await Store().LoadAsync(Ct);

        Assert.Equal(valid, load.Data.Window is not null);
        Assert.Equal(valid ? 0 : 1, load.InvalidEntries.Count);
        if (valid)
        {
            Assert.Equal(left, load.Data.Window!.Left);
            Assert.Equal(top, load.Data.Window.Top);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-007")]
    public async Task A_window_that_is_not_finite_is_not_saved_as_a_number_the_next_load_would_reject()
    {
        var store = Store();

        Assert.True(await store.SaveAsync(FullData with { Window = new WindowPlacement(double.NaN, 0, 800, 600, false) }, Ct));

        var load = await store.LoadAsync(Ct);
        Assert.False(load.Unparsable);
        Assert.Null(load.Data.Window);
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-008")]
    public async Task The_first_save_creates_the_data_folder_and_writes_no_comment_and_no_backup_folder()
    {
        var store = Store();
        Assert.False(Directory.Exists(Locations.LocalDataRoot));

        Assert.True(await store.SaveAsync(FullData, Ct));

        var text = await File.ReadAllTextAsync(store.FilePath, Ct);
        Assert.DoesNotContain("//", text.Replace("C:/games/games.json", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("/*", text, StringComparison.Ordinal);
        Assert.DoesNotContain("backupRoot", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["windowState", "lastCatalog", "logLevel"], Parse(store.FilePath).Select(p => p.Key));
        Assert.Equal("debug", (string)Parse(store.FilePath)["logLevel"]!);
        Assert.Equal([store.FilePath], Directory.EnumerateFileSystemEntries(Locations.LocalDataRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-SETTINGS-009")]
    public async Task An_error_or_a_crash_at_every_counted_call_of_a_save_leaves_the_old_or_the_new_file_always_parsable()
    {
        var oldText = Full.Replace("\"ember\"", "\"cinder\"", StringComparison.Ordinal);
        var newData = FullData with { LastGame = "ember", LogLevel = LogLevel.Warning };

        // Dry run: the new bytes, and how many counted calls a save makes.
        Reset(oldText);
        var dry = new FaultInjectingFileOperations(_real, FaultPlan.None);
        Assert.True(await Store(dry).SaveAsync(newData, Ct));
        var newBytes = await File.ReadAllBytesAsync(Store().FilePath, Ct);
        Assert.True(dry.CallLog.Count >= 3, "create folder, write temp, replace");

        foreach (var oldPresent in new[] { true, false })
        {
            foreach (var crash in new[] { false, true })
            {
                byte[]? oldBytes = null;
                bool? saved = null;

                var counted = await FaultHarness.ForEachCallIndexAsync(
                    planFor: n =>
                    {
                        oldBytes = Reset(oldPresent ? oldText : null);
                        saved = null;
                        return crash ? FaultPlan.CrashAfter(n) : FaultPlan.FailBefore(n);
                    },
                    runOnce: async wrapper => saved = await Store(wrapper).SaveAsync(newData, Ct),
                    assertAfter: async (n, wrapper) =>
                    {
                        var path = Store().FilePath;
                        if (!wrapper.Triggered)
                        {
                            Assert.True(saved);
                            Assert.Equal(newBytes, await File.ReadAllBytesAsync(path, Ct));
                            return;
                        }

                        if (File.Exists(path))
                        {
                            var bytes = await File.ReadAllBytesAsync(path, Ct);
                            Assert.NotNull(JsonNode.Parse(bytes));
                            Assert.True(
                                bytes.AsSpan().SequenceEqual(newBytes) || (oldBytes is not null && bytes.AsSpan().SequenceEqual(oldBytes)),
                                $"call {n}: the file is neither the old nor the new one");
                        }
                        else
                        {
                            Assert.False(oldPresent, $"call {n}: the old file is gone");
                        }

                        if (!crash)
                        {
                            Assert.False(saved);
                            Assert.DoesNotContain(
                                Directory.Exists(Locations.LocalDataRoot) ? Directory.EnumerateFileSystemEntries(Locations.LocalDataRoot) : [],
                                p => p.EndsWith(".tmp", StringComparison.Ordinal));
                        }
                    },
                    real: _real,
                    maxCalls: 20);

                Assert.Equal(dry.CallLog.Count, counted);
            }
        }
    }

    /// <summary>Puts the data folder back to one settings file, or to none; synchronous because the harness asks for its plan synchronously.</summary>
    private byte[]? Reset(string? text)
    {
        if (Directory.Exists(Locations.LocalDataRoot))
        {
            Directory.Delete(Locations.LocalDataRoot, recursive: true);
        }

        if (text is null)
        {
            return null;
        }

        Write(text);
        return File.ReadAllBytes(Store().FilePath);
    }
}
