using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-09, UI-SPEC section 12.1: where the main window opens. The decision is a pure function of the saved place and the screen, so
/// every case here is a number in and a number out; the window tests below it prove the two callers, the start and the close.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class WindowPlacerTests(StaHost host)
{
    private static readonly Rect Screen = new(0, 0, 1920, 1080);
    private static readonly Size Minimum = new(1000, 500);
    private static readonly Size Normal = new(1200, 760);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static WindowPlacement Place(WindowPlacement? saved, Rect? screen = null, Rect? primary = null) =>
        WindowPlacer.Place(saved, [screen ?? Screen], primary ?? screen ?? Screen, Minimum, Normal);

    private static void AssertDefaultCentred(WindowPlacement placed, Rect screen)
    {
        Assert.Equal(Normal.Width, placed.Width);
        Assert.Equal(Normal.Height, placed.Height);
        Assert.Equal(screen.Left + ((screen.Width - placed.Width) / 2), placed.Left);
        Assert.Equal(screen.Top + ((screen.Height - placed.Height) / 2), placed.Top);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_place_on_the_screen_is_kept_as_it_is()
    {
        var saved = new WindowPlacement(100, 50, 1100, 600, false);

        Assert.Equal(saved, Place(saved));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_maximized_window_keeps_its_normal_bounds_and_its_state()
    {
        var saved = new WindowPlacement(100, 50, 1100, 600, true);

        Assert.Equal(saved, Place(saved));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void No_saved_place_gives_the_default_size_centred()
    {
        AssertDefaultCentred(Place(null), Screen);
        Assert.False(Place(null).Maximized);
    }

    [Theory]
    [InlineData(5000, 5000)]
    [InlineData(-5000, 100)]
    [InlineData(100, -4000)]
    [InlineData(1900, 1060)]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_place_that_is_on_no_screen_gives_the_default_size_centred(double left, double top)
    {
        // The last case shows a corner of 20 by 20 units: too little to reach the window, so it counts as gone.
        AssertDefaultCentred(Place(new WindowPlacement(left, top, 1100, 600, false)), Screen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_place_on_a_second_screen_left_of_the_first_is_kept_while_that_screen_is_there_and_dropped_when_it_is_gone()
    {
        var saved = new WindowPlacement(-1500, 50, 1100, 600, false);

        Assert.Equal(saved, Place(saved, new Rect(-1920, 0, 3840, 1080), Screen));
        AssertDefaultCentred(Place(saved), Screen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_place_whose_title_bar_is_above_the_screen_gives_the_default_although_its_lower_part_shows()
    {
        // Left on a screen above the first one, which is gone now: the last 50 units reach the screen, but nothing to drag the window by.
        AssertDefaultCentred(Place(new WindowPlacement(100, -900, 1100, 950, false)), Screen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_place_in_a_corner_that_no_screen_shows_gives_the_default()
    {
        Rect[] screens = [Screen, new Rect(1920, 0, 2560, 1440)];
        var corner = new WindowPlacement(100, 1150, 1100, 600, false);
        var beside = new WindowPlacement(2000, 1150, 1100, 600, false);

        AssertDefaultCentred(WindowPlacer.Place(corner, screens, Screen, Minimum, Normal), Screen);
        Assert.Equal(beside, WindowPlacer.Place(beside, screens, Screen, Minimum, Normal));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void The_screens_are_scaled_from_pixels_to_the_units_of_the_window()
    {
        Rect[] pixels = [new Rect(0, 0, 3840, 2160), new Rect(-1920, 0, 1920, 1080)];

        Assert.Equal([new Rect(0, 0, 1920, 1080), new Rect(-960, 0, 960, 540)], Screens.Scale(pixels, new Rect(-960, 0, 2880, 1080)));
        var all = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Assert.Equal(all, Screens.InUnitsOf(all).Aggregate(Rect.Empty, Rect.Union));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_window_larger_than_the_screen_gives_the_default_size_centred()
    {
        AssertDefaultCentred(Place(new WindowPlacement(0, 0, 2500, 1500, false)), Screen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_size_below_the_minimum_becomes_the_minimum_at_the_same_corner()
    {
        WindowPlacement placed = Place(new WindowPlacement(100, 100, 400, 300, false));

        Assert.Equal(new WindowPlacement(100, 100, 1000, 500, false), placed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void A_maximized_window_whose_normal_place_is_gone_still_opens_maximized_at_the_default_size()
    {
        WindowPlacement placed = Place(new WindowPlacement(9000, 9000, 1100, 600, true));

        AssertDefaultCentred(placed, Screen);
        Assert.True(placed.Maximized);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public void The_default_size_never_exceeds_a_small_screen_and_is_never_below_the_minimum()
    {
        var small = new Rect(0, 0, 1024, 728);

        WindowPlacement placed = Place(null, small);

        Assert.Equal(new WindowPlacement(0, 0, 1024, 728, false), placed);
    }

    private static ShellViewModel ShellWith(SettingsKeeper keeper, out DialogHost dialogs)
    {
        var gate = new CommandGate();
        dialogs = DialogHost.ForCurrentThread(gate);
        return ShellRig.Create(new FakeEngine(("alpha", "Alpha Quest")), new ManualDispatcher(), TimeProvider.System, "C:/fake/games.json", null, gate, dialogs, keeper);
    }

    private static async Task<SettingsKeeper> KeeperAsync(AppWorld world, string? json)
    {
        if (json is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(world.SettingsFile)!);
            await File.WriteAllTextAsync(world.SettingsFile, json, Ct);
        }

        return await SettingsKeeper.LoadAsync(world.Settings, world.Log, TimeSpan.FromSeconds(60), TimeProvider.System, Ct);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public async Task The_window_is_created_at_the_saved_place_before_it_is_shown()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await KeeperAsync(world, """{ "windowState": { "left": 12, "top": 14, "width": 1000, "height": 520, "maximized": false } }""");
        await host.InvokeAsync(() =>
        {
            ShellViewModel shell = ShellWith(keeper, out DialogHost dialogs);
            var window = new MainWindow(shell, dialogs);
            try
            {
                Assert.Equal(12, window.Left);
                Assert.Equal(14, window.Top);
                Assert.Equal(1000, window.Width);
                Assert.Equal(520, window.Height);
                Assert.Equal(WindowState.Normal, window.WindowState);
                Assert.False(window.IsVisible);
            }
            finally
            {
                window.Close();
                shell.Dispose();
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public async Task A_saved_maximized_state_is_applied_before_the_window_is_shown()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await KeeperAsync(world, """{ "windowState": { "left": 12, "top": 14, "width": 1000, "height": 520, "maximized": true } }""");
        await host.InvokeAsync(() =>
        {
            ShellViewModel shell = ShellWith(keeper, out DialogHost dialogs);
            var window = new MainWindow(shell, dialogs);
            try
            {
                Assert.Equal(WindowState.Maximized, window.WindowState);
                Assert.Equal(1000, window.Width);
            }
            finally
            {
                window.Close();
                shell.Dispose();
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public async Task A_window_without_settings_keeps_its_own_size_and_place()
    {
        await host.InvokeAsync(() =>
        {
            var gate = new CommandGate();
            DialogHost dialogs = DialogHost.ForCurrentThread(gate);
            ShellViewModel shell = ShellRig.Create(new FakeEngine(), new ManualDispatcher(), TimeProvider.System, "C:/fake/games.json", null, gate, dialogs);
            var window = new MainWindow(shell, dialogs);
            try
            {
                Assert.Equal(1200, window.Width);
                Assert.Equal(760, window.Height);
                Assert.Equal(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
            }
            finally
            {
                window.Close();
                shell.Dispose();
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-220")]
    public async Task Closing_the_window_hands_its_restored_place_and_the_selected_game_to_the_settings()
    {
        using AppWorld world = AppWorld.Create();
        SettingsKeeper keeper = await KeeperAsync(world, null);
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
            var ui = new ManualDispatcher();
            var gate = new CommandGate();
            DialogHost dialogs = DialogHost.ForCurrentThread(gate);
            ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", null, gate, dialogs, keeper);
            var window = new MainWindow(shell, dialogs);
            Visuals.ShowOffScreen(window);
            await shell.LoadAsync(Ct);
            ui.RunPending();
            shell.Rows.SelectOnly(GameId.Create("beta")!);
            await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
            Rect restore = window.RestoreBounds;

            window.Close();
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            while (window.IsLoaded)
            {
                Assert.True(DateTime.UtcNow < end, "The window did not close in 30 seconds.");
                ui.RunPending();
                await Task.Delay(10, Ct);
            }

            Assert.Equal(new WindowPlacement(restore.Left, restore.Top, restore.Width, restore.Height, false), keeper.Window);
            Assert.Equal("beta", keeper.LastGame);
            shell.Dispose();
        });
    }
}
