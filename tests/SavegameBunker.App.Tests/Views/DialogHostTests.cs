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

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-12, UI-SPEC section 9: every dialog goes through the one host. The tests show real dialogs over the real window, click their
/// buttons through the automation peer (the route a screen reader takes, which runs the button's own click) and send keys as events.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class DialogHostTests(StaHost host)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DialogRequest Three(string title = "Restore Alpha Quest?") =>
        new(
            title,
            DialogSeverity.Warning,
            ["Your current saves are backed up first."],
            [
                new DialogButton("save", "Restore backup", DialogButtonRole.Danger),
                new DialogButton("skip", "Skip this game"),
                new DialogButton("cancel", "Cancel", IsDefault: true, IsDismiss: true),
            ]);

    private static ShellDialog? Open(WindowRig rig) => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault();

    private static async Task<ShellDialog> ShownAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Open(rig) is not null);
        return Open(rig)!;
    }

    private static async Task ClickAsync(WindowRig rig, ShellDialog dialog, string id)
    {
        Button button = Visuals.All(dialog).OfType<Button>().First(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:" + id);
        var peer = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!;
        peer.Invoke();
        await rig.SettleAsync();
    }

    private static void Key(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-321")]
    public async Task A_dialog_has_the_same_gap_of_24_on_every_side_and_a_border_of_one()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Three(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            var library = Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.ContentDialog>().Single();
            Border box = Visuals.All(library).OfType<Border>().Single(border => border.Effect is not null && border.IsAncestorOf(dialog));
            Point at = dialog.TranslatePoint(default, box);
            double edge = box.BorderThickness.Left;
            Assert.Equal(1, edge);
            Assert.Equal(24, at.X - edge, 1.0);
            Assert.Equal(24, at.Y - edge, 1.0);
            Assert.Equal(24, box.ActualWidth - edge - at.X - dialog.ActualWidth, 1.0);
            Assert.Equal(24, box.ActualHeight - edge - at.Y - dialog.ActualHeight, 1.0);

            // The surface the library paints behind the content reaches the border: no second frame inside the dialog.
            Border[] surfaces = [.. Visuals.All(library).OfType<Border>()
                .Where(border => border != box && border.IsVisible && border.Background is not null && box.IsAncestorOf(border) && !dialog.IsAncestorOf(border)
                    && border.ActualHeight > dialog.ActualHeight / 2)];
            Assert.NotEmpty(surfaces);
            Assert.All(surfaces, surface =>
            {
                Assert.Equal(box.ActualWidth - (2 * edge), surface.ActualWidth, 1.0);
                Assert.Equal(box.ActualHeight - (2 * edge), surface.ActualHeight, 1.0);
            });
            await ClickAsync(rig, dialog, "cancel");
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-263")]
    public async Task A_dialog_is_rounded_at_all_four_corners()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Three(), Ct);
            ShellDialog dialog = await ShownAsync(rig);

            // The library paints the dialog with surfaces around and behind its content. Each one is round at the bottom as at the top.
            var box = Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.ContentDialog>().Single();
            List<CornerRadius> rounded = [.. Visuals.All(box).OfType<Border>()
                .Where(border => border.IsVisible && border.Background is not null && !dialog.IsAncestorOf(border) && border.CornerRadius.TopLeft > 0)
                .Select(border => border.CornerRadius)];
            Assert.NotEmpty(rounded);
            Assert.All(rounded, corners => Assert.Equal(new CornerRadius(corners.TopLeft), corners));
            await ClickAsync(rig, dialog, "cancel");
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-249")]
    public async Task The_button_Enter_presses_is_the_one_accent_button_of_a_dialog()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Three(), Ct);
            ShellDialog dialog = await ShownAsync(rig);

            Assert.Equal(
                [Wpf.Ui.Controls.ControlAppearance.Danger, Wpf.Ui.Controls.ControlAppearance.Secondary, Wpf.Ui.Controls.ControlAppearance.Primary],
                Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>()
                    .Where(button => AutomationProperties.GetAutomationId(button).StartsWith("DialogButton:", StringComparison.Ordinal))
                    .Select(button => button.Appearance));
            await ClickAsync(rig, dialog, "cancel");
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        });
    }

    [Theory]
    [InlineData("save")]
    [InlineData("skip")]
    [InlineData("cancel")]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button(string id)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            DialogHost dialogs = rig.Dialogs;
            Task<string> asked = Task.Run(() => dialogs.ShowAsync(Three()), Ct);

            ShellDialog dialog = await ShownAsync(rig);
            Assert.True(rig.Shell.Gate.IsDialogOpen);
            Assert.True(dialog.Dispatcher.CheckAccess());

            await ClickAsync(rig, dialog, id);

            Assert.Equal(id, await asked.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            await rig.UntilAsync(() => Open(rig) is null);
            Assert.False(rig.Shell.Gate.IsDialogOpen);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task Enter_gives_the_default_button_and_Esc_the_dismissing_one()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            DialogRequest request = new(
                "Delete the backup?",
                DialogSeverity.Warning,
                ["It can't be undone."],
                [
                    new DialogButton("delete", "Delete backup", DialogButtonRole.Danger),
                    new DialogButton("keep", "Keep backup", IsDefault: true),
                    new DialogButton("later", "Ask me later", IsDismiss: true),
                ]);

            Task<string> enter = rig.Dialogs.ShowAsync(request, Ct);
            ShellDialog dialog = await ShownAsync(rig);
            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Enter);
            Assert.Equal("keep", await enter.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            await rig.UntilAsync(() => Open(rig) is null);

            Task<string> escape = rig.Dialogs.ShowAsync(request, Ct);
            dialog = await ShownAsync(rig);
            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Escape);
            Assert.Equal("later", await escape.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        });
    }

    // A click on a free spot of the dialog takes the focus out of the content.
    [Theory]
    [Trait("Behavior", "BHV-UI-148")]
    [InlineData("frame")]
    [InlineData("host")]
    [InlineData("window")]
    public async Task Esc_dismisses_the_dialog_also_when_the_focus_is_outside_its_content(string focused)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Three(), Ct);
            await ShownAsync(rig);

            FrameworkElement target = focused switch
            {
                "frame" => Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.ContentDialog>().Single(),
                "host" => Visuals.All(rig.Window).OfType<Wpf.Ui.Controls.ContentDialogHost>().Single(),
                _ => rig.Window,
            };
            Key(target, System.Windows.Input.Key.Escape);
            await rig.SettleAsync();

            Assert.True(answer.IsCompleted, "Esc did not close the dialog.");
            Assert.Equal("cancel", await answer);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task Two_requests_at_once_are_shown_one_after_the_other_in_order_and_a_failing_show_does_not_block_the_next()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            DialogRequest broken = new("Broken", DialogSeverity.Error, [], null!);

            Task<string> first = rig.Dialogs.ShowAsync(Three("First"), Ct);
            Task<string> failing = rig.Dialogs.ShowAsync(broken, Ct);
            Task<string> third = rig.Dialogs.ShowAsync(Three("Third"), Ct);

            ShellDialog dialog = await ShownAsync(rig);
            Assert.Equal("First", Visuals.Get<TextBlock>(dialog, "DialogTitle").Text);
            Assert.False(third.IsCompleted);
            await ClickAsync(rig, dialog, "skip");
            Assert.Equal("skip", await first.WaitAsync(TimeSpan.FromSeconds(30), Ct));

            await Assert.ThrowsAsync<ArgumentNullException>(() => failing.WaitAsync(TimeSpan.FromSeconds(30), Ct));

            await rig.UntilAsync(() => Open(rig) is { } next && Visuals.Get<TextBlock>(next, "DialogTitle").Text == "Third");
            await ClickAsync(rig, Open(rig)!, "save");
            Assert.Equal("save", await third.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            await rig.UntilAsync(() => !rig.Shell.Gate.IsDialogOpen);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task A_cancelled_token_closes_the_open_dialog_and_gives_the_dismissing_result()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            using var cts = new CancellationTokenSource();
            Task<string> asked = rig.Dialogs.ShowAsync(Three(), cts.Token);
            await ShownAsync(rig);

            await cts.CancelAsync();

            Assert.Equal("cancel", await asked.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            await rig.UntilAsync(() => Open(rig) is null);
            Assert.False(rig.Shell.Gate.IsDialogOpen);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task A_button_that_does_not_close_does_its_work_and_leaves_the_dialog_open()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            int opened = 0;
            DialogRequest request = new(
                "A restore was interrupted",
                DialogSeverity.Warning,
                ["Your saves from before the restore are safe."],
                [
                    new DialogButton("open", "Open folder", Closes: false, Run: () => opened++),
                    new DialogButton("later", "Not now", IsDefault: true, IsDismiss: true),
                ]);

            Task<string> asked = rig.Dialogs.ShowAsync(request, Ct);
            ShellDialog dialog = await ShownAsync(rig);

            await ClickAsync(rig, dialog, "open");
            await ClickAsync(rig, dialog, "open");

            Assert.Equal(2, opened);
            Assert.False(asked.IsCompleted);
            Assert.NotNull(Open(rig));

            await ClickAsync(rig, dialog, "later");
            Assert.Equal("later", await asked.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-148")]
    public async Task A_list_of_forty_entries_shows_about_six_rows_and_scrolls_and_a_long_title_takes_two_lines_with_the_full_text_as_tooltip()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            string title = string.Join(' ', Enumerable.Repeat("Back up every game before the end", 9));
            DialogRequest request = new(
                title,
                DialogSeverity.Info,
                ["Forty games have play that is not backed up."],
                [new DialogButton("close", "Close", IsDefault: true, IsDismiss: true)],
                Entries: [.. Enumerable.Range(1, 40).Select(n => "Game number " + n.ToString(System.Globalization.CultureInfo.InvariantCulture))]);

            Task<string> asked = rig.Dialogs.ShowAsync(request, Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            var entries = Visuals.Get<Border>(dialog, "DialogEntries");
            ScrollViewer scroller = Visuals.All(entries).OfType<ScrollViewer>().First();
            Assert.InRange(scroller.ActualHeight, 96, 144);
            Assert.True(scroller.ExtentHeight >= 40 * 24);
            Assert.True(scroller.ScrollableHeight > 0);

            var titleBlock = Visuals.Get<TextBlock>(dialog, "DialogTitle");
            Assert.InRange(titleBlock.ActualHeight, 50, 56);
            Assert.Equal(title, titleBlock.ToolTip);

            await ClickAsync(rig, dialog, "close");
            await asked.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task The_first_backup_dialog_shows_the_note_the_field_and_the_status_line_and_Use_this_folder_waits_for_a_checked_folder()
    {
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest")) { Free = 1_209_462_790_554L };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var platform = new FakePlatform { Drive = new DriveFacts("E:", DriveKind.Removable) };
            var chooser = new BackupFolderChooser(engine, platform, rig.Dialogs, rig.Ui);

            Task<string?> chosen = chooser.ChooseAsync(engine.Catalog, Ct);
            ShellDialog dialog = await ShownAsync(rig);
            var content = (FolderChoiceViewModel)Visuals.Get<ContentPresenter>(dialog, "DialogContent").Content;
            Button use = Visuals.All(dialog).OfType<Button>().First(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:use");

            Assert.Equal(Strings.FolderChoice_Title, Visuals.Get<TextBlock>(dialog, "DialogTitle").Text);
            Assert.Equal(Strings.FolderChoice_Note, Visuals.Get<TextBlock>(dialog, "FolderNote").Text);
            Assert.False(use.IsEnabled);
            Assert.Equal(Visibility.Collapsed, Visuals.Get<StackPanel>(dialog, "FolderStatus").Visibility);

            // Enter in the field does not press a Use button that is off.
            TextBox box = Visuals.Get<TextBox>(dialog, "FolderBox");
            Key(box, System.Windows.Input.Key.Enter);
            Assert.False(chosen.IsCompleted);

            box.Text = @"E:\SaveBackups";
            await content.Settled.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.SettleAsync();

            Assert.True(use.IsEnabled);
            Assert.Equal(Visibility.Visible, Visuals.Get<StackPanel>(dialog, "FolderStatus").Visibility);
            Assert.StartsWith("E: · " + Strings.Drive_Removable, Visuals.Get<TextBlock>(dialog, "FolderStatusText").Text, StringComparison.Ordinal);

            await ClickAsync(rig, dialog, "use");
            Assert.Equal("E:/SaveBackups", await chosen.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task A_refused_folder_shows_its_error_line_and_keeps_Use_this_folder_off()
    {
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"))
            {
                Probe = text => new FolderProbe(text, new FolderOverlap("Alpha Quest", SavegameBunker.Core.Layout.OverlapRelation.SaveFolderContainsBackup)),
            };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var chooser = new BackupFolderChooser(engine, new FakePlatform(), rig.Dialogs, rig.Ui);

            Task<string?> chosen = chooser.ChooseAsync(engine.Catalog, Ct);
            ShellDialog dialog = await ShownAsync(rig);
            var content = (FolderChoiceViewModel)Visuals.Get<ContentPresenter>(dialog, "DialogContent").Content;
            Button use = Visuals.All(dialog).OfType<Button>().First(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:use");

            Visuals.Get<TextBox>(dialog, "FolderBox").Text = @"C:\Saves";
            await content.Settled.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.SettleAsync();

            Assert.False(use.IsEnabled);
            TextBlock status = Visuals.Get<TextBlock>(dialog, "FolderStatusText");
            Assert.Contains("Alpha Quest", status.Text, StringComparison.Ordinal);
            Assert.Contains(@"C:\Saves", status.Text, StringComparison.Ordinal);

            await ClickAsync(rig, dialog, "cancel");
            Assert.Null(await chosen.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        });
    }
}
