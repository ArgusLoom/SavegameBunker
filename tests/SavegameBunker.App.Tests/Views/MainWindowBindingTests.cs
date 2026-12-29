using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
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
        NotLoaded,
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

    private static readonly string[] AddGameButtons = ["AddGameButton", "FirstRunAddButton", "NoMatchAddButton"];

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
                WindowState.NotLoaded => new FakeEngine { Fatal = OperationError.Of(ErrorCode.CatalogMalformed, "C:/fake/games.json") },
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

        if (state == WindowState.NotLoaded)
        {
            // The games list could not be used: its reason and Refresh in the centre, no first-run screen, no columns, no band.
            Assert.False(firstRun.IsVisible);
            Assert.False(columns.IsVisible);
            Assert.False(band.IsVisible);
            Assert.True(Visuals.Get<FrameworkElement>(window, "NotLoaded").IsVisible);
            Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.CatalogMalformed, "C:/fake/games.json")), Visuals.Get<TextBlock>(window, "NotLoadedText").Text);
            Assert.True(Visuals.Get<Wpf.Ui.Controls.Button>(window, "NotLoadedRefresh").IsEnabled);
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
    public async Task The_Find_games_entry_point_is_visible_and_on_without_a_tooltip_and_a_dropped_folder_is_accepted()
    {
        host.Binding.Clear();
        string folder = Directory.CreateTempSubdirectory("sgb-drop-").FullName;
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            var button = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, "FindGamesButton");
            Assert.True(button.IsVisible);
            Assert.True(button.IsEnabled);
            Assert.Null(button.ToolTip);

            Assert.True(rig.Window.AllowDrop);
            await rig.Window.DropTarget.EnterAsync([folder]);
            await rig.SettleAsync();
            Assert.True(rig.Window.DropTarget.Accepts);
            Assert.Empty(host.Binding.Errors);
        });
        Directory.Delete(folder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-143")]
    public async Task The_first_run_shows_the_centre_message_without_a_band_and_offers_Find_games_first()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine());
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "FirstRun").IsVisible);
            Assert.False(Visuals.Get<FrameworkElement>(rig.Window, "Band").IsVisible);
            Assert.Equal("Keep your game saves safe", Visuals.Get<TextBlock>(rig.Window, "FirstRunTitle").Text);
            var button = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, "FirstRunFindButton");
            Assert.True(button.IsEnabled);
            Assert.Null(button.ToolTip);
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, button.Appearance);

            Assert.Empty(host.Binding.Errors);
        });
    }

    [Theory]
    [InlineData("AddGameButton")]
    [InlineData("FirstRunAddButton")]
    [InlineData("NoMatchAddButton")]
    [Trait("Behavior", "BHV-UI-257")]
    public async Task Each_Add_a_game_entry_point_opens_the_dialog_and_the_others_are_off_while_it_is_open(string name)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = name == "FirstRunAddButton" ? new FakeEngine() : ThreeGames();
            // No backup rows: rows of the detail pane that leave the tree on a change of selection write a binding trace of their own
            // (a known trace of the detail pane), which is not what this test is about.
            engine.Listing = _ => new ArchiveListing(true, []);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            if (name == "NoMatchAddButton")
            {
                rig.Shell.Rows.SearchText = "zzz";
                await rig.SettleAsync();
            }

            Button button = Visuals.Get<Button>(rig.Window, name);
            Assert.True(button.IsVisible);
            Assert.True(button.IsEnabled, name + " is off.");
            Assert.Null(button.ToolTip);

            Invoke(button);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(dialog => Visuals.Find<TextBox>(dialog, "AddGameName") is not null));
            Assert.All(AddGameButtons, other => Assert.False(Visuals.Get<Button>(rig.Window, other).IsEnabled, other + " is on behind a dialog."));

            // The game the dialog adds is listed and selected, also from the first run and from a search that found nothing.
            ShellDialog open = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            var content = Assert.IsType<AddGameViewModel>(((DialogRequest)open.DataContext).Content);
            Visuals.Get<TextBox>(open, "AddGameName").Text = "Delta Force";
            Visuals.Get<TextBox>(open, "FolderBox").Text = "D:/Saves/Delta";
            await content.Choice.Settled;
            await rig.UntilAsync(() => content.AddState.IsEnabled);
            Invoke(Visuals.All(open).OfType<Button>().Single(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:add"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted && rig.Shell.Rows.SelectedRow?.Name == "Delta Force");

            Assert.False(Visuals.Get<FrameworkElement>(rig.Window, "FirstRun").IsVisible);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "GameList").IsVisible);
            Assert.False(rig.Shell.Rows.HasNoMatch);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-257")]
    public async Task The_Add_a_game_entry_points_are_off_while_a_backup_runs_and_when_the_games_list_could_not_be_loaded()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = ThreeGames();
            FakeEngine.Gate gate = engine.Hold();
            using (WindowRig running = await WindowRig.OpenAsync(engine))
            {
                running.Shell.Rows.SelectOnly(Id("alpha"));
                running.Shell.BackUpCommand.Execute(null);
                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                await running.SettleAsync();
                Assert.All(AddGameButtons, name => Assert.False(Visuals.Get<Button>(running.Window, name).IsEnabled, name + " is on while a backup runs."));

                gate.Release();
                await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                await running.SettleAsync();
                Assert.All(AddGameButtons, name => Assert.True(Visuals.Get<Button>(running.Window, name).IsEnabled, name + " stayed off."));
            }

            using WindowRig notLoaded = await WindowRig.OpenAsync(new FakeEngine { Fatal = OperationError.Of(ErrorCode.CatalogMalformed, "C:/fake/games.json") });
            await notLoaded.UntilAsync(() => notLoaded.Shell.ShowListNotLoaded);
            Assert.All(AddGameButtons, name => Assert.False(Visuals.Get<Button>(notLoaded.Window, name).IsEnabled, name + " is on without a games list."));
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-283")]
    public async Task Both_Find_games_entry_points_are_off_while_a_backup_runs_while_a_dialog_is_open_and_without_a_games_list()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            string[] entries = ["FindGamesButton", "FirstRunFindButton"];
            FakeEngine engine = ThreeGames();
            // No backup rows, as in the Add a game case above.
            engine.Listing = _ => new ArchiveListing(true, []);
            FakeEngine.Gate gate = engine.Hold();
            using (WindowRig rig = await WindowRig.OpenAsync(engine))
            {
                void AssertEntries(bool on, string when) =>
                    Assert.All(entries, name => Assert.True(Visuals.Get<Button>(rig.Window, name).IsEnabled == on, name + " is " + (on ? "off " : "on ") + when));

                rig.Shell.Rows.SelectOnly(Id("alpha"));
                rig.Shell.BackUpCommand.Execute(null);
                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                await rig.SettleAsync();
                AssertEntries(false, "while a backup runs.");

                gate.Release();
                await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                await rig.SettleAsync();
                AssertEntries(true, "after the backup.");

                Invoke(Visuals.Get<Button>(rig.Window, "AddGameButton"));
                await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(dialog => dialog.IsLoaded));
                AssertEntries(false, "behind a dialog.");
                ShellDialog open = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
                Invoke(Visuals.All(open).OfType<Button>().Single(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:cancel"));
                await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted && !Visuals.All(rig.Window).OfType<ShellDialog>().Any());
                await rig.SettleAsync();
                AssertEntries(true, "after the dialog.");
            }

            using WindowRig notLoaded = await WindowRig.OpenAsync(new FakeEngine { Fatal = OperationError.Of(ErrorCode.CatalogMalformed, "C:/fake/games.json") });
            await notLoaded.UntilAsync(() => notLoaded.Shell.ShowListNotLoaded);
            Assert.All(entries, name => Assert.False(Visuals.Get<Button>(notLoaded.Window, name).IsEnabled, name + " is on without a games list."));
            Assert.Empty(host.Binding.Errors);
        });
    }

    private static void Invoke(Button button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!).Invoke();

    [Theory]
    [InlineData(ErrorCode.CatalogMalformed)]
    [InlineData(ErrorCode.CatalogUnreadable)]
    [Trait("Behavior", "BHV-UI-187")]
    public async Task A_games_list_that_could_not_be_loaded_says_once_in_the_centre_to_choose_Refresh(ErrorCode code)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine { Fatal = OperationError.Of(code, "C:/fake/games.json") });
            await rig.UntilAsync(() => rig.Shell.ShowListNotLoaded);
            var centre = Visuals.Get<FrameworkElement>(rig.Window, "NotLoaded");
            string[] shown = [.. Visuals.All(centre).OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text)];
            Assert.Equal(1, shown.Count(text => text.Contains("choose Refresh", StringComparison.Ordinal)));
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-251")]
    public async Task The_first_run_icon_is_256_wide_and_gives_way_when_the_window_is_at_its_minimum_height()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine());
            var icon = Visuals.Get<Image>(rig.Window, "FirstRunIcon");
            Assert.Equal(256, icon.MaxHeight);

            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();

            var hint = Visuals.Get<FrameworkElement>(rig.Window, "FirstRunHint");
            var status = Visuals.Get<FrameworkElement>(rig.Window, "StatusBar");
            var text = Visuals.Get<FrameworkElement>(rig.Window, "FirstRunTitle");
            double Top(FrameworkElement element) => element.TransformToAncestor(rig.Window).Transform(default).Y;
            Assert.True(icon.ActualHeight >= 100, $"The icon is only {icon.ActualHeight} high.");
            Assert.True(Top(icon) >= 40, "The icon is cut at the top, where the title bar's row ends.");
            Assert.True(Top(icon) + icon.ActualHeight <= Top(text), "The icon is cut at the bottom.");
            Assert.True(Top(hint) + hint.ActualHeight + 24 <= Top(status), "The hint stands too close to the status bar.");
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
            Assert.Equal(new Size(1200, 760), rig.StartSize);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "ListColumn").ActualWidth is >= 340 and <= 440);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-240")]
    public async Task Every_row_stands_under_the_header_of_its_group_after_the_checks_and_after_a_backup()
    {
        await host.InvokeAsync(async () =>
        {
            // All three have a backup, so all three start in "Backed up"; the checks then move alpha and gamma.
            FakeEngine engine = ThreeGames();
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            rig.Shell.Rows.SelectOnly(Id("alpha"));
            await rig.SettleAsync();
            AssertGroups(list, rig.Shell.Rows);
            Assert.Equal(GameGroup.NeedsYou, rig.Shell.Rows.Find(Id("alpha"))!.Group);
            Assert.Equal([rig.Shell.Rows.Find(Id("alpha"))], list.SelectedItems.Cast<RowViewModel>());

            engine.StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value);
            rig.Shell.BackUpCommand.Execute(null);
            await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
            await rig.SettleAsync();
            Assert.Equal(GameGroup.BackedUp, rig.Shell.Rows.Find(Id("alpha"))!.Group);
            AssertGroups(list, rig.Shell.Rows);
            Assert.Equal([rig.Shell.Rows.Find(Id("alpha"))], list.SelectedItems.Cast<RowViewModel>());
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-240")]
    public async Task Rows_that_change_their_group_in_any_order_keep_the_order_of_the_view_model()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = new([.. Enumerable.Range(0, 12).Select(index => ($"g{index:00}", $"Game {index:00}"))]);
            StatusVerdictKind[] kinds = [StatusVerdictKind.UpToDate, StatusVerdictKind.Changed, StatusVerdictKind.NeverBackedUp, StatusVerdictKind.NoSaveData];
            int shift = 0;
            engine.StatusResult = game =>
            {
                StatusVerdictKind kind = kinds[(int.Parse(game.Value[1..], System.Globalization.CultureInfo.InvariantCulture) * 5 + shift) % kinds.Length];
                return kind == StatusVerdictKind.NoSaveData
                    ? Reports.Of(kind, SaveFolderState.NoSaves, game: game.Value)
                    : Reports.Of(kind, newest: kind == StatusVerdictKind.NeverBackedUp ? null : new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified), game: game.Value);
            };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            for (shift = 0; shift < kinds.Length; shift++)
            {
                rig.Shell.RefreshCommand.Execute(null);
                await rig.Shell.RefreshTask.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                await rig.SettleAsync();
                AssertGroups(list, rig.Shell.Rows);
                Assert.Equal(3, list.Items.Groups!.Count);
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-124")]
    public async Task Select_all_leaves_the_games_of_a_folded_group_out()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            rig.Shell.Rows.SetCollapsed(GameGroup.BackedUp, collapsed: true);
            await rig.SettleAsync();

            // The key marks the change as the user's; the command is what Ctrl+A runs.
            list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, Environment.TickCount, Key.A) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            list.SelectAll();
            await rig.SettleAsync();

            Assert.Equal([Id("alpha"), Id("gamma")], rig.Shell.Rows.SelectedIds);
            Assert.Equal(2, list.SelectedItems.Count);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-245")]
    public async Task The_reason_of_a_failed_game_can_be_read_in_its_detail_pane()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = ThreeGames();
            engine.BackUpResult = request => request.Game.Value == "alpha"
                ? EnsureBackupResult.Failed(OperationError.Of(ErrorCode.SaveFolderUnreadable, "C:/fake/saves/alpha"))
                : engine.Created(request.Game);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(Id("alpha"));
            rig.Shell.BackUpGamesCommand.Execute(null);
            await engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
            await rig.SettleAsync();

            string message = Assert.Single(rig.Shell.Detail.Notices).Message;
            var notices = Visuals.Get<ItemsControl>(rig.Window, "DetailNotices");
            TextBlock text = Assert.Single(Visuals.All(notices).OfType<TextBlock>(), block => block.Text == message);
            Assert.True(text.IsVisible && text.ActualHeight > 0);
        });
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-246")]
    public async Task The_controls_of_the_library_wear_the_accent_of_the_tokens_unchanged(ApplicationTheme theme)
    {
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            var accent = (Color)Application.Current.Resources["SavegameBunkerAccentColor"];
            Wpf.Ui.Controls.Button primary = Visuals.All(Visuals.Get<ItemsControl>(rig.Window, "BandButtons")).OfType<Wpf.Ui.Controls.Button>().First(button => button.IsVisible);
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, primary.Appearance);
            Assert.Equal(accent, ((SolidColorBrush)primary.Background).Color);

            rig.Shell.Rows.SetActivity(Id("alpha"), RowActivity.Running, 64);
            await rig.SettleAsync();
            ProgressBar bar = Visuals.All(Visuals.Get<ListView>(rig.Window, "GameList")).OfType<ProgressBar>().Single(candidate => candidate.IsVisible);
            Assert.Equal(accent, ((SolidColorBrush)bar.Foreground).Color);
        }));
    }

    private static void AssertGroups(ListView list, RowListViewModel rows)
    {
        (GameGroup, string)[] shown = [.. list.Items.Groups!.Cast<CollectionViewGroup>().SelectMany(group => group.Items.Cast<RowViewModel>().Select(row => ((GameGroup)group.Name, row.Id.Value)))];
        Assert.Equal([.. rows.Rows.Select(row => (row.Group, row.Id.Value))], shown);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-241")]
    public async Task The_selected_row_wears_the_tint_and_the_bar_of_the_tokens()
    {
        await host.InvokeAsync(async () => await InThemeAsync(ApplicationTheme.Dark, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            rig.Shell.Rows.SelectOnly(Id("beta"));
            await rig.SettleAsync();
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            ListViewItem item = Visuals.All(list).OfType<ListViewItem>().Single(row => row.IsSelected);
            Assert.Same(Application.Current.Resources["SavegameBunkerSelBrush"], Visuals.Get<Border>(item, "Chrome").Background);
            Assert.Same(Application.Current.Resources["SavegameBunkerAccentBrush"], Visuals.Get<Border>(item, "Bar").Background);
            Assert.True(Visuals.Get<Border>(item, "Bar").IsVisible);
        }));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-242")]
    public async Task The_row_of_a_running_backup_shows_a_bar_with_its_percent()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            rig.Shell.Rows.SetActivity(Id("alpha"), RowActivity.Running, 64);
            await rig.SettleAsync();
            ProgressBar[] bars = [.. Visuals.All(Visuals.Get<ListView>(rig.Window, "GameList")).OfType<ProgressBar>().Where(bar => bar.IsVisible)];
            ProgressBar shown = Assert.Single(bars);
            Assert.Equal(64, shown.Value);
            Assert.Equal(40, shown.ActualWidth);
            Assert.Same(rig.Shell.Rows.Find(Id("alpha")), shown.DataContext);

            rig.Shell.Rows.SetActivity(Id("alpha"), RowActivity.None, null);
            await rig.SettleAsync();
            Assert.False(shown.IsVisible);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-243")]
    public async Task The_multi_view_shows_the_tiles_of_the_games_and_their_state_in_its_colour()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            rig.Shell.Rows.SetSelection([Id("alpha"), Id("beta")], Id("alpha"));
            await rig.SettleAsync();
            var tiles = Visuals.Get<ItemsControl>(rig.Window, "MultiTiles");
            Assert.Equal(["AQ", "BR"], Visuals.All(tiles).OfType<TextBlock>().Select(text => text.Text));
            var card = Visuals.Get<ItemsControl>(rig.Window, "MultiList");
            TextBlock state = Visuals.All(card).OfType<TextBlock>().Single(text => text.Text == rig.Shell.Rows.Find(Id("alpha"))!.ListText);
            Assert.Same(Application.Current.Resources["SavegameBunkerWarnBrush"], state.Foreground);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-244")]
    public async Task The_title_bar_names_the_app_and_its_version()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(ThreeGames());
            Wpf.Ui.Controls.TitleBar bar = Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.TitleBar>().Single();
            Assert.Equal("SavegameBunker 2.0", bar.Title);
            Assert.Equal("SavegameBunker", rig.Window.Title);
        });
    }

    private sealed class SampleModel
    {
        public string Present { get; } = "here";
    }
}
