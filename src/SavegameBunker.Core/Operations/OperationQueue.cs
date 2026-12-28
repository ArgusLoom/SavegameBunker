using System.Diagnostics.CodeAnalysis;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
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
///
/// A user operation that arrives while the background <see cref="OperationKind.StatusSweep"/> runs
/// pre-empts it: the sweep is cancelled cooperatively, the user operation starts once the sweep body has
/// returned, and the sweep request is started again when the user operation ends. The queue keeps the
/// waiting user request and the sweep request in two fields, never in a list: there is no FIFO.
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
    private TaskCompletionSource _userWorkEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IOperationObserver? _observer;
    private OperationState _current = new(0, null, null, QueuePhase.Idle, null, false, null);
    private Slot? _running;
    private Slot? _pendingUser;
    private OperationRequest? _sweepToRerun;
    private long _lastId;
    private bool _everStarted;
    private bool _delivering;

    /// <summary>Creates an idle queue; <paramref name="timeProvider"/> stamps <see cref="OperationState.StartedAtUtc"/>.</summary>
    public OperationQueue(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _clock = timeProvider;
        _drained.SetResult();
        _userWorkEnded.SetResult();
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
    /// A task that is completed while no operation but the background status sweep runs or waits to start, so
    /// <see cref="TryStart"/> accepts a user operation again. Unlike <see cref="Drained"/> it does not wait for a sweep
    /// that starts again after the operation that pre-empted it, and the observer may not have been told of the end yet.
    /// </summary>
    public Task UserWorkEnded
    {
        get
        {
            lock (_gate)
            {
                return _userWorkEnded.Task;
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
    /// Starts <paramref name="request"/> when the queue is idle, and returns Busy otherwise. A busy queue
    /// never remembers the request: commands are disabled while an operation runs, so there is nothing to
    /// queue (E1). The one exception is a user operation that arrives during a status sweep: it is accepted,
    /// the sweep is cancelled, and the operation starts as soon as the sweep body has returned.
    /// </summary>
    /// <remarks>
    /// A status sweep that gets Busy is dropped, not remembered; only a sweep that a user operation pre-empted
    /// is started again. The queue never throws for an operation's failure; a body that throws is reported to
    /// the observer.
    /// </remarks>
    public StartResult TryStart(OperationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Slot slot;
        Slot? preempted = null;
        lock (_gate)
        {
            if (_running is null)
            {
                slot = NewSlot(request);
                Run(slot);
            }
            else if (_running.Request.Kind == OperationKind.StatusSweep
                && request.Kind != OperationKind.StatusSweep
                && _pendingUser is null)
            {
                slot = NewSlot(request);
                _pendingUser = slot;
                _sweepToRerun = _running.Request;
                preempted = _running;
                if (!_current.CancelRequested)
                {
                    Publish(_current with { CancelRequested = true });
                }
            }
            else
            {
                return StartResult.Busy();
            }
        }

        if (preempted is null)
        {
            Launch(slot);
        }
        else
        {
            preempted.Cancel();
        }

        Deliver();
        return StartResult.Started(slot.Id);
    }

    /// <summary>
    /// Asks the running operation to stop: <see cref="OperationState.CancelRequested"/> becomes true in one new
    /// state and the body's token is cancelled. Asking again, or while idle, changes nothing. In the
    /// <see cref="QueuePhase.Finishing"/> phase the request is recorded but the token stays live, because the
    /// body is past the point where stopping is safe (a restore swapping the save folder). A user operation that still waits for a
    /// pre-empted sweep to stop is what the caller means, so it is cancelled too: its body starts with a cancelled token.
    /// </summary>
    public void CancelCurrent()
    {
        lock (_gate)
        {
            _pendingUser?.Cancel();
            if (_running is not { } running || _current.CancelRequested)
            {
                return;
            }

            Publish(_current with { CancelRequested = true });

            // Decided and signalled in the critical section EnterFinishing also takes, so a body that enters
            // Finishing right after this check cannot have its token cancelled. Slot.Cancel runs no callback
            // inline (CancelAsync), and _gate before the slot lock is the order Complete already uses.
            if (_current.Phase != QueuePhase.Finishing)
            {
                running.Cancel();
            }
        }

        Deliver();
    }

    // Under the lock: numbers an accepted operation; it holds no slot until Run.
    private Slot NewSlot(OperationRequest request)
    {
        if (request.Kind != OperationKind.StatusSweep && _userWorkEnded.Task.IsCompleted)
        {
            _userWorkEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        var id = new OperationId(++_lastId);
        return new Slot(id, request, new OperationContext(this, id));
    }

    // Under the lock: makes the slot the running operation, so only one operation exists at a time.
    private void Run(Slot slot)
    {
        _running = slot;
        _everStarted = true;
        if (_drained.Task.IsCompleted)
        {
            _drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        // The token is cancelled already when the cancel came while the operation waited for a sweep.
        Publish(new OperationState(0, slot.Id, slot.Request.Kind, QueuePhase.Running, null, slot.Token.IsCancellationRequested, _clock.GetUtcNow()));
    }

    private void Launch(Slot slot) => _ = Task.Run(() => RunAsync(slot));

    // Never throws: a body's exception is turned into a notification, and Deliver swallows the observer's.
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Any exception from an operation body must reach the observer, not escape a pool thread.")]
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "A slot is disposed by Complete when its operation ends; the one it returns is launched and disposed in turn.")]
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

        Slot? next = Complete(slot, fault);
        if (next is not null)
        {
            Launch(next);
        }

        Deliver();
    }

    // Ends the operation and returns the one that takes its place without the queue going idle in between:
    // the user operation a sweep made way for, or the sweep once that user operation is done.
    private Slot? Complete(Slot slot, Exception? fault)
    {
        lock (_gate)
        {
            if (fault is not null)
            {
                _outbox.Enqueue(observer => observer.OperationFaulted(slot.Id, fault));
            }

            _running = null;
            slot.Dispose();
            Slot? next = null;
            if (_pendingUser is not null)
            {
                next = _pendingUser;
                _pendingUser = null;
            }
            else if (_sweepToRerun is not null)
            {
                next = NewSlot(_sweepToRerun);
                _sweepToRerun = null;
            }

            if (next is null)
            {
                Publish(new OperationState(0, null, null, QueuePhase.Idle, null, false, null));
            }
            else
            {
                Run(next);
            }

            // After the new state is in place, so a waiter never reads the operation that has ended.
            if (next is null || next.Request.Kind == OperationKind.StatusSweep)
            {
                _userWorkEnded.TrySetResult();
            }

            return next;
        }
    }

    // The members OperationContext offers a body. Each acts only while the context's operation is the
    // running one, so a body that outlives its operation cannot change the state of a later one.
    internal void ChangeState(OperationId id, Func<OperationState, OperationState> change)
    {
        lock (_gate)
        {
            if (_current.Id != id)
            {
                return;
            }

            OperationState changed = change(_current);
            if (changed == _current)
            {
                return;
            }

            Publish(changed);
        }

        Deliver();
    }

    // The inverse of EnterFinishing, for an operation that has more than one final step (a bulk restore). In the same critical
    // section as CancelCurrent, so a cancel recorded while Finishing is either seen here and signalled now, or arrives later and
    // finds the phase Running: none is lost and none is signalled twice.
    internal void LeaveFinishing(OperationId id)
    {
        lock (_gate)
        {
            if (_current.Id != id || _current.Phase != QueuePhase.Finishing || _running is not { } running)
            {
                return;
            }

            bool cancelRequested = _current.CancelRequested;
            Publish(_current with { Phase = QueuePhase.Running });

            // Slot.Cancel runs no callback inline (CancelAsync), so it is safe under the lock, as in CancelCurrent.
            if (cancelRequested)
            {
                running.Cancel();
            }
        }

        Deliver();
    }

    internal void ReportGameCompleted(OperationId id, GameId game, GameOutcome outcome)
    {
        lock (_gate)
        {
            if (_current.Id != id)
            {
                return;
            }

            _outbox.Enqueue(observer => observer.GameCompleted(id, game, outcome));
        }

        Deliver();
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

        // CancelAsync signals the token before it returns but runs the body's callbacks on the thread pool, so a
        // callback never runs under this lock or on the caller's thread, and a callback that throws cannot escape
        // into TryStart or CancelCurrent and skip Deliver. Its exception is observed and dropped: it belongs to
        // the body, whose own task reports how the operation ended.
        public void Cancel()
        {
            Task callbacks;
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                callbacks = _source.CancelAsync();
            }

            _ = callbacks.ContinueWith(
                static finished => _ = finished.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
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
