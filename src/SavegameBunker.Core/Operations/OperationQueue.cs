using System.Diagnostics.CodeAnalysis;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Operations;

/// <summary>
/// The single-slot runner behind every operation (CONT-11, ARCHITECTURE 7.1): at most one operation
/// runs, <see cref="Current"/> is the one source of UI state, and an <see cref="IOperationObserver"/>
/// hears every change in order.
/// </summary>
/// <remarks>
/// Every state change is made under one private lock, which also gives it its
/// <see cref="OperationState.Version"/>, and is appended to an outbox. The observer is never called
/// while that lock is held: a thread that finds no delivery in progress becomes the deliverer and
/// drains the outbox outside the lock, while a thread that finds one running, including a call made
/// from inside the observer, only appends. Calls therefore stay serialised and in Version order
/// without a callback that calls back into the queue being able to deadlock or re-enter itself.
/// The consequence is that <see cref="TryStart"/> may return before the observer has seen the new
/// state; a consumer reads <see cref="Current"/> or waits for the next Version.
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "The name is the domain term of ARCHITECTURE 7.1.")]
public sealed class OperationQueue
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _clock;
    private readonly Queue<Action<IOperationObserver>> _outbox = new();
    private TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IOperationObserver? _observer;
    private OperationState _current = new(0, null, null, QueuePhase.Idle, null, false, null);
    private Slot? _running;
    private long _lastId;
    private bool _everStarted;
    private bool _delivering;

    /// <summary>Creates an idle queue; <paramref name="timeProvider"/> stamps <see cref="OperationState.StartedAtUtc"/>.</summary>
    public OperationQueue(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _clock = timeProvider;
        _drained.SetResult();
    }

    /// <summary>The latest state. It starts as idle with Version 0, which no observer is told about.</summary>
    public OperationState Current => Volatile.Read(ref _current);

    /// <summary>
    /// A task that is completed while the queue is idle and the observer has been told of every change, so
    /// nothing more reaches it once this completes; it is replaced when an operation starts.
    /// </summary>
    public Task Drained
    {
        get
        {
            lock (_gate)
            {
                return _drained.Task;
            }
        }
    }

    /// <summary>
    /// Sets the observer that is told about every state change from now on. It can be set once and only
    /// before the first operation starts, so the observer can never change in the middle of one.
    /// </summary>
    /// <exception cref="InvalidOperationException">An observer is attached already, or an operation has started.</exception>
    public void AttachObserver(IOperationObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_gate)
        {
            if (_observer is not null)
            {
                throw new InvalidOperationException("An observer is attached already.");
            }

            if (_everStarted)
            {
                throw new InvalidOperationException("The observer must be attached before the first operation starts.");
            }

            _observer = observer;
        }
    }

    /// <summary>
    /// Starts <paramref name="request"/> when the queue is idle and returns Busy otherwise. A busy queue
    /// never remembers the request: commands are disabled while an operation runs, so there is nothing to
    /// queue (E1).
    /// </summary>
    /// <remarks>The queue never throws for an operation's failure; a body that throws is reported to the observer.</remarks>
    public StartResult TryStart(OperationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Slot slot;
        lock (_gate)
        {
            if (_running is not null)
            {
                return StartResult.Busy();
            }

            slot = Begin(request);
        }

        Launch(slot);
        Deliver();
        return StartResult.Started(slot.Id);
    }

    /// <summary>
    /// Asks the running operation to stop: <see cref="OperationState.CancelRequested"/> becomes true in one new
    /// state and the body's token is cancelled. Asking again, or while idle, changes nothing.
    /// </summary>
    public void CancelCurrent()
    {
        Slot slot;
        lock (_gate)
        {
            if (_running is not { } running || _current.CancelRequested)
            {
                return;
            }

            slot = running;
            Publish(_current with { CancelRequested = true });
        }

        slot.Cancel();
        Deliver();
    }

    // Under the lock: takes the slot, so only one operation exists at a time.
    private Slot Begin(OperationRequest request)
    {
        var id = new OperationId(++_lastId);

        var slot = new Slot(id, request, new OperationContext(id));
        _running = slot;
        _everStarted = true;
        if (_drained.Task.IsCompleted)
        {
            _drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        Publish(new OperationState(0, id, request.Kind, QueuePhase.Running, null, false, _clock.GetUtcNow()));
        return slot;
    }

    private void Launch(Slot slot) => _ = Task.Run(() => RunAsync(slot));

    // Never throws: a body's exception is turned into a notification, and Deliver swallows the observer's.
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Any exception from an operation body must reach the observer, not escape a pool thread.")]
    private async Task RunAsync(Slot slot)
    {
        Exception? fault = null;
        try
        {
            await slot.Request.Body(slot.Context, slot.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (slot.Token.IsCancellationRequested)
        {
            // A cancelled operation ends quietly: the state change back to idle is the report.
        }
        catch (Exception exception)
        {
            fault = exception;
        }

        Complete(slot, fault);
        Deliver();
    }

    private void Complete(Slot slot, Exception? fault)
    {
        lock (_gate)
        {
            if (fault is not null)
            {
                _outbox.Enqueue(observer => observer.OperationFaulted(slot.Id, fault));
            }

            _running = null;
            slot.Dispose();
            Publish(new OperationState(0, null, null, QueuePhase.Idle, null, false, null));
        }
    }

    // Under the lock: gives the state its Version and appends it to the outbox.
    private void Publish(OperationState state)
    {
        OperationState numbered = state with { Version = _current.Version + 1 };
        Volatile.Write(ref _current, numbered);
        _outbox.Enqueue(observer => observer.StateChanged(numbered));
    }

    // Calls the observer for everything in the outbox, outside the lock, one item at a time. A thread
    // that finds a delivery in progress returns at once: the running deliverer picks its items up.
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "An observer's exception has no caller that could handle it; it must not stop delivery or corrupt the queue.")]
    private void Deliver()
    {
        lock (_gate)
        {
            if (_delivering || _outbox.Count == 0)
            {
                return;
            }

            _delivering = true;
        }

        bool finished = false;
        try
        {
            while (true)
            {
                Action<IOperationObserver> item;
                IOperationObserver? observer;
                lock (_gate)
                {
                    if (_outbox.Count == 0)
                    {
                        _delivering = false;
                        finished = true;

                        // Idle and nothing left to deliver: this is the moment the queue is drained.
                        if (_running is null)
                        {
                            _drained.TrySetResult();
                        }

                        return;
                    }

                    item = _outbox.Dequeue();
                    observer = _observer;
                }

                if (observer is null)
                {
                    continue;
                }

                try
                {
                    item(observer);
                }
                catch (Exception)
                {
                    // See the attribute above.
                }
            }
        }
        finally
        {
            if (!finished)
            {
                lock (_gate)
                {
                    _delivering = false;
                }
            }
        }
    }

    // One running operation and the source that cancels it. Cancel and Dispose exclude each other, so a
    // CancelCurrent that races the end of the operation never meets a disposed source.
    private sealed class Slot : IDisposable
    {
        private readonly Lock _lock = new();
        private readonly CancellationTokenSource _source = new();
        private bool _disposed;

        public Slot(OperationId id, OperationRequest request, OperationContext context)
        {
            Id = id;
            Request = request;
            Context = context;
            Token = _source.Token;
        }

        public OperationId Id { get; }

        public OperationRequest Request { get; }

        public OperationContext Context { get; }

        // Read once, before the source can be disposed; a token stays usable after its source is gone.
        public CancellationToken Token { get; }

        public void Cancel()
        {
            lock (_lock)
            {
                if (!_disposed)
                {
                    _source.Cancel();
                }
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                _disposed = true;
                _source.Dispose();
            }
        }
    }
}
