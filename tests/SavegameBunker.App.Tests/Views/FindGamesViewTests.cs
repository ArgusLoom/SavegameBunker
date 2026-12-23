using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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

    private static void Key(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-279")]
    public async Task The_scanning_dialog_shows_the_counts_and_the_game_and_Cancel_closes_it(bool escape)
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

            if (escape)
            {
                Key(dialog, System.Windows.Input.Key.Escape);
            }
            else
            {
                Press(DialogButton(dialog, "cancel"));
            }

            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted && !Visuals.All(rig.Window).OfType<ShellDialog>().Any());
            await rig.SettleAsync();
            Assert.Equal(Strings.Find_Cancelled, rig.Shell.Snackbar.Text);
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

            // Enter does not press the button that is off, with the focus on the row or anywhere else in the dialog.
            Key(tick, System.Windows.Input.Key.Enter);
            Key(dialog, System.Windows.Input.Key.Enter);
            await rig.SettleAsync();
            Assert.False(rig.Shell.FlowTask.IsCompleted);
            Assert.True(dialog.IsVisible);
            Assert.Empty(engine.Saves);

            Press(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(engine.Saves);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-284")]
    public async Task The_results_dialog_shows_the_count_Select_all_and_none_and_the_end_of_a_long_folder()
    {
        string folder = "C:/Users/Player/" + string.Join("/", Enumerable.Repeat("Another folder of saves", 8)) + "/TheGame";
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, _) => new ScanResult(
                [
                    new ScanHit("new-one", "New One", folder, 1, 45_000_000, DateTime.UtcNow.AddDays(-75)),
                    new ScanHit("new-two", "Other Two", "C:/fake/found/new-two", 1, 2048, null),
                ],
                [],
                0),
        };
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_ResultsTitle);

            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_Found), "2"), Visuals.Get<TextBlock>(dialog, "FindHeading").Text);
            Assert.Equal(["NO", "OT"], Visuals.All(dialog).OfType<TextBlock>().Where(text => text.Name == "FindHitMonogram").Select(text => text.Text));

            TextBlock detail = Visuals.All(dialog).OfType<TextBlock>().First(text => text.Name == "FindHitDetail");
            Assert.EndsWith("/TheGame", detail.Text, StringComparison.Ordinal);
            Assert.Contains("\u2026", detail.Text, StringComparison.Ordinal);
            Assert.Equal(folder, detail.ToolTip);
            var whole = new TextBlock { Text = detail.Text, FontSize = detail.FontSize, FontFamily = detail.FontFamily, FontWeight = detail.FontWeight };
            whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(whole.DesiredSize.Width <= detail.ActualWidth + 0.5, $"The line is cut at its end: {whole.DesiredSize.Width} in {detail.ActualWidth}.");

            Press(Visuals.Get<Button>(dialog, "FindSelectNone"));
            await rig.SettleAsync();
            Assert.All(Visuals.All(dialog).OfType<CheckBox>(), tick => Assert.False(tick.IsChecked));
            Assert.False(DialogButton(dialog, "add").IsEnabled);

            Press(Visuals.Get<Button>(dialog, "FindSelectAll"));
            await rig.SettleAsync();
            Assert.All(Visuals.All(dialog).OfType<CheckBox>(), tick => Assert.True(tick.IsChecked));
            Assert.True(DialogButton(dialog, "add").IsEnabled);

            Press(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-280")]
    public async Task Enter_with_the_focus_on_a_ticked_row_adds_the_ticked_games()
    {
        FakeEngine engine = Engine([null]);
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_ResultsTitle);
            CheckBox tick = Assert.Single(Visuals.All(dialog).OfType<CheckBox>());

            // As after a player has set the ticks with the space key.
            Key(tick, System.Windows.Input.Key.Enter);
            await rig.SettleAsync();

            Assert.False(Visuals.All(rig.Window).OfType<ShellDialog>().Any(), "Enter on a row did not press the add button.");
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Single(engine.Saves);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-285")]
    [Trait("Behavior", "BHV-UI-306")]
    public async Task The_results_dialog_has_two_closed_rows_for_what_was_left_out()
    {
        KnownGame[] shared = [.. KnownGamesCatalog.All.Take(2)];
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, _) => new ScanResult(
                [new ScanHit("new-one", "New One", "C:/fake/found/new-one", 1, 2048, null)], [.. shared.Select(game => game.Id)], 4),
        };
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_ResultsTitle);
            var already = Visuals.Get<ToggleButton>(dialog, "FindAlready");
            var leftOut = Visuals.Get<ToggleButton>(dialog, "FindLeftOut");
            Assert.True(already.IsVisible && leftOut.IsVisible);
            Assert.False(already.IsChecked == true || leftOut.IsChecked == true);
            object focus = Application.Current.FindResource("DefaultControlFocusVisualStyle");
            Assert.Same(focus, already.FocusVisualStyle);
            Assert.Same(focus, leftOut.FocusVisualStyle);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_Already), "4"), already.Content);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Find_LeftOut), "2"), leftOut.Content);
            string[] Shown() => [.. Visuals.All(dialog).OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text)];
            Assert.DoesNotContain(Strings.Find_AlreadyNote, Shown());
            Assert.DoesNotContain(Strings.Find_LeftOutShared, Shown());

            already.IsChecked = true;
            await rig.SettleAsync();
            Assert.Contains(Strings.Find_AlreadyNote, Shown());
            Assert.DoesNotContain("Alpha Quest", Shown());
            Assert.DoesNotContain("New One", Shown());

            leftOut.IsChecked = true;
            await rig.SettleAsync();
            Assert.False(already.IsChecked);
            Assert.All(shared, game => Assert.Contains(game.DisplayName, Shown()));
            Assert.Equal(2, Shown().Count(text => text == Strings.Find_LeftOutShared));

            leftOut.IsChecked = false;
            await rig.SettleAsync();
            Assert.Contains("New One", Shown());

            Press(DialogButton(dialog, "cancel"));
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Theory]
    [InlineData("manual")]
    [InlineData("close")]
    [InlineData("escape")]
    [Trait("Behavior", "BHV-UI-282")]
    public async Task Nothing_found_offers_Add_a_game_manually_and_Close(string act)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            ShellDialog dialog = await PressFindAsync(rig, Strings.Find_NothingTitle);
            Assert.Equal(Strings.FirstRun_Add, DialogButton(dialog, "manual").Content);
            Assert.Equal(Strings.Dialog_Close, DialogButton(dialog, "close").Content);

            if (act == "escape")
            {
                Key(dialog, System.Windows.Input.Key.Escape);
            }
            else
            {
                Press(DialogButton(dialog, act));
            }

            if (act == "manual")
            {
                await UntilShownAsync(rig, Strings.AddGame_Title);

                // The flow in flight is the add flow.
                Assert.False(rig.Shell.FlowTask.IsCompleted);
                Press(DialogButton(Visuals.All(rig.Window).OfType<ShellDialog>().Single(), "cancel"));
            }

            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted && !Visuals.All(rig.Window).OfType<ShellDialog>().Any());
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
