using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-01: whether a command may start or cancel is read from the queue state in one place, and every state
/// change is raised to every command the gate made (T-07-01). The rules of the start and cancel tables are
/// written out here in full, so a change to the gate has to change a test too.
/// </summary>
public sealed class CommandGateTests
{
    private static OperationState State(OperationKind? kind, QueuePhase phase, bool cancelRequested = false) =>
        new(1, kind is null ? null : new OperationId(1), kind, phase, null, cancelRequested, null);

    public static TheoryData<OperationKind, QueuePhase, bool> EveryKindAndPhase()
    {
        TheoryData<OperationKind, QueuePhase, bool> data = [];
        foreach (OperationKind kind in Enum.GetValues<OperationKind>())
            foreach (QueuePhase phase in Enum.GetValues<QueuePhase>())
                foreach (bool cancelRequested in new[] { false, true })
                    data.Add(kind, phase, cancelRequested);

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryKindAndPhase))]
    [Trait("Behavior", "BHV-UI-102")]
    [Trait("Behavior", "BHV-UI-103")]
    public void Start_and_cancel_follow_the_table_for_every_kind_and_phase(OperationKind kind, QueuePhase phase, bool cancelRequested)
    {
        var gate = new CommandGate();
        RelayCommand start = gate.MakeStart(() => { });
        RelayCommand cancel = gate.MakeCancel(() => { });

        gate.Refresh(State(kind, phase, cancelRequested));

        // Start: when idle, or while a status sweep runs that nobody cancelled; never otherwise (PA-13).
        bool startEnabled = phase == QueuePhase.Idle
            || (kind == OperationKind.StatusSweep && phase == QueuePhase.Running && !cancelRequested);

        // Cancel: a user operation that runs or waits for an answer and was not asked to stop yet.
        bool cancelEnabled = kind != OperationKind.StatusSweep
            && phase is QueuePhase.Running or QueuePhase.AwaitingConfirmation
            && !cancelRequested;

        Assert.Equal(startEnabled, start.CanExecute(null));
        Assert.Equal(startEnabled, gate.CanStart);
        Assert.Equal(cancelEnabled, cancel.CanExecute(null));
        Assert.Equal(cancelEnabled, gate.CanCancel);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-102")]
    public void A_new_gate_is_idle_so_a_start_with_a_true_predicate_runs_and_a_cancel_does_not()
    {
        var gate = new CommandGate();

        Assert.True(gate.MakeStart(() => { }).CanExecute(null));
        Assert.False(gate.MakeCancel(() => { }).CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-102")]
    public void A_start_command_also_needs_its_own_predicate_and_the_parameter_form_passes_the_parameter_to_it()
    {
        var gate = new CommandGate();
        RelayCommand never = gate.MakeStart(() => { }, () => false);
        var named = gate.MakeStart<string>(_ => { }, name => name == "alpha");

        Assert.False(never.CanExecute(null));
        Assert.True(named.CanExecute("alpha"));
        Assert.False(named.CanExecute("beta"));

        gate.Refresh(State(OperationKind.Backup, QueuePhase.Running));

        Assert.False(named.CanExecute("alpha"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-104")]
    public void Every_refresh_raises_CanExecuteChanged_once_on_every_command_also_when_nothing_changed()
    {
        var gate = new CommandGate();
        RelayCommand start = gate.MakeStart(() => { });
        var withParameter = gate.MakeStart<string>(_ => { });
        RelayCommand cancel = gate.MakeCancel(() => { });
        int[] raised = new int[3];
        start.CanExecuteChanged += (_, _) => raised[0]++;
        withParameter.CanExecuteChanged += (_, _) => raised[1]++;
        cancel.CanExecuteChanged += (_, _) => raised[2]++;

        gate.Refresh(State(OperationKind.Backup, QueuePhase.Running));
        Assert.Equal([1, 1, 1], raised);

        gate.Refresh(State(OperationKind.Backup, QueuePhase.Running));
        Assert.Equal([2, 2, 2], raised);

        gate.Refresh(State(null, QueuePhase.Idle));
        Assert.Equal([3, 3, 3], raised);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-104")]
    public void A_command_made_after_a_refresh_reads_the_state_that_refresh_gave()
    {
        var gate = new CommandGate();
        gate.Refresh(State(OperationKind.BulkBackup, QueuePhase.Running));

        Assert.False(gate.MakeStart(() => { }).CanExecute(null));
        Assert.True(gate.MakeCancel(() => { }).CanExecute(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-235")]
    public void An_open_dialog_refuses_every_start_over_an_idle_queue_and_a_running_sweep_and_leaves_cancel_alone(bool sweep)
    {
        var gate = new CommandGate();
        RelayCommand start = gate.MakeStart(() => { });
        var withParameter = gate.MakeStart<string>(_ => { });
        RelayCommand cancel = gate.MakeCancel(() => { });
        gate.Refresh(sweep ? State(OperationKind.StatusSweep, QueuePhase.Running) : State(null, QueuePhase.Idle));
        Assert.True(start.CanExecute(null));

        gate.SetDialogOpen(true);

        Assert.False(start.CanExecute(null));
        Assert.False(withParameter.CanExecute("alpha"));
        Assert.False(gate.CanStart);
        Assert.False(cancel.CanExecute(null));

        gate.SetDialogOpen(false);

        Assert.True(start.CanExecute(null));
        Assert.True(withParameter.CanExecute("alpha"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-235")]
    public void A_change_of_the_open_flag_raises_every_command_and_the_same_value_raises_nothing()
    {
        var gate = new CommandGate();
        RelayCommand start = gate.MakeStart(() => { });
        RelayCommand cancel = gate.MakeCancel(() => { });
        var window = gate.MakeWindowAction<string>(_ => { });
        int[] raised = new int[3];
        start.CanExecuteChanged += (_, _) => raised[0]++;
        cancel.CanExecuteChanged += (_, _) => raised[1]++;
        window.CanExecuteChanged += (_, _) => raised[2]++;

        gate.SetDialogOpen(true);
        Assert.Equal([1, 1, 1], raised);

        gate.SetDialogOpen(true);
        Assert.Equal([1, 1, 1], raised);

        gate.SetDialogOpen(false);
        Assert.Equal([2, 2, 2], raised);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-144")]
    public void The_placeholder_WPF_gives_a_menu_whose_row_is_gone_disables_the_command_and_throws_nothing()
    {
        var gate = new CommandGate();
        object disconnected = System.Windows.Data.BindingOperations.DisconnectedSource;
        int runs = 0;

        Assert.False(gate.MakeStart<string>(_ => runs++).CanExecute(disconnected));
        Assert.False(gate.MakeWindowAction<string>(_ => runs++).CanExecute(disconnected));
        gate.MakeStart<string>(_ => runs++).Execute(disconnected);
        Assert.Equal(0, runs);
    }
}
