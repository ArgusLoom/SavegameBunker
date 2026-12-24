using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>APP-13: Find games on this PC. The scan is a queue operation with its own dialog; the ticked hits are written once.</summary>
public sealed class FindGamesFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static string Count(int value) => SizeFormat.Count(value, CultureInfo.CurrentCulture);

    private static FakeEngine Two() => new(("alpha", "Alpha Quest"), ("beta", "Beta Quest"));

    // One time for all, so the name alone orders these hits.
    private static readonly DateTime ThreeDaysAgo = DateTime.UtcNow.AddDays(-3);

    private static ScanHit Hit(string id, string name, string? folder = null) =>
        new(id, name, folder ?? "C:/fake/found/" + id, 1, 2048, ThreeDaysAgo);

    private static ScanResult Found(params ScanHit[] hits) => new(hits, [], 0);

    // The scanning dialog stays open until the flow closes it, as the real one does.
    private static FakeDialogs Waiting() => new()
    {
        WhileOpen = (request, token) => request.Content is ScanProgressViewModel ? Task.Delay(System.Threading.Timeout.Infinite, token) : Task.CompletedTask,
    };

    private static async Task<(ShellViewModel Shell, ManualDispatcher Ui)> LoadedAsync(FakeEngine engine, FakeDialogs dialogs)
    {
        var ui = new ManualDispatcher();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", dialogs: dialogs);
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        return (shell, ui);
    }

    private static async Task EndedAsync(ShellViewModel shell, ManualDispatcher ui, FakeEngine engine)
    {
        await shell.FlowTask.WaitAsync(Timeout, Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static async Task FindAsync(ShellViewModel shell, ManualDispatcher ui, FakeEngine engine)
    {
        Assert.True(shell.FindGames.Command.CanExecute(null), "Find games is off.");
        shell.FindGames.Command.Execute(null);
        await EndedAsync(shell, ui, engine);
    }

    // ---- the progress

    [Fact]
    [Trait("Behavior", "BHV-UI-279")]
    public void The_progress_counts_against_the_whole_table_and_only_the_newest_report_waits_for_the_UI_thread()
    {
        var ui = new ManualDispatcher();
        int table = KnownGamesCatalog.All.Count;
        var content = new ScanProgressViewModel(ui, table);
        Assert.Equal(string.Empty, content.Line);
        Assert.Null(content.Current);
        Assert.True(content.IsIndeterminate);

        // Seven entries need no walk; they count as checked from the first report on.
        int walked = table - 7;
        for (int number = 1; number <= 500; number++)
        {
            content.Report(new ScanProgress(number, walked, 1, "Game " + number));
        }

        Assert.Equal(1, ui.PendingCount);
        ui.RunPending();
        Assert.Equal(Fmt(Strings.Find_Progress, Count(507), Count(table), Count(1)), content.Line);
        Assert.Equal(Fmt(Strings.Find_Checking, "Game 500"), content.Current);
        Assert.False(content.IsIndeterminate);
        Assert.Equal(Math.Floor(100d * 507 / table), content.Percent);

        content.Report(new ScanProgress(walked, walked, 2, "Last"));
        Assert.Equal(1, ui.PendingCount);
        ui.RunPending();
        string end = Fmt(Strings.Find_Progress, Count(table), Count(table), Count(2));
        Assert.Equal(end, content.Line);

        content.Report(new ScanProgress(1, walked, 0, "Under way"));
        content.Close();
        content.Report(new ScanProgress(2, walked, 0, "Late"));
        ui.RunPending();
        Assert.Equal(end, content.Line);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-279")]
    public async Task The_scan_reports_to_the_dialog_and_a_report_after_its_end_changes_nothing()
    {
        FakeEngine engine = Two();
        IProgress<ScanProgress>? sink = null;
        engine.GamesScan = (_, progress) =>
        {
            sink = progress;
            return Found();
        };
        var hold = new FakeEngine.Gate();
        engine.GamesScanHold = hold;
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        shell.FindGames.Command.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        DialogRequest scanning = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Find_ScanningTitle, scanning.Title);
        Assert.Equal([Strings.Shell_Cancel], scanning.Buttons.Select(button => button.Text));
        ScanProgressViewModel content = Assert.IsType<ScanProgressViewModel>(scanning.Content);

        // The queue runs a Scan, and the band, which has no state for it (UI-SPEC section 4), does not word it as a backup.
        ui.RunPending();
        Assert.Equal(OperationKind.Scan, engine.Queue.Current.Kind);
        Assert.NotEqual(BandKind.Backing, shell.Band.Kind);

        sink!.Report(new ScanProgress(1, 10, 0, "Some Game"));
        ui.RunPending();
        Assert.Equal(Fmt(Strings.Find_Checking, "Some Game"), content.Current);

        hold.Release();
        await EndedAsync(shell, ui, engine);
        sink.Report(new ScanProgress(2, 10, 0, "Late"));
        ui.RunPending();
        Assert.Equal(Fmt(Strings.Find_Checking, "Some Game"), content.Current);
    }

    // ---- cancel, failure, busy

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task Cancel_stops_the_scan_and_writes_nothing()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        engine.GamesScanHold = new FakeEngine.Gate();
        var dialogs = new FakeDialogs { Answer = request => request.Content is ScanProgressViewModel ? "cancel" : "add" };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.True(engine.GamesScanToken.IsCancellationRequested);
        Assert.Equal(Strings.Find_ScanningTitle, Assert.Single(dialogs.Requests).Title);
        Assert.Empty(engine.Saves);
        Assert.Equal(Strings.Find_Cancelled, shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task Cancel_reaches_a_scan_that_still_waits_for_the_background_check_to_stop()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        engine.GamesScanHold = new FakeEngine.Gate();
        var check = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialogs = new FakeDialogs { Answer = request => request.Content is ScanProgressViewModel ? "cancel" : "add" };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        // A background check that does not stop at once, as on a drive that is waking up.
        Assert.True(engine.Queue.TryStart(new OperationRequest(OperationKind.StatusSweep, (_, _) => check.Task)).IsStarted);
        ui.RunPending();
        shell.FindGames.Command.Execute(null);
        check.SetResult();
        await EndedAsync(shell, ui, engine);

        Assert.True(engine.GamesScanToken.IsCancellationRequested);
        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task Cancel_pressed_as_the_scan_ends_shows_no_results_and_writes_nothing()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        var hold = new FakeEngine.Gate();
        engine.GamesScanHold = hold;
        var dialogs = new FakeDialogs
        {
            Answer = request => request.Content is ScanProgressViewModel ? "cancel" : "add",
            WhileOpen = async (request, _) =>
            {
                if (request.Content is ScanProgressViewModel)
                {
                    hold.Release();
                    await engine.Queue.UserWorkEnded.WaitAsync(Timeout, Ct);
                    request.Buttons[0].Run?.Invoke();
                }
            },
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task A_scan_that_fails_closes_its_dialog_and_is_reported_as_an_unexpected_error()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => throw new InvalidOperationException("scripted");
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);
        await shell.ReportTask.WaitAsync(Timeout, Ct);

        Assert.Equal([Strings.Find_ScanningTitle, Strings.Crash_Title], dialogs.Requests.Select(request => request.Title));
        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task A_busy_queue_starts_no_scan_and_says_so()
    {
        FakeEngine engine = Two();
        var dialogs = new FakeDialogs();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.True(engine.Queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => release.Task)).IsStarted);

        await shell.FindGames.RunAsync(engine.Catalog, Ct);
        ui.RunPending();
        release.SetResult();

        Assert.Equal(Strings.Find_Busy, shell.Snackbar.Text);
        Assert.Empty(dialogs.Requests);
        Assert.DoesNotContain("scan-games", engine.Events);
    }

    // ---- the order and the selection

    private static ScanHit Played(string id, string name, DateTime? played) => new(id, name, "C:/fake/found/" + id, 1, 2048, played);

    [Fact]
    [Trait("Behavior", "BHV-UI-284")]
    public void The_results_list_the_last_played_game_first_games_without_a_time_last_and_equal_times_by_name()
    {
        DateTime yesterday = DateTime.UtcNow.AddDays(-1);
        DateTime lastWeek = DateTime.UtcNow.AddDays(-8);

        // Given in name order, as the scan delivers them; no two of them are in their final place.
        var content = new FindGamesViewModel(
            Found(
                Played("never", "A Never", null),
                Played("tie-upper", "B Zulu", lastWeek),
                Played("tie-lower", "b alpha", lastWeek),
                Played("yesterday", "C Yesterday", yesterday)),
            TimeProvider.System);

        Assert.Equal(["C Yesterday", "b alpha", "B Zulu", "A Never"], content.Hits.Select(hit => hit.Name));
        Assert.Null(content.Hits[3].PlayedText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-284")]
    public void The_heading_counts_the_games_and_Select_all_and_none_set_every_tick_and_the_add_button()
    {
        var content = new FindGamesViewModel(Found(Hit("one", "One"), Hit("two", "Two"), Hit("three", "Three")), TimeProvider.System);
        Assert.Equal(Fmt(Strings.Find_Found, Count(3)), content.Heading);
        Assert.Equal(Strings.Find_Found_One, new FindGamesViewModel(Found(Hit("one", "One")), TimeProvider.System).Heading);

        content.SelectNoneCommand.Execute(null);
        Assert.All(content.Hits, hit => Assert.False(hit.IsTicked));
        Assert.False(content.AddState.IsEnabled);
        Assert.Equal(Fmt(Strings.Find_AddMany, Count(0)), content.AddState.Text);

        content.SelectAllCommand.Execute(null);
        Assert.All(content.Hits, hit => Assert.True(hit.IsTicked));
        Assert.True(content.AddState.IsEnabled);
        Assert.Equal(Fmt(Strings.Find_AddMany, Count(3)), content.AddState.Text);

        content.Hits[1].IsTicked = false;
        Assert.Equal(Fmt(Strings.Find_AddMany, Count(2)), content.AddState.Text);
    }

    // ---- the results and the write

    [Fact]
    [Trait("Behavior", "BHV-UI-280")]
    public async Task With_every_tick_off_an_add_answer_writes_nothing()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        FakeDialogs dialogs = Waiting();
        dialogs.Answer = request =>
        {
            var content = Assert.IsType<FindGamesViewModel>(request.Content);
            content.Hits[0].IsTicked = false;
            return "add";
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-283")]
    public async Task A_second_scan_is_given_the_list_as_it_is_now_and_offers_no_added_game_again()
    {
        FakeEngine engine = Two();
        // As the real scan, the fake leaves out what the list it is given holds.
        engine.GamesScan = (catalog, _) => Found(
            [.. new[] { Hit("new-one", "New One") }.Where(hit => catalog.Data.Games.All(game => game.Id != hit.GameId))]);
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);
        await FindAsync(shell, ui, engine);

        Assert.Equal(
            [Strings.Find_ScanningTitle, Strings.Find_ResultsTitle, Strings.Find_ScanningTitle, Strings.Find_NothingTitle],
            dialogs.Requests.Select(request => request.Title));
        Assert.Single(engine.Saves);
        Assert.Equal(["alpha", "beta", "new-one"], engine.Catalog.Data.Games.Select(game => game.Id));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-281")]
    public async Task A_games_list_changed_outside_before_Add_is_not_written_and_asks_to_add_the_games_again()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        engine.SaveResult = (_, edit) => CatalogSaveResult.Refused(OperationError.Of(ErrorCode.CatalogChangedExternally), edit);
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;
        shell.Rows.SearchText = "Alpha";

        await FindAsync(shell, ui, engine);

        Assert.Equal(
            [Strings.Find_ScanningTitle, Strings.Find_ResultsTitle, Strings.Dialog_ChangedOutside_Title],
            dialogs.Requests.Select(request => request.Title));
        Assert.EndsWith(Strings.Edit_Again_AddGames_One, Assert.Single(dialogs.Requests[2].Body), StringComparison.Ordinal);
        Assert.Equal(["alpha", "beta"], engine.Catalog.Data.Games.Select(game => game.Id));
        Assert.Equal(string.Empty, shell.Snackbar.Text);
        Assert.Equal("Alpha", shell.Rows.SearchText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-280")]
    public async Task The_results_list_every_hit_ticked_and_Add_writes_the_ticked_ones_once()
    {
        FakeEngine engine = Two();
        ScanHit first = Hit("new-one", "A New One");
        ScanHit second = Hit("new-two", "B New Two");
        ScanHit third = Hit("new-three", "C New Three");
        engine.GamesScan = (_, _) => Found(first, second, third);
        FindGamesViewModel? results = null;
        FakeDialogs dialogs = Waiting();
        dialogs.Answer = request =>
        {
            if (request.Content is not FindGamesViewModel content)
            {
                return "cancel";
            }

            results = content;
            DialogButton add = request.Buttons[0];
            Assert.Equal("add", request.DefaultId);
            Assert.Equal("cancel", request.DismissId);
            Assert.Same(content.AddState, add.State);
            Assert.All(content.Hits, hit => Assert.True(hit.IsTicked));
            Assert.Equal(Fmt(Strings.Find_AddMany, Count(3)), content.AddState.Text);
            Assert.Equal(["A New One", "B New Two", "C New Three"], content.Hits.Select(hit => hit.Name));
            Assert.Equal(
                Fmt(Strings.Find_Played, RelativeTimeFormat.Describe(first.LastPlayedUtc!.Value.ToLocalTime(), DateTime.Now, CultureInfo.CurrentCulture)),
                content.Hits[0].PlayedText);
            Assert.Equal(SizeFormat.Describe(first.TotalBytes, CultureInfo.CurrentCulture), content.Hits[0].SizeText);
            Assert.Equal(first.ResolvedPath, content.Hits[0].Path);

            foreach (FindGamesHit hit in content.Hits)
            {
                hit.IsTicked = false;
            }

            Assert.False(content.AddState.IsEnabled);
            Assert.Equal(Fmt(Strings.Find_AddMany, Count(0)), content.AddState.Text);
            content.Hits[0].IsTicked = true;
            Assert.True(content.AddState.IsEnabled);
            Assert.Equal(Strings.Find_AddOne, content.AddState.Text);
            content.Hits[2].IsTicked = true;
            return "add";
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;
        shell.Rows.SearchText = "Alpha";

        await FindAsync(shell, ui, engine);

        Assert.NotNull(results);
        Assert.Equal([Strings.Find_ScanningTitle, Strings.Find_ResultsTitle], dialogs.Requests.Select(request => request.Title));
        Assert.Equal(new CatalogEdit(CatalogEditKind.AddGames, null, 2), Assert.Single(engine.Saves));
        Assert.Equal(["alpha", "beta", "new-one", "new-three"], engine.Catalog.Data.Games.Select(game => game.Id));
        Assert.Equal(new CatalogGame("new-one", "A New One", "C:/fake/found/new-one"), engine.Catalog.Data.Games[2]);
        Assert.Equal(Fmt(Strings.Find_Added, Count(2)), shell.Snackbar.Text);
        Assert.Equal(string.Empty, shell.Rows.SearchText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-282")]
    public async Task A_hit_whose_id_or_folder_the_list_holds_already_is_not_written()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(
            Hit("ALPHA", "Alpha again"),
            Hit("beta-twin", "Beta twin", "c:/FAKE/saves/beta/"),
            Hit("new-one", "New One"));
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Equal(["alpha", "beta", "new-one"], engine.Catalog.Data.Games.Select(game => game.Id));
        DialogRequest taken = dialogs.Requests[^1];
        Assert.Equal(Strings.Find_TakenTitle_One, taken.Title);
        Assert.Equal([Strings.Find_TakenBody], taken.Body);
        Assert.Equal(["Alpha again", "Beta twin"], taken.Entries);

        // One act, one report: the dialog stands for the message.
        Assert.Equal(string.Empty, shell.Snackbar.Text);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task A_pick_taken_meanwhile_is_not_written_again_and_is_named(bool both, int picks)
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-alpha", "A New"), Hit("new-beta", "B New"));
        FakeDialogs dialogs = Waiting();
        dialogs.Answer = request =>
        {
            if (request.Content is not FindGamesViewModel)
            {
                return request.DefaultId ?? request.DismissId;
            }

            // The list gains the games while the results are open, as a change of the file that was read again does.
            CatalogData data = engine.Catalog.Data;
            CatalogGame[] meanwhile = [new("new-beta", "Beta of the file", "C:/fake/other/beta"), new("new-alpha", "Alpha of the file", "C:/fake/other/alpha")];
            _ = engine.SaveCatalogAsync(data with { Games = [.. data.Games, .. meanwhile.Take(both ? 2 : 1)] }, new CatalogEdit(CatalogEditKind.AddGame, null, 1), Ct);
            engine.Saves.Clear();
            return "add";
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        DialogRequest taken = dialogs.Requests[^1];
        Assert.Equal(both ? Strings.Find_TakenTitle_Nothing : Strings.Find_TakenTitle_One, taken.Title);
        Assert.Equal([Strings.Find_TakenBody], taken.Body);
        Assert.Equal(both ? ["A New", "B New"] : ["B New"], taken.Entries);
        Assert.Equal([Strings.Dialog_Close], taken.Buttons.Select(button => button.Text));
        Assert.Equal(string.Empty, shell.Snackbar.Text);
        Assert.Equal(
            ["alpha", "beta", "new-beta", "new-alpha"],
            engine.Catalog.Data.Games.Select(game => game.Id));
        Assert.Equal("Beta of the file", engine.Catalog.Data.Games[2].DisplayName);
        if (both)
        {
            Assert.Empty(engine.Saves);
        }
        else
        {
            Assert.Equal(new CatalogEdit(CatalogEditKind.AddGames, null, picks), Assert.Single(engine.Saves));
            Assert.Equal("A New", engine.Catalog.Data.Games[3].DisplayName);
        }

        // The window shows the list as it is now, also when nothing was written.
        Assert.Equal(4, shell.Rows.AllRows.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task A_pick_that_overlaps_the_backup_folder_is_left_out_and_named_and_the_others_are_added(bool probeThrows)
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"), Hit("new-two", "New Two"), Hit("beta-twin", "Beta twin", "c:/FAKE/saves/beta/"));
        engine.SaveProbe = (game, text, _) => game.Value == "new-two"
            ? Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 1, 1, new FolderOverlap("New Two", OverlapRelation.SaveFolderInsideBackup), "C:/fake/backups", false))
            : probeThrows ? throw new IOException("gone") : Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 1, 1, null, null, false));
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Equal(["alpha", "beta", "new-one"], engine.Catalog.Data.Games.Select(game => game.Id));
        DialogRequest report = dialogs.Requests[^1];
        Assert.Equal(Strings.Find_TakenTitle_One, report.Title);

        // Only the paths are compared inside the write: no save folder is walked while the queue is held and the window may close.
        Assert.Empty(engine.SaveProbes);
        Assert.Equal([Strings.Find_LeftOutBody], report.Body);
        Assert.Equal([Fmt(Strings.Find_LeftOutOverlap, "New Two"), Fmt(Strings.Find_LeftOutTaken, "Beta twin")], report.Entries);
        Assert.Equal(string.Empty, shell.Snackbar.Text);
    }

    // The folders are looked at inside the write: a backup that could start in between would cost the player all picks.
    [Fact]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task Nothing_else_starts_while_the_folders_of_the_picks_are_checked()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.SaveProbe = async (_, text, _) =>
        {
            entered.TrySetResult();
            await release.Task;
            return new SaveFolderProbe(text, SaveFolderKind.Found, 1, 1, null, null, false);
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, Waiting());
        using ShellViewModel owner = shell;

        shell.FindGames.Command.Execute(null);
        await entered.Task.WaitAsync(Timeout, Ct);
        bool started = engine.Queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => Task.CompletedTask)).IsStarted;
        release.SetResult();
        await EndedAsync(shell, ui, engine);

        Assert.False(started);
        Assert.Equal(["alpha", "beta", "new-one"], engine.Catalog.Data.Games.Select(game => game.Id));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task With_every_pick_overlapping_the_backup_folder_nothing_is_written_and_the_report_says_so()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"));
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 1, 1, new FolderOverlap("New One", OverlapRelation.SaveFolderContainsBackup), "C:/fake/backups", false));
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Empty(engine.Saves);
        Assert.Equal(Strings.Find_TakenTitle_Nothing, dialogs.Requests[^1].Title);
        Assert.Equal([Fmt(Strings.Find_LeftOutOverlap, "New One")], dialogs.Requests[^1].Entries);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task A_refused_write_adds_none_of_the_picks_and_the_dialog_says_why()
    {
        FakeEngine engine = Two();
        engine.GamesScan = (_, _) => Found(Hit("new-one", "New One"), Hit("new-two", "New Two"));
        OperationError overlap = OperationError.Of(ErrorCode.LayoutSaveFolderContainsBackup, "C:/fake/backups");
        engine.SaveResult = (_, edit) => CatalogSaveResult.Refused(overlap, edit);
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Equal(
            [Strings.Find_ScanningTitle, Strings.Find_ResultsTitle, Strings.Dialog_CatalogNotSaved_Title],
            dialogs.Requests.Select(request => request.Title));
        Assert.Equal(Messages.Describe(overlap) + " " + Fmt(Strings.Edit_Again_AddGames, "2"), Assert.Single(dialogs.Requests[2].Body));
        Assert.Equal(["alpha", "beta"], engine.Catalog.Data.Games.Select(game => game.Id));
        Assert.Equal(string.Empty, shell.Snackbar.Text);
    }

    // ---- what was left out

    [Fact]
    [Trait("Behavior", "BHV-UI-285")]
    public void Games_of_the_list_are_counted_without_a_name_and_shared_folders_are_named()
    {
        KnownGame[] shared = [.. KnownGamesCatalog.All.Take(2)];
        var content = new FindGamesViewModel(new ScanResult([Hit("new-one", "New One")], [.. shared.Select(game => game.Id)], 4), TimeProvider.System);

        Assert.Equal(Fmt(Strings.Find_Already, Count(4)), content.AlreadyText);
        Assert.Equal(Fmt(Strings.Find_LeftOut, Count(2)), content.LeftOutText);
        Assert.Equal(shared.Select(game => game.DisplayName), content.LeftOut);

        var nothing = new FindGamesViewModel(Found(Hit("new-one", "New One")), TimeProvider.System);
        Assert.Null(nothing.AlreadyText);
        Assert.Null(nothing.LeftOutText);
        Assert.Empty(nothing.LeftOut);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-282")]
    public async Task A_scan_without_a_hit_shows_no_results_and_says_how_many_games_were_checked()
    {
        FakeEngine engine = Two();
        FakeDialogs dialogs = Waiting();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, dialogs);
        using ShellViewModel owner = shell;

        await FindAsync(shell, ui, engine);

        Assert.Equal([Strings.Find_ScanningTitle, Strings.Find_NothingTitle], dialogs.Requests.Select(request => request.Title));
        DialogRequest nothing = dialogs.Requests[1];

        // The size of the bundled table, the number the scanning dialog counts against; no report of the scan is needed for it.
        Assert.Equal([Fmt(Strings.Find_NothingBody, Count(KnownGamesCatalog.All.Count)), Strings.Find_NothingReason], nothing.Body);
        Assert.Equal([Strings.FirstRun_Add, Strings.Dialog_Close], nothing.Buttons.Select(button => button.Text));
        Assert.Equal("close", nothing.DefaultId);
        Assert.Equal("close", nothing.DismissId);
        Assert.Equal(string.Empty, shell.Snackbar.Text);
        Assert.Empty(engine.Saves);
    }
}
