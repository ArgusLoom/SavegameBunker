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
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.Tests.Views;

/// <summary>APP-13: what the window shows of Find games, and that closing it is never held up by the two dialogs.</summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class FindGamesViewTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine Engine(IProgress<ScanProgress>?[] sink) => new(("alpha", "Alpha Quest"))
    {
        GamesScan = (_, progress) =>
        {
            sink[0] = progress;
            return new ScanResult([new ScanHit("new-one", "New One", "C:/fake/found/new-one", 1, 2048, DateTime.UtcNow.AddDays(-3))], [], 0);
        },
    };

    private static async Task<ShellDialog> PressFindAsync(WindowRig rig, string title)
    {
        var find = Visuals.Get<Button>(rig.Window, "FindGamesButton");
        Assert.True(find.IsEnabled, "Find games is off.");
        ((IInvokeProvider)new ButtonAutomationPeer(find).GetPattern(PatternInterface.Invoke)).Invoke();
        await UntilShownAsync(rig, title);
        return Visuals.All(rig.Window).OfType<ShellDialog>().Single();
    }

    private static Task UntilShownAsync(WindowRig rig, string title) =>
        rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(dialog => ((DialogRequest)dialog.DataContext).Title == title && dialog.IsLoaded));

    private static Button DialogButton(ShellDialog dialog, string id) =>
        Visuals.All(dialog).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:" + id);

    private static void Press(Button button) => ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();

    [Fact]
    [Trait("Behavior", "BHV-UI-279")]
    public async Task The_scanning_dialog_shows_the_counts_and_the_game_and_Cancel_closes_it()
    {
        IProgress<ScanProgress>?[] sink = [null];
        FakeEngine engine = Engine(sink);
        var hold = new FakeEngine.Gate();
        engine.GamesScanHold = hold;
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_ScanningTitle);
            await hold.Entered.Task.WaitAsync(Timeout, Ct);
            TextBlock line = Visuals.Get<TextBlock>(dialog, "ScanProgressLine");
            Assert.False(line.IsVisible);
            Assert.True(Visuals.Get<ProgressBar>(dialog, "ScanProgressBar").IsIndeterminate);

            int table = KnownGamesCatalog.All.Count;
            sink[0]!.Report(new ScanProgress(3, table, 1, "Some Game"));
            await rig.SettleAsync();

            Assert.True(line.IsVisible);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_Progress), "3", table.ToString("N0", CultureInfo.CurrentCulture), "1"), line.Text);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_Checking), "Some Game"), Visuals.Get<TextBlock>(dialog, "ScanCurrent").Text);

            Press(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted && !Visuals.All(rig.Window).OfType<ShellDialog>().Any());
            Assert.True(engine.GamesScanToken.IsCancellationRequested);
            Assert.Empty(engine.Saves);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-280")]
    public async Task The_results_dialog_shows_each_hit_and_the_button_follows_the_ticks()
    {
        FakeEngine engine = Engine([null]);
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_ResultsTitle);

            CheckBox tick = Assert.Single(Visuals.All(dialog).OfType<CheckBox>());
            Assert.True(tick.IsChecked);
            Assert.Equal("New One", Visuals.Get<TextBlock>(dialog, "FindHitName").Text);
            Assert.Contains("C:/fake/found/new-one", Visuals.Get<TextBlock>(dialog, "FindHitDetail").Text, StringComparison.Ordinal);
            Button add = DialogButton(dialog, "add");
            Assert.Equal(Strings.Find_AddOne, add.Content);
            Assert.True(add.IsEnabled);
            Assert.Equal(Strings.Shell_Cancel, DialogButton(dialog, "cancel").Content);

            tick.IsChecked = false;
            await rig.SettleAsync();
            Assert.False(add.IsEnabled);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_AddMany), "0"), add.Content);

            Press(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(engine.Saves);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task The_window_closes_while_the_scan_runs_and_while_the_results_are_shown(bool scanning)
    {
        FakeEngine engine = Engine([null]);
        if (scanning)
        {
            engine.GamesScanHold = new FakeEngine.Gate();
        }

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            await PressFindAsync(rig, scanning ? Strings.Find_ScanningTitle : Strings.Find_ResultsTitle);
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;

            rig.Window.Close();
            await rig.UntilAsync(() => closed);

            Assert.Empty(engine.Saves);
        });
    }
}
