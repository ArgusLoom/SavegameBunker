using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-01, APP-03, APP-04, APP-06: restoring several games in one operation. The questions come one game at a time in list order,
/// a skip and a cancel end differently, a game with nothing to restore is named and left out, and one run never leaks into the next.
/// One run goes over the real engine in a temp folder (test files only).
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class BulkRestoreTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static readonly string[] Three = ["alpha", "beta", "gamma"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string value) => GameId.Create(value)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static FakeEngine Games(params (string Id, string Name)[] games) =>
        new(games)
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
        };

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs, FakePlatform Platform) Create(IShellEngine engine, string catalogPath = "C:/fake/games.json")
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, catalogPath, platform, gate, dialogs);
        return (shell, ui, dialogs, platform);
    }

    private static async Task SettleAsync(ShellViewModel shell, ManualDispatcher ui, IShellEngine engine)
    {
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    // The backup lists are read off the UI thread first; the restore starts in the turn of the UI thread after that.
    private static async Task ListedAsync(ShellViewModel shell, ManualDispatcher ui)
    {
        await shell.RestoreListTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static async Task RunAsync(ShellViewModel shell, ManualDispatcher ui, IShellEngine engine)
    {
        Assert.True(shell.RestoreSelectedGamesCommand.CanExecute(null));
        shell.RestoreSelectedGamesCommand.Execute(null);
        await ListedAsync(shell, ui);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static bool IsQuestion(DialogRequest request) => request.Buttons.Any(button => button.Id == RestorePromptText.RestoreId);

    [Fact]
    [Trait("Behavior", "BHV-UI-176")]
    public async Task The_questions_come_one_game_at_a_time_in_list_order_with_the_place_and_the_next_game_named_and_nothing_else_can_start_meanwhile()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("gamma"), Id("alpha"), Id("beta")], Id("alpha"));
        List<(bool Restore, bool BackUp, bool Bulk, bool Cancel)> whileOpen = [];
        dialogs.Answer = request =>
        {
            whileOpen.Add((shell.RestoreCommand.CanExecute(null), shell.BackUpCommand.CanExecute(null), shell.RestoreSelectedGamesCommand.CanExecute(null), CommandGate.CanCancelIn(engine.Queue.Current)));
            return IsQuestion(request) ? RestorePromptText.RestoreId : request.DefaultId ?? request.DismissId;
        };

        await RunAsync(shell, ui, engine);

        // The list shows the games alphabetically here; the run takes them in that order, whatever order they were ticked in.
        Assert.Equal(
            [
                Fmt(Strings.Restore_Prompt_TitleBulk, "Alpha Quest", 1, 3),
                Fmt(Strings.Restore_Prompt_TitleBulk, "Beta Run", 2, 3),
                Fmt(Strings.Restore_Prompt_TitleBulk, "Gamma Ray", 3, 3),
            ],
            dialogs.Requests.Where(IsQuestion).Select(request => request.Title));
        DialogRequest first = dialogs.Requests[0];
        Assert.Equal(Fmt(Strings.Restore_Prompt_Next, "Beta Run"), first.Body[^1]);
        Assert.Equal(Fmt(Strings.Restore_Prompt_Next, "Gamma Ray"), dialogs.Requests[1].Body[^1]);
        Assert.DoesNotContain(dialogs.Requests[2].Body, line => line.StartsWith("Next", StringComparison.Ordinal));
        Assert.Equal(
            [RestorePromptText.RestoreId, RestorePromptText.SkipId, RestorePromptText.CancelId],
            first.Buttons.Select(button => button.Id));
        Assert.Equal(Strings.Restore_Button_CancelAll, first.Buttons[2].Text);
        Assert.Equal(RestorePromptText.CancelId, first.DefaultId);
        Assert.Equal(RestorePromptText.CancelId, first.DismissId);
        Assert.All(whileOpen, state => Assert.False(state.Restore || state.BackUp || state.Bulk));
        Assert.All(whileOpen, state => Assert.True(state.Cancel));
        Assert.Equal(
            ["alpha:" + Reports.Archive("alpha", Newest).FileName, "beta:" + Reports.Archive("beta", Newest).FileName, "gamma:" + Reports.Archive("gamma", Newest).FileName],
            engine.RestoreLog);
        Assert.Equal(Fmt(Strings.Restore_Bulk_All, 3), shell.Snackbar.Text);
        Assert.Equal(3, engine.RestoreChecks.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-176")]
    public async Task The_band_says_which_game_of_the_run_is_restored_and_clears_when_the_run_ends()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        FakeEngine.Gate extract = engine.HoldExtract("beta");
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreSelectedGamesCommand.Execute(null);
        await ListedAsync(shell, ui);
        await extract.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(Fmt(Strings.Band_BulkRestoring_Title, 2, 3, "Beta Run"), shell.Band.Title);
        Assert.Equal(BandKind.Restoring, shell.Band.Kind);
        extract.Released.TrySetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.NotEqual(BandKind.Restoring, shell.Band.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-177")]
    public async Task Skip_leaves_one_game_and_goes_on_and_Cancel_all_ends_the_run_and_the_line_names_the_skipped_game_only()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("charlie", "Charlie Hunt"), ("delta", "Delta Force"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("charlie"), Id("delta")], Id("alpha"));
        dialogs.Answer = request => request.Title.Contains("Beta", StringComparison.Ordinal)
            ? RestorePromptText.SkipId
            : request.Title.Contains("Delta", StringComparison.Ordinal)
                ? RestorePromptText.CancelId
                : RestorePromptText.RestoreId;

        await RunAsync(shell, ui, engine);

        // Alpha restored, Beta skipped, Charlie restored, and Cancel all at Delta: the run stops there and says so in its counts.
        Assert.Equal(4, dialogs.Requests.Count);
        Assert.Equal([("alpha", Newest), ("charlie", Newest)], engine.RestoreChecks);
        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 4) + " " + Fmt(Strings.Restore_Bulk_Skipped, "Beta Run"), shell.Snackbar.Text);
        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-177")]
    public async Task A_cancel_in_the_first_question_ends_the_run_without_a_word_and_a_failed_game_does_not_stop_the_run()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        engine.RestoreResult = request => request.Game.Value == "beta"
            ? RestoreOutcome.Failed(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/beta"))
            : RestoreOutcome.Restored(null, null, []);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));

        dialogs.Answer = _ => RestorePromptText.CancelId;
        await RunAsync(shell, ui, engine);
        Assert.Single(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Empty(engine.RestoreChecks);

        dialogs.Answer = _ => RestorePromptText.RestoreId;
        await RunAsync(shell, ui, engine);

        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 3) + " " + Fmt(Strings.Restore_Bulk_Failed, "Beta Run"), shell.Snackbar.Text);
        Assert.Equal([("alpha", Newest), ("gamma", Newest)], engine.RestoreChecks);

        // No dialog per game in a run: the failed game keeps its reason in its detail pane.
        shell.Rows.SelectOnly(Id("beta"));
        ui.RunPending();
        DetailNotice notice = Assert.Single(shell.Detail.Notices);
        Assert.Equal(NoticeSeverity.Error, notice.Severity);
        Assert.Contains(Messages.Describe(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/beta")), notice.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-333")]
    public async Task The_closing_line_of_a_run_names_the_games_whose_safety_copy_is_too_large_to_restore()
    {
        var limits = new RestoreLimits(100_000, 100_000, 32L << 30);
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        engine.RestoreResult = request => RestoreOutcome.Restored(null, null, [], request.Game.Value == "alpha" ? null : limits);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        await RunAsync(shell, ui, engine);

        CultureInfo culture = CultureInfo.CurrentCulture;
        Assert.Equal(
            Fmt(Strings.Restore_Bulk_All, 3) + "\n" + Fmt(Strings.Bulk_TooLarge, "Beta Run, Gamma Ray", SizeFormat.Count(limits.Files, culture), SizeFormat.Count(limits.EmptyFolders, culture), SizeFormat.Describe(limits.Bytes, culture)),
            shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-178")]
    public async Task A_game_without_a_restorable_backup_or_with_an_open_interrupted_restore_is_left_out_and_named()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"), ("delta", "Delta Force"));
        engine.Listing = game => game.Value switch
        {
            // A partial archive and a v1 safety copy are no backup a restore without a picker takes.
            "beta" => new ArchiveListing(true, [Reports.Archive("beta", Newest, kind: ArchiveKind.Partial), Reports.Archive("beta", Newest.AddDays(-1)) with { IsLegacySafetyCopy = true }]),
            _ => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]),
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetRestoreLocked(Id("gamma"), true);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma"), Id("delta")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        await RunAsync(shell, ui, engine);

        Assert.Equal(
            [Fmt(Strings.Restore_Prompt_TitleBulk, "Alpha Quest", 1, 2), Fmt(Strings.Restore_Prompt_TitleBulk, "Delta Force", 2, 2)],
            dialogs.Requests.Select(request => request.Title));
        Assert.Equal(
            Fmt(Strings.Restore_Bulk_All, 2) + " " + Fmt(Strings.Restore_Bulk_NoBackup_One, "Beta Run") + " " + Fmt(Strings.Restore_Bulk_Locked_One, "Gamma Ray"),
            shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-248")]
    public async Task A_game_that_cannot_be_restored_now_is_left_out_and_never_said_to_have_no_backup()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));

        // Beta is blocked, so its own Restore is off; the backup folder of Gamma exists but cannot be read.
        engine.StatusResult = game => game.Value == "beta"
            ? Reports.Of(StatusVerdictKind.NoSaveData, SaveFolderState.PathError, newest: Newest, game: game.Value)
            : Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value);
        engine.Listing = game => game.Value == "gamma" ? new ArchiveListing(false, []) : new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        await RunAsync(shell, ui, engine);

        Assert.Equal(["alpha:" + Reports.Archive("alpha", Newest).FileName], engine.RestoreLog);
        Assert.Equal(Fmt(Strings.Restore_Bulk_Single, "Alpha Quest") + " " + Fmt(Strings.Restore_Bulk_Unavailable_Many, 2), shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-178")]
    public async Task More_than_one_game_left_out_for_one_reason_is_counted_and_a_run_with_no_game_left_starts_nothing()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        engine.Listing = _ => new ArchiveListing(true, []);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));

        shell.RestoreSelectedGamesCommand.Execute(null);
        await ListedAsync(shell, ui);
        ui.RunPending();

        Assert.Empty(engine.RestoreLog);
        Assert.Empty(dialogs.Requests);
        Assert.Null(engine.Queue.Current.Kind);
        Assert.Equal(Fmt(Strings.Restore_Bulk_NoBackup_Many, 3), shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-179")]
    public void The_closing_line_follows_the_rules_of_the_core_and_never_claims_all_for_a_run_with_a_skip_or_a_failure()
    {
        RestoreTarget Target(string id, int place) => new(Id(id), id, Reports.Archive(id, Newest), place, 3);
        var plan = new BulkRestorePlan([Target("a", 1), Target("b", 2), Target("c", 3)], [], [], []);

        Assert.Equal(Fmt(Strings.Restore_Bulk_All, 3), RestoreActions.ResultText(plan, 3, [], []));
        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 3) + " " + Fmt(Strings.Restore_Bulk_Skipped, "b, c"), RestoreActions.ResultText(plan, 2, [], ["b", "c"]));
        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 3) + " " + Fmt(Strings.Restore_Bulk_Failed, "b"), RestoreActions.ResultText(plan, 2, ["b"], ["c"]));
        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 1, 3), RestoreActions.ResultText(plan, 1, [], []));
        Assert.Equal(string.Empty, RestoreActions.ResultText(plan, 0, [], []));
        Assert.Equal(Fmt(Strings.Restore_Bulk_Single, "a"), RestoreActions.ResultText(new BulkRestorePlan([Target("a", 1)], [], [], []), 1, [], []));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-179")]
    public async Task Two_runs_in_a_row_do_not_mix_their_counts_places_or_skips()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));
        dialogs.Answer = request => request.Title.Contains("Beta", StringComparison.Ordinal) ? RestorePromptText.SkipId : RestorePromptText.RestoreId;
        await RunAsync(shell, ui, engine);
        Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 3) + " " + Fmt(Strings.Restore_Bulk_Skipped, "Beta Run"), shell.Snackbar.Text);
        shell.Snackbar.Dismiss();

        // The second run covers two games and skips none: its line has nothing of the first.
        shell.Rows.SetSelection([Id("alpha"), Id("gamma")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;
        FakeEngine.Gate extract = engine.HoldExtract("alpha");
        shell.RestoreSelectedGamesCommand.Execute(null);
        await ListedAsync(shell, ui);
        await extract.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.Equal(Fmt(Strings.Band_BulkRestoring_Title, 1, 2, "Alpha Quest"), shell.Band.Title);
        extract.Released.TrySetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(Fmt(Strings.Restore_Bulk_All, 2), shell.Snackbar.Text);
        Assert.All(shell.Rows.Rows, row => Assert.NotEqual(Strings.Row_Restoring, row.ListText));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-177")]
    public async Task One_bulk_run_of_three_games_with_a_skip_runs_on_the_real_engine_over_test_files()
    {
        await host.InvokeAsync(async () =>
        {
            using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
            Directory.CreateDirectory(world.BackupRoot);
            var engine = new ShellEngine(world.Engine);
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine, world.CatalogPath);
            await SettleAsync(shell, ui, engine);
            shell.BackUpGamesCommand.Execute(null);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            ui.RunPending();
            foreach (string id in Three)
            {
                Assert.Single(Directory.GetFiles(Path.Combine(world.BackupRoot, id), "*.zip"));
                await File.WriteAllTextAsync(Path.Combine(world.SaveFolder(id), "slot1.sav"), "played " + id, Ct);
            }

            shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("alpha"));
            dialogs.Answer = request => request.Title.Contains("Beta", StringComparison.Ordinal) ? RestorePromptText.SkipId : RestorePromptText.RestoreId;

            await RunAsync(shell, ui, engine);

            Assert.Equal("save data of alpha", await File.ReadAllTextAsync(Path.Combine(world.SaveFolder("alpha"), "slot1.sav"), Ct));
            Assert.Equal("played beta", await File.ReadAllTextAsync(Path.Combine(world.SaveFolder("beta"), "slot1.sav"), Ct));
            Assert.Equal("save data of gamma", await File.ReadAllTextAsync(Path.Combine(world.SaveFolder("gamma"), "slot1.sav"), Ct));
            Assert.Equal(2, Directory.GetFiles(Path.Combine(world.BackupRoot, "alpha"), "*.zip").Length);
            Assert.Single(Directory.GetFiles(Path.Combine(world.BackupRoot, "beta"), "*.zip"));
            Assert.Equal(Fmt(Strings.Restore_Bulk_Partial, 2, 3) + " " + Fmt(Strings.Restore_Bulk_Skipped, "Beta Run"), shell.Snackbar.Text);
            Assert.Null(engine.Queue.Current.Kind);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-325")]
    public async Task The_reason_a_game_of_a_run_was_stopped_stays_in_its_detail_pane()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        OperationError error = OperationError.Of(ErrorCode.WriteFailed, "E:/backups");
        engine.RestoreResult = request => request.Game.Value == "beta"
            ? RestoreOutcome.Stopped(EnsureBackupResult.Failed(error))
            : RestoreOutcome.Cancelled(recoveryPending: true);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("alpha"), Id("beta")], Id("alpha"));
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        await RunAsync(shell, ui, engine);

        shell.Rows.SelectOnly(Id("beta"));
        DetailNotice stopped = Assert.Single(shell.Detail.Notices);
        Assert.Equal(NoticeSeverity.Error, stopped.Severity);
        Assert.Equal(Strings.Restore_Stopped_Body + " " + Messages.Describe(error), stopped.Message);
        shell.Rows.SelectOnly(Id("alpha"));
        Assert.Equal(Fmt(Strings.Restore_Pending, "Alpha Quest"), Assert.Single(shell.Detail.Notices).Message);
    }
}
