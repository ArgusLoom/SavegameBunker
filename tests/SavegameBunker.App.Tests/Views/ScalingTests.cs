using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Scan;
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
    public Task About_with_the_line_of_the_guide_link_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.AboutCommand.Execute(null);
                return Task.CompletedTask;
            },
            async (rig, dialog) =>
            {
                var about = Assert.IsType<AboutViewModel>(((DialogRequest)dialog.DataContext).Content);
                await about.OpenGuideCommand.ExecuteAsync(null);
                await rig.SettleAsync();
                Assert.True(Visuals.Get<TextBlock>(dialog, "AboutGuideStatus").IsVisible);

                // The press scrolls a low dialog to the line (its own test below); the check of the whole dialog starts at the top.
                Visuals.Get<ScrollViewer>(dialog, "DialogScroll").ScrollToTop();
            });

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-297")]
    public async Task At_150_percent_the_line_of_the_guide_link_is_scrolled_into_view_when_it_appears(ApplicationTheme theme)
    {
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, 1.5);
            rig.Shell.AboutCommand.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            await rig.SettleAsync();

            // The player scrolls to the link, no further, and presses it.
            var guide = Visuals.All(dialog).OfType<ButtonBase>().Single(button => AutomationProperties.GetAutomationId(button) == "AboutOpenGuide");
            var scroll = Visuals.Get<ScrollViewer>(dialog, "DialogScroll");
            Rect link = guide.TransformToAncestor(scroll).TransformBounds(new Rect(guide.RenderSize));
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + link.Bottom - scroll.ViewportHeight);
            await rig.SettleAsync();
            var about = Assert.IsType<AboutViewModel>(((DialogRequest)dialog.DataContext).Content);
            await about.OpenGuideCommand.ExecuteAsync(null);
            await rig.SettleAsync();

            var line = Visuals.Get<TextBlock>(dialog, "AboutGuideStatus");
            Rect place = line.TransformToAncestor(scroll).TransformBounds(new Rect(line.RenderSize));
            Assert.True(place.Top > -0.5 && place.Bottom < scroll.ActualHeight + 0.5, $"The line at {place} is not in view of {scroll.ActualHeight}.");
        }));
    }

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
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_scanning_dialog_of_Find_games_stays_inside_the_window(double factor, ApplicationTheme theme)
    {
        var hold = new FakeEngine.Gate();
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, progress) =>
            {
                progress!.Report(new ScanProgress(3, 500, 12, LongName));
                return new ScanResult([], [], 0);
            },
            GamesScanHold = hold,
        };
        return AssertDialogFitsAsync(factor, theme, Find, async (rig, dialog) =>
        {
            await rig.UntilAsync(() => Visuals.Get<TextBlock>(dialog, "ScanCurrent").Text.Length > 0);
        }, engine);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Nothing_found_by_Find_games_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, Find);

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_results_of_Find_games_scroll_in_their_list_and_keep_the_count_and_the_buttons_in_view(double factor, ApplicationTheme theme)
    {
        // Two hundred characters of folder, and twelve games with names of 85.
        string folder = "C:/Users/Player/" + string.Join("/", Enumerable.Repeat("Another folder of saves", 8));
        ScanHit[] hits =
        [
            .. Enumerable.Range(10, 12).Select(number =>
                new ScanHit("new-" + number, number + LongName[2..], folder + "/" + number, 1, 45_000_000, DateTime.UtcNow.AddDays(-number))),
        ];
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, _) => new ScanResult(hits, [.. KnownGamesCatalog.All.Take(6).Select(game => game.Id)], 4),
        };
        return AssertDialogFitsAsync(
            factor,
            theme,
            Find,
            async (rig, dialog) =>
            {
                await AssertResultsAsync(rig, dialog);
                TextBlock detail = Visuals.All(dialog).OfType<TextBlock>().First(text => text.Name == "FindHitDetail");
                Assert.Equal(TextTrimming.CharacterEllipsis, detail.TextTrimming);
                TextBlock name = Visuals.All(dialog).OfType<TextBlock>().First(text => text.Name == "FindHitName");
                Assert.Equal(TextTrimming.CharacterEllipsis, name.TextTrimming);
                Assert.Equal(name.Text, name.ToolTip);

                // Opened, a row tells in the place of the list and nothing leaves the window; one row is open at a time.
                var already = Visuals.Get<ToggleButton>(dialog, "FindAlready");
                var leftOut = Visuals.Get<ToggleButton>(dialog, "FindLeftOut");
                leftOut.IsChecked = true;
                await rig.SettleAsync();
                Scaling.AssertFits(dialog, rig.Window);
                await AssertResultsAsync(rig, dialog);
                var names = Visuals.Get<ScrollViewer>(dialog, "FindLeftOutList");
                Assert.True(names.IsVisible && names.ViewportHeight >= 36, $"The left-out games show {names.ViewportHeight}, less than one.");
                already.IsChecked = true;
                await rig.SettleAsync();
                Assert.False(leftOut.IsChecked);
                Assert.True(Visuals.Get<TextBlock>(dialog, "FindAlreadyNote").IsVisible);
                Scaling.AssertFits(dialog, rig.Window);
                await AssertResultsAsync(rig, dialog);
            },
            engine);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_delete_question_with_a_long_name_and_long_path_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            async rig =>
            {
                rig.Shell.Rows.SelectOnly(GameId.Create(LongId)!);
                await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 1);
                rig.Shell.DeleteBackup.Command.Execute(rig.Shell.Detail.Backups[0]);
            },
            engine: OneBackup());

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-291")]
    public async Task A_backup_row_with_a_note_keeps_its_text_and_both_buttons_inside_the_card(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            FakeEngine engine = OneBackup();
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            GameId game = GameId.Create(LongId)!;
            rig.Shell.Rows.SelectOnly(game);
            await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 1);
            StoredArchive archive = rig.Shell.Detail.Backups[0].Archive;
            rig.Shell.Rows.Find(game)!.SetRestored(new RestoreSession(archive.TakenAt, archive.TakenAt, archive.FullPath));
            rig.Shell.Detail.Reword();
            await rig.UntilAsync(() => rig.Shell.Detail.Backups is [{ Note: not null }]);

            var card = Visuals.Get<FrameworkElement>(rig.Window, "BackupsCard");
            card.BringIntoView();
            await rig.SettleAsync();
            Rect Place(FrameworkElement element) => element.TransformToAncestor(card).TransformBounds(new Rect(element.RenderSize));
            Button[] buttons =
            [
                .. Visuals.All(card).OfType<Button>().Where(button => AutomationProperties.GetAutomationId(button) is "BackupRestoreButton" or "BackupDeleteButton"),
            ];
            Assert.Equal(2, buttons.Length);
            Assert.All(buttons, button =>
            {
                Rect place = Place(button);
                Assert.True(place.Width >= 30 && place.Left >= 0 && place.Right <= card.ActualWidth + 0.5, $"A button is at {place} of {card.ActualWidth}.");
            });
            double buttonsStart = buttons.Min(button => Place(button).Left);
            var note = Visuals.Get<TextBlock>(card, "BackupNote");
            TextBlock[] texts = [.. Visuals.All(card).OfType<TextBlock>().Where(text => text.DataContext is BackupEntry && !Visuals.All(card).OfType<Button>().Any(button => Visuals.All(button).Contains(text)))];
            Assert.Contains(note, texts);
            Assert.All(texts.Where(text => text.IsVisible), text =>
            {
                Assert.True(LayoutInformation.GetLayoutClip(text) is null, $"'{text.Text}' is cut off.");
                Assert.True(Place(text).Right <= buttonsStart + 0.5, $"'{text.Text}' at {Place(text)} runs under the buttons at {buttonsStart}.");
            });
            Assert.Empty(host.Binding.Errors);
        }));
    }

    private static FakeEngine OneBackup() =>
        new((LongId, LongName))
        {
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, new DateTime(2026, 11, 9, 8, 15, 0, DateTimeKind.Unspecified), size: 598_000_000)]),
        };

    private static Task Find(WindowRig rig)
    {
        rig.Shell.FindGames.Command.Execute(null);
        return Task.CompletedTask;
    }

    // The count, Select all and Select none are seen without any scrolling, the dialog itself does not scroll, and the list does, with
    // at least one whole row in view.
    private static async Task AssertResultsAsync(WindowRig rig, ShellDialog dialog)
    {
        await rig.SettleAsync();
        var middle = Visuals.Get<ScrollViewer>(dialog, "DialogScroll");
        Assert.Equal(0, middle.ScrollableHeight);
        foreach (string name in new[] { "FindHeading", "FindSelectAll", "FindSelectNone", "FindAlready", "FindLeftOut" })
        {
            var element = Visuals.Get<FrameworkElement>(dialog, name);
            Rect bounds = element.TransformToAncestor(middle).TransformBounds(new Rect(element.RenderSize));
            Assert.True(bounds.Top > -0.5 && bounds.Bottom < middle.ActualHeight + 0.5, $"{name} at {bounds} of {middle.ActualHeight}.");
        }

        var list = Visuals.Get<ScrollViewer>(dialog, "FindList");
        Assert.True(list.ScrollableHeight > 0, "The list does not scroll.");
        Assert.True(list.ViewportHeight >= 44, $"The list shows {list.ViewportHeight}, less than one row.");
    }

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
