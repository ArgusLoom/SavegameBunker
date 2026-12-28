using System.Globalization;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-06: what closing the window does while the queue is in each state. The decision is one pure function, tested over every kind and
/// phase; the flow around it (the question, the cancel, the bounded wait that never ends a final step) is tested over the shell with
/// operations that the test holds and releases. No test sleeps: every wait is a task, a signal or a fake clock.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class CloseFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly OperationKind[] AskKinds =
        [OperationKind.Backup, OperationKind.BulkBackup, OperationKind.Restore, OperationKind.BulkRestore, OperationKind.Relocation];

    private static readonly CloseFacts Facts = new("Alpha Quest", new DateTime(2026, 11, 25, 9, 0, 0, DateTimeKind.Unspecified), 2, 3, 1, "E:/SaveBackups", "F:/GameBackups");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static OperationState State(OperationKind? kind, QueuePhase phase, bool cancelRequested = false) =>
        new(1, kind is null ? null : new OperationId(1), kind, phase, null, cancelRequested, null);

    public static TheoryData<OperationKind, QueuePhase> EveryPair()
    {
        TheoryData<OperationKind, QueuePhase> data = [];
        foreach (OperationKind kind in Enum.GetValues<OperationKind>())
        {
            foreach (QueuePhase phase in new[] { QueuePhase.Running, QueuePhase.AwaitingConfirmation, QueuePhase.Finishing })
            {
                data.Add(kind, phase);
            }
        }

        return data;
    }

    // The table of the spec (UI-SPEC section 9, PA-23), written out once more and separately from the code that decides.
    private static Type Expected(OperationKind kind, QueuePhase phase) => (kind, phase) switch
    {
        (OperationKind.StatusSweep or OperationKind.Scan, _) => typeof(CloseNow),
        (_, QueuePhase.AwaitingConfirmation) => typeof(CancelQuestionThenClose),
        (OperationKind.Recovery, _) => typeof(Refuse),
        (_, QueuePhase.Finishing) => typeof(Refuse),
        (OperationKind.CatalogWrite or OperationKind.Delete, QueuePhase.Running) => typeof(WaitThenClose),
        _ => typeof(Ask),
    };

    [Theory]
    [MemberData(nameof(EveryPair))]
    [Trait("Behavior", "BHV-UI-180")]
    [Trait("Behavior", "BHV-UI-287")]
    public void Every_kind_and_phase_has_exactly_one_answer_and_it_is_the_one_of_the_spec(OperationKind kind, QueuePhase phase)
    {
        CloseDecision decision = CloseFlow.Decide(State(kind, phase), Facts);

        Assert.IsType(Expected(kind, phase), decision);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public void An_idle_queue_closes_at_once_and_a_cancel_already_asked_for_is_waited_for_without_a_second_question()
    {
        Assert.IsType<CloseNow>(CloseFlow.Decide(State(null, QueuePhase.Idle), Facts));
        foreach (OperationKind kind in AskKinds)
        {
            Assert.IsType<WaitThenClose>(CloseFlow.Decide(State(kind, QueuePhase.Running, cancelRequested: true), Facts));
        }

        Assert.IsType<Refuse>(CloseFlow.Decide(State(OperationKind.Recovery, QueuePhase.Running, cancelRequested: true), Facts));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public void The_question_of_each_kind_has_the_title_and_body_of_the_spec_and_Keep_waiting_as_its_default()
    {
        DialogRequest Ask(OperationKind kind, CloseFacts? facts = null) => Assert.IsType<Ask>(CloseFlow.Decide(State(kind, QueuePhase.Running), facts ?? Facts)).Request;
        string date = RelativeTimeFormat.Absolute(Facts.ArchiveTakenAt!.Value, CultureInfo.CurrentCulture);

        DialogRequest backup = Ask(OperationKind.Backup);
        Assert.Equal(Strings.Close_Backup_Title, backup.Title);
        Assert.Equal([Fmt(Strings.Close_Backup_Body, "Alpha Quest")], backup.Body);
        Assert.Equal(
            [CloseFlow.CancelAndCloseId, CloseFlow.KeepWaitingId],
            backup.Buttons.Select(button => button.Id));
        Assert.Equal([Strings.Close_CancelAndClose, Strings.Close_KeepWaiting], backup.Buttons.Select(button => button.Text));
        Assert.Equal(CloseFlow.KeepWaitingId, backup.DefaultId);
        Assert.Equal(CloseFlow.KeepWaitingId, backup.DismissId);

        // A run of several games counts, and the finished ones are kept in the singular or the plural, or not named when none finished.
        Assert.Equal([Fmt(Strings.Close_BulkBackup_Body_One, "Alpha Quest", 2, 3)], Ask(OperationKind.BulkBackup).Body);
        Assert.Equal([Fmt(Strings.Close_BulkBackup_Body_Many, "Alpha Quest", 3, 4)], Ask(OperationKind.BulkBackup, Facts with { Place = 3, Total = 4, Finished = 2 }).Body);
        Assert.Equal([Fmt(Strings.Close_BulkBackup_Body, "Alpha Quest", 1, 3)], Ask(OperationKind.BulkBackup, Facts with { Place = 1, Finished = 0 }).Body);

        DialogRequest restore = Ask(OperationKind.Restore);
        Assert.Equal(Strings.Close_Restore_Title, restore.Title);
        Assert.Equal([Fmt(Strings.Close_Restore_Body, "Alpha Quest", date)], restore.Body);
        Assert.Equal([Fmt(Strings.Close_BulkRestore_Body, "Alpha Quest", 2, 3, date)], Ask(OperationKind.BulkRestore).Body);

        DialogRequest copy = Ask(OperationKind.Relocation);
        Assert.Equal(Strings.Close_Relocation_Title, copy.Title);
        Assert.Equal([Fmt(Strings.Close_Relocation_Body, "F:/GameBackups", "E:/SaveBackups")], copy.Body);
        Assert.Equal([Strings.Close_Relocation_BodyNoFolders], Ask(OperationKind.Relocation, Facts with { RelocationFrom = null, RelocationTo = null }).Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-181")]
    public void The_final_step_and_the_recovery_refuse_with_one_button_and_never_offer_a_cancel()
    {
        DialogRequest Refused(OperationKind kind, QueuePhase phase, CloseFacts? facts = null) =>
            Assert.IsType<Refuse>(CloseFlow.Decide(State(kind, phase), facts ?? Facts)).Request;

        DialogRequest final = Refused(OperationKind.Restore, QueuePhase.Finishing);
        Assert.Equal(Strings.Close_Final_Title, final.Title);
        Assert.Equal([Fmt(Strings.Close_Final_Body, "Alpha Quest")], final.Body);
        Assert.Equal([Strings.Close_KeepWaiting], final.Buttons.Select(button => button.Text));
        Assert.Equal(CloseFlow.KeepWaitingId, final.DefaultId);
        Assert.Equal(CloseFlow.KeepWaitingId, final.DismissId);
        Assert.Equal(DialogSeverity.Info, final.Severity);
        Assert.Equal([Strings.Close_Final_BodyNoGame], Refused(OperationKind.BulkRestore, QueuePhase.Finishing, Facts with { Game = null }).Body);

        foreach (QueuePhase phase in new[] { QueuePhase.Running, QueuePhase.Finishing })
        {
            DialogRequest recovery = Refused(OperationKind.Recovery, phase);
            Assert.Equal(Strings.Close_Final_Title, recovery.Title);
            Assert.Equal([Strings.Close_Recovery_Body], recovery.Body);
            Assert.Single(recovery.Buttons);
        }
    }

    // ---- the flow, over a shell whose queue the test drives ----

    private static (ShellViewModel Shell, FakeEngine Engine, FakeDialogs Dialogs, FakeTimeProvider Clock) Create()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        ShellViewModel shell = ShellRig.Create(engine, new ManualDispatcher(), clock, "C:/fake/games.json", null, gate, dialogs);
        return (shell, engine, dialogs, clock);
    }

    // An operation of any kind that runs until the test lets it end; with ignoreCancel it does not even look at its token.
    private static async Task<(TaskCompletionSource Release, TaskCompletionSource Started)> StartAsync(
        OperationQueue queue, OperationKind kind, bool ignoreCancel = false, Action<OperationContext>? enter = null)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult result = queue.TryStart(new OperationRequest(
            kind,
            async (context, token) =>
            {
                enter?.Invoke(context);
                started.TrySetResult();
                await (ignoreCancel ? release.Task : release.Task.WaitAsync(token));
            }));
        Assert.True(result.IsStarted);
        await started.Task.WaitAsync(Timeout, Ct);
        return (release, started);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in 30 seconds.");
            await Task.Yield();
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public async Task With_nothing_running_the_window_may_close_and_nothing_is_asked()
    {
        (ShellViewModel shell, _, FakeDialogs dialogs, _) = Create();

        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        Assert.Empty(dialogs.Requests);
        Assert.False(shell.Closing.IsDeciding);
    }

    [Theory]
    [InlineData(OperationKind.StatusSweep)]
    [InlineData(OperationKind.Scan)]
    [Trait("Behavior", "BHV-UI-183")]
    public async Task A_background_check_or_a_scan_does_not_hold_the_window_back(OperationKind kind)
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, kind);

        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        Assert.Empty(dialogs.Requests);
        Assert.False(engine.Queue.Current.CancelRequested);
        release.TrySetResult();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-180")]
    public async Task Keep_waiting_leaves_the_window_open_and_the_work_running_and_the_question_comes_again()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Backup);
        dialogs.Answer = _ => CloseFlow.KeepWaitingId;

        Assert.False(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        Assert.False(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.Equal(Strings.Close_Backup_Title, dialogs.Requests[0].Title);
        Assert.Equal(OperationKind.Backup, engine.Queue.Current.Kind);
        Assert.False(engine.Queue.Current.CancelRequested);
        release.TrySetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-182")]
    public async Task Cancel_and_close_cancels_once_waits_for_the_end_and_then_the_window_may_close()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Restore);
        dialogs.Answer = _ => CloseFlow.CancelAndCloseId;

        Task<bool> closing = shell.Closing.RunAsync();

        Assert.True(await closing.WaitAsync(Timeout, Ct));
        Assert.Single(dialogs.Requests);
        Assert.Null(engine.Queue.Current.Kind);
        Assert.False(release.Task.IsCompleted);

        // A second request, now that nothing runs, asks nothing.
        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        Assert.Single(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-182")]
    public async Task While_the_wait_after_Cancel_and_close_goes_on_a_second_close_asks_nothing()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Backup, ignoreCancel: true);
        dialogs.Answer = _ => CloseFlow.CancelAndCloseId;

        Task<bool> first = shell.Closing.RunAsync();
        await UntilAsync(() => engine.Queue.Current.CancelRequested);

        Assert.True(shell.Closing.IsDeciding);
        Assert.IsType<WaitThenClose>(CloseFlow.Decide(engine.Queue.Current, Facts));
        Assert.Single(dialogs.Requests);
        release.TrySetResult();
        Assert.True(await first.WaitAsync(Timeout, Ct));
        Assert.False(shell.Closing.IsDeciding);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-184")]
    public async Task The_wait_ends_after_ten_seconds_for_work_that_does_not_stop()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, FakeTimeProvider clock) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Backup, ignoreCancel: true);
        dialogs.Answer = _ => CloseFlow.CancelAndCloseId;

        Task<bool> closing = shell.Closing.RunAsync();
        await UntilAsync(() => shell.Closing.IsWaiting);
        clock.Advance(CloseCoordinator.Bound - TimeSpan.FromSeconds(1));
        await Task.Yield();
        Assert.False(closing.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.True(await closing.WaitAsync(Timeout, Ct));
        Assert.NotNull(engine.Queue.Current.Kind);
        release.TrySetResult();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-184")]
    public async Task The_bound_never_applies_in_the_final_step_and_the_window_stays_until_that_step_has_ended()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, FakeTimeProvider clock) = Create();
        var enterFinal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult result = engine.Queue.TryStart(new OperationRequest(
            OperationKind.Restore,
            async (context, _) =>
            {
                await enterFinal.Task;
                context.EnterFinishing();
                await release.Task;
            }));
        Assert.True(result.IsStarted);
        dialogs.Answer = _ => CloseFlow.CancelAndCloseId;

        Task<bool> closing = shell.Closing.RunAsync();
        await UntilAsync(() => shell.Closing.IsWaiting);
        enterFinal.TrySetResult();
        await UntilAsync(() => engine.Queue.Current.Phase == QueuePhase.Finishing);
        for (int i = 0; i < 5; i++)
        {
            clock.Advance(CloseCoordinator.Bound);
            await Task.Yield();
        }

        Assert.False(closing.IsCompleted);
        Assert.True(shell.Closing.IsInFinalStep);
        release.TrySetResult();
        Assert.True(await closing.WaitAsync(Timeout, Ct));
        Assert.Null(engine.Queue.Current.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-182")]
    public async Task Cancel_and_close_given_when_the_final_step_has_just_begun_waits_for_its_end_and_then_closes()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, FakeTimeProvider clock) = Create();
        var enterFinal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult result = engine.Queue.TryStart(new OperationRequest(
            OperationKind.Restore,
            async (context, _) =>
            {
                await enterFinal.Task;
                context.EnterFinishing();
                await release.Task;
            }));
        Assert.True(result.IsStarted);
        dialogs.Answer = _ =>
        {
            enterFinal.TrySetResult();
            SpinWait.SpinUntil(() => engine.Queue.Current.Phase == QueuePhase.Finishing, Timeout);
            return CloseFlow.CancelAndCloseId;
        };

        Task<bool> closing = shell.Closing.RunAsync();
        await UntilAsync(() => shell.Closing.IsWaiting || closing.IsCompleted);
        clock.Advance(CloseCoordinator.Bound * 3);
        await Task.Yield();

        Assert.False(closing.IsCompleted);
        Assert.Single(dialogs.Requests);
        release.TrySetResult();
        Assert.True(await closing.WaitAsync(Timeout, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-181")]
    public async Task In_the_final_step_the_notice_is_shown_and_the_window_stays()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Restore, ignoreCancel: true, enter: context => context.EnterFinishing());

        Assert.False(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));

        DialogRequest shown = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Close_Final_Title, shown.Title);
        Assert.Single(shown.Buttons);
        Assert.False(engine.Queue.Current.CancelRequested);
        release.TrySetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
    }

    [Theory]
    [InlineData(OperationKind.Recovery)]
    [InlineData(OperationKind.Restore)]
    [Trait("Behavior", "BHV-UI-183")]
    public async Task A_question_that_is_open_is_cancelled_and_nothing_is_written_and_the_window_closes_without_a_question_of_its_own(OperationKind kind)
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        var asking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool wrote = false;
        StartResult result = engine.Queue.TryStart(new OperationRequest(
            kind,
            async (context, token) =>
            {
                bool yes = await context.AwaitConfirmationAsync(
                    null,
                    async cancelToken =>
                    {
                        asking.TrySetResult();
                        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancelToken);
                        return true;
                    },
                    token);
                wrote = yes;
            }));
        Assert.True(result.IsStarted);
        await asking.Task.WaitAsync(Timeout, Ct);
        await UntilAsync(() => engine.Queue.Current.Phase == QueuePhase.AwaitingConfirmation);

        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));

        Assert.False(wrote);
        Assert.Empty(dialogs.Requests);
        Assert.Null(engine.Queue.Current.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-183")]
    public async Task A_catalog_write_is_waited_for_with_no_question_and_no_cancel()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.CatalogWrite, ignoreCancel: true);

        Task<bool> closing = shell.Closing.RunAsync();
        await Task.Yield();
        Assert.False(closing.IsCompleted);
        Assert.False(engine.Queue.Current.CancelRequested);
        release.TrySetResult();

        Assert.True(await closing.WaitAsync(Timeout, Ct));
        Assert.Empty(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-183")]
    public async Task While_the_start_up_recovery_works_the_window_cannot_be_closed()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Recovery, ignoreCancel: true);

        Assert.False(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));

        DialogRequest shown = Assert.Single(dialogs.Requests);
        Assert.Equal([Strings.Close_Recovery_Body], shown.Body);
        Assert.False(engine.Queue.Current.CancelRequested);
        release.TrySetResult();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-183")]
    public async Task When_the_work_ends_while_the_question_is_open_either_answer_is_valid()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        (TaskCompletionSource release, _) = await StartAsync(engine.Queue, OperationKind.Backup);
        dialogs.Answer = _ =>
        {
            release.TrySetResult();
            engine.Queue.Drained.Wait(Timeout, Ct);
            return CloseFlow.CancelAndCloseId;
        };

        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        Assert.Null(engine.Queue.Current.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-182")]
    public async Task Cancel_and_close_does_not_wait_for_the_background_check_that_starts_again_after_the_work()
    {
        (ShellViewModel shell, FakeEngine engine, FakeDialogs dialogs, _) = Create();
        int sweeps = 0;
        StartResult sweep = engine.Queue.TryStart(new OperationRequest(
            OperationKind.StatusSweep,
            async (_, token) =>
            {
                Interlocked.Increment(ref sweeps);
                await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, token);
            }));
        Assert.True(sweep.IsStarted);
        await UntilAsync(() => Volatile.Read(ref sweeps) == 1);
        await StartAsync(engine.Queue, OperationKind.Backup);
        dialogs.Answer = _ => CloseFlow.CancelAndCloseId;

        // The clock of the shell stands still, so only the end of the backup can end this wait, never the ten-second bound.
        Assert.True(await shell.Closing.RunAsync().WaitAsync(TimeSpan.FromSeconds(10), Ct));

        Assert.Equal(OperationKind.StatusSweep, engine.Queue.Current.Kind);
        engine.Queue.CancelCurrent();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }
}
