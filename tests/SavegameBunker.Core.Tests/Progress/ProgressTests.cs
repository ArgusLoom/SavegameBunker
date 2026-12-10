using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Tests.Progress;

/// <summary>
/// CONT-07: progress carries its operation id and is throttled at the producer on the injected
/// clock. The sink is the synchronous <see cref="RecordingProgress{T}"/>, never <c>Progress&lt;T&gt;</c>,
/// whose callbacks arrive late in a test host.
/// </summary>
public sealed class ProgressTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);
    private static readonly OperationId Operation = new(7);

    private readonly FakeTimeProvider _clock = new();
    private readonly RecordingProgress<OperationProgress> _sink = new();

    private static OperationProgress Report(
        OperationPhase phase = OperationPhase.Packing,
        long done = 1,
        long total = 100,
        bool isFinal = false,
        OperationId? id = null) =>
        new(id ?? Operation, phase, done, total, isFinal);

    private ProgressThrottle Throttle(TimeSpan? interval = null) => new(_sink, _clock, interval ?? Interval);

    [Fact]
    public void The_first_report_is_forwarded()
    {
        Throttle().Report(Report());

        Assert.Single(_sink.Values);
    }

    [Fact]
    public void A_report_inside_the_interval_in_the_same_phase_is_dropped()
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(done: 1));
        _clock.Advance(Interval - TimeSpan.FromTicks(1));

        throttle.Report(Report(done: 2));

        Assert.Single(_sink.Values);
    }

    [Fact]
    public void A_report_exactly_one_interval_after_the_last_forwarded_one_is_forwarded()
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(done: 1));
        _clock.Advance(Interval);

        throttle.Report(Report(done: 2));

        Assert.Equal([1L, 2L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    public void The_interval_is_measured_from_the_last_forwarded_report_not_the_last_reported_one()
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(done: 1));
        _clock.Advance(TimeSpan.FromMilliseconds(60));
        throttle.Report(Report(done: 2));
        _clock.Advance(TimeSpan.FromMilliseconds(40));

        throttle.Report(Report(done: 3));

        Assert.Equal([1L, 3L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    public void A_phase_change_is_forwarded_immediately()
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(OperationPhase.Hashing));

        throttle.Report(Report(OperationPhase.Packing));

        Assert.Equal([OperationPhase.Hashing, OperationPhase.Packing], _sink.Values.Select(report => report.Phase));
    }

    [Fact]
    public void A_final_report_is_forwarded_inside_the_interval()
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(done: 1));

        throttle.Report(Report(done: 50, isFinal: true));

        Assert.True(_sink.Values[^1].IsFinal);
        Assert.Equal(2, _sink.Values.Count);
    }

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(100L, 100L)]
    public void Equal_byte_counts_without_the_final_flag_are_throttled_like_any_other_report(long done, long total)
    {
        ProgressThrottle throttle = Throttle();
        throttle.Report(Report(done: 1));

        throttle.Report(Report(done: done, total: total, isFinal: false));

        Assert.Single(_sink.Values);
    }

    [Fact]
    public void A_zero_interval_forwards_every_report()
    {
        ProgressThrottle throttle = Throttle(TimeSpan.Zero);

        for (long done = 1; done <= 5; done++)
            throttle.Report(Report(done: done));

        Assert.Equal(5, _sink.Values.Count);
    }

    [Fact]
    public void Forwarded_reports_keep_their_order_and_their_operation_id()
    {
        ProgressThrottle throttle = Throttle();
        OperationId other = new(99);
        throttle.Report(Report(OperationPhase.Walking, done: 1, id: other));
        throttle.Report(Report(OperationPhase.Hashing, done: 2, id: other));
        throttle.Report(Report(OperationPhase.Packing, done: 3, id: other));

        Assert.Equal([1L, 2L, 3L], _sink.Values.Select(report => report.BytesDone));
        Assert.All(_sink.Values, report => Assert.Equal(other, report.Id));
    }

    [Fact]
    public void A_null_sink_makes_report_a_no_op()
    {
        ProgressThrottle throttle = new(sink: null, _clock, Interval);

        throttle.Report(Report());
        throttle.Report(Report(isFinal: true));
    }

    [Fact]
    public void An_operation_id_prints_its_number()
    {
        Assert.Equal("7", Operation.ToString());
    }
}
