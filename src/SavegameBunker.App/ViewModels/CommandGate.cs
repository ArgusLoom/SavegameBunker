using CommunityToolkit.Mvvm.Input;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The only place a command of the App is made, and the one reader of the queue phase (APP-01).
/// Whether a command may start comes from <see cref="CanStart"/> and <see cref="CanCancel"/> alone, and
/// <see cref="Refresh"/> is the one raise point, so a state change cannot leave a menu item enabled
/// during a run (the failure class of v1, wiki: ui-busy-gating).
/// </summary>
/// <remarks>
/// A start is allowed while the queue is idle and while a status sweep that nobody cancelled runs,
/// because the queue pre-empts a sweep (PA-13); without that the first sweep would lock every button
/// (APP-11). A dialog that is open adds one more reason to refuse, added where the dialog lives
/// (O-01); nothing else enables a start. <see cref="Refresh"/> runs on the UI thread, from the bridge.
/// </remarks>
internal sealed class CommandGate
{
    private readonly List<IRelayCommand> _commands = [];
    private readonly List<IRelayCommand> _starts = [];
    private OperationState? _state;
    private bool _dialogOpen;

    /// <summary>True when a command that starts an operation may run in the state last given to <see cref="Refresh"/>.</summary>
    public bool CanStart => !_dialogOpen && CanStartIn(_state);

    /// <summary>
    /// Every command made by <c>MakeStart</c>: the ones that start an operation. A test walks this list to prove that each of them is
    /// refused while a bulk run goes on, so a command added later is covered without a line in the test.
    /// </summary>
    internal IReadOnlyList<IRelayCommand> StartCommands => _starts;

    /// <summary>True while a dialog of the one dialog host is open; set by the host, on the UI thread, with <see cref="SetDialogOpen"/>.</summary>
    public bool IsDialogOpen => _dialogOpen;

    /// <summary>True when the running operation may be cancelled in the state last given to <see cref="Refresh"/>.</summary>
    public bool CanCancel => CanCancelIn(_state);

    /// <summary>The start rule for <paramref name="state"/>; null is the initial idle queue.</summary>
    public static bool CanStartIn(OperationState? state) =>
        state is null
        || state.Phase == QueuePhase.Idle
        || (state.Kind == OperationKind.StatusSweep && state.Phase == QueuePhase.Running && !state.CancelRequested);

    /// <summary>
    /// The cancel rule for <paramref name="state"/>: a user operation that is running or waiting for an
    /// answer and has not been asked to stop. A sweep stops by itself when a start pre-empts it, and a
    /// restore past its point of no return only finishes.
    /// </summary>
    public static bool CanCancelIn(OperationState? state) =>
        state is { Kind: not null and not OperationKind.StatusSweep, CancelRequested: false }
        && state.Phase is QueuePhase.Running or QueuePhase.AwaitingConfirmation;

    /// <summary>Makes a command that starts an operation; it runs when <see cref="CanStart"/> and <paramref name="extra"/> hold.</summary>
    public RelayCommand MakeStart(Action execute, Func<bool>? extra = null)
    {
        var command = new RelayCommand(execute, () => CanStart && (extra?.Invoke() ?? true));
        _commands.Add(command);
        _starts.Add(command);
        return command;
    }

    /// <summary>
    /// Makes a command with a parameter that starts an operation. A parameter of another type disables it: an open menu whose
    /// row left the list passes a placeholder of WPF, and a typed relay command would throw on it.
    /// </summary>
    public RelayCommand<object> MakeStart<T>(Action<T?> execute, Func<T?, bool>? extra = null)
        where T : class =>
        Make(execute, parameter => CanStart && (extra?.Invoke(parameter) ?? true), starts: true);

    /// <summary>
    /// Makes a command of the window that starts no operation, such as opening a folder: it stays available while an operation
    /// runs, because it changes nothing the queue protects. It runs when <paramref name="extra"/> holds.
    /// </summary>
    public RelayCommand<object> MakeWindowAction<T>(Action<T?> execute, Func<T?, bool>? extra = null)
        where T : class =>
        Make(execute, parameter => extra?.Invoke(parameter) ?? true);

    private RelayCommand<object> Make<T>(Action<T?> execute, Func<T?, bool> canExecute, bool starts = false)
        where T : class
    {
        var command = new RelayCommand<object>(
            parameter =>
            {
                if (parameter is null or T)
                {
                    execute((T?)parameter);
                }
            },
            parameter => parameter is null or T && canExecute((T?)parameter));
        _commands.Add(command);
        if (starts)
        {
            _starts.Add(command);
        }

        return command;
    }

    /// <summary>
    /// Says that a dialog of the one host is open or closed (O-01). Only the start rule reads it: while a dialog is open no shortcut and
    /// no menu command starts anything, also over an idle queue. Cancel stays available, because the dialog may be about the run.
    /// A change raises <c>CanExecuteChanged</c> on every command, as a queue state does.
    /// </summary>
    public void SetDialogOpen(bool isOpen)
    {
        if (_dialogOpen == isOpen)
        {
            return;
        }

        _dialogOpen = isOpen;
        RaiseAll();
    }

    /// <summary>Makes the command that cancels the running operation; it runs when <see cref="CanCancel"/> holds.</summary>
    public RelayCommand MakeCancel(Action execute)
    {
        var command = new RelayCommand(execute, () => CanCancel);
        _commands.Add(command);
        return command;
    }

    /// <summary>
    /// Takes <paramref name="state"/> as the one the rules read and raises <c>CanExecuteChanged</c> on every
    /// command, also when its result did not change, so no command can miss a state.
    /// </summary>
    public void Refresh(OperationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        RaiseAll();
    }

    private void RaiseAll()
    {
        foreach (IRelayCommand command in _commands)
        {
            command.NotifyCanExecuteChanged();
        }
    }
}
