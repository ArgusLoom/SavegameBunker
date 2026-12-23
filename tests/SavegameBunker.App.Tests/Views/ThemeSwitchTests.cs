using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Operations;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// The theme switch of the Settings menu (UI-SPEC section 7, D-01): the choice, what it does to the real window and that it lasts for
/// the run only. The theme is global to the test process, so every test that changes it puts it back.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ThemeSwitchTests(StaHost host)
{
    // The one window message the watcher of the library shares with Windows that needs no text: WM_THEMECHANGED.
    private const int ThemeChanged = 0x031A;

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool[] Flags(ThemeSwitcher theme) => [theme.IsFollow, theme.IsLight, theme.IsDark];

#pragma warning disable SYSLIB1054, CA5392 // LibraryImport needs unsafe code, which this project does not allow; one call does not justify it.
    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);
#pragma warning restore SYSLIB1054, CA5392

    // Tells one window of this test, and no other window of the machine, that the Windows theme changed.
    private static async Task ReportThemeChangeAsync(WindowRig rig)
    {
        SendMessage(new WindowInteropHelper(rig.Window).Handle, ThemeChanged, 0, 0);
        await rig.SettleAsync();
    }

    // What the library makes of the Windows setting of this machine, and the other one of light and dark. No setting is changed or assumed.
    private Task InThemeAsync(Func<ApplicationTheme, ApplicationTheme, Task> work) =>
        host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
            try
            {
                ApplicationThemeManager.ApplySystemTheme(updateAccent: false);
                ApplicationTheme system = ApplicationThemeManager.GetAppTheme();
                await work(system, system == ApplicationTheme.Dark ? ApplicationTheme.Light : ApplicationTheme.Dark);
            }
            finally
            {
                ApplicationThemeManager.Apply(before, WindowBackdropType.None, updateAccent: false);
            }
        });

    private static void Choose(WindowRig rig, ApplicationTheme theme) =>
        (theme == ApplicationTheme.Light ? rig.Shell.Theme.LightCommand : rig.Shell.Theme.DarkCommand).Execute(null);

    private static Color Token(ApplicationTheme theme, string name)
    {
        var tokens = new ResourceDictionary { Source = new Uri($"pack://application:,,,/SavegameBunker.App;component/Themes/Tokens.{theme}.xaml", UriKind.Absolute) };
        return (Color)tokens[$"SavegameBunker{name}Color"];
    }

    private static void AssertTheme(WindowRig rig, ApplicationTheme theme)
    {
        Assert.Equal(theme, ApplicationThemeManager.GetAppTheme());
        Assert.Equal(Token(theme, "Win"), ((SolidColorBrush)rig.Window.FindResource("SavegameBunkerWinBrush")).Color);
    }

    private static FakeEngine Games() =>
        new(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            StatusResult = game => Reports.Of(game.Value == "alpha" ? StatusVerdictKind.Changed : StatusVerdictKind.UpToDate, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
        };

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public void A_new_run_follows_Windows_and_each_command_sets_its_choice_and_its_check()
    {
        var theme = new ThemeSwitcher(new CommandGate());

        Assert.Equal(ThemeChoice.FollowWindows, theme.Choice);
        Assert.Equal([true, false, false], Flags(theme));

        theme.LightCommand.Execute(null);
        Assert.Equal(ThemeChoice.Light, theme.Choice);
        Assert.Equal([false, true, false], Flags(theme));

        theme.DarkCommand.Execute(null);
        Assert.Equal(ThemeChoice.Dark, theme.Choice);
        Assert.Equal([false, false, true], Flags(theme));

        theme.FollowCommand.Execute(null);
        Assert.Equal(ThemeChoice.FollowWindows, theme.Choice);
        Assert.Equal([true, false, false], Flags(theme));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public void The_theme_stays_usable_while_a_backup_runs_and_is_off_while_a_dialog_is_open()
    {
        FakeEngine engine = new(("alpha", "Alpha Quest"));
        using ShellViewModel shell = ShellRig.Create(engine, new ManualDispatcher(), TimeProvider.System, "C:/fake/games.json");
        var gate = shell.Gate;
        var theme = shell.Theme;

        gate.Refresh(new OperationState(1, null, OperationKind.Backup, QueuePhase.Running, null, false, TimeProvider.System.GetUtcNow()));
        Assert.True(theme.FollowCommand.CanExecute(null) && theme.LightCommand.CanExecute(null) && theme.DarkCommand.CanExecute(null));

        gate.SetDialogOpen(true);
        Assert.False(theme.FollowCommand.CanExecute(null) || theme.LightCommand.CanExecute(null) || theme.DarkCommand.CanExecute(null));

        gate.SetDialogOpen(false);
        Assert.True(theme.DarkCommand.CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-309")]
    public async Task The_theme_entries_stand_under_a_caption_and_show_one_check_mark_and_no_empty_box()
    {
        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            var menu = (ContextMenu)rig.Window.FindResource("SettingsMenu");
            menu.PlacementTarget = rig.Window;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Center;
            menu.DataContext = rig.Shell;
            menu.IsOpen = true;
            try
            {
                await rig.SettleAsync();

                // The word Theme is a caption like the one on top of the menu, not an entry that is off.
                TextBlock caption = menu.Items.OfType<TextBlock>().Single(block => block.Text == Strings.Menu_Theme);
                TextBlock top = menu.Items.OfType<TextBlock>().First(block => !ReferenceEquals(block, caption));
                Assert.Equal(top.FontSize, caption.FontSize);
                Assert.Same(top.Foreground, caption.Foreground);
                Assert.Equal(top.Margin, caption.Margin);
                Assert.DoesNotContain(menu.Items.OfType<MenuItem>(), item => Equals(item.Header, Strings.Menu_Theme));

                MenuItem[] entries = [.. menu.Items.OfType<MenuItem>().Where(item => item.IsCheckable)];
                Assert.Equal(3, entries.Length);
                foreach (MenuItem entry in entries)
                {
                    Border box = Visuals.Get<Border>(entry, "CheckBoxIconBorder");
                    Assert.Equal(Colors.Transparent.A, ((SolidColorBrush)box.BorderBrush).Color.A);
                    Assert.Equal(Colors.Transparent.A, ((SolidColorBrush)box.Background).Color.A);
                    TextBlock mark = Visuals.Get<TextBlock>(entry, "CheckBoxIcon");
                    Assert.Equal(entry.IsChecked, mark.Text.Length > 0);

                    var toggle = (IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(entry).GetPattern(PatternInterface.Toggle)!;
                    Assert.Equal(entry.IsChecked ? System.Windows.Automation.ToggleState.On : System.Windows.Automation.ToggleState.Off, toggle.ToggleState);
                }

                Assert.Single(entries, entry => entry.IsChecked);
            }
            finally
            {
                menu.IsOpen = false;
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public async Task A_click_on_an_entry_checks_it_alone_and_a_click_on_the_checked_one_leaves_it_checked()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            var settings = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, "SettingsButton");
            ContextMenu menu = settings.ContextMenu!;
            menu.PlacementTarget = settings;
            menu.IsOpen = true;
            await rig.SettleAsync();
            string[] headers = [Strings.Menu_ThemeFollow, Strings.Menu_ThemeLight, Strings.Menu_ThemeDark];
            MenuItem[] items = [.. menu.Items.OfType<MenuItem>().Where(item => headers.Contains((string)item.Header))];

            async Task ClickAsync(MenuItem item)
            {
                ((IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)!).Invoke();
                await rig.SettleAsync();
            }

            try
            {
                await ClickAsync(items[2]);
                Assert.Equal(ThemeChoice.Dark, rig.Shell.Theme.Choice);
                Assert.Equal([false, false, true], items.Select(item => item.IsChecked));

                await ClickAsync(items[2]);
                Assert.Equal([false, false, true], items.Select(item => item.IsChecked));

                await ClickAsync(items[0]);
                Assert.Equal(ThemeChoice.FollowWindows, rig.Shell.Theme.Choice);
                Assert.Equal([true, false, false], items.Select(item => item.IsChecked));
            }
            finally
            {
                rig.Shell.Theme.FollowCommand.Execute(null);
                menu.IsOpen = false;
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-295")]
    public async Task The_other_theme_repaints_the_window_at_once_and_stays_when_Windows_reports_a_change()
    {
        host.Binding.Clear();
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());

            // The message reaches the watcher of this window: while the app follows Windows it puts the Windows theme back.
            ApplicationThemeManager.Apply(other, WindowBackdropType.None, updateAccent: false);
            await ReportThemeChangeAsync(rig);
            AssertTheme(rig, system);

            Choose(rig, other);
            await rig.SettleAsync();
            AssertTheme(rig, other);

            await ReportThemeChangeAsync(rig);
            AssertTheme(rig, other);
        });
        Assert.Empty(host.Binding.Errors);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-295")]
    public async Task Follow_Windows_applies_the_Windows_theme_at_once_and_follows_it_again() =>
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            Choose(rig, other);
            await rig.SettleAsync();

            rig.Shell.Theme.FollowCommand.Execute(null);
            await rig.SettleAsync();
            AssertTheme(rig, system);

            ApplicationThemeManager.Apply(other, WindowBackdropType.None, updateAccent: false);
            await ReportThemeChangeAsync(rig);
            AssertTheme(rig, system);
        });

    [Fact]
    [Trait("Behavior", "BHV-UI-295")]
    public async Task After_several_switches_one_report_of_Windows_is_answered_once_and_a_chosen_theme_not_at_all() =>
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            int applied = 0;
            void Count(ApplicationTheme theme, Color accent) => applied++;

            async Task<int> AnswersAsync()
            {
                applied = 0;
                await ReportThemeChangeAsync(rig);
                return applied;
            }

            ApplicationThemeManager.Changed += Count;
            try
            {
                ThemeSwitcher theme = rig.Shell.Theme;
                foreach (var command in new[] { theme.LightCommand, theme.DarkCommand, theme.FollowCommand, theme.DarkCommand, theme.FollowCommand, theme.FollowCommand })
                {
                    command.Execute(null);
                    await rig.SettleAsync();
                }

                Assert.Equal(1, await AnswersAsync());

                Choose(rig, other);
                await rig.SettleAsync();
                Assert.Equal(0, await AnswersAsync());
            }
            finally
            {
                ApplicationThemeManager.Changed -= Count;
            }
        });

    [Fact]
    [Trait("Behavior", "BHV-UI-295")]
    public async Task A_choice_that_is_in_place_already_repaints_nothing() =>
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            int applied = 0;
            void Count(ApplicationTheme theme, Color accent) => applied++;
            ApplicationThemeManager.Changed += Count;
            try
            {
                // Following already; then the theme Windows is set to, twice.
                rig.Shell.Theme.FollowCommand.Execute(null);
                Choose(rig, system);
                Choose(rig, system);
                await rig.SettleAsync();
                Assert.Equal(0, applied);
                AssertTheme(rig, system);
            }
            finally
            {
                ApplicationThemeManager.Changed -= Count;
            }
        });

    [Fact]
    [Trait("Behavior", "BHV-UI-295")]
    public async Task After_a_switch_the_window_and_its_menus_look_as_if_they_were_opened_in_that_theme()
    {
        host.Binding.Clear();
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await ShownWithGamesAsync();
            string[] atStart = await PaintAsync(rig);
            AssertAccentButton(rig, system);

            Choose(rig, other);
            await rig.SettleAsync();
            AssertAccentButton(rig, other);
            string[] switched = await PaintAsync(rig);

            rig.Shell.Theme.FollowCommand.Execute(null);
            await rig.SettleAsync();
            string[] back = await PaintAsync(rig);
            AssertAccentButton(rig, system);

            // A second window that is opened while the other theme is already in place. The first window follows Windows again, so the
            // library does not put the Windows theme back when it starts to watch the second one.
            ApplicationThemeManager.Apply(other, WindowBackdropType.None, updateAccent: false);
            using WindowRig fresh = await ShownWithGamesAsync();
            Assert.Equal(other, ApplicationThemeManager.GetAppTheme());
            Choose(fresh, other);
            await fresh.SettleAsync();

            Assert.NotEqual(atStart, switched);
            Assert.Equal(await PaintAsync(fresh), switched);
            Assert.Equal(atStart, back);
        });
        Assert.Empty(host.Binding.Errors);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-296")]
    public async Task The_chosen_theme_is_not_written_and_the_next_window_follows_Windows()
    {
        using AppWorld world = AppWorld.Create();
        Task<SettingsKeeper> LoadAsync() => SettingsKeeper.LoadAsync(world.Settings, world.Log, TimeSpan.FromSeconds(60), TimeProvider.System, Ct);
        SettingsKeeper keeper = await LoadAsync();

        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(), settings: keeper, log: world.Log);
            rig.Shell.Theme.DarkCommand.Execute(null);
            await rig.SettleAsync();

            rig.Window.Close();
            await rig.UntilAsync(() => !rig.Window.IsLoaded);
        });
        Assert.True(await keeper.SaveAsync(Ct), "The close left nothing to write, so this test would prove nothing.");

        JsonObject written = JsonNode.Parse(await File.ReadAllTextAsync(world.SettingsFile, Ct))!.AsObject();
        Assert.DoesNotContain(Names(written), name => name.Contains("theme", StringComparison.OrdinalIgnoreCase));

        SettingsKeeper next = await LoadAsync();
        await InThemeAsync(async (system, other) =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(), settings: next, log: world.Log);
            Assert.Equal(ThemeChoice.FollowWindows, rig.Shell.Theme.Choice);
        });
    }

    // The band's "Back up 1 game" is filled with the accent of the theme: the fill comes from a brush of the library, not from a token.
    private static void AssertAccentButton(WindowRig rig, ApplicationTheme theme)
    {
        Button button = Visuals.All(rig.Window).OfType<Button>().Single(candidate => candidate is { IsVisible: true, Appearance: ControlAppearance.Primary, TemplatedParent: not TitleBar });
        Assert.Equal(Token(theme, "Accent"), ((SolidColorBrush)button.Background).Color);
    }

    // The names of every entry, also of the ones inside an entry.
    private static IEnumerable<string> Names(JsonObject entries) =>
        entries.SelectMany(entry => entry.Value is JsonObject inner ? Names(inner).Prepend(entry.Key) : [entry.Key]);

    private static async Task<WindowRig> ShownWithGamesAsync()
    {
        WindowRig rig = await WindowRig.OpenAsync(Games());
        rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows.Single(row => row.Name == "Alpha Quest");
        await rig.SettleAsync();
        await rig.Shell.Detail.ListingTask;
        await rig.SettleAsync();
        return rig;
    }

    // Every text, icon and filled box of the window, of the Settings menu and of a row's menu, each with its colour. The menus are
    // opened and closed again, so a second call shows what a menu that was made before looks like now.
    private static async Task<string[]> PaintAsync(WindowRig rig)
    {
        static string Colour(Brush? brush) => brush switch
        {
            null => "none",
            SolidColorBrush solid => solid.Color.ToString(CultureInfo.InvariantCulture),
            _ => brush.GetType().Name,
        };

        static IEnumerable<string> Painted(DependencyObject root) =>
            Visuals.All(root).Select(element => element switch
            {
                TextBlock { IsVisible: true, Text.Length: > 0 } text => $"text '{text.Text}' {Colour(text.Foreground)}",
                Border { IsVisible: true } border => $"box {Colour(border.Background)} {Colour(border.BorderBrush)}",
                System.Windows.Shapes.Shape { IsVisible: true } shape => $"shape {Colour(shape.Fill)}",
                _ => string.Empty,
            }).Where(line => line.Length > 0);

        List<string> painted = [.. Painted(rig.Window)];
        Button settings = Visuals.Get<Button>(rig.Window, "SettingsButton");
        ListBoxItem row = Visuals.All(rig.Window).OfType<ListBoxItem>().First(item => item.ContextMenu is not null);
        foreach (FrameworkElement owner in new FrameworkElement[] { settings, row })
        {
            ContextMenu menu = owner.ContextMenu!;
            menu.PlacementTarget = owner;
            menu.IsOpen = true;
            await rig.SettleAsync();
            string[] lines = [.. Painted(menu)];
            Assert.Contains(lines, line => line.StartsWith("text ", StringComparison.Ordinal));
            painted.AddRange(lines);
            menu.IsOpen = false;
            await rig.SettleAsync();
        }

        return [.. painted];
    }
}
