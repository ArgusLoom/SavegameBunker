using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-03, APP-06, APP-12 over the real window: the restore question as a dialog the player sees, Ctrl+R and the menu that start it,
/// and the warning of a leftover folder as the realised InfoBar with its button, because a binding that finds nothing shows nothing and
/// the view model alone would still pass.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class RestoreWindowTests(StaHost host)
{
    private const int VkControl = 0x11;
    private const int VkLeftControl = 0xA2;

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine Games() =>
        new(("alpha", "Alpha Quest"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
        };

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static ShellDialog? Open(WindowRig rig) => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault();

    private static async Task<ShellDialog> ShownAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Open(rig) is not null);
        return Open(rig)!;
    }

    private static void Invoke(System.Windows.Controls.Button button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!).Invoke();

    private static void Key(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    private static void CtrlR(FrameworkElement target)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        byte[] keys = new byte[256];
        GetKeyboardState(keys);
        byte[] before = [.. keys];
        keys[VkControl] = keys[VkLeftControl] = 0x80;
        SetKeyboardState(keys);
        try
        {
            foreach (RoutedEvent routed in new[] { Keyboard.KeyDownEvent, Keyboard.KeyUpEvent })
            {
                target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, System.Windows.Input.Key.R) { RoutedEvent = routed, Source = target });
            }
        }
        finally
        {
            SetKeyboardState(before);
        }
    }

