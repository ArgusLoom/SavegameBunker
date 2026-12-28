using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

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
    private readonly VerdictBandViewModel _band;
    private readonly Action<string?> _showStatus;
    private readonly Action<Exception>? _fault;
    private readonly FileLog? _log;
    private readonly TimeProvider _clock;
    private readonly object _logSync = new();
    private OperationState? _last;

    /// <summary>
    /// Creates the bridge. <paramref name="band"/> follows the queue state; <paramref name="showStatus"/> receives the shell's status text: the failure of a
    /// game, the fault of an operation, or null for an outcome that needs no words yet.
    /// </summary>
    public QueueBridge(
        IUiDispatcher ui,
        RowListViewModel rows,
        CommandGate gate,
        VerdictBandViewModel band,
        Action<string?> showStatus,
        Action<Exception>? fault = null,
        FileLog? log = null,
        TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(band);
        ArgumentNullException.ThrowIfNull(showStatus);
        _ui = ui;
        _rows = rows;
        _gate = gate;
        _band = band;
        _showStatus = showStatus;
        _fault = fault;
        _log = log;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public void StateChanged(OperationState state)
    {
        LogState(state);
        _ui.Post(() =>
        {
            // The rows first: the commands ask them when the gate tells them to look again.
            _rows.ApplyOperation(state);
            _gate.Refresh(state);
            _band.Apply(state);
        });
    }

    /// <inheritdoc />
    public void GameCompleted(OperationId id, GameId game, GameOutcome outcome)
    {
        LogOutcome(game, outcome);
        _ui.Post(() =>
        {
            _rows.Complete(game, outcome);
            _band.GameCompleted(id, game, outcome);

            // A status check follows every backup and must not wipe the words of the backup's failure.
            if (outcome is not StatusChecked)
            {
                _showStatus(StatusFor(outcome));
            }
        });
    }

    /// <inheritdoc />
    public void OperationFaulted(OperationId id, Exception exception)
    {
        _ui.Post(() => _showStatus(Strings.Shell_OperationFaulted));

        // The fault becomes the report of the shell, with its exception in the log; the status text above stays for a bridge that has none.
        _fault?.Invoke(exception);
    }

    // One line when an operation starts and one when it ends with how long it took; the phases in between are Debug. The check of every
    // game is Debug as a whole, so a quiet run is not a log of sweeps. Only kinds, ids, phases and counts reach the line.
    private void LogState(OperationState state)
    {
        if (_log is null)
        {
            return;
        }

        lock (_logSync)
        {
            OperationState? previous = _last;
            _last = state;
            if (previous is { Id: { } before, Kind: { } beforeKind } && state.Id != before)
            {
                long? ms = previous.StartedAtUtc is { } begun ? (long)(_clock.GetUtcNow() - begun).TotalMilliseconds : null;
                _log.Write(LevelOf(beforeKind), ms is { } took ? $"operation {beforeKind} {before.Value} ended after {took} ms" : $"operation {beforeKind} {before.Value} ended");
            }

            if (state is { Id: { } id, Kind: { } kind })
            {
                if (state.Id != previous?.Id)
                {
                    _log.Write(LevelOf(kind), $"operation {kind} {id.Value} started");
                }

                if (state.Id != previous?.Id || state.Phase != previous.Phase)
                {
                    _log.Write(LogLevel.Debug, $"operation {kind} {id.Value} phase {state.Phase}");
                }
            }
        }
    }

    private static LogLevel LevelOf(OperationKind kind) => kind == OperationKind.StatusSweep ? LogLevel.Debug : LogLevel.Info;

    // The outcome of a game by its type name and, for a failure, its code, its arguments (paths and ids) and the code beneath it.
    private void LogOutcome(GameId game, GameOutcome outcome)
    {
        if (_log is null)
        {
            return;
        }

        string name = outcome.GetType().Name;
        OperationError? error = outcome switch
        {
            EnsureBackupFailed failed => failed.Error,
            RestoreFailed failed => failed.Error,
            RecoveryFailed failed => failed.Error,
            _ => null,
        };
        if (error is not null)
        {
            string arguments = error.Arguments.Count == 0 ? string.Empty : " " + string.Join(' ', error.Arguments);
            string cause = error.Cause is { } below ? $" cause {below}" : string.Empty;
            _log.Write(LogLevel.Error, $"game {game.Value} {name} {error.Code}{arguments}{cause}");
            return;
        }

        _log.Write(
            outcome is StatusChecked ? LogLevel.Debug : outcome is EnsureBackupPartial ? LogLevel.Warning : LogLevel.Info,
            $"game {game.Value} {name}");
    }

    private static string? StatusFor(GameOutcome outcome) =>
        outcome is EnsureBackupFailed failed ? Messages.Describe(failed.Error) : null;
}

/// <summary>
/// The sink an operation's progress goes to: it posts each report to the UI thread and returns, so the engine's thread is
/// never held (wiki: ui-progress-on-the-thread-pool). What the report means is decided there, where the current
/// operation is known, so a late report cannot change anything (APP-12).
/// </summary>
internal sealed class ProgressSink : IProgress<OperationProgress>
{
    private readonly IUiDispatcher _ui;
    private readonly Action<OperationProgress> _apply;

    /// <summary>Creates a sink that runs <paramref name="apply"/> on the UI thread for each report.</summary>
    public ProgressSink(IUiDispatcher ui, Action<OperationProgress> apply)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(apply);
        _ui = ui;
        _apply = apply;
    }

    /// <inheritdoc />
    public void Report(OperationProgress value) => _ui.Post(() => _apply(value));
}
