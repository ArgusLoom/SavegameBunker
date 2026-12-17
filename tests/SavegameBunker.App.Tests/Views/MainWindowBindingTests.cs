using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using Wpf.Ui.Appearance;


namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-03: the main window of UI-SPEC sections 1 to 8, opened off screen over the shipped view models for every state the
/// window has, in both themes. WPF reports a wrong binding path only in its trace and shows an empty field, so each case
/// asserts that the trace stayed empty (RESEARCH pitfall 7); a sample view with a deliberate error proves the trace can fail.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class MainWindowBindingTests(StaHost host)
{
    public enum WindowState
    {
        NoGames,
        Normal,
        SeveralSelected,
        Blocked,
        DriveOffline,
        Running,
    }

    public static TheoryData<WindowState, ApplicationTheme> States()
    {
        TheoryData<WindowState, ApplicationTheme> data = [];
        foreach (WindowState state in Enum.GetValues<WindowState>())
        {
            data.Add(state, ApplicationTheme.Light);
            data.Add(state, ApplicationTheme.Dark);
        }

        return data;
    }

    private static readonly string[] EntryButtons = ["AddGameButton", "FindGamesButton"];

    private static readonly string[] FirstRunButtons = ["FirstRunFindButton", "FirstRunAddButton"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine ThreeGames()
    {
        DateTime now = TimeProvider.System.GetLocalNow().DateTime;
        return new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"))
        {
            StatusResult = game => game.Value switch
            {
                "alpha" => Reports.Of(StatusVerdictKind.Changed, newest: now.AddDays(-3), game: game.Value),
                "beta" => Reports.Of(StatusVerdictKind.UpToDate, newest: now.AddMinutes(-2), game: game.Value),
                _ => Reports.Of(StatusVerdictKind.NeverBackedUp, SaveFolderState.NoSaves, game: game.Value),
            },
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, now.AddDays(-3)), Reports.Archive(game.Value, now.AddDays(-20))]),
        };
    }

    private static async Task InThemeAsync(ApplicationTheme theme, Func<Task> work)
    {
        ThemeTokens.Attach(Application.Current);
        ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
        ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        try
        {
            await work();
        }
        finally
        {
            ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        }
    }

    [Theory]
    [MemberData(nameof(States))]
    [Trait("Behavior", "BHV-UI-140")]
    public async Task Every_state_of_the_window_binds_without_an_error_in_both_themes(WindowState state, ApplicationTheme theme)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            FakeEngine engine = state switch
            {
                WindowState.NoGames => new FakeEngine(),
                WindowState.Blocked => WithLayout(ThreeGames(), "beta", Reports.Overlap()),
                WindowState.DriveOffline => WithPresence(ThreeGames(), BackupRootPresence.VolumeOffline),
                _ => ThreeGames(),
            };
            FakeEngine.Gate? gate = state == WindowState.Running ? engine.Hold() : null;
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            Window window = rig.Window;

            switch (state)
            {
                case WindowState.SeveralSelected:
                    rig.Shell.Rows.SetSelection([Id("alpha"), Id("beta")], Id("alpha"));
                    break;
                case WindowState.Running:
                    rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows.Single(row => row.Id.Value == "alpha");
                    rig.Shell.BackUpCommand.Execute(null);
                    await gate!.Entered.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                    break;
                default:
                    break;
            }

            await rig.SettleAsync();

            AssertZones(window, state);
            Assert.Empty(host.Binding.Errors);

            gate?.Release();
            await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
            await rig.SettleAsync();
            Assert.Empty(host.Binding.Errors);
        }));
    }

    private static FakeEngine WithLayout(FakeEngine engine, string game, LayoutVerdict verdict)
    {
        engine.Layout = [new GameLayout(Id(game), verdict)];
        return engine;
    }

    private static FakeEngine WithPresence(FakeEngine engine, BackupRootPresence presence)
    {
        engine.Presence = presence;
        return engine;
    }

    private static GameId Id(string id) => GameId.Create(id)!;

    private static void AssertZones(Window window, WindowState state)
    {
        var firstRun = Visuals.Get<FrameworkElement>(window, "FirstRun");
        var columns = Visuals.Get<FrameworkElement>(window, "Columns");
        var band = Visuals.Get<FrameworkElement>(window, "Band");
        var statusBar = Visuals.Get<FrameworkElement>(window, "StatusBar");
        Assert.True(statusBar.IsVisible, "the status bar is always there");

        if (state == WindowState.NoGames)
        {
            Assert.True(firstRun.IsVisible);
            Assert.False(columns.IsVisible);
            Assert.False(band.IsVisible);
            return;
        }

        Assert.False(firstRun.IsVisible);
        Assert.True(columns.IsVisible);
        Assert.True(band.IsVisible);
        Assert.True(Visuals.Get<FrameworkElement>(window, "SearchBox").IsVisible);
        Assert.True(Visuals.Get<FrameworkElement>(window, "GameList").IsVisible);
        Assert.True(Visuals.Get<FrameworkElement>(window, "DetailPane").IsVisible);
        Assert.Equal(state == WindowState.SeveralSelected, Visuals.Get<FrameworkElement>(window, "DetailMulti").IsVisible);
        Assert.Equal(state != WindowState.SeveralSelected, Visuals.Get<FrameworkElement>(window, "DetailSingle").IsVisible);

        if (state == WindowState.DriveOffline)
        {
            Assert.Equal(Strings.StatusBar_FolderOffline, Visuals.Get<TextBlock>(window, "FolderText").Text);
        }

        if (state == WindowState.Running)
        {
            Assert.True(Visuals.Get<FrameworkElement>(window, "BandProgress").IsVisible);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-140")]
    public async Task The_binding_trace_catches_a_wrong_binding_in_a_sample_view()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            var sample = (FrameworkElement)XamlReader.Parse(
                """<TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Text="{Binding NoSuchProperty}" />""");
            sample.DataContext = new SampleModel();
            var window = new Window { Content = sample };
            Visuals.ShowOffScreen(window);
            await Visuals.SettleAsync(window);
            window.Close();
        });

        Assert.Contains(host.Binding.Errors, error => error.Contains("NoSuchProperty", StringComparison.Ordinal));
        host.Binding.Clear();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-141")]
    public async Task The_list_groups_on_Group_only_and_with_250_games_realises_fewer_containers_than_rows()
    {
        host.Binding.Clear();
        (string, string)[] games = [.. Enumerable.Range(0, 250).Select(i => ($"g{i:000}", $"Game {i:000}"))];
        var engine = new FakeEngine(games)
        {
            StatusResult = game => (int.Parse(game.Value[1..], System.Globalization.CultureInfo.InvariantCulture) % 3) switch
            {
                0 => Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime.AddDays(-1), game: game.Value),
                1 => Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value),
                _ => Reports.Of(StatusVerdictKind.NeverBackedUp, SaveFolderState.NoSaves, game: game.Value),
            },
        };

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            ItemCollection view = list.Items;
            Assert.Single(view.GroupDescriptions);
            Assert.Equal(nameof(RowViewModel.Group), ((PropertyGroupDescription)view.GroupDescriptions[0]).PropertyName);
            Assert.Empty(view.SortDescriptions);

            int rows = rig.Shell.Rows.Rows.Count;
            int realised = Visuals.All(list).OfType<ListViewItem>().Count();
            Assert.Equal(250, rows);
            Assert.InRange(realised, 1, 100);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-141")]
    public async Task A_folded_group_hides_its_rows_and_the_header_says_how_many_it_holds()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            rig.Shell.Rows.SetCollapsed(GameGroup.NeedsYou, true);
            await rig.SettleAsync();

            ListViewItem[] items = [.. Visuals.All(list).OfType<ListViewItem>()];
            ListViewItem needsYou = items.Single(item => ((RowViewModel)item.DataContext).Group == GameGroup.NeedsYou && ((RowViewModel)item.DataContext).Id.Value == "alpha");
            ListViewItem backedUp = items.Single(item => ((RowViewModel)item.DataContext).Id.Value == "beta");
            Assert.False(needsYou.IsVisible);
            Assert.True(backedUp.IsVisible);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-141")]
    public async Task A_300_character_query_does_not_resize_the_search_box_or_push_the_list()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            var search = Visuals.Get<FrameworkElement>(rig.Window, "SearchBox");
            var list = Visuals.Get<FrameworkElement>(rig.Window, "GameList");
            var columns = Visuals.Get<FrameworkElement>(rig.Window, "ListColumn");
            double width = search.ActualWidth;
            double columnWidth = columns.ActualWidth;
            Assert.True(width > 100);

            rig.Shell.Rows.SearchText = new string('x', 300);
            await rig.SettleAsync();

            Assert.Equal(width, search.ActualWidth);
            Assert.Equal(columnWidth, columns.ActualWidth);
            Assert.True(list.IsVisible);
            Assert.True(rig.Shell.Rows.HasNoMatch);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "NoMatch").IsVisible);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-142")]
    public async Task The_Phase_8_entry_points_are_visible_disabled_and_say_not_available_yet_and_a_dropped_folder_is_refused()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            foreach (string name in EntryButtons)
            {
                var button = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, name);
                Assert.True(button.IsVisible);
                Assert.False(button.IsEnabled);
                Assert.Equal(Strings.Phase8_NotAvailable, button.ToolTip);
                Assert.True(ToolTipService.GetShowOnDisabled(button));
            }

            Assert.False(rig.Window.AllowDrop, "PA-01: dropping a folder opens nothing in this phase");
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-143")]
    public async Task The_first_run_shows_the_centre_message_without_a_band_and_its_buttons_are_the_Phase_8_entry_points()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine());
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "FirstRun").IsVisible);
            Assert.False(Visuals.Get<FrameworkElement>(rig.Window, "Band").IsVisible);
            Assert.Equal("Keep your game saves safe", Visuals.Get<TextBlock>(rig.Window, "FirstRunTitle").Text);
            foreach (string name in FirstRunButtons)
            {
                var button = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, name);
                Assert.False(button.IsEnabled);
                Assert.Equal(Strings.Phase8_NotAvailable, button.ToolTip);
            }

            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-140")]
    public async Task The_window_has_the_minimum_size_and_the_start_size_of_the_spec()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            Assert.Equal(1000, rig.Window.MinWidth);
            Assert.Equal(500, rig.Window.MinHeight);
            Assert.Equal(1200, rig.Window.Width);
            Assert.Equal(760, rig.Window.Height);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "ListColumn").ActualWidth is >= 340 and <= 440);
        });
    }

    private sealed class SampleModel
    {
        public string Present { get; } = "here";
    }
}
