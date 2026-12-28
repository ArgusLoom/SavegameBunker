using System.Text.RegularExpressions;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Logging;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-10 and BHV-UI-057/061 in the shell: what the log holds of a run and what the player sees of an unexpected error. The report is
/// worded for the player (activity, the innermost message, the reassurance, no stack and no type name) and the details go to the log.
/// Every test writes its log into a temp folder and waits on tasks and states, never on time.
/// </summary>
public sealed partial class CrashReportTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [GeneratedRegex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z (?<level>debug|info|warning|error) (?<text>.*)$")]
    private static partial Regex Line();

#pragma warning disable CA1031 // The test needs the exception with the stack a throw gives it.
    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }
#pragma warning restore CA1031

    private static async Task<string[]> LinesAsync(AppWorld world)
    {
        await world.Log.FlushAsync();
        string file = Path.Combine(world.Log.Folder, "savegamebunker.log");
        return File.Exists(file) ? await File.ReadAllLinesAsync(file, Ct) : [];
    }

    private static async Task SettleAsync(ManualDispatcher ui, FakeEngine engine, ShellViewModel shell)
    {
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-227")]
    public void The_report_holds_the_activity_the_innermost_message_and_the_reassurance_and_nothing_a_developer_wrote(bool background)
    {
        CrashActivity activity = background ? CrashActivity.Background : CrashActivity.Action;
        Exception failure = Thrown(new InvalidOperationException("outer", Thrown(new IOException("The disk is full."))));

        IReadOnlyList<string> body = CrashReport.Body(failure, activity);

        Assert.Equal(
            [background ? Strings.Crash_WhileBackground : Strings.Crash_WhileAction, "The disk is full.", Strings.Crash_Reassurance],
            body);
        string text = string.Join("\n", body);
        Assert.DoesNotContain("   at ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
        Assert.DoesNotContain("outer", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-227")]
    public void A_failure_without_a_message_says_so_and_a_missing_failure_is_refused()
    {
        Assert.Equal(Strings.Crash_NoDetail, CrashReport.Body(new InvalidOperationException(" "), CrashActivity.Action)[1]);
        Assert.Throws<ArgumentNullException>(() => CrashReport.Body(null!, CrashActivity.Action));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-227")]
    public void The_dialog_offers_Open_log_folder_that_leaves_it_open_and_a_default_Close()
    {
        int shown = 0;

        DialogRequest request = CrashReport.Request(new InvalidOperationException("boom"), CrashActivity.Action, () => shown++);

        Assert.Equal(Strings.Crash_Title, request.Title);
        Assert.Equal(DialogSeverity.Error, request.Severity);
        Assert.Equal(Strings.Crash_Hint, request.Note);
        Assert.Equal(2, request.Buttons.Count);
        DialogButton details = request.Buttons[0];
        Assert.Equal(Strings.Crash_OpenLogFolder, details.Text);
        Assert.False(details.Closes);
        Assert.False(details.IsDefault);
        details.Run!();
        Assert.Equal(1, shown);
        DialogButton close = request.Buttons[1];
        Assert.Equal(Strings.Crash_Close, close.Text);
        Assert.True(close.IsDefault);
        Assert.True(close.IsDismiss);
        Assert.Equal(close.Id, request.DismissId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-228")]
    public async Task A_fault_of_an_operation_shows_the_dialog_keeps_the_status_text_and_writes_the_exception_to_the_log()
    {
        using AppWorld world = AppWorld.Create();
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { BackUpThrows = new InvalidOperationException("secret detail of the exception") };
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, null, world.Log);
#pragma warning restore CA2000
        await shell.LoadAsync(Ct);
        await SettleAsync(ui, engine, shell);
        shell.Rows.SelectedRow = shell.Rows.Rows[0];

        shell.BackUpCommand.Execute(null);
        await SettleAsync(ui, engine, shell);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Crash_Title, request.Title);
        Assert.Contains("secret detail of the exception", request.Body, StringComparer.Ordinal);
        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        string[] lines = await LinesAsync(world);
        Assert.Contains(lines, line => Line().Match(line) is { Success: true } m && m.Groups["level"].Value == "error" && line.Contains("secret detail of the exception", StringComparison.Ordinal) && line.Contains("InvalidOperationException", StringComparison.Ordinal));
        shell.Dispose();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-228")]
    public async Task Two_faults_show_two_dialogs_in_the_order_they_came_and_Open_log_folder_opens_the_log_folder_without_closing_the_dialog()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, null, world.Log);
#pragma warning restore CA2000

        shell.ReportUnexpected(new InvalidOperationException("first failure"), CrashActivity.Background);
        shell.ReportUnexpected(new InvalidOperationException("second failure"), CrashActivity.Action);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.Contains("first failure", dialogs.Requests[0].Body, StringComparer.Ordinal);
        Assert.Contains("second failure", dialogs.Requests[1].Body, StringComparer.Ordinal);
        DialogButton details = dialogs.Requests[0].Buttons[0];
        Assert.False(details.Closes);
        details.Run!();
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal([world.Log.Folder], platform.OpenedFolders);
        shell.Dispose();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-228")]
    public async Task The_same_fault_again_while_its_report_is_open_shows_no_second_dialog_and_after_it_was_closed_a_new_one()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialogs = new FakeDialogs { WhileOpen = (_, _) => closed.Task };
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", null, null, dialogs, null, world.Log);
#pragma warning restore CA2000

        for (int press = 0; press < 5; press++)
        {
            shell.ReportUnexpected(new ArgumentException("the same failure"), CrashActivity.Action);
        }

        ui.RunPending();
        Assert.Single(dialogs.Requests);
        Assert.Equal(5, (await LinesAsync(world)).Count(line => line.Contains("the same failure", StringComparison.Ordinal)));

        closed.SetResult();
        await shell.ReportTask.WaitAsync(Timeout, Ct);
        shell.ReportUnexpected(new ArgumentException("the same failure"), CrashActivity.Action);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);

        Assert.Equal(2, dialogs.Requests.Count);
        shell.Dispose();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-228")]
    public async Task A_step_of_the_start_that_throws_ends_the_checking_state_and_shows_the_dialog()
    {
        using AppWorld world = AppWorld.Create();
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { LoadThrows = new IOException("The games list is locked.") };
        var ui = new ManualDispatcher();
        var dialogs = new FakeDialogs();
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", null, null, dialogs, null, world.Log);
#pragma warning restore CA2000

        await shell.StartAsync().WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.False(shell.IsLoading);
        Assert.Contains(dialogs.Requests, request => request.Title == Strings.Crash_Title && request.Body.Contains("The games list is locked.", StringComparer.Ordinal));
        shell.Dispose();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-228")]
    public async Task A_failure_while_the_dialog_is_shown_is_swallowed_after_it_was_logged()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var dialogs = new FakeDialogs { Answer = _ => throw new InvalidOperationException("the host broke") };
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", null, null, dialogs, null, world.Log);
#pragma warning restore CA2000

        shell.ReportUnexpected(new InvalidOperationException("the failure"), CrashActivity.Action);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);

        Assert.Contains(await LinesAsync(world), line => line.Contains("the failure", StringComparison.Ordinal));
        shell.Dispose();
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-008")]
    public async Task The_start_names_the_version_and_the_games_list_and_counts_what_it_loaded()
    {
        using AppWorld world = AppWorld.Create();
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        var ui = new ManualDispatcher();
#pragma warning disable CA2000 // Disposed at the end of the test.
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", null, null, null, null, world.Log);
#pragma warning restore CA2000

        Task start = shell.StartAsync();
        DateTime stop = DateTime.UtcNow + Timeout;
        while (!start.IsCompleted)
        {
            Assert.True(DateTime.UtcNow < stop, "The start did not end in time.");
            ui.RunPending();
            await Task.Delay(1, Ct);
        }

        await start;
        await SettleAsync(ui, engine, shell);

        string[] lines = await LinesAsync(world);
        string version = AboutViewModel.VersionText(typeof(ShellViewModel).Assembly.GetName().Version)!;
        Assert.Contains(lines, line => line.Contains(" info start ", StringComparison.Ordinal) && line.Contains(version, StringComparison.Ordinal) && line.Contains("C:/fake/games.json", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(" info games list loaded: 2 games, 0 problems", StringComparison.Ordinal));
        shell.Dispose();
    }

    private static async Task<(string[] Lines, string Secret)> RunRealBackupAndFailureAsync(Action<AppWorld>? before = null)
    {
        const string secret = "SECRETCONTENT-7731";
        var world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        before?.Invoke(world);
        Directory.CreateDirectory(world.BackupRoot);
        await File.WriteAllTextAsync(Path.Combine(world.SaveFolder("alpha"), "secret.txt"), secret, Ct);
        await File.WriteAllTextAsync(Path.Combine(world.SaveFolder("beta"), "secret.txt"), secret, Ct);
        using WorldRig rig = await WorldRig.OpenAsync(world);

        rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows.Single(row => row.Id.Value == "alpha");
        await rig.UntilAsync(() => rig.Shell.BackUpCommand.CanExecute(null));
        rig.Shell.BackUpCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.IdleAsync();

        // A file where the archive folder of the second game belongs makes its backup fail on the real engine.
        await File.WriteAllTextAsync(Path.Combine(world.BackupRoot, "beta"), "in the way", Ct);
        rig.Shell.Rows.SelectedRow = rig.Shell.Rows.Rows.Single(row => row.Id.Value == "beta");
        await rig.UntilAsync(() => rig.Shell.BackUpCommand.CanExecute(null));
        rig.Shell.BackUpCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.IdleAsync();

        return (await LinesAsync(world), secret);
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-008")]
    public async Task One_backup_and_one_failure_on_the_real_engine_leave_lines_with_ids_paths_and_codes_and_no_content_and_no_sentence()
    {
        (string[] lines, string secret) = await RunRealBackupAndFailureAsync();

        Assert.All(lines, line => Assert.Matches(Line(), line));
        Assert.Contains(lines, line => Regex.IsMatch(line, @" info operation Backup \d+ started$"));
        Assert.Contains(lines, line => Regex.IsMatch(line, @" info operation Backup \d+ ended after \d+ ms$"));
        Assert.Contains(lines, line => line.EndsWith(" info game alpha EnsureBackupCreated", StringComparison.Ordinal));
        Assert.Contains(lines, line => Regex.IsMatch(line, @" error game beta EnsureBackupFailed \w+( .*)?$"));
        Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(Strings.Shell_OperationFaulted, StringComparison.Ordinal) || line.Contains(Strings.Crash_Hint, StringComparison.Ordinal) || line.Contains(Strings.Row_NeverBackedUp, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-LOG-009")]
    public async Task The_level_decides_what_is_kept_Debug_adds_the_phases_and_Error_keeps_the_failure_only()
    {
        (string[] debug, _) = await RunRealBackupAndFailureAsync(world => world.Log.Level = LogLevel.Debug);
        (string[] error, _) = await RunRealBackupAndFailureAsync(world => world.Log.Level = LogLevel.Error);

        Assert.Contains(debug, line => Regex.IsMatch(line, @" debug operation Backup \d+ phase \w+$"));
        Assert.All(error, line => Assert.Equal("error", Line().Match(line).Groups["level"].Value));
        Assert.Contains(error, line => line.Contains("EnsureBackupFailed", StringComparison.Ordinal));
    }
}
