using System.Globalization;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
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

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-03, APP-04, APP-12: what one backup says when it ends, how it is stopped, and what a row says afterwards. The text of every
/// <see cref="EnsureBackupResult"/> case is one row of a table over <see cref="BackupActions.Present"/>; the flows run over
/// <see cref="FakeEngine"/>; the cancel cases run the real engine over a temp folder and stop it inside each of its phases.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class BackupActionsTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly GameId Alpha = GameId.Create("alpha")!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static BackupArchiveRef Ref() =>
        new(Alpha, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 1, 21, 14, 0, TimeSpan.Zero), ArchiveKind.Complete), "C:/fake/backups/alpha/2026-12-01_211400.zip");

    private static BackupPresentation Present(EnsureBackupResult result, Recorder recorder, long? bytes = 640L * 1024 * 1024) =>
        BackupActions.Present(Alpha, "Alpha Quest", bytes, result, new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Unspecified), CultureInfo.CurrentCulture, recorder.Up);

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

    private static async Task BackUpAsync(ShellViewModel shell, ManualDispatcher ui, IShellEngine engine)
    {
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        Assert.True(shell.BackUpCommand.CanExecute(null));
        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    public static TheoryData<string> ResultCases() =>
        ["created", "reused", "partial", "nothing-missing", "nothing-empty", "failed", "cancelled"];

    private static EnsureBackupResult Result(string name) => name switch
    {
        "created" => EnsureBackupResult.Created(Ref()),
        "reused" => EnsureBackupResult.Reused(Ref()),
        "partial" => EnsureBackupResult.Partial(Ref(), [new UnreadablePath("a.sav", UnreadableReason.SharingViolation)]),
        "nothing-missing" => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing),
        "nothing-empty" => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty),
        "failed" => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, "E:/backups")),
        _ => EnsureBackupResult.Cancelled(),
    };

    [Theory]
    [MemberData(nameof(ResultCases))]
    [Trait("Behavior", "BHV-UI-150")]
    public void Every_result_case_has_a_presentation_of_the_kind_the_spec_gives_it(string name)
    {
        BackupPresentation presentation = Present(Result(name), new Recorder());

        Type expected = name switch
        {
            "failed" => typeof(DialogPresentation),
            "cancelled" => typeof(NoPresentation),
            _ => typeof(SnackbarPresentation),
        };
        Assert.IsType(expected, presentation);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public void A_new_archive_says_its_size_and_offers_to_show_it_in_its_folder()
    {
        var recorder = new Recorder();
        var snackbar = Assert.IsType<SnackbarPresentation>(Present(Result("created"), recorder));

        string size = SizeFormat.Describe(640L * 1024 * 1024, CultureInfo.CurrentCulture);
        Assert.Equal(Fmt(Strings.Result_Created, "Alpha Quest", size, Strings.RelativeTime_JustNow), snackbar.Text);
        Assert.Equal(Strings.Result_ShowInFolder, snackbar.ActionText);
        snackbar.Action!();
        Assert.Equal(["C:/fake/backups/alpha/2026-12-01_211400.zip"], recorder.Shown);

        var unknown = Assert.IsType<SnackbarPresentation>(Present(Result("created"), recorder, bytes: null));
        Assert.Equal(Fmt(Strings.Result_CreatedNoSize, "Alpha Quest", Strings.RelativeTime_JustNow), unknown.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public void An_archive_that_still_matches_says_so_with_its_date_and_offers_Back_up_anyway()
    {
        var recorder = new Recorder();
        var snackbar = Assert.IsType<SnackbarPresentation>(Present(Result("reused"), recorder));

        string date = RelativeTimeFormat.Absolute(Ref().Name.TakenAt, CultureInfo.CurrentCulture);
        Assert.Equal(Fmt(Strings.Result_Reused, "Alpha Quest", date), snackbar.Text);
        Assert.Equal(Strings.Menu_BackUpAnyway, snackbar.ActionText);
        snackbar.Action!();
        Assert.Equal([Alpha], recorder.Anyway);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public void A_partial_backup_says_how_many_files_could_not_be_read_and_names_one_file_in_the_singular()
    {
        UnreadablePath[] three = [new("a.sav", UnreadableReason.AccessDenied), new("b.sav", UnreadableReason.Other), new("c.sav", UnreadableReason.SharingViolation)];
        var many = Assert.IsType<SnackbarPresentation>(Present(EnsureBackupResult.Partial(Ref(), three), new Recorder()));
        Assert.Equal(Fmt(Strings.Result_Partial_Many, "Alpha Quest", "3"), many.Text);
        Assert.Null(many.ActionText);

        var one = Assert.IsType<SnackbarPresentation>(Present(Result("partial"), new Recorder()));
        Assert.Equal(Fmt(Strings.Result_Partial_One, "Alpha Quest"), one.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public void Nothing_to_protect_says_whether_the_folder_is_missing_or_empty()
    {
        var missing = Assert.IsType<SnackbarPresentation>(Present(Result("nothing-missing"), new Recorder()));
        var empty = Assert.IsType<SnackbarPresentation>(Present(Result("nothing-empty"), new Recorder()));

        Assert.Equal(Fmt(Strings.Result_Nothing_Missing, "Alpha Quest"), missing.Text);
        Assert.Equal(Fmt(Strings.Result_Nothing_Empty, "Alpha Quest"), empty.Text);
    }

    [Theory]
    [InlineData(ErrorCode.BackupRootUnavailable, "choose")]
    [InlineData(ErrorCode.LayoutUnknown, "check")]
    [InlineData(ErrorCode.WriteFailed, "")]
    [InlineData(ErrorCode.VerificationFailed, "")]
    [Trait("Behavior", "BHV-UI-150")]
    public void A_failure_is_a_dialog_with_the_cause_and_the_one_fix_that_exists(ErrorCode code, string fix)
    {
        var recorder = new Recorder();
        OperationError error = OperationError.Of(code, "E:/backups");
        var dialog = Assert.IsType<DialogPresentation>(Present(EnsureBackupResult.Failed(error), recorder)).Request;

        Assert.Equal(Fmt(Strings.Result_Failed_Title, "Alpha Quest"), dialog.Title);
        Assert.Equal(DialogSeverity.Error, dialog.Severity);
        Assert.Equal([Messages.Describe(error)], dialog.Body);
        DialogButton last = dialog.Buttons[^1];
        Assert.Equal(Strings.Dialog_Close, last.Text);
        Assert.True(last.IsDismiss);
        if (fix.Length == 0)
        {
            Assert.Single(dialog.Buttons);
            Assert.Equal(last.Id, dialog.DefaultId ?? last.Id);
            return;
        }

        Assert.Equal(2, dialog.Buttons.Count);
        DialogButton fixButton = dialog.Buttons[0];
        Assert.Equal(fix == "choose" ? Strings.Band_ChooseFolder : Strings.Band_CheckAgain, fixButton.Text);
        Assert.True(fixButton.IsDefault);
        fixButton.Run!();
        Assert.Equal(fix == "choose" ? (1, 0) : (0, 1), (recorder.Chose, recorder.Checked));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public void A_failure_of_unreadable_files_lists_them_and_a_cancel_says_nothing()
    {
        var failed = EnsureBackupResult.Failed(
            OperationError.Of(ErrorCode.AllUnreadable, "C:/saves/alpha"),
            [new UnreadablePath("a.sav", UnreadableReason.AccessDenied), new UnreadablePath("sub/b.sav", UnreadableReason.Other)]);
        var dialog = Assert.IsType<DialogPresentation>(Present(failed, new Recorder())).Request;

        Assert.Equal(["a.sav", "sub/b.sav"], dialog.Entries);
        Assert.Same(NoPresentation.Instance, Present(Result("cancelled"), new Recorder()));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public async Task A_backup_from_the_window_ends_in_a_snackbar_that_shows_the_archive_folder()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform) = Create(engine);
        await SettleAsync(shell, ui, engine);

        await BackUpAsync(shell, ui, engine);

        Assert.True(shell.Snackbar.IsVisible);
        Assert.StartsWith("Backed up Alpha Quest", shell.Snackbar.Text, StringComparison.Ordinal);
        Assert.Equal(Strings.Result_ShowInFolder, shell.Snackbar.ActionText);
        Assert.Empty(dialogs.Requests);
        shell.Snackbar.ActionCommand.Execute(null);
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        string folder = Path.GetDirectoryName("C:/fake/backups/alpha/archive.zip")!;
        Assert.Equal([folder], platform.OpenedFolders);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public async Task A_failed_backup_opens_the_failure_dialog_and_no_snackbar()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            BackUpResult = _ => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, "E:/backups/alpha")),
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        await BackUpAsync(shell, ui, engine);
        await shell.ResultTask.WaitAsync(Timeout, Ct);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(Strings.Result_Failed_Title, "Alpha Quest"), request.Title);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public async Task A_folder_that_looked_missing_and_then_cannot_be_used_ends_in_the_normal_failure_text_with_the_path_and_the_fix()
    {
        // The probe says the folder is missing on a connected drive, so Back up is on (PA-14); the engine then cannot create it.
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Presence = BackupRootPresence.FolderMissing,
            StatusResult = game => Reports.Of(StatusVerdictKind.BackupFolderNotAvailable, game: game.Value),
            BackUpResult = _ => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, "C:/fake/backups")),
        };
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        Assert.True(shell.BackUpCommand.CanExecute(null));

        dialogs.Answer = request => request.DismissId;
        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.ResultTask.WaitAsync(Timeout, Ct);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Contains("C:/fake/backups", Assert.Single(request.Body), StringComparison.Ordinal);
        Assert.Equal(Strings.Band_ChooseFolder, request.Buttons[0].Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-151")]
    public async Task Back_up_anyway_from_the_snackbar_asks_the_engine_for_a_new_archive_without_reuse()
    {
        List<EnsureBackupOptions> options = [];
        FakeEngine? fake = null;
        fake = new FakeEngine(("alpha", "Alpha Quest"))
        {
            BackUpResult = request =>
            {
                options.Add(request.Options);
                return request.Options.AllowReuse ? EnsureBackupResult.Reused(Ref()) : fake!.Created(request.Game);
            },
        };
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(fake);
        await SettleAsync(shell, ui, fake);

        await BackUpAsync(shell, ui, fake);
        Assert.Equal(Strings.Menu_BackUpAnyway, shell.Snackbar.ActionText);

        shell.Snackbar.ActionCommand.Execute(null);
        await fake.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal([EnsureBackupOptions.ForBackupButton, EnsureBackupOptions.ForBackupAnyway], options);
        Assert.StartsWith("Backed up Alpha Quest", shell.Snackbar.Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-151")]
    public async Task Back_up_anyway_on_unchanged_saves_writes_a_second_archive_on_the_real_engine()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        Directory.CreateDirectory(world.BackupRoot);
        var engine = new ShellEngine(world.Engine);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine, world.CatalogPath);
        await SettleAsync(shell, ui, engine);

        await BackUpAsync(shell, ui, engine);
        string folder = Path.Combine(world.BackupRoot, "alpha");
        Assert.Single(Directory.GetFiles(folder, "*.zip"));

        await BackUpAsync(shell, ui, engine);
        Assert.Equal(Strings.Menu_BackUpAnyway, shell.Snackbar.ActionText);
        Assert.Single(Directory.GetFiles(folder, "*.zip"));

        shell.BackUpAnywayRowCommand.Execute(shell.Rows.Rows[0]);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(2, Directory.GetFiles(folder, "*.zip").Length);
        Assert.StartsWith("Backed up Alpha Quest", shell.Snackbar.Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-152")]
    public async Task Cancel_stops_a_held_backup_says_nothing_and_leaves_the_row_as_it_was()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        string before = shell.Rows.Rows[0].ListText;
        FakeEngine.Gate hold = engine.Hold();
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        shell.BackUpCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.True(shell.CancelCommand.CanExecute(null));

        shell.CancelCommand.Execute(null);
        ui.RunPending();

        // After the click the command reads disabled until the queue reports the end.
        Assert.False(shell.CancelCommand.CanExecute(null));
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(before, shell.Rows.Rows[0].ListText);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Empty(dialogs.Requests);
        Assert.Null(shell.StatusText);
    }

    [Theory]
    [InlineData("walking")]
    [InlineData("hashing")]
    [InlineData("packing")]
    [InlineData("verifying")]
    [InlineData("before publishing")]
    [Trait("Behavior", "BHV-UI-152")]
    public async Task A_cancel_inside_each_engine_phase_leaves_no_new_file_and_the_row_as_it_was(string phase)
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        Directory.CreateDirectory(world.BackupRoot);
        bool armed = false;
        Func<OperationProgress, bool> hold = phase switch
        {
            "walking" => report => armed && report.Phase == OperationPhase.Walking,
            "hashing" => report => armed && report.Phase == OperationPhase.Hashing,
            "packing" => report => armed && report.Phase == OperationPhase.Packing,
            "verifying" => report => armed && report.Phase == OperationPhase.Verifying && report.BytesDone == 0,
            _ => report => armed && report.Phase == OperationPhase.Verifying && report.BytesTotal > 0 && report.BytesDone >= report.BytesTotal,
        };
        var engine = new HoldingEngine(new ShellEngine(world.Engine), hold);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine, world.CatalogPath);
        await SettleAsync(shell, ui, engine);

        // The hashing phase only runs when an archive exists that the saves may still match.
        if (phase == "hashing")
        {
            await BackUpAsync(shell, ui, engine);
            shell.Snackbar.Dismiss();
        }

        string folder = Path.Combine(world.BackupRoot, "alpha");
        string[] before = Files(folder);
        string rowBefore = shell.Rows.Rows[0].ListText;
        armed = true;
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        shell.BackUpCommand.Execute(null);
        await engine.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        shell.CancelCommand.Execute(null);
        engine.Released.TrySetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(before, Files(folder));
        Assert.Equal(rowBefore, shell.Rows.Rows[0].ListText);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Empty(dialogs.Requests);
        Assert.Null(shell.StatusText);
    }

    private static string[] Files(string folder) =>
        Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)] : [];

    [Fact]
    [Trait("Behavior", "BHV-UI-153")]
    public async Task After_a_backup_the_row_says_just_now_from_the_backup_s_own_check_with_no_sweep()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        Assert.Equal(1, engine.CheckCalls("alpha"));

        await BackUpAsync(shell, ui, engine);

        Assert.Equal(Strings.RelativeTime_JustNow, shell.Rows.Rows[0].ListText);
        Assert.Equal(2, engine.CheckCalls("alpha"));
        Assert.Equal(1, engine.BackUpCalls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-150")]
    public async Task The_progress_of_the_running_game_shows_in_the_band_and_on_its_row()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        engine.DuringBackUp = (request, progress) =>
            progress!.Report(new OperationProgress(request.Operation, OperationPhase.Packing, 50, 100, false));
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.Hold();

        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        shell.BackUpCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(Fmt(Strings.Band_Backing_Title, "Alpha Quest"), shell.Band.Title);
        Assert.Equal(50, shell.Band.Percent);
        Assert.Equal(Fmt(Strings.Row_Percent, 50), shell.Rows.Rows[0].ListText);
        hold.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-152")]
    public async Task The_cancel_button_of_the_band_reads_disabled_after_the_click_until_the_queue_reports_the_end()
    {
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"));
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            FakeEngine.Gate hold = engine.Hold();
            rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows[0];
            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(Timeout, Ct);
            await rig.UntilAsync(() => rig.Shell.Band.Kind == BandKind.Backing);

            Button cancel = Visuals.All(rig.Window).OfType<Button>().First(button => button.Content as string == Strings.Shell_Cancel);
            Assert.True(cancel.IsEnabled);
            ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(cancel).GetPattern(PatternInterface.Invoke)!).Invoke();
            await rig.SettleAsync();

            // The cancel ends the held backup. Releasing it here could overtake the cancel, which reaches the backup on the pool, and the
            // backup would then rightly say that it was made.
            Assert.False(cancel.IsEnabled);
            await rig.UntilAsync(() => rig.Engine.Queue.Current.Kind is null);
            Assert.False(rig.Shell.Snackbar.IsVisible);
        });
    }

    [Theory]
    [InlineData("created")]
    [InlineData("reused")]
    [InlineData("partial")]
    [Trait("Behavior", "BHV-UI-331")]
    public void A_backup_too_large_to_restore_says_so_after_its_result_and_offers_its_folder(string name)
    {
        var recorder = new Recorder();
        var limits = new RestoreLimits(100_000, 100_000, 32L << 30);
        EnsureBackupResult tooLarge = name switch
        {
            "created" => EnsureBackupResult.Created(Ref(), [], limits),
            "reused" => EnsureBackupResult.Reused(Ref(), [], limits),
            _ => EnsureBackupResult.Partial(Ref(), [new UnreadablePath("a.sav", UnreadableReason.SharingViolation)], [], limits),
        };

        var plain = (SnackbarPresentation)Present(Result(name), new Recorder());
        var warned = (SnackbarPresentation)Present(tooLarge, recorder);

        string count = 100_000.ToString("N0", CultureInfo.CurrentCulture);
        Assert.Equal(plain.Text + "\n" + Fmt(Strings.Result_TooLarge, count, count, SizeFormat.Describe(32L << 30, CultureInfo.CurrentCulture)), warned.Text);
        Assert.Equal(Strings.Result_ShowInFolder, warned.ActionText);
        warned.Action!();
        Assert.Equal([Ref().FullPath], recorder.Shown);
    }

    private sealed class Recorder
    {
        public List<string> Shown { get; } = [];

        public List<GameId> Anyway { get; } = [];

        public int Chose { get; private set; }

        public int Checked { get; private set; }

        public BackupFollowUps Up => new(Shown.Add, Anyway.Add, () => Chose++, () => Checked++);
    }
}
