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
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-01, APP-03, APP-04, APP-06: restoring one game. The words of the question are one function over what the engine tells; the
/// flows run over <see cref="FakeEngine"/> with a scripted restore, and the accepted, declined and cancelled ends run once each over
/// the real engine in a temp folder (test files only).
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class RestoreActionsTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Older = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Now = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Unspecified);

    private static readonly GameId Alpha = GameId.Create("alpha")!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static string Date(DateTime takenAt) => RelativeTimeFormat.Absolute(takenAt, CultureInfo.CurrentCulture);

    private static FakeEngine Games(params (string Id, string Name)[] games) =>
        new(games)
        {
            // A changed game with two backups: Back up and Restore are both open.
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest), Reports.Archive(game.Value, Older)]),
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

    private static async Task DrainAsync(ShellViewModel shell, ManualDispatcher ui, IShellEngine engine)
    {
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static RestorePrompt Prompt(DateTime? liveNewestUtc, bool? complete = true, string target = "C:/saves/alpha", string saveFolder = "C:/saves/alpha") =>
        new(Alpha, Reports.Archive("alpha", Newest, 5L * 1024 * 1024), saveFolder, target, liveNewestUtc, complete);

    private static string Utc(DateTime local) => local.ToString("o", CultureInfo.InvariantCulture);

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public void The_question_leads_with_what_is_lost_then_names_the_backup_and_the_folder_and_the_safety_copy_and_defaults_to_Cancel()
    {
        RestorePrompt prompt = Prompt(Newest.AddDays(2).AddHours(3));

        DialogRequest request = RestorePromptText.Single(prompt, "Alpha Quest", Now, CultureInfo.CurrentCulture);

        Assert.Equal(Fmt(Strings.Restore_Prompt_Title, "Alpha Quest"), request.Title);
        Assert.Equal(DialogSeverity.Warning, request.Severity);
        Assert.Equal(
            [
                Fmt(Strings.Restore_Prompt_Newer, Date(Newest), ElapsedFormat.Describe(TimeSpan.FromDays(2).Add(TimeSpan.FromHours(3)))),
                Fmt(
                    Strings.Restore_Prompt_Backup,
                    Date(Newest),
                    RelativeTimeFormat.Describe(Newest, Now, CultureInfo.CurrentCulture),
                    SizeFormat.Describe(5L * 1024 * 1024, CultureInfo.CurrentCulture)),
                Fmt(Strings.Restore_Prompt_Replaces, "C:/saves/alpha"),
                Strings.Restore_Prompt_SafetyCopy,
            ],
            request.Body);
        Assert.Equal(
            [RestorePromptText.RestoreId, RestorePromptText.CancelId],
            request.Buttons.Select(button => button.Id));
        Assert.Equal(Strings.Restore_Button_Restore, request.Buttons[0].Text);
        Assert.Equal(DialogButtonRole.Secondary, request.Buttons[0].Role);
        Assert.Equal(RestorePromptText.CancelId, request.DefaultId);
        Assert.Equal(RestorePromptText.CancelId, request.DismissId);
        Assert.DoesNotContain(request.Buttons, button => button.Id == RestorePromptText.RestoreId && button.IsDefault);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public void Without_newer_saves_there_is_no_warning_and_without_any_saves_the_question_says_nothing_is_backed_up_first()
    {
        DialogRequest older = RestorePromptText.Single(Prompt(Newest.AddHours(-1)), "Alpha Quest", Now, CultureInfo.CurrentCulture);
        DialogRequest empty = RestorePromptText.Single(Prompt(null), "Alpha Quest", Now, CultureInfo.CurrentCulture);

        Assert.DoesNotContain(older.Body, line => line.StartsWith("Restoring undoes", StringComparison.Ordinal));
        Assert.Equal(Strings.Restore_Prompt_SafetyCopy, older.Body[^1]);
        Assert.Equal(Strings.Restore_Prompt_NoSaves, empty.Body[^1]);
        Assert.DoesNotContain(Strings.Restore_Prompt_SafetyCopy, empty.Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public void A_linked_save_folder_names_the_folder_that_is_replaced_and_an_incomplete_backup_says_so_last()
    {
        DialogRequest linked = RestorePromptText.Single(Prompt(null, target: "D:/real/alpha"), "Alpha Quest", Now, CultureInfo.CurrentCulture);
        DialogRequest incomplete = RestorePromptText.Single(Prompt(null, complete: false), "Alpha Quest", Now, CultureInfo.CurrentCulture);
        DialogRequest unknown = RestorePromptText.Single(Prompt(null, complete: null), "Alpha Quest", Now, CultureInfo.CurrentCulture);

        Assert.Contains(Fmt(Strings.Restore_Prompt_ReplacesLink, "C:/saves/alpha", "D:/real/alpha"), linked.Body);
        Assert.DoesNotContain(Fmt(Strings.Restore_Prompt_Replaces, "C:/saves/alpha"), linked.Body);
        Assert.Equal(Strings.Restore_Prompt_Incomplete, incomplete.Body[^1]);
        Assert.DoesNotContain(Strings.Restore_Prompt_Incomplete, unknown.Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-330")]
    public void A_backup_whose_list_of_files_does_not_match_says_so_after_the_other_lines_and_only_then()
    {
        RestorePrompt plain = Prompt(Newest.AddDays(2), complete: null);

        DialogRequest without = RestorePromptText.Single(plain, "Alpha Quest", Now, CultureInfo.CurrentCulture);
        DialogRequest with = RestorePromptText.Single(plain with { ArchiveHasStaleManifest = true }, "Alpha Quest", Now, CultureInfo.CurrentCulture);

        Assert.DoesNotContain(Strings.Restore_Prompt_StaleManifest, without.Body);
        Assert.Equal([.. without.Body, Strings.Restore_Prompt_StaleManifest], with.Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-330")]
    public void In_a_restore_of_several_games_the_question_of_that_game_says_so_before_it_names_the_next_one()
    {
        RestorePrompt plain = Prompt(null, complete: null);

        DialogRequest without = RestorePromptText.Bulk(plain, "Alpha Quest", 1, 2, "Beta", Now, CultureInfo.CurrentCulture);
        DialogRequest with = RestorePromptText.Bulk(
            plain with { ArchiveHasStaleManifest = true }, "Alpha Quest", 1, 2, "Beta", Now, CultureInfo.CurrentCulture);

        Assert.DoesNotContain(Strings.Restore_Prompt_StaleManifest, without.Body);
        Assert.Equal([.. without.Body.SkipLast(1), Strings.Restore_Prompt_StaleManifest, without.Body[^1]], with.Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task Ctrl_R_asks_before_it_writes_anything_and_restores_the_newest_backup_after_the_player_says_yes()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        Assert.True(shell.RestoreCommand.CanExecute(null));
        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        DialogRequest asked = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(Strings.Restore_Prompt_Title, "Alpha Quest"), asked.Title);
        Assert.Equal(["alpha:" + Reports.Archive("alpha", Newest).FileName], engine.RestoreLog);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task The_newest_backup_for_Ctrl_R_skips_a_partial_and_a_legacy_pre_restore_copy_and_the_button_restores_exactly_its_own_backup()
    {
        StoredArchive partial = Reports.Archive("alpha", Newest.AddDays(2), kind: ArchiveKind.Partial);
        StoredArchive legacy = Reports.Archive("alpha", Newest.AddDays(1)) with { IsLegacySafetyCopy = true };
        StoredArchive good = Reports.Archive("alpha", Newest);
        StoredArchive old = Reports.Archive("alpha", Older);
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.Listing = _ => new ArchiveListing(true, [partial, legacy, good, old]);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);
        BackupEntry entry = shell.Detail.Backups.First(candidate => candidate.Archive.FileName == old.FileName);
        shell.RestoreBackupCommand.Execute(entry);
        await DrainAsync(shell, ui, engine);

        Assert.Equal(["alpha:" + good.FileName, "alpha:" + old.FileName], engine.RestoreLog);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-247")]
    public async Task A_backup_folder_that_does_not_answer_holds_neither_the_window_nor_a_later_start()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        // The list selects its first game by itself, and the detail pane reads that game's folder too: it could take the hold meant for the
        // restore. The selection is cleared and the pane's last read waited for, so the restore is the only reader left.
        RowViewModel row = shell.Rows.Rows[0];
        shell.Rows.SelectedRow = null;
        ui.RunPending();
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.Null(shell.Rows.SelectedRow);
        FakeEngine.Gate held = engine.HoldListing();

        Task press = Task.Run(() => shell.RestoreRowCommand.Execute(row), Ct);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        Task first = await Task.WhenAny(press, Task.Delay(TimeSpan.FromSeconds(5), Ct));
        bool returned = first == press;

        // The games list is read again before the folder answers: what was asked for belongs to the old list and starts nothing.
        if (returned)
        {
            await shell.LoadAsync(Ct);
            ui.RunPending();
        }

        held.Release();
        await press.WaitAsync(Timeout, Ct);
        Assert.True(returned, "Restore waited for the backup folder on the thread that pressed it.");
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);
        Assert.Empty(dialogs.Requests);
        Assert.Empty(engine.RestoreLog);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-248")]
    public async Task Ctrl_R_on_a_game_with_only_incomplete_backups_or_an_unreadable_folder_says_why_nothing_starts()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.Listing = _ => new ArchiveListing(true, [Reports.Archive("alpha", Newest, kind: ArchiveKind.Partial)]);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        Assert.Equal(Fmt(Strings.Restore_Bulk_NoBackup_One, "Alpha Quest"), shell.Snackbar.Text);

        engine.Listing = _ => new ArchiveListing(false, []);
        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        Assert.Equal(Fmt(Strings.Restore_Bulk_Unavailable_One, "Alpha Quest"), shell.Snackbar.Text);
        Assert.Empty(dialogs.Requests);
        Assert.Empty(engine.RestoreLog);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-171")]
    public async Task A_declined_question_writes_nothing_and_says_nothing_and_checks_nothing()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        string before = shell.Rows.Rows[0].ListText;
        int checks = engine.CheckCalls("alpha");
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.CancelId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Equal(before, shell.Rows.Rows[0].ListText);
        Assert.Equal(checks, engine.CheckCalls("alpha"));
        Assert.Empty(engine.RestoreChecks);
        Assert.Null(shell.StatusText);
        Assert.Empty(shell.Detail.Notices);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-172")]
    public async Task After_a_restore_with_a_safety_copy_the_snackbar_says_so_and_the_row_and_the_detail_say_which_backup_the_saves_equal()
    {
        BackupArchiveRef safety = new(Alpha, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero), ArchiveKind.Complete), "C:/fake/backups/alpha/safety.zip");
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(safety, null, []);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.True(shell.Snackbar.IsVisible);
        Assert.Equal(Fmt(Strings.Restore_Result_Done, "Alpha Quest", Date(Newest)), shell.Snackbar.Text);
        Assert.Equal(Strings.Result_ShowInFolder, shell.Snackbar.ActionText);
        shell.Snackbar.ActionCommand.Execute(null);
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal([Path.GetDirectoryName("C:/fake/backups/alpha/safety.zip")!], platform.OpenedFolders);
        Assert.Equal([("alpha", Newest)], engine.RestoreChecks);
        Assert.Equal(Fmt(Strings.State_Current_RestoredNow, RelativeTimeFormat.Date(Newest, CultureInfo.CurrentCulture), Strings.RelativeTime_JustNow), shell.Detail.StatusLine);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-333")]
    public async Task A_restore_whose_safety_copy_is_too_large_to_restore_says_so_under_its_result_and_offers_that_file()
    {
        BackupArchiveRef safety = new(Alpha, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero), ArchiveKind.Complete), "C:/fake/backups/alpha/safety.zip");
        var limits = new RestoreLimits(100_000, 100_000, 32L << 30);
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(safety, null, [], limits);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        CultureInfo culture = CultureInfo.CurrentCulture;
        Assert.Equal(
            Fmt(Strings.Restore_Result_Done, "Alpha Quest", Date(Newest)) + "\n"
                + Fmt(Strings.Result_TooLarge, SizeFormat.Count(limits.Files, culture), SizeFormat.Count(limits.EmptyFolders, culture), SizeFormat.Describe(limits.Bytes, culture)),
            shell.Snackbar.Text);
        Assert.Equal(Strings.Result_ShowInFolder, shell.Snackbar.ActionText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-336")]
    public async Task A_restore_of_an_incomplete_backup_says_under_its_result_that_files_are_missing()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(null, null, [], archiveIsComplete: false);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.Equal(Fmt(Strings.Restore_Result_DoneNoCopy, "Alpha Quest", Date(Newest)) + "\n" + Strings.Restore_Result_Incomplete, shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-172")]
    public async Task A_restore_that_had_no_saves_to_protect_does_not_claim_the_current_saves_were_backed_up()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(null, null, []);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.Equal(Fmt(Strings.Restore_Result_DoneNoCopy, "Alpha Quest", Date(Newest)), shell.Snackbar.Text);
        Assert.DoesNotContain("before the restore", shell.Snackbar.Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-172")]
    public async Task The_backup_a_restore_took_of_the_current_saves_is_marked_in_the_list_for_this_session()
    {
        string safetyPath = Reports.Archive("alpha", Now).FullPath;
        BackupArchiveRef safety = new(Alpha, ArchiveName.ForBackup(new DateTimeOffset(Now, TimeSpan.Zero), ArchiveKind.Complete), safetyPath);
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = request =>
        {
            engine.Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Now), Reports.Archive(game.Value, Newest)]);
            return RestoreOutcome.Restored(safety, null, []);
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();

        BackupEntry marked = Assert.Single(shell.Detail.Backups, entry => entry.Note is not null);
        Assert.Equal(Strings.Detail_Backup_SafetyNote, marked.Note);
        Assert.Equal(safetyPath, marked.Archive.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-173")]
    public async Task A_folder_a_restore_left_behind_is_a_warning_in_the_detail_pane_with_the_folder_to_open()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(null, "C:/saves/alpha.restore-trash", []);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        DetailNotice notice = Assert.Single(shell.Detail.Notices);
        Assert.Equal(NoticeSeverity.Warning, notice.Severity);
        Assert.Equal(Fmt(Strings.Restore_Leftover_Restored, "Alpha Quest", "C:/saves/alpha.restore-trash"), notice.Message);
        Assert.Equal(Strings.Restore_OpenFolder, notice.ActionText);
        Assert.Equal("C:/saves/alpha.restore-trash", notice.ActionPath);
        shell.OpenFolderCommand.Execute(notice.ActionPath);
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal(["C:/saves/alpha.restore-trash"], platform.OpenedFolders);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-173")]
    public async Task Leftover_folders_found_before_the_restore_get_their_own_warning_each()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Restored(null, null, [new LeftoverFolder("C:/saves/alpha.restore-old", LeftoverKind.Old)]);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        DetailNotice notice = Assert.Single(shell.Detail.Notices);
        Assert.Equal(Fmt(Strings.Restore_Leftover_Earlier, "Alpha Quest", "C:/saves/alpha.restore-old"), notice.Message);
        Assert.Equal("C:/saves/alpha.restore-old", notice.ActionPath);
    }

    public static TheoryData<string> FailureCases() => ["stopped-failed", "stopped-partial", "stopped-cancelled", "failed", "failed-pending", "cancelled-pending"];

    private static RestoreOutcome Failure(string name) => name switch
    {
        "stopped-failed" => RestoreOutcome.Stopped(EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, "E:/backups"))),
        "stopped-partial" => RestoreOutcome.Stopped(EnsureBackupResult.Partial(
            new BackupArchiveRef(Alpha, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero), ArchiveKind.Partial), "C:/x.zip"),
            [new UnreadablePath("a.sav", UnreadableReason.SharingViolation)])),
        "stopped-cancelled" => RestoreOutcome.Stopped(EnsureBackupResult.Cancelled()),
        "failed" => RestoreOutcome.Failed(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/alpha")),
        "failed-pending" => RestoreOutcome.FailedPendingRecovery(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/alpha")),
        _ => RestoreOutcome.Cancelled(recoveryPending: true),
    };

    [Theory]
    [MemberData(nameof(FailureCases))]
    [Trait("Behavior", "BHV-UI-174")]
    public async Task Every_way_a_restore_can_stop_is_said_in_a_dialog_with_its_own_title_and_the_reason(string name)
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => Failure(name);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = request => request.Buttons.Any(button => button.Id == RestorePromptText.RestoreId) ? RestorePromptText.RestoreId : request.DefaultId ?? request.DismissId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.Equal(2, dialogs.Requests.Count);
        DialogRequest said = dialogs.Requests[1];
        string expectedTitle = name switch
        {
            var stopped when stopped.StartsWith("stopped", StringComparison.Ordinal) => Fmt(Strings.Restore_Stopped_Title, "Alpha Quest"),
            "cancelled-pending" => Fmt(Strings.Restore_Cancelled_Title, "Alpha Quest"),
            _ => Fmt(Strings.Restore_Failed_Title, "Alpha Quest"),
        };
        Assert.Equal(expectedTitle, said.Title);
        Assert.Equal(DialogSeverity.Error, said.Severity);
        Assert.Equal("close", said.DefaultId);
        if (name.StartsWith("stopped", StringComparison.Ordinal))
        {
            Assert.Equal(Strings.Restore_Stopped_Body, said.Body[0]);
        }

        if (name.EndsWith("pending", StringComparison.Ordinal))
        {
            Assert.Contains(Fmt(Strings.Restore_Pending, "Alpha Quest"), said.Body);
        }
        else
        {
            Assert.DoesNotContain(Fmt(Strings.Restore_Pending, "Alpha Quest"), said.Body);
        }

        if (name == "failed" || name == "failed-pending")
        {
            Assert.Contains(Messages.Describe(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/alpha")), said.Body);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-174")]
    public async Task A_restore_cancelled_with_nothing_left_open_says_nothing()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => RestoreOutcome.Cancelled();
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Empty(shell.Detail.Notices);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-175")]
    public async Task A_cancel_while_the_question_is_open_or_before_the_swap_changes_nothing_and_the_final_step_cannot_be_cancelled()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        FakeEngine.Gate extract = engine.HoldExtract("alpha");
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await extract.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.True(shell.CancelCommand.CanExecute(null));
        Assert.Equal(Strings.Row_Restoring, shell.Rows.Rows[0].ListText);

        shell.CancelCommand.Execute(null);
        extract.Released.TrySetResult();
        await DrainAsync(shell, ui, engine);

        Assert.False(shell.Snackbar.IsVisible);
        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.RestoreChecks);

        // The final step: the swap has begun, so Cancel is off and the band says why.
        FakeEngine.Gate swap = engine.HoldSwap("alpha");
        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await swap.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(QueuePhase.Finishing, engine.Queue.Current.Phase);
        Assert.False(shell.CancelCommand.CanExecute(null));
        BandButton cancel = Assert.Single(shell.Band.Buttons, button => button.Action == BandAction.Cancel);
        Assert.Equal(Strings.Band_Cancel_FinalStep, cancel.DisabledReason);
        swap.Released.TrySetResult();
        await DrainAsync(shell, ui, engine);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-175")]
    public async Task The_band_names_the_game_while_it_is_restored_and_the_cancel_button_has_no_reason_before_the_final_step()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        FakeEngine.Gate extract = engine.HoldExtract("alpha");
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = _ => RestorePromptText.RestoreId;

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await extract.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.True(shell.Band.IsVisible);
        Assert.Equal(Fmt(Strings.Band_Restoring_Title, "Alpha Quest"), shell.Band.Title);
        Assert.Equal(Fmt(Strings.Band_Restoring_From, RelativeTimeFormat.Date(Newest, CultureInfo.CurrentCulture)), shell.Band.Caption);
        Assert.Null(Assert.Single(shell.Band.Buttons, button => button.Action == BandAction.Cancel).DisabledReason);
        shell.Band.Report(new OperationProgress(engine.Queue.Current.Id!.Value, OperationPhase.Extracting, 380, 612, false));
        Assert.StartsWith(
            Fmt(Strings.Row_Percent, "62") + " \u00B7 " + Fmt(Strings.Band_Restoring_FromMid, RelativeTimeFormat.Date(Newest, CultureInfo.CurrentCulture)) + " \u00B7 ",
            shell.Band.Caption,
            StringComparison.Ordinal);
        extract.Released.TrySetResult();
        await DrainAsync(shell, ui, engine);
    }

    public static TheoryData<bool, bool> LockCases() => new() { { true, true }, { true, false }, { false, true }, { false, false } };

    [Theory]
    [MemberData(nameof(LockCases))]
    [Trait("Behavior", "BHV-UI-236")]
    public async Task An_open_interrupted_restore_disables_Restore_of_that_game_and_never_Back_up(bool failed, bool pending)
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        engine.RestoreResult = _ => failed
            ? pending ? RestoreOutcome.FailedPendingRecovery(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/alpha")) : RestoreOutcome.Failed(OperationError.Of(ErrorCode.WriteFailed, "C:/saves/alpha"))
            : RestoreOutcome.Cancelled(pending);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        RowViewModel alpha = shell.Rows.Rows.First(row => row.Id == Alpha);
        RowViewModel beta = shell.Rows.Rows.First(row => row.Id.Value == "beta");
        shell.Rows.SelectedRow = alpha;
        dialogs.Answer = request => request.Buttons.Any(button => button.Id == RestorePromptText.RestoreId) ? RestorePromptText.RestoreId : request.DefaultId ?? request.DismissId;
        Assert.True(alpha.CanRestore);

        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        await DrainAsync(shell, ui, engine);

        // Back up and Restore of the same row, side by side, through the row and through the commands of the window.
        Assert.Equal(!pending, alpha.CanRestore);
        Assert.Equal(pending ? Strings.Reason_RestoreOpen : null, pending ? alpha.RestoreDisabledReason : null);
        Assert.True(alpha.CanBackUp);
        Assert.Null(alpha.BackUpDisabledReason);
        Assert.Equal(!pending, shell.RestoreCommand.CanExecute(null));
        Assert.Equal(!pending, shell.RestoreRowCommand.CanExecute(alpha));
        Assert.True(shell.BackUpCommand.CanExecute(null));
        Assert.True(shell.BackUpRowCommand.CanExecute(alpha));
        Assert.True(beta.CanRestore);

        // A status check and a reload do not lift it.
        shell.RefreshCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        RowViewModel after = shell.Rows.Rows.First(row => row.Id == Alpha);
        Assert.Equal(!pending, after.CanRestore);
        Assert.True(after.CanBackUp);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-236")]
    public async Task The_tooltip_of_a_locked_Restore_says_what_to_do()
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        shell.Rows.SetRestoreLocked(Alpha, true);
        ui.RunPending();

        RowViewModel row = shell.Rows.Rows[0];
        Assert.False(row.CanRestore);
        Assert.Equal(Strings.Reason_RestoreOpen, row.RestoreDisabledReason);
        Assert.True(row.CanBackUp);
        shell.Rows.SelectedRow = row;
        Assert.Equal(Strings.Reason_RestoreOpen, shell.Detail.RestoreDisabledReason);
        Assert.False(shell.Detail.CanRestore);
        Assert.True(shell.Detail.CanBackUp);

        shell.Rows.SetRestoreLocked(Alpha, false);
        Assert.True(row.CanRestore);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-170")]
    public async Task Accepted_declined_and_cancelled_restores_each_run_once_on_the_real_engine_over_test_files()
    {
        await host.InvokeAsync(async () =>
        {
            using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
            Directory.CreateDirectory(world.BackupRoot);
            var engine = new ShellEngine(world.Engine);
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine, world.CatalogPath);
            await SettleAsync(shell, ui, engine);
            shell.Rows.SelectedRow = shell.Rows.Rows[0];
            shell.BackUpCommand.Execute(null);
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            ui.RunPending();
            shell.Snackbar.Dismiss();
            string save = world.SaveFolder("alpha");
            string file = Path.Combine(save, "slot1.sav");
            string original = await File.ReadAllTextAsync(file, Ct);
            await File.WriteAllTextAsync(file, "played on", Ct);

            // Declined: the question is asked, the file stays as it is.
            dialogs.Answer = _ => RestorePromptText.CancelId;
            shell.RestoreCommand.Execute(null);
            await ListedAsync(shell, ui);
            await DrainAsync(shell, ui, engine);
            Assert.Equal("played on", await File.ReadAllTextAsync(file, Ct));
            Assert.Single(dialogs.Requests);

            // Accepted: the saves are the backed-up ones again, and the saves from before are kept as a backup.
            dialogs.Answer = _ => RestorePromptText.RestoreId;
            shell.RestoreCommand.Execute(null);
            await ListedAsync(shell, ui);
            await DrainAsync(shell, ui, engine);
            Assert.Equal(original, await File.ReadAllTextAsync(file, Ct));
            Assert.Equal(2, Directory.GetFiles(Path.Combine(world.BackupRoot, "alpha"), "*.zip").Length);
            Assert.Contains("kept as the newest backup", shell.Snackbar.Text, StringComparison.Ordinal);

            // Cancelled in the question: the file stays as it is.
            await File.WriteAllTextAsync(file, "played again", Ct);
            dialogs.Answer = _ => RestorePromptText.CancelId;
            shell.RestoreCommand.Execute(null);
            await ListedAsync(shell, ui);
            await DrainAsync(shell, ui, engine);
            Assert.Equal("played again", await File.ReadAllTextAsync(file, Ct));
            Assert.Equal(2, Directory.GetFiles(Path.Combine(world.BackupRoot, "alpha"), "*.zip").Length);
        });
    }

    [Theory]
    [MemberData(nameof(FailureCases))]
    [Trait("Behavior", "BHV-UI-324")]
    public async Task A_restore_that_did_not_end_well_checks_its_game_again(string name)
    {
        FakeEngine engine = Games(("alpha", "Alpha Quest"));
        engine.RestoreResult = _ => Failure(name);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = request => request.Buttons.Any(button => button.Id == RestorePromptText.RestoreId) ? RestorePromptText.RestoreId : request.DefaultId ?? request.DismissId;

        // The safety copy is written by then, so the game counts as backed up.
        engine.StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: Newest, game: game.Value);
        shell.RestoreCommand.Execute(null);
        await ListedAsync(shell, ui);
        DateTime end = DateTime.UtcNow.AddSeconds(30);
        while (shell.Rows.Rows[0].State.Kind != GameStateKind.Current)
        {
            Assert.True(DateTime.UtcNow < end, "The game was not checked again.");
            await Task.Delay(1, Ct);
            ui.RunPending();
        }

        Assert.Equal(2, engine.CheckCalls("alpha"));
        Assert.Empty(engine.RestoreChecks);
    }
}
