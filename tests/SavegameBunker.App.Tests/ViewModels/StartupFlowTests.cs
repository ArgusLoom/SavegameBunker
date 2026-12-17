using System.Windows;
using System.Windows.Controls;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-03, APP-11: the start of the app is one ordered sequence of awaited steps that begins after the window is shown. A held step
/// holds every later one and leaves the window free; a step that throws is reported and the later ones still run. The tests wait on
/// states and tasks (a gate, a recorded event), never on time, and read the order from the events the fake engine and the fake
/// dialogs record, so they do not depend on which background reader is first.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class StartupFlowTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private const string CatalogPath = "C:/fake/games.json";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs, FakePlatform Platform) Create(IShellEngine engine, string catalogPath = CatalogPath)
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, catalogPath, platform, gate, dialogs);
        return (shell, ui, dialogs, platform);
    }

    // Runs what the view models posted until the condition holds; fails after a minute rather than hang.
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

    private static async Task FinishAsync(Task start, ManualDispatcher ui, IShellEngine engine)
    {
        await UntilAsync(ui, () => start.IsCompleted);
        await start;
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static CatalogProblem Damaged(CatalogProblemKind kind, string? subject, int position, int? line) => new(kind, subject, position, line);

    [Fact]
    [Trait("Behavior", "BHV-UI-185")]
    public async Task The_start_runs_load_then_the_list_report_then_the_sweep_and_a_held_step_holds_the_later_ones()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Problems = [Damaged(CatalogProblemKind.MissingSaveDir, "Beta Run", 2, 14)],
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        dialogs.Events = engine.Events;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialogs.WhileOpen = (_, token) => release.Task.WaitAsync(token);

        Task start = shell.StartAsync();
        await UntilAsync(ui, () => dialogs.Requests.Count == 1);

        // The report is open and holds the sweep: the rows are there and say Checking, nothing was checked, the start is not over.
        Assert.Equal(["load", "scan", "leftovers", "dialog:" + Strings.Dialog_Damaged_Title], engine.Events.ToArray());
        Assert.Equal(0, engine.CheckCalls("alpha"));
        Assert.False(start.IsCompleted);
        Assert.False(shell.IsLoading);
        Assert.Equal(GameStateKind.Checking, Assert.Single(shell.Rows.AllRows).State.Kind);

        release.SetResult();
        await FinishAsync(start, ui, engine);
        Assert.Equal(["load", "scan", "leftovers", "dialog:" + Strings.Dialog_Damaged_Title, "check"], engine.Events.ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-185")]
    public async Task The_window_is_shown_before_the_games_list_is_read_and_says_it_is_checking_with_no_dialog_in_the_way()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"));
            using WindowRig rig = WindowRig.OpenUnstarted(engine);
            FakeEngine.Gate load = engine.HoldLoad();

            Task start = rig.Shell.StartAsync();
            await load.Entered.Task.WaitAsync(Timeout, Ct);
            await rig.SettleAsync();

            Assert.True(rig.Shell.IsLoading);
            Assert.False(rig.Shell.Gate.IsDialogOpen);
            var loading = Visuals.Get<FrameworkElement>(rig.Window, "LoadingPanel");
            Assert.True(loading.IsVisible);
            Assert.Equal(Strings.Band_Checking_Title, Visuals.Get<TextBlock>(rig.Window, "LoadingText").Text);
            Assert.False(Visuals.Get<FrameworkElement>(rig.Window, "Columns").IsVisible);
            Assert.False(Visuals.Get<FrameworkElement>(rig.Window, "FirstRun").IsVisible);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "StatusBar").IsVisible);

            load.Release();
            await rig.UntilAsync(() => start.IsCompleted);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            await rig.SettleAsync();

            Assert.False(rig.Shell.IsLoading);
            Assert.False(loading.IsVisible);
            Assert.True(Visuals.Get<FrameworkElement>(rig.Window, "Columns").IsVisible);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-185")]
    public async Task A_seeded_games_list_shows_the_first_run_centre_and_no_dialog()
    {
        var engine = new FakeEngine { Seeded = true };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.True(shell.ShowFirstRun);
        Assert.False(shell.ShowColumns);
        Assert.False(shell.ShowListNotLoaded);
        Assert.Empty(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-185")]
    public async Task A_load_that_throws_reaches_the_window_and_the_start_does_not_throw()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { LoadThrows = new InvalidOperationException("the disk went away") };
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);

        Task start = shell.StartAsync();
        await UntilAsync(ui, () => start.IsCompleted);
        await start;

        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        Assert.False(shell.IsLoading);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-185")]
    public async Task A_step_that_throws_is_reported_and_the_later_steps_still_run()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Problems = [Damaged(CatalogProblemKind.NullEntry, null, 2, 22)],
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        dialogs.Answer = _ => throw new InvalidOperationException("the dialog host is gone");

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        Assert.Equal(1, engine.CheckCalls("alpha"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-186")]
    public async Task Two_damaged_entries_of_eight_are_listed_with_their_reasons_and_Continue_with_six_games_is_the_default()
    {
        var engine = new FakeEngine(("a1", "One"), ("a2", "Two"), ("a3", "Three"), ("a4", "Four"), ("a5", "Five"), ("a6", "Six"))
        {
            Problems =
            [
                Damaged(CatalogProblemKind.MissingSaveDir, "Ember Hollow", 3, 14),
                Damaged(CatalogProblemKind.NullEntry, null, 5, 22),
            ],
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Dialog_Damaged_Title, request.Title);
        Assert.Equal(DialogSeverity.Warning, request.Severity);
        Assert.Equal("2 entries in games.json are damaged and were skipped:", Assert.Single(request.Body));
        Assert.Equal(["Line 14 \u2014 Ember Hollow: the save folder is missing", "Line 22 \u2014 the entry can't be read"], request.Entries);
        Assert.Equal(
            "The other 6 games loaded normally. games.json was left as it is, and SavegameBunker won't change it until the damaged entries are fixed.",
            request.Note);

        DialogButton open = request.Buttons.Single(button => button.Id == "open");
        DialogButton go = request.Buttons.Single(button => button.IsDefault);
        Assert.Equal("Continue with 6 games", go.Text);
        Assert.Equal(go.Id, request.DefaultId);
        Assert.Equal(Strings.Dialog_OpenGamesList, open.Text);
        Assert.False(open.Closes);
        open.Run!();
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal([CatalogPath], platform.OpenedLists);

        // The six games that loaded carry on: rows, sweep.
        Assert.Equal(6, shell.Rows.AllRows.Count);
        Assert.Equal(1, engine.CheckCalls("a1"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-186")]
    public async Task One_damaged_entry_and_no_game_that_loaded_each_say_so_in_the_singular_and_the_empty_case()
    {
        var one = new FakeEngine(("a1", "One"), ("a2", "Two")) { Problems = [Damaged(CatalogProblemKind.UnsafeId, "Bad", 3, 9)] };
        (ShellViewModel first, ManualDispatcher firstUi, FakeDialogs firstDialogs, _) = Create(one);
        await FinishAsync(first.StartAsync(), firstUi, one);
        DialogRequest single = Assert.Single(firstDialogs.Requests);
        Assert.Equal("1 entry in games.json is damaged and was skipped:", Assert.Single(single.Body));
        Assert.StartsWith("The other 2 games loaded normally.", single.Note, StringComparison.Ordinal);

        var none = new FakeEngine { Problems = [Damaged(CatalogProblemKind.MissingId, null, 1, 3), Damaged(CatalogProblemKind.DuplicateId, "Dup", 2, null)] };
        (ShellViewModel second, ManualDispatcher secondUi, FakeDialogs secondDialogs, _) = Create(none);
        await FinishAsync(second.StartAsync(), secondUi, none);
        DialogRequest empty = Assert.Single(secondDialogs.Requests);
        Assert.Equal("Continue with no games", empty.Buttons.Single(button => button.IsDefault).Text);
        Assert.StartsWith("No other game could be loaded.", empty.Note, StringComparison.Ordinal);
        Assert.Equal("Line unknown \u2014 Dup: its id is used by an earlier entry", empty.Entries![1]);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-186")]
    public async Task A_backup_folder_that_does_not_expand_is_no_damaged_entry_and_asks_nothing()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Problems = [Damaged(CatalogProblemKind.UnresolvableBackupRoot, "backupRoot", 0, null)] };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Empty(dialogs.Requests);
        Assert.Equal(1, engine.CheckCalls("alpha"));
    }

    public static TheoryData<ErrorCode, bool> Unloadable() => new()
    {
        { ErrorCode.CatalogMalformed, true },
        { ErrorCode.CatalogUnreadable, false },
        { ErrorCode.CatalogFolderUnavailable, false },
    };

    [Theory]
    [MemberData(nameof(Unloadable))]
    [Trait("Behavior", "BHV-UI-187")]
    public async Task A_games_list_that_cannot_be_loaded_says_why_offers_Open_only_for_a_malformed_one_and_the_window_shows_Refresh(ErrorCode code, bool canOpen)
    {
        OperationError error = OperationError.Of(code, CatalogPath);
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Fatal = error };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Dialog_NotLoaded_Title, request.Title);
        Assert.Equal(Messages.Describe(error), Assert.Single(request.Body));
        Assert.Equal(canOpen, request.Buttons.Any(button => button.Id == "open" && button.Text == Strings.Dialog_OpenGamesList));
        Assert.Equal("close", request.DefaultId);

        // The window then says the same with Refresh, not the first-run centre; nothing was checked.
        Assert.True(shell.ShowListNotLoaded);
        Assert.False(shell.ShowFirstRun);
        Assert.False(shell.ShowColumns);
        Assert.Equal(Messages.Describe(error), shell.ListNotLoadedText);
        Assert.True(shell.RefreshCommand.CanExecute(null));
        Assert.Equal(0, engine.CheckCalls("alpha"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-187")]
    public async Task Refresh_after_the_games_list_was_fixed_shows_the_rows_and_runs_the_sweep_without_a_second_report()
    {
        var engine = new FakeEngine { Fatal = OperationError.Of(ErrorCode.CatalogMalformed, CatalogPath) };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await FinishAsync(shell.StartAsync(), ui, engine);
        Assert.True(shell.ShowListNotLoaded);

        engine.Fatal = null;
        engine.SetGames(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        shell.RefreshCommand.Execute(null);
        await shell.RefreshTask.WaitAsync(Timeout, Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.False(shell.ShowListNotLoaded);
        Assert.True(shell.ShowColumns);
        Assert.Null(shell.ListNotLoadedText);
        Assert.Equal(2, shell.Rows.AllRows.Count);
        Assert.Equal(1, engine.CheckCalls("alpha"));
        Assert.Single(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-187")]
    public async Task A_malformed_games_list_on_disk_is_reported_and_its_bytes_are_unchanged()
    {
        using AppWorld world = AppWorld.CreateFromFixture("malformed.json");
        byte[] before = await File.ReadAllBytesAsync(world.CatalogPath, Ct);
        var engine = new ShellEngine(world.Engine);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine, world.CatalogPath);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Dialog_NotLoaded_Title, request.Title);
        Assert.Contains(request.Buttons, button => button.Id == "open");
        Assert.True(shell.ShowListNotLoaded);
        Assert.Equal(before, await File.ReadAllBytesAsync(world.CatalogPath, Ct));
        // No safety copy and no temp file beside it (a wildcard would also match the file itself).
        Assert.Equal(["games.json"], Directory.EnumerateFiles(world.Root).Select(Path.GetFileName).Where(name => name!.StartsWith("games.json", StringComparison.Ordinal)).ToArray());
    }
}
