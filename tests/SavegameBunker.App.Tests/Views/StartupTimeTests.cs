using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-11 (the in-process part): with 100 games and a check that is held open, the window is shown, the list is filled and search,
/// selection and Back up work before the check ends, also while the scan for left-behind folders waits on save folders that do not
/// answer. The tests wait on states and tasks, never on a duration: the 1-second target is defined on the reference machine (07-14), so
/// the measured times only go to the test output. The log gets one "window usable" line per start.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed partial class StartupTimeTests(StaHost host, ITestOutputHelper output)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Name(int number) => $"game{number:000}";

    // 100 games; the first one needs a backup until it was backed up, and every other one is current, so no reminder asks anything at the end.
    private static FakeEngine HundredGames()
    {
        (string, string)[] games = [.. Enumerable.Range(1, 100).Select(number => (Name(number), $"Game {number:000}"))];
        var engine = new FakeEngine(games);
        engine.StatusResult = game => game.Value == Name(1) && engine.BackUpCalls == 0
            ? Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value)
            : Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value);
        return engine;
    }

    private static RowViewModel? Row(WindowRig rig, int number) => rig.Shell.Rows.Find(GameId.Create(Name(number))!);

    // True once the game's row exists and its check has arrived.
    private static bool IsChecked(WindowRig rig, int number) => Row(rig, number) is { State.Kind: not GameStateKind.Checking };

    // The window is usable when every one of these holds; each is read from what the window shows, not from the view model alone.
    private static async Task AssertUsableAsync(WindowRig rig, FakeEngine engine)
    {
        // The list is filled: 100 games in the list and containers on screen.
        ListView list = Visuals.Get<ListView>(rig.Window, "GameList");
        Assert.False(rig.Shell.IsLoading);
        Assert.Equal(100, rig.Shell.Rows.AllRows.Count);
        Assert.Equal(100, list.Items.Count);
        Assert.NotEmpty(Visuals.All(list).OfType<ListViewItem>());

        // Typing in the search filters the list, and clearing it brings every game back.
        var search = Visuals.Get<Wpf.Ui.Controls.TextBox>(rig.Window, "SearchBox");
        search.Text = "Game 07";
        await rig.UntilAsync(() => list.Items.Count == 10);
        Assert.Equal(10, rig.Shell.Rows.Rows.Count);
        search.Text = string.Empty;
        await rig.UntilAsync(() => list.Items.Count == 100);

        // Selecting works: the game becomes the selected one and the detail pane follows it.
        rig.Shell.Rows.SelectOnly(GameId.Create(Name(1))!);
        await rig.SettleAsync();
        Assert.Equal(Name(1), rig.Shell.Rows.SelectedRow?.Id.Value);

        // A checked game can be backed up while the rest are still being checked: the backup starts and the row reads backed up.
        Assert.True(rig.Shell.BackUpCommand.CanExecute(null));
        rig.Shell.BackUpCommand.Execute(null);
        await rig.UntilAsync(() => Row(rig, 1)?.State.Kind == GameStateKind.Current);
        Assert.Equal(1, engine.BackUpCalls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-230")]
    public async Task With_100_games_and_a_check_that_is_held_open_the_window_is_shown_filled_and_usable()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = HundredGames();
            FakeEngine.Gate held = engine.HoldCheck(Name(2));
            using WindowRig rig = WindowRig.OpenUnstarted(engine);
            Stopwatch clock = Stopwatch.StartNew();

            Task start = rig.Shell.StartAsync();
            await rig.UntilAsync(() => held.Entered.Task.IsCompleted && IsChecked(rig, 1));
            output.WriteLine($"100 games, every save folder answers: the first game is checked and the list is filled {clock.ElapsedMilliseconds} ms after the start");

            // The check is held at the second game, so the start has not ended and the rest of the list still says Checking.
            Assert.False(start.IsCompleted);
            Assert.Equal(GameStateKind.Checking, Row(rig, 3)!.State.Kind);
            await AssertUsableAsync(rig, engine);
            output.WriteLine($"... and search, selection and Back up worked {clock.ElapsedMilliseconds} ms after the start");

            held.Release();
            await rig.UntilAsync(() => start.IsCompleted);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            await rig.SettleAsync();
            Assert.Equal(100, rig.Shell.Rows.AllRows.Count(row => row.State.Kind != GameStateKind.Checking));
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-230")]
    public async Task With_100_games_and_save_folders_that_do_not_answer_the_check_runs_beside_the_scan_for_left_behind_folders()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = HundredGames();
            string leftover = Path.Combine(Path.GetTempPath(), "SavegameBunker.StartupTime", ".savegamebunker-restore-old-1");
            engine.Leftovers.Add(new GameLeftover(GameId.Create(Name(1))!, "Game 001", new LeftoverFolder(leftover, LeftoverKind.Old)));
            FakeEngine.Gate scan = engine.HoldLeftovers();
            using WindowRig rig = WindowRig.OpenUnstarted(engine);
            Stopwatch clock = Stopwatch.StartNew();

            Task start = rig.Shell.StartAsync();
            await rig.UntilAsync(() => scan.Entered.Task.IsCompleted);

            // The scan waits. The check does not wait for it: the first game gets its result while the scan is still open.
            await rig.UntilAsync(() => IsChecked(rig, 1));
            Assert.False(scan.Released.Task.IsCompleted);
            Assert.False(start.IsCompleted);
            Assert.Empty(Row(rig, 1)!.Leftovers);
            output.WriteLine($"100 games, the scan for left-behind folders waits: the first game is checked {clock.ElapsedMilliseconds} ms after the start");

            await AssertUsableAsync(rig, engine);
            output.WriteLine($"... and search, selection and Back up worked {clock.ElapsedMilliseconds} ms after the start");

            // The scan ends later and still reaches its game; the start ends after both.
            scan.Release();
            await rig.UntilAsync(() => start.IsCompleted);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            await rig.SettleAsync();
            Assert.Equal(leftover, Assert.Single(Row(rig, 1)!.Leftovers).Path);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-230")]
    public async Task The_dialogs_of_the_start_keep_their_order_with_the_scan_running_beside_the_check()
    {
        await host.InvokeAsync(async () =>
        {
            // One damaged entry in the games list, and games that need a backup: the report comes first and holds the check, the reminder
            // comes last, after the check and after the scan.
            var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
            {
                Problems = [new CatalogProblem(CatalogProblemKind.MissingSaveDir, "Gamma", 3, 20)],
            };
            FakeEngine.Gate scan = engine.HoldLeftovers();
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs) = ShellOver(engine);
            dialogs.Events = engine.Events;
            var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialogs.WhileOpen = (_, token) => answered.Task.WaitAsync(token);

            Task start = shell.StartAsync();
            await UntilAsync(ui, () => dialogs.Requests.Count == 1);

            // The report is open and holds everything behind it: no check and no scan yet.
            Assert.Equal(Strings.Dialog_Damaged_Title, dialogs.Requests[0].Title);
            Assert.Equal(["load", "scan", "dialog:" + Strings.Dialog_Damaged_Title], engine.Events.ToArray());
            Assert.Equal(0, engine.CheckCalls("alpha"));

            // Answered, the check and the scan start together; the scan waits and the check does not wait for it, and no reminder asks yet.
            answered.SetResult();
            await UntilAsync(ui, () => engine.CheckCalls("beta") > 0 && scan.Entered.Task.IsCompleted);
            Assert.Single(dialogs.Requests);
            Assert.False(start.IsCompleted);

            // The reminder comes last: after the check and after the scan.
            scan.Release();
            await UntilAsync(ui, () => dialogs.Requests.Count == 2);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, System.Text.CompositeFormat.Parse(Strings.Band_Needs_Many), 2), dialogs.Requests[1].Title);
            await UntilAsync(ui, () => start.IsCompleted);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-231")]
    public async Task The_window_logs_one_usable_line_per_start_with_the_time_from_a_clock_timestamp()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest")) { StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value) };
            var ui = new ManualDispatcher();
            var gate = new CommandGate();
            DialogHost dialogs = DialogHost.ForCurrentThread(gate);
            ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", null, gate, dialogs, null, world.Log);
            var window = new MainWindow(shell, dialogs);
            try
            {
                long startedAt = TimeProvider.System.GetTimestamp();
                window.NoteStart(startedAt);
                Visuals.ShowOffScreen(window);
                Task start = shell.StartAsync();

                string[] lines = await UsableLinesAsync(world, window, ui);
                Assert.Single(lines);
                Assert.Matches(UsableLine(), lines[0]);

                // Whatever asks again, the start has its one line.
                shell.NoteWindowUsable(startedAt);
                Assert.Single(await UsableLinesAsync(world, window, ui));
                await start;
            }
            finally
            {
                window.CloseWithoutAsking();
                shell.Dispose();
            }
        });
    }

    [GeneratedRegex(@"^\S+ info window usable after \d+ ms$", RegexOptions.CultureInvariant)]
    private static partial Regex UsableLine();

    private static async Task<string[]> UsableLinesAsync(AppWorld world, MainWindow window, ManualDispatcher ui)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (true)
        {
            ui.RunPending();
            await Visuals.SettleAsync(window);
            await world.Log.FlushAsync();
            string file = Path.Combine(world.Log.Folder, "savegamebunker.log");
            string[] lines = File.Exists(file) ? [.. (await File.ReadAllLinesAsync(file, Ct)).Where(line => line.Contains("window usable", StringComparison.Ordinal))] : [];
            if (lines.Length > 0 || DateTime.UtcNow > end)
            {
                return lines;
            }

            await Task.Delay(10, Ct);
        }
    }

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs) ShellOver(FakeEngine engine)
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        return (ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), gate, dialogs), ui, dialogs);
    }

    private static async Task UntilAsync(ManualDispatcher ui, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in a minute.");
            ui.RunPending();
            await Task.Delay(1, Ct);
        }

        ui.RunPending();
    }
}
