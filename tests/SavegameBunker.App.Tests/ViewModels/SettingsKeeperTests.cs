using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-09 from the start to the close, on real files in a throwaway world: the window and the last game come back, an invalid entry is
/// used at its default and named in the log, a file that does not parse is reported and never written, and a failed save never keeps
/// the window open. Nothing here touches the real <c>%LOCALAPPDATA%</c> folder: <see cref="AppWorld"/> hands out its own locations.
/// </summary>
public sealed class SettingsKeeperTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<SettingsKeeper> LoadAsync(AppWorld world) =>
        SettingsKeeper.LoadAsync(world.Settings, world.Log, TimeSpan.FromSeconds(60), TimeProvider.System, Ct);

    private static Task WriteSettingsAsync(AppWorld world, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(world.SettingsFile)!);
        return File.WriteAllTextAsync(world.SettingsFile, json, Ct);
    }

    // The entries of the log file, once everything written so far has reached the disk.
    private static async Task<string[]> LogLinesAsync(AppWorld world)
    {
        await world.Log.FlushAsync();
        string file = Path.Combine(world.Log.Folder, "savegamebunker.log");
        return File.Exists(file) ? await File.ReadAllLinesAsync(file, Ct) : [];
    }

    private static async Task UntilAsync(ManualDispatcher ui, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in a minute.");
            ui.RunPending();
            await Task.Delay(1, Ct);
        }

        ui.RunPending();
    }

    private static FakeEngine Games() =>
        new(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value),
        };

    // Starts a shell over the fake engine and returns when the start has ended and the queue is idle.
    private static async Task<(ShellViewModel Shell, ManualDispatcher Ui, FakePlatform Platform)> StartAsync(SettingsKeeper keeper)
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var platform = new FakePlatform();
        var engine = Games();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform, gate, new FakeDialogs(gate), keeper);
        Task start = shell.StartAsync();
        await UntilAsync(ui, () => start.IsCompleted);
        await start;
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        return (shell, ui, platform);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-220")]
    public async Task A_window_closed_at_a_place_comes_back_at_that_place_in_that_size_and_state(bool maximized)
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper first = await LoadAsync(world);
        var placed = new WindowPlacement(-1500.5, 40, 1100, 640.25, maximized);

        first.NoteWindow(placed);
        Assert.True(await first.SaveAsync(Ct));

        SettingsKeeper second = await LoadAsync(world);
        Assert.Equal(placed, second.Window);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-221")]
    public async Task The_game_selected_at_close_is_selected_again_at_the_next_start()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper first = await LoadAsync(world);
        first.NoteGame("beta");
        Assert.True(await first.SaveAsync(Ct));

        SettingsKeeper second = await LoadAsync(world);
        (ShellViewModel shell, _, _) = await StartAsync(second);

        Assert.Equal(GameId.Create("beta"), shell.Rows.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-221")]
    public async Task A_last_game_that_is_gone_gives_the_rule_of_the_start_selection_the_first_game_of_the_list()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "windowState": { "lastGame": "zeta" } }""");

        (ShellViewModel shell, _, _) = await StartAsync(await LoadAsync(world));

        Assert.NotNull(shell.Rows.SelectedGameId);
        Assert.Equal(shell.Rows.InListOrder[0].Id, shell.Rows.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-221")]
    public async Task Closing_records_the_selected_game_and_the_window_and_a_save_writes_them()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await LoadAsync(world);
        (ShellViewModel shell, _, _) = await StartAsync(keeper);
        shell.Rows.SelectOnly(GameId.Create("gamma")!);

        shell.NoteClosing(new WindowPlacement(10, 20, 1000, 500, false));
        Assert.True(await keeper.SaveAsync(Ct));

        JsonObject saved = JsonNode.Parse(await File.ReadAllTextAsync(world.SettingsFile, Ct))!.AsObject();
        Assert.Equal("gamma", (string?)saved["windowState"]!["lastGame"]);
        Assert.Equal(1000, (double?)saved["windowState"]!["width"]);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task Two_invalid_entries_are_named_once_each_in_the_log_and_the_other_entries_are_used()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "windowState": { "left": 5, "top": 6, "width": -3, "height": 400, "maximized": false, "lastGame": "beta" }, "logLevel": "loud" }""");

        SettingsKeeper keeper = await LoadAsync(world);

        string[] lines = await LogLinesAsync(world);
        Assert.Single(lines, line => line.Contains("windowState", StringComparison.Ordinal));
        Assert.Single(lines, line => line.Contains("logLevel", StringComparison.Ordinal));
        Assert.Equal("beta", keeper.LastGame);
        Assert.Equal(LogLevel.Info, world.Log.Level);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task The_log_level_of_the_file_is_the_level_of_the_log()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "logLevel": "debug" }""");

        await LoadAsync(world);

        Assert.Equal(LogLevel.Debug, world.Log.Level);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task A_file_that_does_not_parse_is_reported_once_with_Open_folder_and_a_close_leaves_its_bytes_alone()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "windowState": { "left": """);
        byte[] before = await File.ReadAllBytesAsync(world.SettingsFile, Ct);
        SettingsKeeper keeper = await LoadAsync(world);
        Assert.True(keeper.Unparsable);

        (ShellViewModel shell, ManualDispatcher ui, FakePlatform platform) = await StartAsync(keeper);

        Assert.True(shell.Snackbar.IsVisible);
        Assert.Equal(Strings.Settings_Unparsable, shell.Snackbar.Text);
        Assert.Equal(Strings.Settings_OpenFolder, shell.Snackbar.ActionText);
        shell.Snackbar.ActionCommand.Execute(null);
        await shell.OpenTask;
        ui.RunPending();
        Assert.Equal([Path.GetDirectoryName(world.SettingsFile)!], platform.OpenedFolders);

        shell.NoteClosing(new WindowPlacement(1, 2, 1000, 500, false));
        Assert.False(await keeper.SaveAsync(Ct));
        Assert.Equal(before, await File.ReadAllBytesAsync(world.SettingsFile, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task A_readable_file_shows_no_snackbar_at_the_start()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "logLevel": "info" }""");

        (ShellViewModel shell, _, _) = await StartAsync(await LoadAsync(world));

        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task An_unknown_entry_is_still_in_the_file_after_a_start_and_a_close()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "future": { "a": [1, 2] }, "windowState": { "lastGame": "alpha" } }""");
        SettingsKeeper keeper = await LoadAsync(world);

        keeper.NoteWindow(new WindowPlacement(1, 2, 1000, 500, false));
        keeper.NoteGame("beta");
        Assert.True(await keeper.SaveAsync(Ct));

        JsonObject saved = JsonNode.Parse(await File.ReadAllTextAsync(world.SettingsFile, Ct))!.AsObject();
        Assert.Equal(2, saved["future"]!["a"]!.AsArray().Count);
        Assert.Equal("beta", (string?)saved["windowState"]!["lastGame"]);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task Nothing_is_written_when_nothing_the_keeper_owns_changed()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await LoadAsync(world);

        Assert.False(await keeper.SaveAsync(Ct));

        Assert.False(File.Exists(world.SettingsFile));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-222")]
    public async Task The_file_holds_only_the_window_with_the_last_game_the_last_list_and_the_log_level()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await LoadAsync(world);
        keeper.NoteWindow(new WindowPlacement(1, 2, 1000, 500, false));
        keeper.NoteGame("alpha");
        keeper.NoteCatalog("C:/lists/retro.json");

        Assert.True(await keeper.SaveAsync(Ct));

        string[] keys = [.. JsonNode.Parse(await File.ReadAllTextAsync(world.SettingsFile, Ct))!.AsObject().Select(entry => entry.Key)];
        Assert.Equal(["lastCatalog", "logLevel", "windowState"], keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-223")]
    public async Task A_settings_file_that_is_locked_at_close_gives_false_and_the_save_ends()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "logLevel": "info" }""");
        SettingsKeeper keeper = await LoadAsync(world);
        keeper.NoteGame("beta");

        // The file is held open without sharing, so the replace of the file is refused.
        using var held = new FileStream(world.SettingsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        bool saved = await keeper.SaveAsync(Ct).WaitAsync(Timeout, Ct);

        Assert.False(saved);
        string[] lines = await LogLinesAsync(world);
        Assert.Contains(lines, line => line.Contains("settings", StringComparison.OrdinalIgnoreCase) && line.Contains("not saved", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-223")]
    public async Task A_load_that_runs_out_of_time_gives_the_defaults_and_the_start_goes_on()
    {
        using AppWorld world = AppWorld.Create();
        var clock = new FakeTimeProvider();
        var never = new TaskCompletionSource<SettingsLoad>(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<SettingsKeeper> loading = SettingsKeeper.LoadAsync(_ => never.Task, world.Settings, world.Log, SettingsKeeper.LoadBound, clock, Ct);
        Assert.False(loading.IsCompleted);
        clock.Advance(SettingsKeeper.LoadBound + TimeSpan.FromMilliseconds(1));
        SettingsKeeper keeper = await loading.WaitAsync(Timeout, Ct);

        Assert.Null(keeper.Window);
        Assert.Null(keeper.LastGame);
        Assert.False(keeper.Unparsable);
        string[] lines = await LogLinesAsync(world);
        Assert.Contains(lines, line => line.Contains("settings", StringComparison.OrdinalIgnoreCase) && line.Contains("defaults", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-223")]
    public async Task A_load_that_ran_out_of_time_does_not_write_its_defaults_over_the_file_at_close()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "logLevel": "error", "windowState": { "left": 1, "top": 2, "width": 1000, "height": 500, "maximized": false, "lastGame": "alpha" } }""");
        SettingsKeeper keeper = await TimedOutAsync(world);
        keeper.NoteCatalog("C:/lists/retro.json");

        Assert.True(await keeper.SaveAsync(Ct));

        SettingsLoad saved = await world.Settings.LoadAsync(Ct);
        Assert.Equal(new SettingsData(new WindowPlacement(1, 2, 1000, 500, false), "alpha", "C:/lists/retro.json", LogLevel.Error), saved.Data);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-223")]
    public async Task What_a_run_noted_after_a_load_that_ran_out_of_time_is_still_saved()
    {
        using AppWorld world = AppWorld.Create();
        await WriteSettingsAsync(world, """{ "logLevel": "error", "windowState": { "lastGame": "alpha" } }""");
        SettingsKeeper keeper = await TimedOutAsync(world);
        keeper.NoteWindow(new WindowPlacement(5, 6, 1100, 600, true));
        keeper.NoteGame("beta");

        Assert.True(await keeper.SaveAsync(Ct));

        SettingsLoad saved = await world.Settings.LoadAsync(Ct);
        Assert.Equal(new SettingsData(new WindowPlacement(5, 6, 1100, 600, true), "beta", null, LogLevel.Error), saved.Data);
    }

    // A keeper whose read of the file did not end within the bound, so it runs on the defaults.
    private static async Task<SettingsKeeper> TimedOutAsync(AppWorld world)
    {
        var clock = new FakeTimeProvider();
        var never = new TaskCompletionSource<SettingsLoad>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<SettingsKeeper> loading = SettingsKeeper.LoadAsync(_ => never.Task, world.Settings, world.Log, SettingsKeeper.LoadBound, clock, Ct);
        clock.Advance(SettingsKeeper.LoadBound + TimeSpan.FromMilliseconds(1));
        return await loading.WaitAsync(Timeout, Ct);
    }
}
