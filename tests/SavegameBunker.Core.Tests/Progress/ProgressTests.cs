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

    // ------------------------------------------------------------------ D-P1: byte steps and the producer-stated phase end

    private ProgressThrottle Stepped(int stepsPerPhase) => new(_sink, _clock, Interval, stepsPerPhase);

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void With_steps_a_report_is_forwarded_once_the_bytes_advanced_by_a_step_although_the_interval_has_not_passed()
    {
        ProgressThrottle throttle = Stepped(4);

        foreach (long done in new long[] { 0, 10, 20, 26, 40, 51 })
            throttle.Report(Report(done: done));

        Assert.Equal([0L, 26L, 51L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void A_step_is_measured_per_phase_and_a_phase_change_still_forwards()
    {
        ProgressThrottle throttle = Stepped(4);
        throttle.Report(Report(OperationPhase.Packing, done: 90));

        throttle.Report(Report(OperationPhase.Verifying, done: 5));
        throttle.Report(Report(OperationPhase.Verifying, done: 6));
        throttle.Report(Report(OperationPhase.Verifying, done: 30));

        Assert.Equal([90L, 5L, 30L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void A_phase_end_is_forwarded_inside_the_interval_and_with_no_byte_advance()
    {
        ProgressThrottle throttle = Stepped(4);
        throttle.Report(Report(done: 50));

        throttle.ReportPhaseEnd(Report(done: 50));

        Assert.Equal([50L, 50L], _sink.Values.Select(report => report.BytesDone));
        Assert.All(_sink.Values, report => Assert.False(report.IsFinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void A_phase_end_is_forwarded_without_steps_and_as_the_first_report()
    {
        ProgressThrottle throttle = Throttle();

        throttle.ReportPhaseEnd(Report(done: 100, total: 100));
        throttle.ReportPhaseEnd(Report(done: 100, total: 100));

        Assert.Equal(2, _sink.Values.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void The_next_step_is_measured_from_a_phase_end()
    {
        ProgressThrottle throttle = Stepped(4);
        throttle.Report(Report(done: 0));
        throttle.ReportPhaseEnd(Report(done: 50));

        throttle.Report(Report(done: 60));
        throttle.Report(Report(done: 75));

        Assert.Equal([0L, 50L, 75L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void Zero_steps_behave_exactly_as_the_three_argument_constructor()
    {
        RecordingProgress<OperationProgress> plainSink = new();
        ProgressThrottle plain = new(plainSink, _clock, Interval);
        ProgressThrottle zero = Stepped(0);

        foreach (long done in new long[] { 0, 10, 26, 51 })
        {
            plain.Report(Report(done: done));
            zero.Report(Report(done: done));
        }

        Assert.Equal(plainSink.Values.Select(report => report.BytesDone), _sink.Values.Select(report => report.BytesDone));
        Assert.Single(_sink.Values);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-298")]
    public void An_unknown_total_with_steps_forwards_only_by_the_existing_rules()
    {
        ProgressThrottle throttle = Stepped(4);

        throttle.Report(Report(done: 0, total: 0));
        throttle.Report(Report(done: 1000, total: 0));
        _clock.Advance(Interval);
        throttle.Report(Report(done: 1001, total: 0));

        Assert.Equal([0L, 1001L], _sink.Values.Select(report => report.BytesDone));
    }

    [Fact]
    public void A_negative_step_count_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Stepped(-1));
    }
}
