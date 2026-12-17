using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The only writer of row state: the queue's observer. Every callback makes exactly one
/// <see cref="IUiDispatcher.Post"/>, so the view models change on the UI thread and in the order the queue
/// delivered, which is <see cref="OperationState.Version"/> order (APP-01).
/// </summary>
/// <remarks>
/// The queue swallows an exception an observer throws, so nothing here throws or waits for the UI thread:
/// the engine thread is released the moment the work is posted.
/// </remarks>
internal sealed class QueueBridge : IOperationObserver
{
    private readonly IUiDispatcher _ui;
    private readonly RowListViewModel _rows;
    private readonly CommandGate _gate;
    private readonly Action<string?> _showStatus;

    /// <summary>
    /// Creates the bridge. <paramref name="showStatus"/> receives the shell's status text: the failure of a
    /// game, the fault of an operation, or null for an outcome that needs no words yet.
    /// </summary>
    public QueueBridge(IUiDispatcher ui, RowListViewModel rows, CommandGate gate, Action<string?> showStatus)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(showStatus);
        _ui = ui;
        _rows = rows;
        _gate = gate;
        _showStatus = showStatus;
    }

    /// <inheritdoc />
    public void StateChanged(OperationState state) => _ui.Post(() => _gate.Refresh(state));

    /// <inheritdoc />
    public void GameCompleted(OperationId id, GameId game, GameOutcome outcome) =>
        _ui.Post(() =>
        {
            _rows.Complete(game, outcome);

            // A status check follows every backup and must not wipe the words of the backup's failure.
            if (outcome is not StatusChecked)
            {
                _showStatus(StatusFor(outcome));
            }
        });

    /// <inheritdoc />
    public void OperationFaulted(OperationId id, Exception exception) =>
        _ui.Post(() => _showStatus(Strings.Shell_OperationFaulted));

    private static string? StatusFor(GameOutcome outcome) =>
        outcome is EnsureBackupFailed failed ? Messages.Describe(failed.Error) : null;
}
