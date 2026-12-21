using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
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
}
