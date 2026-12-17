using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// UI-SPEC sections 6 and 9, APP-07: a blocked game shows its notice with the button that fixes it in a real window, and the Change
/// save folder dialog opens from that button and fits the window at its smallest size in both themes.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class BlockedNoticeWindowTests(StaHost host)
{
    private static readonly System.Text.CompositeFormat TitleFormat = System.Text.CompositeFormat.Parse(Strings.ChangeSave_Title);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string id) => GameId.Create(id)!;

    private static FakeEngine Blocked() =>
        new(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            Layout = [new GameLayout(Id("beta"), Reports.Overlap())],
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified), game: game.Value),
        };

    private static ShellDialog? Open(WindowRig rig) => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault();

    private static Button Named(DependencyObject root, string automationId) =>
        Visuals.All(root).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == automationId);

    private static async Task InvokeAsync(WindowRig rig, Button button)
    {
        var peer = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!;
        peer.Invoke();
        await rig.SettleAsync();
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

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-200")]
    public async Task The_notice_of_a_blocked_game_shows_its_sentence_the_button_and_the_link_and_the_button_opens_the_dialog_inside_the_smallest_window(ApplicationTheme theme)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Blocked());
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            rig.Shell.Rows.SelectOnly(Id("beta"));
            await rig.SettleAsync();

            DetailNotice notice = Assert.Single(rig.Shell.Detail.Notices);
            var notices = Visuals.Get<ItemsControl>(rig.Window, "DetailNotices");
            Assert.Contains(Visuals.All(notices).OfType<TextBlock>(), block => block.Text == notice.Message && block.IsVisible);
            Button fix = Named(notices, "NoticeAction");
            Button link = Named(notices, "NoticeLink");
            Assert.Equal(Strings.Menu_ChangeSaveFolder, fix.Content);
            Assert.Equal(Strings.Notice_ChooseOtherBackupFolder, link.Content);
            Assert.True(fix.IsVisible && fix.IsEnabled);
            Assert.True(link.IsVisible && link.IsEnabled);

            await InvokeAsync(rig, fix);
            await rig.UntilAsync(() => Open(rig) is not null);
            ShellDialog dialog = Open(rig)!;
            await rig.SettleAsync();

            Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, TitleFormat, "Beta Run"), Visuals.Get<TextBlock>(dialog, "DialogTitle").Text);
            Point topLeft = dialog.TranslatePoint(new Point(0, 0), rig.Window);
            Assert.True(topLeft.Y >= 0 && topLeft.Y + dialog.ActualHeight <= rig.Window.ActualHeight, "The dialog runs past the window.");
            Assert.True(topLeft.X >= 0 && topLeft.X + dialog.ActualWidth <= rig.Window.ActualWidth, "The dialog runs past the window's side.");
            Button use = Named(dialog, "DialogButton:use");
            Button cancel = Named(dialog, "DialogButton:cancel");
            Assert.False(use.IsEnabled);
            Assert.True(cancel.TranslatePoint(default, rig.Window).Y + cancel.ActualHeight <= rig.Window.ActualHeight, "Cancel runs past the bottom of the window.");
            Assert.Empty(host.Binding.Errors);

            await InvokeAsync(rig, cancel);
            await rig.UntilAsync(() => Open(rig) is null);
            await rig.Shell.FlowTask.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            Assert.Empty(host.Binding.Errors);
        }));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-200")]
    public async Task The_game_menu_and_the_pane_menu_offer_Change_save_folder_for_every_game()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Blocked());

            var menu = (ContextMenu)rig.Window.FindResource("GameMenu");

            MenuItem item = Assert.Single(menu.Items.OfType<MenuItem>(), candidate => Equals(candidate.Header, Strings.Menu_ChangeSaveFolder));
            Assert.NotNull(item.GetBindingExpression(MenuItem.CommandProperty));
            Assert.True(rig.Shell.ChangeSaveFolderCommand.CanExecute(rig.Shell.Rows.Rows.First(row => row.Id.Value == "alpha")));
            Assert.True(rig.Shell.ChangeSaveFolderCommand.CanExecute(rig.Shell.Rows.Rows.First(row => row.Id.Value == "beta")));
        });
    }
}
