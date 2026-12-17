using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-01: the queue bridge is the only writer of row state and of the gate. Each observer callback makes one
/// post, the posts run in the order the queue delivered them, and nothing changes before the dispatcher runs.
/// The shell tests use a real queue under <see cref="FakeEngine"/>, so the order, the busy answer and the fault
/// path are the queue's own.
/// </summary>
public sealed class QueueBridgeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OperationState State(long version, OperationKind? kind, QueuePhase phase) =>
        new(version, kind is null ? null : new OperationId(1), kind, phase, null, false, null);

    private static async Task<(ShellViewModel Shell, ManualDispatcher Ui, FakeEngine Engine)> LoadedShellAsync()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        var ui = new ManualDispatcher();
        var shell = new ShellViewModel(engine, ui, TimeProvider.System, "C:/fake/games.json");
        await shell.LoadAsync(Ct);
        ui.RunPending();

        // The sweep that starts with the load runs to its end first, so every row has its state.
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.Rows.SelectedRow = shell.Rows.Rows[0];

        // The pane lists the archives of the selected game in the background; its result is part of the settled state.
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        return (shell, ui, engine);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-105")]
    public async Task Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending()
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var bridge = new QueueBridge(ui, new RowListViewModel(TimeProvider.System), gate, _ => { });
        var start = gate.MakeStart(() => { });
        var cancel = gate.MakeCancel(() => { });
        List<string> seen = [];
        start.CanExecuteChanged += (_, _) => seen.Add($"start:{gate.CanStart}");
        cancel.CanExecuteChanged += (_, _) => seen.Add($"cancel:{gate.CanCancel}");

        await Task.Run(() => bridge.StateChanged(State(1, OperationKind.Backup, QueuePhase.Running)), Ct);
        await Task.Run(() => bridge.StateChanged(State(2, null, QueuePhase.Idle)), Ct);

        Assert.Equal(2, ui.PendingCount);
        Assert.Empty(seen);
        Assert.True(start.CanExecute(null));

        Assert.Equal(2, ui.RunPending());

        Assert.Equal(["start:False", "cancel:True", "start:True", "cancel:False"], seen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-105")]
    public async Task A_running_backup_disables_the_commands_only_after_the_dispatcher_ran_and_the_result_reaches_the_row()
    {
        (ShellViewModel shell, ManualDispatcher ui, FakeEngine engine) = await LoadedShellAsync();
        FakeEngine.Gate held = engine.Hold();

        shell.BackUpCommand.Execute(null);
        await held.Entered.Task.WaitAsync(Timeout, Ct);

        Assert.True(ui.PendingCount > 0);
        Assert.True(shell.BackUpCommand.CanExecute(null));
        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[0].ListText);

        ui.RunPending();

        Assert.False(shell.BackUpCommand.CanExecute(null));
        Assert.True(shell.CancelCommand.CanExecute(null));
        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[0].ListText);

        held.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.True(shell.BackUpCommand.CanExecute(null));
        Assert.False(shell.CancelCommand.CanExecute(null));
        // The backed-up game moved to "Backed up" below the one that still needs a backup.
        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[0].ListText);
        Assert.Equal(Strings.RelativeTime_JustNow, shell.Rows.Rows[1].ListText);
        Assert.Equal("alpha", shell.Rows.Rows[1].Id.Value);
        Assert.Null(shell.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-102")]
    public async Task A_start_the_queue_answers_with_Busy_changes_no_row_and_throws_nothing()
    {
        (ShellViewModel shell, ManualDispatcher ui, FakeEngine engine) = await LoadedShellAsync();
        FakeEngine.Gate held = engine.Hold();
        shell.BackUpCommand.Execute(null);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        string before = shell.Rows.Rows[0].ListText;

        StartResult second = new BackupActions(engine, new StatusSweep(engine, ui, shell.Rows)).Start(engine.Catalog, GameId.Create("beta")!);

        Assert.False(second.IsStarted);
        Assert.Equal(0, ui.PendingCount);
        Assert.Equal(1, engine.BackUpCalls);
        Assert.Equal(before, shell.Rows.Rows[0].ListText);
        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[1].ListText);

        held.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-105")]
    public async Task A_failed_backup_leaves_the_row_alone_and_shows_the_described_error_in_the_status_text()
    {
        (ShellViewModel shell, ManualDispatcher ui, FakeEngine engine) = await LoadedShellAsync();
        engine.BackUpResult = _ => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, "E:/Backups"));

        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[0].ListText);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.BackupRootUnavailable, "E:/Backups")), shell.StatusText);
        Assert.True(shell.BackUpCommand.CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-106")]
    public async Task A_body_that_throws_ends_in_a_status_text_the_queue_is_idle_again_and_the_commands_are_enabled()
    {
        (ShellViewModel shell, ManualDispatcher ui, FakeEngine engine) = await LoadedShellAsync();
        engine.BackUpThrows = new InvalidOperationException("secret detail of the exception");

        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        Assert.True(shell.BackUpCommand.CanExecute(null));
        Assert.False(shell.CancelCommand.CanExecute(null));
        Assert.Equal(Strings.Row_NeverBackedUp, shell.Rows.Rows[0].ListText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-105")]
    public void An_outcome_for_a_game_that_is_not_listed_changes_no_row_and_throws_nothing()
    {
        var ui = new ManualDispatcher();
        var rows = new RowListViewModel(TimeProvider.System);
        var bridge = new QueueBridge(ui, rows, new CommandGate(), _ => { });
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        GameId stranger = GameId.Create("stranger")!;

        bridge.GameCompleted(new OperationId(1), stranger, engine.Created(stranger));

        Assert.Equal(1, ui.RunPending());
        Assert.Empty(rows.Rows);
    }
}
