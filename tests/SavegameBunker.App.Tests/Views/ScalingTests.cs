using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-14: the dialogs at 125 and 150 percent, at the window's minimum size and in both themes. Each dialog keeps its title and its
/// buttons in view; what does not fit between them scrolls.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ScalingTests(StaHost host)
{
    // 85 characters, about as long as a game's name gets.
    private const string LongName = "The Extraordinary Chronicles of the Northern Lighthouse Keeper - Definitive Edition X";

    // The id names the save folder and the backup folder of the fake game: a long path with no place to break it.
    private const string LongId = "theextraordinarychroniclesofthenorthernlighthousekeeperdefinitiveedition";

    public static TheoryData<double, ApplicationTheme> Cases()
    {
        TheoryData<double, ApplicationTheme> data = [];
        foreach (double factor in Scaling.Factors)
        {
            data.Add(factor, ApplicationTheme.Light);
            data.Add(factor, ApplicationTheme.Dark);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task About_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, rig =>
        {
            rig.Shell.AboutCommand.Execute(null);
            return Task.CompletedTask;
        });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_unexpected_error_dialog_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, rig =>
        {
            rig.Shell.ReportUnexpected(new InvalidOperationException("The disk is full."), CrashActivity.Background);
            return Task.CompletedTask;
        });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Add_a_game_with_a_long_name_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.AddGame.Command.Execute(null);
                return Task.CompletedTask;
            },
            async (rig, dialog) =>
            {
                var content = Assert.IsType<AddGameViewModel>(((DialogRequest)dialog.DataContext).Content);
                Visuals.Get<TextBox>(dialog, "AddGameName").Text = LongName;
                Visuals.Get<TextBox>(dialog, "FolderBox").Text = "D:/Saves/" + LongName;
                await content.Choice.Settled;
                await rig.UntilAsync(() => content.AddState.IsEnabled);
            });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Remove_from_list_with_a_long_name_and_long_paths_wraps_them_and_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.RemoveGame.Command.Execute(Assert.Single(rig.Shell.Rows.Rows));
                return Task.CompletedTask;
            },
            (rig, dialog) =>
            {
                Assert.True(dialog.ActualWidth <= 560, $"The dialog is {dialog.ActualWidth} wide.");
                var body = Visuals.Get<ItemsControl>(dialog, "DialogBody");
                TextBlock paragraph = Visuals.All(body).OfType<TextBlock>().Single();
                Assert.Contains(LongId, paragraph.Text, StringComparison.Ordinal);

                // Lines of 20: the two paths without one space in them take several, and none of them reaches past the dialog.
                Assert.True(paragraph.ActualHeight >= 80, $"The paths did not wrap: {paragraph.ActualHeight} high.");
                Rect bounds = paragraph.TransformToAncestor(dialog).TransformBounds(new Rect(paragraph.RenderSize));
                Assert.True(bounds.Right <= dialog.ActualWidth + 0.5, $"The text ends at {bounds.Right} of {dialog.ActualWidth}.");
                return Task.CompletedTask;
            },
            new FakeEngine((LongId, LongName)));

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-270")]
    public async Task The_card_of_a_dragged_folder_with_a_long_path_stays_inside_the_window(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        DirectoryInfo root = Directory.CreateTempSubdirectory("sgb-drop-");
        string folder = root.CreateSubdirectory(LongName).FullName;
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor);
            await rig.Window.DropTarget.EnterAsync([folder]);
            await rig.SettleAsync();

            Scaling.AssertFits(Visuals.Get<FrameworkElement>(rig.Window, "DropCard"), rig.Window);
            Scaling.AssertFits(Visuals.Get<FrameworkElement>(rig.Window, "DropBorder"), rig.Window);
            Assert.Empty(host.Binding.Errors);
        }));
        root.Delete(recursive: true);
    }

    private async Task AssertDialogFitsAsync(
        double factor, ApplicationTheme theme, Func<WindowRig, Task> open, Func<WindowRig, ShellDialog, Task>? fill = null, FakeEngine? engine = null)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            await open(rig);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            if (fill is not null)
            {
                await fill(rig, dialog);
            }

            await rig.SettleAsync();

            // A dialog that has to scroll opens at the top of its middle part, not wherever a focus on the way left it.
            Assert.Equal(0, Visuals.Get<ScrollViewer>(dialog, "DialogScroll").VerticalOffset);
            Scaling.AssertFits(dialog, rig.Window);
            Assert.Empty(host.Binding.Errors);
        }));
    }

    private static async Task<WindowRig> OpenSmallAsync(AppWorld world, double factor, FakeEngine? engine = null)
    {
        WindowRig rig = await WindowRig.OpenAsync(engine ?? new FakeEngine(("alpha", "Alpha Quest")), log: world.Log);
        rig.Window.Width = rig.Window.MinWidth;
        rig.Window.Height = rig.Window.MinHeight;
        Scaling.Apply(rig.Window, factor);
        await rig.SettleAsync();
        return rig;
    }

    // ---- that the check can fail

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.5, false)]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task A_probe_of_900_units_beside_the_About_dialog_fits_at_100_percent_and_not_at_150(double factor, bool fits)
    {
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor);
            rig.Shell.AboutCommand.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));

            // In the layer of the dialogs, not in the dialog box: the box is 560 wide at most and would cut the probe at any factor.
            var probe = new Border { Width = 900, Height = 1, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRowSpan(probe, 4);
            ((Grid)rig.Window.Content).Children.Add(probe);
            await rig.SettleAsync();

            Exception? cut = Record.Exception(() => Scaling.AssertFits(probe, rig.Window));
            Assert.Equal(fits, cut is null);
        });
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.5, false)]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task An_edge_on_the_window_edge_is_inside_and_half_a_unit_past_it_is_cut_off(double past, bool fits)
    {
        await host.InvokeAsync(async () =>
        {
            var button = new Button { Width = 100, Height = 20 };
            var canvas = new Canvas();
            canvas.Children.Add(button);
            // Without a resize border the content is as large as the window, so its edge is the window's edge.
            var window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, UseLayoutRounding = false, Width = 400, Height = 300, Content = canvas };
            Visuals.ShowOffScreen(window);
            try
            {
                Canvas.SetLeft(button, canvas.ActualWidth - button.Width + past);
                Canvas.SetTop(button, canvas.ActualHeight - button.Height);
                await Visuals.SettleAsync(window);

                Exception? cut = Record.Exception(() => Scaling.AssertFits(canvas, window));
                Assert.Equal(fits, cut is null);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task A_menu_takes_the_scale_although_it_is_a_popup_of_its_own()
    {
        await host.InvokeAsync(async () =>
        {
            var target = new Border { Width = 100, Height = 20 };
            var window = new Window { Width = 400, Height = 300, Content = target };
            Visuals.ShowOffScreen(window);
            var item = new MenuItem { Header = "One entry of a menu" };
            var menu = new ContextMenu { PlacementTarget = target };
            menu.Items.Add(item);
            try
            {
                menu.IsOpen = true;
                await Visuals.SettleAsync(window);
                Assert.Equal(item.ActualWidth, WidthOnScreen(item), 0.5);

                Scaling.ApplyToPopup(menu, 1.5);
                await Visuals.SettleAsync(window);

                Assert.Equal(item.ActualWidth * 1.5, WidthOnScreen(item), 0.5);
            }
            finally
            {
                menu.IsOpen = false;
                window.Close();
            }
        });
    }

    // How wide an element is drawn: its width under every transform up to the root of its own visual tree.
    private static double WidthOnScreen(FrameworkElement element)
    {
        DependencyObject root = element;
        while (VisualTreeHelper.GetParent(root) is { } parent)
        {
            root = parent;
        }

        return element.TransformToAncestor((Visual)root).TransformBounds(new Rect(element.RenderSize)).Width;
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
}