#pragma warning disable SYSLIB1054, CA5392 // LibraryImport needs unsafe code, which this project does not allow; two calls do not justify it.
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState(byte[] keyState);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keyState);
#pragma warning restore SYSLIB1054, CA5392

    private static async Task SelectAlphaAsync(WindowRig rig)
    {
        System.Windows.Controls.ListViewItem item = Visuals.All(rig.Window).OfType<System.Windows.Controls.ListViewItem>().First(candidate => candidate.DataContext is RowViewModel row && row.Id.Value == "alpha");
        rig.Shell.Rows.SelectedRow = (RowViewModel)item.DataContext;
        await rig.SettleAsync();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task Ctrl_R_shows_the_question_with_Cancel_as_the_button_Enter_presses_and_Enter_restores_nothing()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);

            CtrlR(Visuals.Get<FrameworkElement>(rig.Window, "GameList"));
            ShellDialog dialog = await ShownAsync(rig);

            Assert.Equal(Fmt(Strings.Restore_Prompt_Title, "Alpha Quest"), Visuals.Get<System.Windows.Controls.TextBlock>(dialog, "DialogTitle").Text);
            string[] ids = [.. Visuals.All(dialog).OfType<System.Windows.Controls.Button>().Select(AutomationProperties.GetAutomationId).Where(id => id.StartsWith("DialogButton:", StringComparison.Ordinal))];
            Assert.Equal(["DialogButton:restore", "DialogButton:cancel"], ids);

            // A second Ctrl+R while the question is open starts nothing (O-01).
            CtrlR(Visuals.Get<FrameworkElement>(dialog, "DialogBody"));
            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Enter);
            await rig.UntilAsync(() => Open(rig) is null && engine.Queue.Current.Kind is null);

            Assert.Single(engine.RestoreLog);
            Assert.Empty(engine.RestoreChecks);
            Assert.False(rig.Shell.Snackbar.IsVisible);

            // The window works again after the question closed.
            CtrlR(Visuals.Get<FrameworkElement>(rig.Window, "GameList"));
            await ShownAsync(rig);
            Key(Visuals.Get<FrameworkElement>(Open(rig)!, "DialogBody"), System.Windows.Input.Key.Escape);
            await rig.UntilAsync(() => Open(rig) is null && engine.Queue.Current.Kind is null);
            Assert.Equal(2, engine.RestoreLog.Count);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-250")]
    public async Task The_longest_snackbar_shows_its_whole_text_and_keeps_both_buttons_inside_the_bar()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            rig.Shell.Snackbar.Show(Fmt(Strings.Restore_Result_Done, "Iron Meridian: Siege Edition", "14 Dec 2026, 20:41"), Strings.Result_ShowInFolder, () => { });
            await rig.SettleAsync();

            var bar = Visuals.Get<Border>(rig.Window, "SnackbarBorder");

            // A colour of its own: on the colour of the detail pane the message is easily missed.
            Assert.Same(Application.Current.Resources["SavegameBunkerSnackBrush"], bar.Background);
            Assert.Same(Application.Current.Resources["SavegameBunkerAccentBrush"], bar.BorderBrush);
            foreach (string name in (string[])["SnackbarText", "SnackbarAction", "SnackbarDismiss"])
            {
                var part = Visuals.Get<FrameworkElement>(rig.Window, name);
                Rect place = part.TransformToAncestor(bar).TransformBounds(new Rect(part.RenderSize));
                Assert.True(place.Width > 0 && place.Left >= 0 && place.Right <= bar.ActualWidth, $"{name} is outside the bar: {place} of {bar.ActualWidth}.");
            }

            // Whole: the text takes the lines it needs instead of ending in an ellipsis.
            Assert.Equal(TextWrapping.Wrap, Visuals.Get<System.Windows.Controls.TextBlock>(rig.Window, "SnackbarText").TextWrapping);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-333")]
    public async Task The_closing_line_that_names_backups_too_large_to_restore_is_whole_in_the_smallest_window()
    {
        await host.InvokeAsync(async () =>
        {
            var limits = new RestoreLimits(100_000, 100_000, 32L << 30);
            var engine = new FakeEngine(("alpha", "Iron Meridian: Siege Edition"), ("beta", "Hollow Lantern Chronicles"))
            {
                StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
                Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
                RestoreResult = _ => RestoreOutcome.Restored(null, null, [], limits),
            };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Window.Width = 1000;
            rig.Window.Height = 500;
            rig.Shell.Rows.SetSelection([GameId.Create("alpha")!, GameId.Create("beta")!], GameId.Create("alpha")!);

            rig.Shell.RestoreSelectedGamesCommand.Execute(null);
            for (int question = 0; question < 2; question++)
            {
                ShellDialog dialog = await ShownAsync(rig);
                Invoke(Visuals.All(dialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:" + RestorePromptText.RestoreId));
                await rig.UntilAsync(() => !ReferenceEquals(Open(rig), dialog));
            }

            await rig.UntilAsync(() => engine.Queue.Current.Kind is null && rig.Shell.Snackbar.IsVisible);
            await rig.SettleAsync();

            var text = Visuals.Get<System.Windows.Controls.TextBlock>(rig.Window, "SnackbarText");
            Assert.Contains("Hollow Lantern Chronicles", text.Text, StringComparison.Ordinal);
            var content = (FrameworkElement)rig.Window.Content;
            var bar = Visuals.Get<Border>(rig.Window, "SnackbarBorder");
            Rect place = bar.TransformToAncestor(content).TransformBounds(new Rect(bar.RenderSize));
            Assert.True(
                place.Left >= 0 && place.Top >= 0 && place.Right <= content.ActualWidth && place.Bottom <= content.ActualHeight,
                $"The snackbar is outside the window: {place} of {content.ActualWidth} x {content.ActualHeight}.");
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task The_restore_button_of_a_backup_wears_the_restore_icon()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count > 0);

            Wpf.Ui.Controls.Button button = Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.Button>().First(candidate => candidate.DataContext is BackupEntry);
            Assert.Equal(Wpf.Ui.Controls.SymbolRegular.ArrowCounterclockwise24, Visuals.All(button).OfType<Wpf.Ui.Controls.SymbolIcon>().FirstOrDefault()?.Symbol);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task The_game_menu_and_the_button_of_a_backup_start_the_same_question()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);

            System.Windows.Controls.ListViewItem row = Visuals.All(rig.Window).OfType<System.Windows.Controls.ListViewItem>().First(item => item.DataContext is RowViewModel r && r.Id.Value == "alpha");
            row.ContextMenu!.PlacementTarget = row;
            row.ContextMenu.IsOpen = true;
            System.Windows.Controls.MenuItem restore = row.ContextMenu.Items.OfType<System.Windows.Controls.MenuItem>().First(item => (string?)item.Header == Strings.Menu_RestoreNewest);
            Assert.True(restore.IsEnabled);
            ((IInvokeProvider)new MenuItemAutomationPeer(restore).GetPattern(PatternInterface.Invoke)!).Invoke();
            ShellDialog menuDialog = await ShownAsync(rig);
            Invoke(Visuals.All(menuDialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:cancel"));
            await rig.UntilAsync(() => Open(rig) is null && engine.Queue.Current.Kind is null);

            System.Windows.Controls.Button perBackup = Visuals.All(rig.Window).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "BackupRestoreButton");
            Assert.True(perBackup.IsEnabled);
            Invoke(perBackup);
            ShellDialog buttonDialog = await ShownAsync(rig);
            Invoke(Visuals.All(buttonDialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:cancel"));
            await rig.UntilAsync(() => Open(rig) is null && engine.Queue.Current.Kind is null);

            Assert.Equal(2, engine.RestoreLog.Count);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-173")]
    public async Task A_leftover_folder_shows_as_a_visible_warning_bar_with_its_text_and_an_Open_folder_button_that_opens_it()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            engine.RestoreResult = _ => RestoreOutcome.Restored(null, "C:/saves/alpha.restore-trash", []);
            var platform = new FakePlatform();
            using WindowRig rig = await WindowRig.OpenAsync(engine, platform: platform);
            await SelectAlphaAsync(rig);

            CtrlR(Visuals.Get<FrameworkElement>(rig.Window, "GameList"));
            ShellDialog dialog = await ShownAsync(rig);
            Invoke(Visuals.All(dialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:restore"));
            await rig.UntilAsync(() => rig.Shell.Detail.Notices.Count == 1 && engine.Queue.Current.Kind is null);

            Wpf.Ui.Controls.InfoBar bar = Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.InfoBar>().Single();
            Assert.True(bar.IsOpen);
            Assert.Equal(Wpf.Ui.Controls.InfoBarSeverity.Warning, bar.Severity);
            Assert.Equal(Fmt(Strings.Restore_Leftover_Restored, "Alpha Quest", "C:/saves/alpha.restore-trash"), bar.Message);
            Assert.True(bar.IsVisible);
            Assert.True(bar.ActualHeight > 0);
            System.Windows.Controls.Button open = Visuals.All(rig.Window).OfType<System.Windows.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "NoticeAction");
            Assert.Equal(Strings.Restore_OpenFolder, open.Content);
            Assert.True(open.IsVisible);

            Invoke(open);
            await rig.UntilAsync(() => platform.OpenedFolders.Count == 1);
            Assert.Equal(["C:/saves/alpha.restore-trash"], platform.OpenedFolders);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-175")]
    public async Task In_the_final_step_the_Cancel_button_of_the_band_is_disabled_and_its_tooltip_says_why()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            FakeEngine.Gate swap = engine.HoldSwap("alpha");
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);

            CtrlR(Visuals.Get<FrameworkElement>(rig.Window, "GameList"));
            ShellDialog dialog = await ShownAsync(rig);
            Invoke(Visuals.All(dialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:restore"));
            await swap.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.UntilAsync(() => rig.Shell.Band.Buttons.Any(button => button.DisabledReason is not null));

            System.Windows.Controls.Button cancel = Visuals.All(rig.Window).OfType<System.Windows.Controls.Button>().First(button => button.Content is string text && text == Strings.Shell_Cancel && button.Command == rig.Shell.CancelCommand);
            Assert.False(cancel.IsEnabled);
            Assert.True(cancel.IsVisible);
            Assert.Equal(Strings.Band_Cancel_FinalStep, cancel.ToolTip);

            swap.Released.TrySetResult();
            await rig.UntilAsync(() => engine.Queue.Current.Kind is null);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-176")]
    public async Task The_several_games_view_offers_Restore_newest_backups_and_its_button_starts_the_run_with_the_first_game()
    {
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
            {
                StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
                Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
            };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SetSelection([GameId.Create("alpha")!, GameId.Create("beta")!], GameId.Create("alpha")!);
            await rig.SettleAsync();

            System.Windows.Controls.Button restore = Visuals.All(rig.Window).OfType<System.Windows.Controls.Button>().First(button => button.Content as string == Strings.Detail_Multi_Restore);
            Assert.True(restore.IsVisible);
            Assert.True(restore.IsEnabled);
            Invoke(restore);
            ShellDialog dialog = await ShownAsync(rig);

            Assert.Equal(Fmt(Strings.Restore_Prompt_TitleBulk, "Alpha Quest", 1, 2), Visuals.Get<System.Windows.Controls.TextBlock>(dialog, "DialogTitle").Text);
            string[] ids = [.. Visuals.All(dialog).OfType<System.Windows.Controls.Button>().Select(AutomationProperties.GetAutomationId).Where(id => id.StartsWith("DialogButton:", StringComparison.Ordinal))];
            Assert.Equal(["DialogButton:restore", "DialogButton:skip", "DialogButton:cancel"], ids);

            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Enter);
            await rig.UntilAsync(() => Open(rig) is null && engine.Queue.Current.Kind is null);
            Assert.Single(engine.RestoreLog);
        });
    }

    // ---- delete one backup (BHV-UI-291)

    private static System.Windows.Controls.Button[] DeleteButtons(Window window) =>
        [.. Visuals.All(window).OfType<System.Windows.Controls.Button>().Where(button => AutomationProperties.GetAutomationId(button) == "BackupDeleteButton")];

    private static System.Windows.Controls.Button DialogButton(ShellDialog dialog, string id) =>
        Visuals.All(dialog).OfType<System.Windows.Controls.Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:" + id);

    [Fact]
    [Trait("Behavior", "BHV-UI-291")]
    public async Task Every_backup_has_a_delete_button_named_for_its_date()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            engine.Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest), Reports.Archive(game.Value, Newest.AddDays(-31))]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 2);

            System.Windows.Controls.Button[] buttons = DeleteButtons(rig.Window);
            Assert.Equal(2, buttons.Length);
            foreach (System.Windows.Controls.Button button in buttons)
            {
                string expected = Fmt(Strings.Delete_Tip, ((BackupEntry)button.DataContext).DateText);
                Assert.Equal(expected, button.ToolTip);
                Assert.Equal(expected, AutomationProperties.GetName(button));
                Assert.True(ToolTipService.GetShowOnDisabled(button));
                Assert.True(button.IsVisible && button.IsEnabled && button.Focusable);
                Assert.NotNull(button.FocusVisualStyle);
                Assert.Equal(Wpf.Ui.Controls.SymbolRegular.Delete24, Visuals.All(button).OfType<Wpf.Ui.Controls.SymbolIcon>().FirstOrDefault()?.Symbol);
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-293")]
    public async Task The_more_button_says_in_its_tooltip_whose_actions_it_opens()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            await SelectAlphaAsync(rig);

            System.Windows.Controls.Button more = Visuals.Get<System.Windows.Controls.Button>(rig.Window, "DetailMoreButton");
            Assert.Equal(Fmt(Strings.Detail_MoreActions, "Alpha Quest"), more.ToolTip);
            Assert.Equal(more.ToolTip, AutomationProperties.GetName(more));
        });
    }

    [Theory]
    [InlineData(Wpf.Ui.Appearance.ApplicationTheme.Light)]
    [InlineData(Wpf.Ui.Appearance.ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-292")]
    public async Task The_delete_question_wears_the_red_of_the_theme_and_the_trash_icon(Wpf.Ui.Appearance.ApplicationTheme theme)
    {
        await host.InvokeAsync(async () =>
        {
            SavegameBunker.App.Infrastructure.ThemeTokens.Attach(Application.Current);
            Wpf.Ui.Appearance.ApplicationTheme before = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
            Wpf.Ui.Appearance.ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            try
            {
                using WindowRig rig = await WindowRig.OpenAsync(Games());
                await SelectAlphaAsync(rig);
                await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count > 0);
                System.Windows.Media.Color bad = Token("SavegameBunkerBadBrush");

                // Twice: an icon that one button keeps would be missing on the next.
                for (int i = 0; i < 2; i++)
                {
                    Invoke(DeleteButtons(rig.Window)[0]);
                    ShellDialog dialog = await ShownAsync(rig);
                    var button = (Wpf.Ui.Controls.Button)DialogButton(dialog, "delete");
                    await rig.SettleAsync();

                    Assert.Equal(bad, ((System.Windows.Media.SolidColorBrush)button.Background).Color);
                    Assert.Equal(Token("SavegameBunkerOnBadBrush"), ((System.Windows.Media.SolidColorBrush)button.Foreground).Color);
                    Assert.Equal(bad, ((System.Windows.Media.SolidColorBrush)button.MouseOverBackground).Color);
                    Assert.Equal(bad, ((System.Windows.Media.SolidColorBrush)button.PressedBackground).Color);
                    Assert.Equal(Wpf.Ui.Controls.SymbolRegular.Delete24, Visuals.All(button).OfType<Wpf.Ui.Controls.SymbolIcon>().FirstOrDefault()?.Symbol);

                    Wpf.Ui.Controls.SymbolIcon icon = Visuals.All(dialog).OfType<Wpf.Ui.Controls.SymbolIcon>().First(candidate => candidate.Name == "DialogIcon");
                    Assert.Equal(Wpf.Ui.Controls.SymbolRegular.Warning24, icon.Symbol);
                    Assert.Equal(bad, ((System.Windows.Media.SolidColorBrush)icon.Foreground).Color);

                    Invoke(DialogButton(dialog, "cancel"));
                    await rig.UntilAsync(() => Open(rig) is null && rig.Shell.FlowTask.IsCompleted);
                }
            }
            finally
            {
                Wpf.Ui.Appearance.ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            }
        });

        static System.Windows.Media.Color Token(string key) => ((System.Windows.Media.SolidColorBrush)Application.Current.FindResource(key)).Color;
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-307")]
    public async Task A_delete_Add_game_or_Find_games_button_that_is_off_while_a_backup_runs_says_why()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => DeleteButtons(rig.Window) is [{ IsEnabled: true }]);
            System.Windows.Controls.Button add = Visuals.Get<System.Windows.Controls.Button>(rig.Window, "AddGameButton");
            System.Windows.Controls.Button find = Visuals.Get<System.Windows.Controls.Button>(rig.Window, "FindGamesButton");
            string tip = (string)DeleteButtons(rig.Window)[0].ToolTip;
            Assert.Null(add.ToolTip);
            Assert.Null(find.ToolTip);
            Assert.Equal(1, DeleteButtons(rig.Window)[0].Opacity);
            FakeEngine.Gate hold = engine.HoldBackUp("alpha");

            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.UntilAsync(() => DeleteButtons(rig.Window) is [{ IsEnabled: false }]);

            Assert.Equal(Strings.Delete_Busy, DeleteButtons(rig.Window)[0].ToolTip);
            Assert.Equal(0.4, DeleteButtons(rig.Window)[0].Opacity);
            Assert.False(add.IsEnabled);
            Assert.False(find.IsEnabled);
            Assert.Equal(Strings.AddGame_Busy, add.ToolTip);
            Assert.Equal(Strings.Find_Busy, find.ToolTip);
            Assert.True(ToolTipService.GetShowOnDisabled(add) && ToolTipService.GetShowOnDisabled(find));

            hold.Release();
            await rig.UntilAsync(() => engine.Queue.Current.Kind is null && DeleteButtons(rig.Window) is [{ IsEnabled: true }]);
            Assert.Equal(tip, DeleteButtons(rig.Window)[0].ToolTip);
            Assert.Null(add.ToolTip);
            Assert.Null(find.ToolTip);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-310")]
    public async Task The_second_sentence_of_the_delete_question_follows_the_first_after_8()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            engine.Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest), Reports.Archive(game.Value, Newest.AddDays(-31))]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count > 0);

            Invoke(DeleteButtons(rig.Window)[0]);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            var note = Visuals.Get<System.Windows.Controls.TextBlock>(dialog, "DialogNote");
            Assert.Equal(Strings.Delete_BodyOthers, note.Text);
            var first = Visuals.All(Visuals.Get<FrameworkElement>(dialog, "DialogBody")).OfType<System.Windows.Controls.TextBlock>().Last();
            double gap = note.TranslatePoint(default, dialog).Y - first.TranslatePoint(new Point(0, first.ActualHeight), dialog).Y;
            Assert.Equal(8, gap, 0.6);

            Invoke(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => Open(rig) is null && rig.Shell.FlowTask.IsCompleted);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-291")]
    public async Task The_delete_button_is_off_while_a_backup_runs()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => DeleteButtons(rig.Window) is [{ IsEnabled: true }]);
            FakeEngine.Gate hold = engine.HoldBackUp("alpha");

            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.UntilAsync(() => DeleteButtons(rig.Window) is [{ IsEnabled: false }]);

            hold.Release();
            await rig.UntilAsync(() => engine.Queue.Current.Kind is null && DeleteButtons(rig.Window) is [{ IsEnabled: true }]);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-291")]
    [Trait("Behavior", "BHV-UI-307")]
    public async Task The_delete_button_is_off_while_the_backup_folder_cannot_be_reached()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            engine.Presence = BackupRootPresence.VolumeOffline;
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await SelectAlphaAsync(rig);
            await rig.UntilAsync(() => DeleteButtons(rig.Window).Length == 1);

            Assert.False(DeleteButtons(rig.Window)[0].IsEnabled);
            Assert.Equal(Strings.Reason_DriveOffline, DeleteButtons(rig.Window)[0].ToolTip);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-291")]
    public async Task A_click_on_delete_and_on_Delete_backup_removes_that_file_from_the_disk()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            var engine = new ShellEngine(world.Engine);
            var ui = new ManualDispatcher();
            var gate = new CommandGate();
            DialogHost dialogs = DialogHost.ForCurrentThread(gate);
            using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, world.CatalogPath, gate: gate, dialogs: dialogs, log: world.Log);
            var window = new MainWindow(shell, dialogs);
            Visuals.ShowOffScreen(window);
            try
            {
                async Task UntilAsync(Func<bool> condition)
                {
                    DateTime end = DateTime.UtcNow.AddSeconds(60);
                    while (true)
                    {
                        ui.RunPending();
                        await Visuals.SettleAsync(window);
                        ui.RunPending();
                        if (condition())
                        {
                            return;
                        }

                        Assert.True(DateTime.UtcNow < end, "The condition did not come true in 60 seconds.");
                        await Task.Delay(10, Ct);
                    }
                }

                bool Idle() => engine.Queue.Current.Kind is null && shell.Detail.ListingTask.IsCompleted;
                await shell.LoadAsync(Ct);
                await UntilAsync(() => shell.Rows.Rows.Count == 1 && Idle());
                shell.Rows.SelectOnly(GameId.Create("alpha")!);
                await UntilAsync(Idle);

                // Two real backups of two different saves.
                shell.BackUpCommand.Execute(null);
                await UntilAsync(() => Idle() && shell.Detail.Backups.Count == 1);
                await File.WriteAllTextAsync(Path.Combine(world.SaveFolder("alpha"), "second.sav"), "more", Ct);
                await UntilAsync(() => Idle() && shell.BackUpCommand.CanExecute(null));
                shell.BackUpCommand.Execute(null);
                await UntilAsync(() => Idle() && shell.Detail.Backups.Count == 2);
                string newer = shell.Detail.Backups[0].Archive.FullPath;
                string older = shell.Detail.Backups[1].Archive.FullPath;
                await UntilAsync(() => Idle() && DeleteButtons(window).Length == 2);

                Invoke(DeleteButtons(window).Single(button => ((BackupEntry)button.DataContext).Archive.FullPath == older));
                await UntilAsync(() => Visuals.All(window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
                Assert.True(File.Exists(older));
                Invoke(DialogButton(Visuals.All(window).OfType<ShellDialog>().Single(), "delete"));
                await UntilAsync(() => shell.FlowTask.IsCompleted && Idle() && DeleteButtons(window).Length == 1);

                Assert.False(File.Exists(older));
                Assert.True(File.Exists(newer));
                Assert.Equal(newer, Assert.Single(shell.Detail.Backups).Archive.FullPath);
                Assert.True(shell.Snackbar.IsVisible);
                Assert.Empty(host.Binding.Errors);
            }
            finally
            {
                window.CloseWithoutAsking();
            }
        });
    }
}
