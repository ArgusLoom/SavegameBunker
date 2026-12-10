using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Tests.Outcomes;

/// <summary>
/// CONT-06: <see cref="Cancellable.RunAsync{T}"/> turns the caller's cancellation into the caller's
/// own Cancelled outcome, runs the cleanup delegate exactly once under
/// <see cref="CancellationToken.None"/>, and never lets a cleanup failure mask what the body did.
/// </summary>
public sealed class CancellationTests
{
    private const string Done = "done";
    private const string Cancelled = "cancelled";

    private sealed class CleanupProbe
    {
        public int Calls { get; private set; }

        public CancellationToken Received { get; private set; }

        public Func<CancellationToken, Task> Delegate => token =>
        {
            Calls++;
            Received = token;
            return Task.CompletedTask;
        };
    }

    private static Task<string> RunAsync(
        Func<CancellationToken, Task<string>> body,
        Func<CancellationToken, Task>? cleanup,
        CancellationToken token) =>
        Cancellable.RunAsync(body, () => Cancelled, cleanup, token);

    [Fact]
    public async Task A_token_cancelled_before_start_yields_cancelled_without_invoking_the_body()
    {
        using CancellationTokenSource source = new();
        await source.CancelAsync();
        CleanupProbe cleanup = new();
        int bodyCalls = 0;

        string result = await RunAsync(
            _ =>
            {
                bodyCalls++;
                return Task.FromResult(Done);
            },
            cleanup.Delegate,
            source.Token);

        Assert.Equal(Cancelled, result);
        Assert.Equal(0, bodyCalls);
        Assert.Equal(1, cleanup.Calls);
        Assert.Equal(CancellationToken.None, cleanup.Received);
    }

    [Fact]
    public async Task A_body_that_observes_the_callers_token_and_throws_yields_cancelled()
    {
        using CancellationTokenSource source = new();
        CleanupProbe cleanup = new();

        string result = await RunAsync(
            async token =>
            {
                await source.CancelAsync();
                token.ThrowIfCancellationRequested();
                return Done;
            },
            cleanup.Delegate,
            source.Token);

        Assert.Equal(Cancelled, result);
        Assert.Equal(1, cleanup.Calls);
        Assert.Equal(CancellationToken.None, cleanup.Received);
    }

    [Fact]
    public async Task A_cancellation_for_a_token_that_is_not_the_callers_propagates()
    {
        using CancellationTokenSource caller = new();
        using CancellationTokenSource other = new();
        await other.CancelAsync();
        CleanupProbe cleanup = new();

        await Assert.ThrowsAsync<OperationCanceledException>(() => RunAsync(
            _ => throw new OperationCanceledException(other.Token),
            cleanup.Delegate,
            caller.Token));

        Assert.Equal(1, cleanup.Calls);
    }

    [Fact]
    public async Task Cancellation_requested_after_the_body_returned_yields_the_bodys_outcome()
    {
        using CancellationTokenSource source = new();
        CleanupProbe cleanup = new();

        string result = await RunAsync(
            async _ =>
            {
                await source.CancelAsync();
                return Done;
            },
            cleanup.Delegate,
            source.Token);

        Assert.Equal(Done, result);
        Assert.Equal(1, cleanup.Calls);
        Assert.Equal(CancellationToken.None, cleanup.Received);
    }

    [Fact]
    public async Task The_cleanup_runs_after_the_body_has_finished_and_gets_none_even_when_the_callers_token_is_cancelled()
    {
        using CancellationTokenSource source = new();
        List<string> events = [];

        string result = await RunAsync(
            async token =>
            {
                events.Add("body-start");
                await source.CancelAsync();
                events.Add("body-end");
                token.ThrowIfCancellationRequested();
                return Done;
            },
            token =>
            {
                events.Add(token == CancellationToken.None && !token.CanBeCanceled ? "cleanup-none" : "cleanup-other");
                return Task.CompletedTask;
            },
            source.Token);

        Assert.Equal(Cancelled, result);
        Assert.Equal(["body-start", "body-end", "cleanup-none"], events);
    }

    [Fact]
    public async Task A_body_that_throws_another_exception_propagates_it_after_the_cleanup_ran()
    {
        CleanupProbe cleanup = new();

        await Assert.ThrowsAsync<IOException>(() => RunAsync(
            _ => throw new IOException("disk"),
            cleanup.Delegate,
            CancellationToken.None));

        Assert.Equal(1, cleanup.Calls);
    }

    [Fact]
    public async Task A_cleanup_exception_never_replaces_the_bodys_exception()
    {
        await Assert.ThrowsAsync<IOException>(() => RunAsync(
            _ => throw new IOException("body"),
            _ => throw new InvalidOperationException("cleanup"),
            CancellationToken.None));
    }

    [Fact]
    public async Task A_cleanup_exception_never_replaces_a_cancelled_outcome()
    {
        using CancellationTokenSource source = new();

        string result = await RunAsync(
            async token =>
            {
                await source.CancelAsync();
                token.ThrowIfCancellationRequested();
                return Done;
            },
            _ => throw new InvalidOperationException("cleanup"),
            source.Token);

        Assert.Equal(Cancelled, result);
    }

    [Fact]
    public async Task A_cleanup_exception_after_a_normal_return_propagates()
    {
        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            _ => Task.FromResult(Done),
            _ => throw new InvalidOperationException("cleanup"),
            CancellationToken.None));

        Assert.Equal("cleanup", thrown.Message);
    }

    [Fact]
    public async Task A_missing_cleanup_is_allowed()
    {
        string result = await RunAsync(_ => Task.FromResult(Done), cleanup: null, CancellationToken.None);

        Assert.Equal(Done, result);
    }

    [Fact]
    public void A_cancelled_result_is_neither_a_success_nor_a_failure()
    {
        Result<int> cancelled = Result.Cancelled<int>();

        Assert.True(cancelled.IsCancelled);
        Assert.False(cancelled.IsSuccess);
        Assert.Null(cancelled.Error);
    }

    [Fact]
    public void Ok_and_fail_results_are_not_cancelled()
    {
        Assert.False(Result.Ok(1).IsCancelled);
        Assert.False(Result.Fail<int>(OperationError.Of(ErrorCode.PathEmpty)).IsCancelled);
    }
}
