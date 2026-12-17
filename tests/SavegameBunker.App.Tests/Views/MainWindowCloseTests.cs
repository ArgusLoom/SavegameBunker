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
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-06 on a real window: closing it while nothing runs, while a restore runs and while it is in its final step. The window is the
/// shipped one over a scripted engine; a close is a real <c>Window.Close()</c>, an answer is a real click or key in the dialog, and
/// every wait is a bounded poll on a condition, never a fixed sleep. Each test leaves no window open and no operation running.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class MainWindowCloseTests(StaHost host)
{
    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine Games() =>
        new(("alpha", "Alpha Quest"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
        };

    private static ShellDialog? Open(WindowRig rig) => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault();

    private static async Task<ShellDialog> ShownAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Open(rig) is not null);
        return Open(rig)!;
    }

    private static async Task ClickAsync(WindowRig rig, ShellDialog dialog, string id)
    {
        System.Windows.Controls.Button button = Visuals.All(dialog).OfType<System.Windows.Controls.Button>().First(candidate => AutomationProperties.GetAutomationId(candidate) == "DialogButton:" + id);
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!).Invoke();
        await rig.SettleAsync();
    }

    private static string[] ButtonIds(ShellDialog dialog) =>
        [.. Visuals.All(dialog).OfType<System.Windows.Controls.Button>().Select(AutomationProperties.GetAutomationId).Where(id => id.StartsWith("DialogButton:", StringComparison.Ordinal))];

    private static void Key(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    // Polls with the dispatcher running until the window has closed; the shipped window closes only after its flow said yes.
    private static async Task ClosedAsync(WindowRig rig, Func<bool> closed)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(30);
        while (!closed())
        {
            Assert.True(DateTime.UtcNow < end, "The window did not close in 30 seconds.");
            rig.Ui.RunPending();
            await Task.Delay(10, Ct);
        }
    }

    // A restore of Alpha Quest that the engine holds: answered yes, then waiting inside the extraction (or inside the swap).
    private static async Task StartRestoreAsync(WindowRig rig, FakeEngine.Gate held)
    {
        await rig.UntilAsync(() => rig.Shell.Rows.Rows.Count == 1);
        rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows[0];
        rig.Shell.RestoreCommand.Execute(null);
        ShellDialog question = await ShownAsync(rig);
        await ClickAsync(rig, question, RestorePromptText.RestoreId);
        await held.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await rig.UntilAsync(() => rig.Shell.Band.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public async Task With_nothing_running_closing_the_window_closes_it_and_asks_nothing()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games());
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;

            rig.Window.Close();
            await ClosedAsync(rig, () => closed);

            Assert.False(rig.Shell.Closing.IsDeciding);
            Assert.True(closed);
            Assert.Empty(Visuals.All(rig.Window).OfType<ShellDialog>());
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public async Task While_a_restore_runs_closing_asks_and_Keep_waiting_leaves_the_window_open_and_the_restore_running()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            FakeEngine.Gate extract = engine.HoldExtract("alpha");
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;
            await StartRestoreAsync(rig, extract);

            rig.Window.Close();
            ShellDialog dialog = await ShownAsync(rig);

            Assert.Equal(Strings.Close_Restore_Title, Visuals.Get<System.Windows.Controls.TextBlock>(dialog, "DialogTitle").Text);
            Assert.Equal(["DialogButton:cancel-close", "DialogButton:wait"], ButtonIds(dialog));

            // A second click on the close button while the question is open asks nothing more.
            rig.Window.Close();
            await rig.SettleAsync();
            Assert.Single(Visuals.All(rig.Window).OfType<ShellDialog>());

            // Enter is Keep waiting: nothing is cancelled and the window stays.
            Key(Visuals.Get<FrameworkElement>(dialog, "DialogBody"), System.Windows.Input.Key.Enter);
            await rig.UntilAsync(() => Open(rig) is null && !rig.Shell.Closing.IsDeciding);

            Assert.False(closed);
            Assert.Equal(OperationKind.Restore, engine.Queue.Current.Kind);
            Assert.False(engine.Queue.Current.CancelRequested);
            extract.Released.TrySetResult();
            await rig.UntilAsync(() => engine.Queue.Current.Kind is null);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-182")]
    public async Task Cancel_and_close_stops_the_restore_before_its_final_step_and_closes_the_window_once()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            FakeEngine.Gate extract = engine.HoldExtract("alpha");
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;
            await StartRestoreAsync(rig, extract);

            rig.Window.Close();
            ShellDialog dialog = await ShownAsync(rig);
            await ClickAsync(rig, dialog, CloseFlow.CancelAndCloseId);
            await ClosedAsync(rig, () => closed);

            Assert.Null(engine.Queue.Current.Kind);
            Assert.Empty(engine.RestoreChecks);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-181")]
    public async Task In_the_final_step_the_window_cannot_be_closed_and_closes_once_the_step_has_ended()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games();
            FakeEngine.Gate swap = engine.HoldSwap("alpha");
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            bool closed = false;
            rig.Window.Closed += (_, _) => closed = true;
            await StartRestoreAsync(rig, swap);
            Assert.Equal(QueuePhase.Finishing, engine.Queue.Current.Phase);

            rig.Window.Close();
            ShellDialog dialog = await ShownAsync(rig);

            Assert.Equal(Strings.Close_Final_Title, Visuals.Get<System.Windows.Controls.TextBlock>(dialog, "DialogTitle").Text);
            Assert.Equal(["DialogButton:wait"], ButtonIds(dialog));
            await ClickAsync(rig, dialog, CloseFlow.KeepWaitingId);
            await rig.UntilAsync(() => Open(rig) is null && !rig.Shell.Closing.IsDeciding);
            Assert.False(closed);
            Assert.Equal(QueuePhase.Finishing, engine.Queue.Current.Phase);

            swap.Released.TrySetResult();
            await rig.UntilAsync(() => engine.Queue.Current.Kind is null);
            rig.Window.Close();
            await ClosedAsync(rig, () => closed);
        });
    }
}
