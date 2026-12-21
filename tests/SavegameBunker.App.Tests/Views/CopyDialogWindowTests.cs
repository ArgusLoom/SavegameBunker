using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Progress;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// UI-SPEC section 9, artboards 32 and 33: the dialog of a running copy and the dialog after a copy that left backups behind, in a real
/// window at its smallest size and in both themes. A long path wraps, the list scrolls, and no button leaves the window.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class CopyDialogWindowTests(StaHost host)
{
    private const string LongFolder = @"F:\Games\Retro Collection\Savegame Backups\Second Drive\A very long folder name that goes on and on";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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

    private static void AssertInside(WindowRig rig, ShellDialog dialog, Button lastButton)
    {
        Point topLeft = dialog.TranslatePoint(new Point(0, 0), rig.Window);
        Assert.True(topLeft.Y >= 0 && topLeft.Y + dialog.ActualHeight <= rig.Window.ActualHeight, "The dialog runs past the window.");
        Assert.True(topLeft.X >= 0 && topLeft.X + dialog.ActualWidth <= rig.Window.ActualWidth, "The dialog runs past the window's side.");
        Assert.True(lastButton.TranslatePoint(default, rig.Window).Y + lastButton.ActualHeight <= rig.Window.ActualHeight, "The last button runs past the bottom of the window.");
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task The_copy_dialog_shows_the_line_and_a_determinate_bar_and_fits_the_smallest_window_in_both_themes(ApplicationTheme theme)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();
            var content = new CopyProgressViewModel(TimeProvider.System, string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.RootChange_Copying_Note), @"E:\SaveBackups"));
            content.Report(new OperationProgress(new OperationId(1), OperationPhase.Publishing, 1_600_000_000, 8_000_000_000, false, 6, 14));
            Task<string> answer = rig.Dialogs.ShowAsync(RootChangeFlow.CopyRequest(content, LongFolder), Ct);
            await rig.UntilAsync(() => Open(rig) is not null);
            ShellDialog dialog = Open(rig)!;
            await rig.SettleAsync();

            Assert.Contains(LongFolder, Visuals.Get<TextBlock>(dialog, "DialogTitle").Text, StringComparison.Ordinal);
            var bar = Visuals.Get<ProgressBar>(dialog, "CopyProgressBar");
            Assert.False(bar.IsIndeterminate);
            Assert.Equal(20, bar.Value);
            Assert.Contains(Visuals.All(dialog).OfType<TextBlock>(), block => block.Text == content.Line && block.IsVisible);
            Assert.Contains(Visuals.All(dialog).OfType<TextBlock>(), block => block.Text == content.Note && block.IsVisible);
            Button cancel = Named(dialog, "DialogButton:cancel");
            AssertInside(rig, dialog, cancel);
            Assert.Empty(host.Binding.Errors);

            await InvokeAsync(rig, cancel);
            Assert.Equal("cancel", await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        }));
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-210")]
    public async Task The_problems_dialog_scrolls_a_long_list_and_fits_the_smallest_window_in_both_themes(ApplicationTheme theme)
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();
            string[] lines = [.. Enumerable.Range(1, 30).Select(number => $"The backup \"F:/GameBackups/alpha/2026-12-{number:00}_10-00-00.zip\" already exists in the new folder with different contents, so it was left alone and not copied.")];
            Task<string> answer = rig.Dialogs.ShowAsync(RootChangeFlow.ProblemsRequest(12, lines, @"E:\SaveBackups"), Ct);
            await rig.UntilAsync(() => Open(rig) is not null);
            ShellDialog dialog = Open(rig)!;
            await rig.SettleAsync();

            Assert.Equal(Strings.RootChange_Problems_Title, Visuals.Get<TextBlock>(dialog, "DialogTitle").Text);
            Button keep = Named(dialog, "DialogButton:keep");
            Button use = Named(dialog, "DialogButton:use");
            AssertInside(rig, dialog, keep);
            AssertInside(rig, dialog, use);
            Assert.True(dialog.ActualHeight <= 500, "The dialog is taller than the window's smallest height.");
            Assert.Empty(host.Binding.Errors);

            await InvokeAsync(rig, keep);
            Assert.Equal("keep", await answer.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        }));
    }
}
