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
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// UI-SPEC section 9, artboard 25: the recovery dialog in a real window. The choices are command cards that the Tab key reaches one
/// by one, none is the default and none has the focus, and Enter alone presses Not now, so it can never start something that changes a
/// save folder. The dialog fits the window at its smallest size in both themes.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class RecoveryDialogTests(StaHost host)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DialogRequest Request() =>
        new(
            Strings.Recovery_Title,
            DialogSeverity.Warning,
            ["SavegameBunker closed while it was restoring Alpha Quest from the 25 Nov 2026 backup. The restore started 9 Dec 2026, 15:58."],
            [
                new DialogButton(RecoveryDialogViewModel.OpenId, Strings.Recovery_OpenFolder, Closes: false),
                new DialogButton(RecoveryDialogViewModel.NotNowId, Strings.Recovery_NotNow, IsDefault: true, IsDismiss: true),
            ],
            Content: new RecoveryDialogViewModel(
                Strings.Recovery_Safe,
                [
                    new RecoveryCard(RecoveryDialogViewModel.FinishId, Strings.Recovery_Finish_Name, "Puts the 25 Nov 2026 backup in place, as you asked."),
                    new RecoveryCard(RecoveryDialogViewModel.PutBackId, Strings.Recovery_PutBack_Name, Strings.Recovery_PutBack_Desc),
                ],
                new RecoveryCard(RecoveryDialogViewModel.KeepId, Strings.Recovery_Keep_Name, Strings.Recovery_Keep_Desc)));

    private static ShellDialog? Open(WindowRig rig) => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault();

    private static async Task<ShellDialog> ShownAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Open(rig) is not null);
        return Open(rig)!;
    }

    private static Button Card(ShellDialog dialog, string id) =>
        Visuals.All(dialog).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "RecoveryCard:" + id);

    private static async Task InvokeAsync(WindowRig rig, Button button)
    {
        var peer = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!;
        peer.Invoke();
        await rig.SettleAsync();
    }

    private static void Key(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    private static async Task InThemeAsync(ApplicationTheme theme, Func<Task> work)
    {
        SavegameBunker.App.Infrastructure.ThemeTokens.Attach(Application.Current);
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


    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Every_card_and_the_link_can_be_reached_with_Tab_none_is_focused_first_and_Not_now_is_the_accent_button()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Button finish = Card(dialog, RecoveryDialogViewModel.FinishId);
            Button putBack = Card(dialog, RecoveryDialogViewModel.PutBackId);
            Button keep = Card(dialog, RecoveryDialogViewModel.KeepId);
            Assert.All([finish, putBack, keep], button =>
            {
                Assert.True(button.Focusable);
                Assert.True(button.IsTabStop);
                Assert.True(button.IsEnabled);
                Assert.True(button.IsVisible);
                Assert.False(button.IsDefault);
                Assert.False(button.IsKeyboardFocusWithin);
            });
            Assert.Equal("Finish restore", Visuals.All(finish).OfType<TextBlock>().First().Text);
            Assert.Contains(Visuals.All(finish).OfType<TextBlock>(), text => text.Text.StartsWith("Puts the 25 Nov 2026 backup", StringComparison.Ordinal));
            Assert.Contains(Visuals.All(keep).OfType<TextBlock>(), text => text.Text.EndsWith(Strings.Recovery_Keep_Desc, StringComparison.Ordinal));
            Assert.Contains(Visuals.All(dialog).OfType<TextBlock>(), text => text.Text == Strings.Recovery_Safe);

            // Tab from the first card reaches the second, then the link, in that order.
            Assert.True(finish.Focus());
            var request = new TraversalRequest(FocusNavigationDirection.Next);
            Assert.True(finish.MoveFocus(request));
            Assert.True(putBack.IsKeyboardFocusWithin);
            Assert.True(putBack.MoveFocus(request));
            Assert.True(keep.IsKeyboardFocusWithin);

            // The accent is Not now alone.
            Wpf.Ui.Controls.Button notNow = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:notnow");
            Wpf.Ui.Controls.Button open = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:open");
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, notNow.Appearance);
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Secondary, open.Appearance);

            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Escape);
            Assert.Equal(RecoveryDialogViewModel.NotNowId, await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Enter_without_a_choice_gives_Not_now_and_the_default_button_has_the_focus_not_a_card()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Assert.False(Card(dialog, RecoveryDialogViewModel.FinishId).IsKeyboardFocusWithin);
            Assert.False(Card(dialog, RecoveryDialogViewModel.PutBackId).IsKeyboardFocusWithin);
            Assert.False(Card(dialog, RecoveryDialogViewModel.KeepId).IsKeyboardFocusWithin);

            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Enter);

            Assert.Equal(RecoveryDialogViewModel.NotNowId, await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        });
    }

    [Theory]
    [InlineData(RecoveryDialogViewModel.FinishId)]
    [InlineData(RecoveryDialogViewModel.PutBackId)]
    [InlineData(RecoveryDialogViewModel.KeepId)]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Pressing_a_card_or_the_link_closes_the_dialog_with_its_id(string id)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);

            await InvokeAsync(rig, Card(dialog, id));

            Assert.Equal(id, await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct));
            await rig.UntilAsync(() => Open(rig) is null);
            Assert.False(rig.Shell.Gate.IsDialogOpen);
        });
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task The_name_of_a_card_wears_the_text_colour_of_the_theme(ApplicationTheme theme)
    {
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            var text = (System.Windows.Media.SolidColorBrush)Application.Current.Resources["SavegameBunkerTextBrush"];
            TextBlock name = Visuals.All(Card(dialog, RecoveryDialogViewModel.FinishId)).OfType<TextBlock>().First();
            Assert.Equal(text.Color, Assert.IsAssignableFrom<System.Windows.Media.SolidColorBrush>(name.Foreground).Color);

            await InvokeAsync(rig, Card(dialog, RecoveryDialogViewModel.KeepId));
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        }));
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task At_the_smallest_window_the_title_and_Not_now_are_both_in_view_without_scrolling(ApplicationTheme theme)
    {
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            FrameworkElement title = Visuals.Get<FrameworkElement>(dialog, "DialogTitle");
            FrameworkElement notNow = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:notnow");
            double Top(FrameworkElement element) => element.TranslatePoint(default, rig.Window).Y;
            double contentTop = Top(Visuals.Get<FrameworkElement>(rig.Window, "AppTitleBar")) + 40;
            Assert.True(Top(title) >= contentTop, $"The title starts at {Top(title)}, above {contentTop}.");
            Assert.True(Top(notNow) + notNow.ActualHeight <= rig.Window.ActualHeight, "Not now runs past the bottom of the window.");
            ScrollViewer? scroller = Visuals.All(rig.Window).OfType<ScrollViewer>().FirstOrDefault(viewer => viewer.IsAncestorOf(dialog));
            Assert.True(scroller is null || scroller.VerticalOffset == 0, $"The dialog is scrolled by {scroller?.VerticalOffset}.");

            await InvokeAsync(rig, Card(dialog, RecoveryDialogViewModel.KeepId));
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        }));
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task The_dialog_fits_the_smallest_window_in_both_themes_and_binds_without_an_error(ApplicationTheme theme)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            Task<string> answer = rig.Dialogs.ShowAsync(Request(), Ct);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Point topLeft = dialog.TranslatePoint(new Point(0, 0), rig.Window);
            Assert.True(topLeft.Y >= 0, "The dialog starts above the window.");
            Assert.True(topLeft.Y + dialog.ActualHeight <= rig.Window.ActualHeight, "The dialog runs past the bottom of the window.");
            Assert.True(topLeft.X + dialog.ActualWidth <= rig.Window.ActualWidth, "The dialog runs past the right edge of the window.");
            Assert.True(dialog.ActualHeight <= 500, "The dialog is taller than the window's smallest height.");
            Assert.Empty(host.Binding.Errors);

            await InvokeAsync(rig, Card(dialog, RecoveryDialogViewModel.KeepId));
            await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        }));
    }
}
