using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Operations;

/// <summary>
/// The single-slot queue of ARCHITECTURE 7.1 (CONT-11). Every test is deterministic: bodies wait on
/// <see cref="TaskCompletionSource"/> gates and the clock is a <see cref="FakeTimeProvider"/>, so no
/// test sleeps or reads a timer. An observer's contract breaches are collected by
/// <see cref="RecordingObserver"/> and asserted empty, because the queue swallows an observer's exception.
/// </summary>
public sealed class OperationQueueTests
{
    private readonly FakeTimeProvider _clock = new();

    private static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // A body that reports it entered and then waits for the gate or for cancellation.
    private static OperationRequest Blocked(OperationKind kind, TaskCompletionSource entered, TaskCompletionSource release) =>
        new(kind, async (_, ct) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(ct);
        });

    // A body that runs until it is cancelled.
    private static OperationRequest UntilCancelled(OperationKind kind, TaskCompletionSource entered) =>
        new(kind, async (_, ct) =>
        {
            entered.TrySetResult();
            await NewGate().Task.WaitAsync(ct);
        });

    private (OperationQueue Queue, RecordingObserver Observer) NewQueue()
    {
        var queue = new OperationQueue(_clock);
        var observer = new RecordingObserver();
        queue.AttachObserver(observer);
        return (queue, observer);
    }

    [Fact]
    public async Task A_user_operation_while_a_user_operation_runs_gets_Busy_and_the_state_is_unchanged()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();
        StartResult first = queue.TryStart(Blocked(OperationKind.Backup, entered, release));
        await entered.Task;
        OperationState before = queue.Current;

        StartResult second = queue.TryStart(Blocked(OperationKind.Restore, NewGate(), NewGate()));

        Assert.True(first.IsStarted);
        Assert.False(second.IsStarted);
        Assert.Null(second.Id);
        Assert.Equal(before, queue.Current);
        release.SetResult();
        await queue.Drained;
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task Starting_the_same_request_again_while_it_runs_returns_Busy()
    {
        (OperationQueue queue, _) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();
        OperationRequest request = Blocked(OperationKind.Backup, entered, release);
        queue.TryStart(request);
        await entered.Task;

        StartResult again = queue.TryStart(request);

        Assert.False(again.IsStarted);
        release.SetResult();
        await queue.Drained;
    }

    [Fact]
    public async Task A_sweep_while_a_user_operation_runs_gets_Busy_and_is_not_remembered()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();
        queue.TryStart(Blocked(OperationKind.Backup, entered, release));
        await entered.Task;
        int sweepRuns = 0;

        StartResult sweep = queue.TryStart(new OperationRequest(OperationKind.StatusSweep, (_, _) =>
        {
            Interlocked.Increment(ref sweepRuns);
            return Task.CompletedTask;
        }));
        release.SetResult();
        await queue.Drained;

        Assert.False(sweep.IsStarted);
        Assert.Equal(0, Volatile.Read(ref sweepRuns));
        Assert.Equal([OperationKind.Backup, null], observer.States.Select(state => state.Kind));
    }

    [Fact]
    public async Task A_sweep_while_a_sweep_runs_gets_Busy()
    {
        (OperationQueue queue, _) = NewQueue();
        TaskCompletionSource entered = NewGate();
        queue.TryStart(UntilCancelled(OperationKind.StatusSweep, entered));
        await entered.Task;

        StartResult second = queue.TryStart(UntilCancelled(OperationKind.StatusSweep, NewGate()));

        Assert.False(second.IsStarted);
        queue.CancelCurrent();
        await queue.Drained;
    }

    [Fact]
    public async Task A_user_operation_during_a_sweep_cancels_it_waits_for_its_body_and_the_sweep_runs_again_afterwards()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        List<string> log = [];
        void Log(string entry)
        {
            lock (log)
            {
                log.Add(entry);
            }
        }

        TaskCompletionSource sweepEntered = NewGate();
        TaskCompletionSource sweepMayExit = NewGate();
        TaskCompletionSource secondSweepRelease = NewGate();
        TaskCompletionSource secondSweepEntered = NewGate();
        TaskCompletionSource userEntered = NewGate();
        TaskCompletionSource userRelease = NewGate();
        int sweepRuns = 0;
        var sweep = new OperationRequest(OperationKind.StatusSweep, async (_, ct) =>
        {
            if (Interlocked.Increment(ref sweepRuns) == 1)
            {
                Log("sweep-1-start");
                sweepEntered.SetResult();
                try
                {
                    await NewGate().Task.WaitAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    Log("sweep-1-cancelled");
                    await sweepMayExit.Task;
                    Log("sweep-1-end");
                }
            }
            else
            {
                Log("sweep-2-start");
                secondSweepEntered.SetResult();
                await secondSweepRelease.Task;
                Log("sweep-2-end");
            }
        });
        var user = new OperationRequest(OperationKind.Backup, async (_, _) =>
        {
            Log("user-start");
            userEntered.SetResult();
            await userRelease.Task;
            Log("user-end");
        });
        queue.TryStart(sweep);
        await sweepEntered.Task;

        StartResult started = queue.TryStart(user);

        Assert.True(started.IsStarted);
        // TryStart publishes the pre-emption under the queue lock before it returns, so no wait is needed.
        Assert.True(queue.Current.CancelRequested);
        Assert.Equal(OperationKind.StatusSweep, queue.Current.Kind);
        Assert.False(userEntered.Task.IsCompleted, "the user body must wait until the sweep body has returned");
        Assert.False(queue.TryStart(new OperationRequest(OperationKind.Restore, (_, _) => Task.CompletedTask)).IsStarted);
        Assert.False(queue.TryStart(sweep).IsStarted);

        sweepMayExit.SetResult();
        await userEntered.Task;
        Assert.Equal(OperationKind.Backup, queue.Current.Kind);
        Assert.Equal(started.Id, queue.Current.Id);
        Assert.False(queue.Current.CancelRequested);
        userRelease.SetResult();
        await secondSweepEntered.Task;
        Assert.Equal(OperationKind.StatusSweep, queue.Current.Kind);
        Assert.False(queue.Drained.IsCompleted, "a pre-empted sweep that has not run again keeps the queue from draining");
        secondSweepRelease.SetResult();
        await queue.Drained;

        Assert.Equal(
            ["sweep-1-start", "sweep-1-cancelled", "sweep-1-end", "user-start", "user-end", "sweep-2-start", "sweep-2-end"],
            log);
        Assert.Equal(
            [
                (OperationKind.StatusSweep, false),
                (OperationKind.StatusSweep, true),
                (OperationKind.Backup, false),
                (OperationKind.StatusSweep, false),
            ],
            observer.States.Where(state => state.Phase != QueuePhase.Idle).Select(state => (state.Kind!.Value, state.CancelRequested)));
        Assert.Equal(QueuePhase.Idle, observer.States[^1].Phase);
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task CancelCurrent_sets_CancelRequested_once_cancels_the_token_and_a_second_call_adds_no_state()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource tokenSeen = NewGate();
        queue.TryStart(new OperationRequest(OperationKind.Backup, async (_, ct) =>
        {
            entered.SetResult();
            try
            {
                await NewGate().Task.WaitAsync(ct);
            }
            finally
            {
                tokenSeen.SetResult();
            }
        }));
        await entered.Task;

        queue.CancelCurrent();
        queue.CancelCurrent();
        await tokenSeen.Task;
        await queue.Drained;

        Assert.Equal(
            [(QueuePhase.Running, false), (QueuePhase.Running, true), (QueuePhase.Idle, false)],
            observer.States.Select(state => (state.Phase, state.CancelRequested)));
        Assert.Equal([1L, 2L, 3L], observer.States.Select(state => state.Version));
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public void CancelCurrent_while_idle_changes_nothing()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();

        queue.CancelCurrent();

        Assert.Equal(0, queue.Current.Version);
        Assert.Equal(QueuePhase.Idle, queue.Current.Phase);
        Assert.Empty(observer.States);
    }

    [Fact]
    public async Task A_body_cancelled_through_its_token_ends_without_a_fault()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        queue.TryStart(UntilCancelled(OperationKind.Scan, entered));
        await entered.Task;

        queue.CancelCurrent();
        await queue.Drained;

        Assert.DoesNotContain(observer.Events, item => item is FaultedEvent);
        Assert.Equal(QueuePhase.Idle, queue.Current.Phase);
    }

    [Fact]
    public async Task A_body_that_throws_is_reported_as_faulted_and_the_queue_is_idle_and_usable_again()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        var failure = new InvalidOperationException("boom");

        StartResult first = queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => throw failure));
        await queue.Drained;

        Assert.True(first.IsStarted);
        Assert.Collection(
            observer.Events,
            item => Assert.Equal(QueuePhase.Running, Assert.IsType<OperationState>(item).Phase),
            item =>
            {
                FaultedEvent faulted = Assert.IsType<FaultedEvent>(item);
                Assert.Equal(first.Id, faulted.Id);
                Assert.Same(failure, faulted.Exception);
            },
            item => Assert.Equal(QueuePhase.Idle, Assert.IsType<OperationState>(item).Phase));
        Assert.True(queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => Task.CompletedTask)).IsStarted);
        await queue.Drained;
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task A_body_that_throws_an_OperationCanceledException_nobody_asked_for_is_a_fault()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();

        queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => throw new OperationCanceledException()));
        await queue.Drained;

        Assert.Contains(observer.Events, item => item is FaultedEvent);
    }

    [Fact]
    public async Task Of_32_racing_TryStart_calls_exactly_one_starts()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource release = NewGate();
        using var go = new ManualResetEventSlim();
        Task<StartResult>[] attempts =
        [
            .. Enumerable.Range(0, 32).Select(_ => Task.Factory.StartNew(
                () =>
                {
                    go.Wait();
                    return queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => release.Task));
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)),
        ];

        go.Set();
        StartResult[] results = await Task.WhenAll(attempts);
        release.SetResult();
        await queue.Drained;

        Assert.Single(results, result => result.IsStarted);
        Assert.Equal(31, results.Count(result => !result.IsStarted));
        Assert.Equal([1L, 2L], observer.States.Select(state => state.Version));
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task Concurrent_state_changes_reach_the_observer_in_Version_order_and_never_overlap()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        using var stop = new CancellationTokenSource();
        Task[] cancellers =
        [
            .. Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            {
                while (!stop.IsCancellationRequested)
                {
                    queue.CancelCurrent();
                    GC.KeepAlive(queue.Current);
                }
            })),
        ];

        for (int i = 0; i < 100; i++)
        {
            while (!queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => Task.CompletedTask)).IsStarted)
            {
                await Task.Yield();
            }
        }

        await queue.Drained;
        await stop.CancelAsync();
        await Task.WhenAll(cancellers);
        await queue.Drained;

        Assert.Empty(observer.Violations);
        long[] versions = [.. observer.States.Select(state => state.Version)];
        Assert.Equal(Enumerable.Range(1, versions.Length).Select(v => (long)v), versions);
        Assert.Equal(queue.Current, observer.States[^1]);
    }

    [Fact]
    public async Task Observer_calling_back_into_the_queue_is_not_reentered()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        List<(long Delivered, long Current)> read = [];
        List<StartResult> inner = [];
        TaskCompletionSource callbackDone = NewGate();
        observer.OnStateChanged = state =>
        {
            if (state.Phase != QueuePhase.Running || state.CancelRequested)
            {
                return;
            }

            read.Add((state.Version, queue.Current.Version));
            queue.CancelCurrent();
            inner.Add(queue.TryStart(new OperationRequest(OperationKind.Restore, (_, _) => Task.CompletedTask)));
            callbackDone.SetResult();
        };

        // The body outlives the callback, so the TryStart inside the callback meets a busy queue on every run.
        queue.TryStart(new OperationRequest(OperationKind.Backup, async (_, ct) =>
        {
            try
            {
                await NewGate().Task.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                await callbackDone.Task;
            }
        }));
        await queue.Drained;

        Assert.Empty(observer.Violations);
        Assert.Equal([1L, 2L, 3L], observer.States.Select(state => state.Version));
        Assert.Equal(
            [(QueuePhase.Running, false), (QueuePhase.Running, true), (QueuePhase.Idle, false)],
            observer.States.Select(state => (state.Phase, state.CancelRequested)));
        Assert.Single(read);
        Assert.True(read[0].Current >= read[0].Delivered);
        Assert.False(Assert.Single(inner).IsStarted);
    }

    [Fact(Timeout = 20_000)]
    public async Task Observer_is_called_without_the_queue_lock_held()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource observerEntered = NewGate();
        using var releaseObserver = new ManualResetEventSlim();
        observer.OnStateChanged = state =>
        {
            if (state.Version == 1)
            {
                observerEntered.SetResult();
                releaseObserver.Wait();
            }
        };
        TaskCompletionSource bodyEntered = NewGate();
        Task<OperationState> otherThread = Task.Run(async () =>
        {
            await observerEntered.Task;
            OperationState seen = queue.Current;
            queue.CancelCurrent();
            return seen;
        });
        Task<StartResult> starter = Task.Run(() => queue.TryStart(UntilCancelled(OperationKind.Backup, bodyEntered)));

        OperationState readWhileBlocked = await otherThread.WaitAsync(TestContext.Current.CancellationToken);
        releaseObserver.Set();
        await starter;
        await queue.Drained;

        Assert.Equal(1, readWhileBlocked.Version);
        Assert.Equal([1L, 2L, 3L], observer.States.Select(state => state.Version));
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task Drained_is_complete_while_idle_pending_while_running_and_complete_again_at_the_end()
    {
        (OperationQueue queue, _) = NewQueue();
        Assert.True(queue.Drained.IsCompleted);
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();

        queue.TryStart(Blocked(OperationKind.Scan, entered, release));
        await entered.Task;
        Assert.False(queue.Drained.IsCompleted);
        release.SetResult();
        await queue.Drained;

        Assert.True(queue.Drained.IsCompleted);
        Assert.Equal(QueuePhase.Idle, queue.Current.Phase);
    }

    [Fact]
    public async Task UserWorkEnded_waits_for_the_user_operation_and_not_for_the_sweep_that_starts_again()
    {
        (OperationQueue queue, _) = NewQueue();
        Assert.True(queue.UserWorkEnded.IsCompleted);
        TaskCompletionSource sweepEntered = NewGate();
        queue.TryStart(UntilCancelled(OperationKind.StatusSweep, sweepEntered));
        await sweepEntered.Task;
        Assert.True(queue.UserWorkEnded.IsCompleted);
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();

        queue.TryStart(Blocked(OperationKind.Backup, entered, release));

        // Pending from the moment it is accepted, also while the sweep still makes way for it.
        Assert.False(queue.UserWorkEnded.IsCompleted);
        await entered.Task;
        Assert.False(queue.UserWorkEnded.IsCompleted);
        release.SetResult();
        await queue.UserWorkEnded;

        Assert.Equal(OperationKind.StatusSweep, queue.Current.Kind);
        Assert.False(queue.Drained.IsCompleted);
        queue.CancelCurrent();
        await queue.Drained;
    }

    [Fact]
    public async Task StartedAtUtc_is_the_injected_clock_at_the_start_and_cleared_when_idle()
    {
        _clock.SetUtcNow(new DateTimeOffset(2030, 5, 6, 7, 8, 9, TimeSpan.Zero));
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();

        queue.TryStart(Blocked(OperationKind.Scan, entered, release));
        await entered.Task;
        _clock.Advance(TimeSpan.FromMinutes(5));
        DateTimeOffset? started = queue.Current.StartedAtUtc;
        release.SetResult();
        await queue.Drained;

        Assert.Equal(new DateTimeOffset(2030, 5, 6, 7, 8, 9, TimeSpan.Zero), started);
        Assert.Null(observer.States[^1].StartedAtUtc);
    }

    [Fact]
    public async Task The_observer_can_be_attached_once_and_only_before_the_first_operation()
    {
        var queue = new OperationQueue(_clock);
        queue.AttachObserver(new RecordingObserver());

        Assert.Throws<InvalidOperationException>(() => queue.AttachObserver(new RecordingObserver()));

        var other = new OperationQueue(_clock);
        other.TryStart(new OperationRequest(OperationKind.Scan, (_, _) => Task.CompletedTask));
        await other.Drained;
        Assert.Throws<InvalidOperationException>(() => other.AttachObserver(new RecordingObserver()));
        Assert.Throws<ArgumentNullException>(() => other.AttachObserver(null!));
    }

    [Fact]
    public async Task With_no_observer_attached_states_are_still_versioned()
    {
        var queue = new OperationQueue(_clock);

        queue.TryStart(new OperationRequest(OperationKind.Scan, (_, _) => Task.CompletedTask));
        await queue.Drained;

        Assert.Equal(2, queue.Current.Version);
    }

    [Fact]
    public async Task An_observer_that_throws_does_not_stop_delivery_or_the_queue()
    {
        var queue = new OperationQueue(_clock);
        var observer = new RecordingObserver { OnStateChanged = _ => throw new InvalidOperationException("observer bug") };
        queue.AttachObserver(observer);

        StartResult started = queue.TryStart(new OperationRequest(OperationKind.Scan, (_, _) => Task.CompletedTask));
        await queue.Drained;

        Assert.True(started.IsStarted);
        Assert.Equal([1L, 2L], observer.States.Select(state => state.Version));
        Assert.True(queue.TryStart(new OperationRequest(OperationKind.Scan, (_, _) => Task.CompletedTask)).IsStarted);
        await queue.Drained;
    }

    [Fact]
    public void A_null_request_or_clock_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new OperationQueue(null!));
        Assert.Throws<ArgumentNullException>(() => new OperationQueue(_clock).TryStart(null!));
    }

    private static GameId Game(string id) => GameId.Create(id)!;

    [Fact]
    public async Task AwaitConfirmationAsync_shows_AwaitingConfirmation_with_the_game_while_pending_and_returns_the_answer()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource asked = NewGate();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool? received = null;
        GameId game = Game("hades");
        queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, ct) =>
        {
            received = await context.AwaitConfirmationAsync(
                game,
                _ =>
                {
                    asked.SetResult();
                    return new ValueTask<bool>(answer.Task);
                },
                ct);
        }));
        await asked.Task;

        OperationState waiting = queue.Current;
        answer.SetResult(true);
        await queue.Drained;

        Assert.Equal(QueuePhase.AwaitingConfirmation, waiting.Phase);
        Assert.Equal(game, waiting.CurrentGame);
        Assert.True(received);
        Assert.Equal(
            [QueuePhase.Running, QueuePhase.AwaitingConfirmation, QueuePhase.Running, QueuePhase.Idle],
            observer.States.Select(state => state.Phase));
        Assert.Empty(observer.Violations);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-153")]
    public async Task A_question_that_belongs_to_no_game_keeps_the_queue_busy_and_has_no_current_game_while_it_is_open()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource asked = NewGate();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool? received = null;
        queue.TryStart(new OperationRequest(OperationKind.Recovery, async (context, ct) =>
        {
            context.SetCurrentGame(Game("hades"));
            received = await context.AwaitConfirmationAsync<bool>(
                null,
                _ =>
                {
                    asked.SetResult();
                    return new ValueTask<bool>(answer.Task);
                },
                ct);
        }));
        await asked.Task;

        OperationState waiting = queue.Current;
        StartResult meanwhile = queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => Task.CompletedTask));
        answer.SetResult(true);
        await queue.Drained;

        Assert.Equal(QueuePhase.AwaitingConfirmation, waiting.Phase);
        Assert.Null(waiting.CurrentGame);
        Assert.False(meanwhile.IsStarted);
        Assert.True(received);
        Assert.Equal(
            [QueuePhase.Running, QueuePhase.Running, QueuePhase.AwaitingConfirmation, QueuePhase.Running, QueuePhase.Idle],
            observer.States.Select(state => state.Phase));
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task A_relocation_holds_the_slot_like_any_user_operation()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();
        StartResult first = queue.TryStart(Blocked(OperationKind.Relocation, entered, release));
        await entered.Task;

        StartResult second = queue.TryStart(Blocked(OperationKind.Backup, NewGate(), NewGate()));
        StartResult sweep = queue.TryStart(Blocked(OperationKind.StatusSweep, NewGate(), NewGate()));

        Assert.True(first.IsStarted);
        Assert.Equal(OperationKind.Relocation, queue.Current.Kind);
        Assert.False(second.IsStarted);
        Assert.False(sweep.IsStarted);
        release.SetResult();
        await queue.Drained;
        Assert.Empty(observer.Violations);
    }

    [Fact]
    public async Task AwaitConfirmationAsync_returns_to_Running_when_the_callback_throws()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        var failure = new InvalidOperationException("dialog failed");

        queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, ct) =>
        {
            await context.AwaitConfirmationAsync<bool>(Game("hades"), _ => throw failure, ct);
        }));
        await queue.Drained;

        Assert.Equal(
            [QueuePhase.Running, QueuePhase.AwaitingConfirmation, QueuePhase.Running, QueuePhase.Idle],
            observer.States.Select(state => state.Phase));
        Assert.Same(failure, Assert.Single(observer.Events.OfType<FaultedEvent>()).Exception);
    }

    [Fact]
    public async Task EnterFinishing_sets_the_phase_and_a_later_cancel_is_recorded_without_leaving_it()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource finishing = NewGate();
        TaskCompletionSource release = NewGate();
        queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, _) =>
        {
            context.EnterFinishing();
            finishing.SetResult();
            await release.Task;
        }));
        await finishing.Task;

        queue.CancelCurrent();
        OperationState cancelled = queue.Current;
        release.SetResult();
        await queue.Drained;

        Assert.Equal(QueuePhase.Finishing, cancelled.Phase);
        Assert.True(cancelled.CancelRequested);
        Assert.Equal(
            [(QueuePhase.Running, false), (QueuePhase.Finishing, false), (QueuePhase.Finishing, true), (QueuePhase.Idle, false)],
            observer.States.Select(state => (state.Phase, state.CancelRequested)));
    }

    [Fact]
    public async Task A_cancel_after_EnterFinishing_leaves_the_body_token_uncancelled()
    {
        (OperationQueue queue, _) = NewQueue();
        TaskCompletionSource finishing = NewGate();
        TaskCompletionSource release = NewGate();
        CancellationToken bodyToken = default;
        queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, token) =>
        {
            bodyToken = token;
            context.EnterFinishing();
            finishing.SetResult();
            await release.Task;
        }));
        await finishing.Task;

        queue.CancelCurrent();
        bool cancelledWhileFinishing = bodyToken.IsCancellationRequested;
        release.SetResult();
        await queue.Drained;

        Assert.False(cancelledWhileFinishing);
    }

    [Fact]
    public async Task LeaveFinishing_returns_to_Running_and_a_cancel_made_in_Finishing_now_reaches_the_token()
    {
        // A bulk restore leaves the final step after each game; a cancel asked for during the swap must not be lost for the next game.
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource finishing = NewGate();
        TaskCompletionSource left = NewGate();
        TaskCompletionSource<bool> tokenCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.TryStart(new OperationRequest(OperationKind.BulkRestore, async (context, token) =>
        {
            context.EnterFinishing();
            finishing.SetResult();
            await left.Task;
            context.LeaveFinishing();
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
            try
            {
                await Task.Delay(Timeout.Infinite, CancellationTokenSource.CreateLinkedTokenSource(token, timeout.Token).Token);
            }
            catch (OperationCanceledException)
            {
                tokenCancelled.SetResult(token.IsCancellationRequested);
            }
        }));
        await finishing.Task;
        queue.CancelCurrent();
        Assert.Equal(QueuePhase.Finishing, queue.Current.Phase);

        left.SetResult();

        Assert.True(await tokenCancelled.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        await queue.Drained;
        Assert.Contains(observer.States, state => state.Phase == QueuePhase.Running && state.CancelRequested);
    }

    [Fact]
    public async Task LeaveFinishing_outside_Finishing_changes_nothing()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        queue.TryStart(new OperationRequest(OperationKind.BulkRestore, (context, _) =>
        {
            context.LeaveFinishing();
            return Task.CompletedTask;
        }));
        await queue.Drained;

        Assert.Equal([QueuePhase.Running, QueuePhase.Idle], observer.States.Select(state => state.Phase));
    }

    [Fact]
    public async Task A_cancel_racing_EnterFinishing_cancels_the_token_only_when_it_was_recorded_before_Finishing()
    {
        // The phase check and the token signal must sit in one critical section with EnterFinishing:
        // a cancel recorded while Running cancels the token, one recorded in Finishing never does.
        for (int round = 0; round < 300; round++)
        {
            (OperationQueue queue, RecordingObserver observer) = NewQueue();
            TaskCompletionSource entered = NewGate();
            TaskCompletionSource go = NewGate();
            TaskCompletionSource cancelReturned = NewGate();
            TaskCompletionSource<bool> cancelledAtEnd = new(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.TryStart(new OperationRequest(OperationKind.Restore, async (context, token) =>
            {
                entered.SetResult();
                await go.Task;
                context.EnterFinishing();
                await cancelReturned.Task;
                cancelledAtEnd.SetResult(token.IsCancellationRequested);
            }));
            await entered.Task;

            Task cancel = Task.Run(queue.CancelCurrent, TestContext.Current.CancellationToken);
            go.SetResult();
            await cancel;
            cancelReturned.SetResult();
            bool cancelled = await cancelledAtEnd.Task;
            await queue.Drained;

            OperationState recorded = observer.States.First(state => state.CancelRequested);
            Assert.Equal(recorded.Phase != QueuePhase.Finishing, cancelled);
        }
    }

    [Fact]
    public async Task A_throwing_cancel_callback_neither_escapes_CancelCurrent_nor_hides_the_cancel_state()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource cancelled = NewGate();
        queue.TryStart(new OperationRequest(OperationKind.Backup, async (_, token) =>
        {
            using CancellationTokenRegistration throwing = token.Register(() => throw new InvalidOperationException("callback"));
            using CancellationTokenRegistration signal = token.Register(cancelled.SetResult);
            entered.SetResult();
            await cancelled.Task;
        }));
        await entered.Task;

        Exception? escaped = Record.Exception(queue.CancelCurrent);
        await queue.Drained;

        Assert.Null(escaped);
        Assert.Contains(observer.States, state => state.CancelRequested);
    }

    [Fact]
    public async Task A_cancel_callback_runs_after_CancelCurrent_returns_and_not_inside_it()
    {
        // The callback blocks until the test signals that CancelCurrent has returned. Run inside
        // CancelCurrent, it could never see that signal and would report false after the timeout.
        (OperationQueue queue, _) = NewQueue();
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource returned = NewGate();
        TaskCompletionSource<bool> sawReturn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.TryStart(new OperationRequest(OperationKind.Backup, async (_, token) =>
        {
            using CancellationTokenRegistration registration =
                token.Register(() => sawReturn.SetResult(returned.Task.Wait(TimeSpan.FromSeconds(20))));
            entered.SetResult();
            await sawReturn.Task;
        }));
        await entered.Task;

        queue.CancelCurrent();
        returned.SetResult();
        bool callbackSawReturn = await sawReturn.Task;
        await queue.Drained;

        Assert.True(callbackSawReturn);
    }

    [Fact]
    public async Task SetCurrentGame_changes_the_state_once_per_change_and_idle_clears_it()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        GameId first = Game("hades");
        GameId second = Game("celeste");

        queue.TryStart(new OperationRequest(OperationKind.BulkBackup, (context, _) =>
        {
            context.SetCurrentGame(first);
            context.SetCurrentGame(first);
            context.SetCurrentGame(second);
            context.SetCurrentGame(null);
            return Task.CompletedTask;
        }));
        await queue.Drained;

        Assert.Equal([null, first, second, null, null], observer.States.Select(state => state.CurrentGame));
        Assert.Equal(QueuePhase.Idle, observer.States[^1].Phase);
    }

    [Fact]
    public async Task ReportGameCompleted_reaches_the_observer_per_game_in_report_order_with_the_operations_id()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        GameId first = Game("hades");
        GameId second = Game("celeste");
        GameOutcome backedUp = EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing);
        GameOutcome declined = RestoreOutcome.Declined();

        StartResult started = queue.TryStart(new OperationRequest(OperationKind.BulkRestore, (context, _) =>
        {
            context.ReportGameCompleted(first, backedUp);
            context.ReportGameCompleted(second, declined);
            return Task.CompletedTask;
        }));
        await queue.Drained;

        GameCompletedEvent[] completed = [.. observer.Events.OfType<GameCompletedEvent>()];
        Assert.Equal([first, second], completed.Select(item => item.Game));
        Assert.Same(backedUp, completed[0].Outcome);
        Assert.Same(declined, completed[1].Outcome);
        Assert.All(completed, item => Assert.Equal(started.Id, item.Id));
        Assert.True(observer.Events.ToList().IndexOf(completed[1]) < observer.Events.ToList().IndexOf(observer.States[^1]));
    }

    [Fact]
    public async Task A_context_whose_operation_has_ended_changes_nothing()
    {
        (OperationQueue queue, RecordingObserver observer) = NewQueue();
        OperationContext? stale = null;
        queue.TryStart(new OperationRequest(OperationKind.Scan, (context, _) =>
        {
            stale = context;
            return Task.CompletedTask;
        }));
        await queue.Drained;
        TaskCompletionSource entered = NewGate();
        TaskCompletionSource release = NewGate();
        queue.TryStart(Blocked(OperationKind.Backup, entered, release));
        await entered.Task;
        OperationState before = queue.Current;

        stale!.SetCurrentGame(Game("hades"));
        stale.EnterFinishing();
        stale.ReportGameCompleted(Game("hades"), RestoreOutcome.Declined());
        release.SetResult();
        await queue.Drained;

        Assert.Equal(before, observer.States.Single(state => state.Version == before.Version));
        Assert.Empty(observer.Events.OfType<GameCompletedEvent>());
        Assert.DoesNotContain(observer.States, state => state.CurrentGame is not null || state.Phase == QueuePhase.Finishing);
    }

    [Fact]
    public async Task The_context_rejects_a_missing_argument()
    {
        (OperationQueue queue, _) = NewQueue();
        OperationContext? captured = null;
        queue.TryStart(new OperationRequest(OperationKind.Scan, (context, _) =>
        {
            captured = context;
            return Task.CompletedTask;
        }));
        await queue.Drained;

        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await captured!.AwaitConfirmationAsync<bool>(Game("hades"), null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>(() => captured!.ReportGameCompleted(null!, RestoreOutcome.Declined()));
        Assert.Throws<ArgumentNullException>(() => captured!.ReportGameCompleted(Game("hades"), null!));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task A_cancel_while_the_sweep_still_stops_reaches_the_operation_that_waits_for_it()
    {
        (OperationQueue queue, RecordingObserver _) = NewQueue();
        TaskCompletionSource sweepEntered = NewGate();
        TaskCompletionSource sweepMayExit = NewGate();
        queue.TryStart(new OperationRequest(OperationKind.StatusSweep, async (_, _) =>
        {
            sweepEntered.TrySetResult();
            await sweepMayExit.Task;
        }));
        await sweepEntered.Task;
        bool? cancelled = null;
        bool? requested = null;
        StartResult start = queue.TryStart(new OperationRequest(OperationKind.Relocation, (_, token) =>
        {
            cancelled = token.IsCancellationRequested;
            requested = queue.Current.CancelRequested;
            return Task.CompletedTask;
        }));
        Assert.True(start.IsStarted);

        queue.CancelCurrent();
        sweepMayExit.SetResult();
        await queue.Drained;

        Assert.True(cancelled);
        Assert.True(requested);
    }
}
