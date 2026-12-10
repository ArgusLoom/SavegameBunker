using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Tests.Operations;

/// <summary>A game the observer was told had finished.</summary>
internal sealed record GameCompletedEvent(OperationId Id, GameId Game, GameOutcome Outcome);

/// <summary>A body exception the observer was told about.</summary>
internal sealed record FaultedEvent(OperationId Id, Exception Exception);

/// <summary>
/// An <see cref="IOperationObserver"/> that records what it hears, in order, and records (instead of
/// throwing, because the queue swallows an observer's exception) every breach of the contract: a call
/// while another call is still running, or a Version that does not grow.
/// </summary>
internal sealed class RecordingObserver : IOperationObserver
{
    private readonly Lock _gate = new();
    private readonly List<object> _events = [];
    private readonly List<string> _violations = [];
    private readonly List<(int Count, TaskCompletionSource Source)> _waiters = [];
    private int _inside;
    private long _lastVersion = -1;

    /// <summary>Runs inside every <see cref="StateChanged"/> call, after it is recorded; tests use it to call back into the queue.</summary>
    public Action<OperationState>? OnStateChanged { get; set; }

    /// <summary>Every state, game completion and fault, in the order they were delivered.</summary>
    public IReadOnlyList<object> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    /// <summary>The states in delivery order.</summary>
    public IReadOnlyList<OperationState> States => [.. Events.OfType<OperationState>()];

    /// <summary>The contract breaches seen so far; empty when the queue behaved.</summary>
    public IReadOnlyList<string> Violations
    {
        get
        {
            lock (_gate)
            {
                return [.. _violations];
            }
        }
    }

    /// <summary>Completes once at least <paramref name="count"/> states were delivered.</summary>
    public Task WhenStatesAsync(int count)
    {
        lock (_gate)
        {
            if (_events.OfType<OperationState>().Count() >= count)
            {
                return Task.CompletedTask;
            }

            var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiters.Add((count, source));
            return source.Task;
        }
    }

    public void StateChanged(OperationState state)
    {
        if (Interlocked.Increment(ref _inside) != 1)
        {
            AddViolation($"StateChanged for version {state.Version} was entered while another call was running");
        }

        try
        {
            List<TaskCompletionSource> ready = [];
            lock (_gate)
            {
                if (state.Version <= _lastVersion)
                {
                    _violations.Add($"Version {state.Version} arrived after version {_lastVersion}");
                }

                _lastVersion = state.Version;
                _events.Add(state);
                int seen = _events.OfType<OperationState>().Count();
                foreach ((int count, TaskCompletionSource source) in _waiters.Where(w => seen >= w.Count).ToList())
                {
                    ready.Add(source);
                    _waiters.Remove((count, source));
                }
            }

            foreach (TaskCompletionSource source in ready)
            {
                source.TrySetResult();
            }

            OnStateChanged?.Invoke(state);
        }
        finally
        {
            Interlocked.Decrement(ref _inside);
        }
    }

    public void GameCompleted(OperationId id, GameId game, GameOutcome outcome)
    {
        EnterAndRecord(new GameCompletedEvent(id, game, outcome));
    }

    public void OperationFaulted(OperationId id, Exception exception)
    {
        EnterAndRecord(new FaultedEvent(id, exception));
    }

    private void EnterAndRecord(object item)
    {
        if (Interlocked.Increment(ref _inside) != 1)
        {
            AddViolation($"{item.GetType().Name} was entered while another call was running");
        }

        try
        {
            lock (_gate)
            {
                _events.Add(item);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _inside);
        }
    }

    private void AddViolation(string message)
    {
        lock (_gate)
        {
            _violations.Add(message);
        }
    }
}
