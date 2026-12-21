using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-05, PA-09: the figures of a running operation come from the reports and the clock alone. All time here is a
/// <see cref="FakeTimeProvider"/>, so a rate is exact and no case waits.
/// </summary>
public sealed class ProgressMeterTests
{
    private static readonly OperationId Op = new(1);

    private static (ProgressMeter Meter, FakeTimeProvider Clock) Make()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        return (new ProgressMeter(clock), clock);
    }

    private static OperationProgress At(long done, long total, OperationPhase phase = OperationPhase.Packing, bool final = false) =>
        new(Op, phase, done, total, final);

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void Reports_at_zero_and_half_a_second_give_no_rate_and_one_second_gives_one()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();

        meter.Report(At(0, 1000));
        Assert.Null(meter.BytesPerSecond);

        clock.Advance(TimeSpan.FromMilliseconds(500));
        meter.Report(At(100, 1000));
        Assert.Null(meter.BytesPerSecond);

        clock.Advance(TimeSpan.FromMilliseconds(500));
        meter.Report(At(200, 1000));
        Assert.Equal(200d, meter.BytesPerSecond);
        Assert.Equal(TimeSpan.FromSeconds(4), meter.TimeLeft);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void A_pause_of_five_seconds_makes_the_rate_fall_and_it_is_never_negative_or_infinite()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(0, 10_000));
        clock.Advance(TimeSpan.FromSeconds(1));
        meter.Report(At(1000, 10_000));
        double before = meter.BytesPerSecond!.Value;

        clock.Advance(TimeSpan.FromSeconds(5));
        meter.Report(At(1000, 10_000));

        double after = meter.BytesPerSecond!.Value;
        Assert.True(after < before);
        Assert.True(after >= 0 && double.IsFinite(after));
        Assert.Equal(1000d / 6, after, 6);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void A_count_that_moves_backwards_is_no_progress_and_not_a_negative_rate()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(5000, 10_000));
        clock.Advance(TimeSpan.FromSeconds(2));
        meter.Report(At(1000, 10_000));

        Assert.Equal(0d, meter.BytesPerSecond);
        Assert.Null(meter.TimeLeft);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void A_total_of_zero_has_no_percent_and_no_time_left_and_divides_by_nothing()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(0, 0, OperationPhase.Walking));
        clock.Advance(TimeSpan.FromSeconds(2));
        meter.Report(At(4000, 0, OperationPhase.Walking));

        Assert.Null(meter.Percent);
        Assert.Null(meter.TimeLeft);
        Assert.Equal(2000d, meter.BytesPerSecond);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void A_first_report_that_is_already_complete_gives_one_hundred_percent_and_no_time_left()
    {
        (ProgressMeter meter, _) = Make();

        meter.Report(At(500, 500, final: true));

        Assert.Equal(100d, meter.Percent);
        Assert.True(meter.IsFinal);
        Assert.Null(meter.BytesPerSecond);
        Assert.Null(meter.TimeLeft);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void A_new_phase_starts_the_figures_over_because_hashing_and_packing_each_count_the_whole_set()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(0, 1000, OperationPhase.Hashing));
        clock.Advance(TimeSpan.FromSeconds(2));
        meter.Report(At(1000, 1000, OperationPhase.Hashing));
        Assert.NotNull(meter.BytesPerSecond);

        clock.Advance(TimeSpan.FromSeconds(1));
        meter.Report(At(0, 1000, OperationPhase.Packing));

        Assert.Equal(OperationPhase.Packing, meter.Phase);
        Assert.Null(meter.BytesPerSecond);
        Assert.Equal(0d, meter.Percent);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void Only_the_last_ten_seconds_count_for_the_rate()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(0, 100_000));
        clock.Advance(TimeSpan.FromSeconds(1));
        meter.Report(At(50_000, 100_000));
        for (int second = 0; second < 12; second++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            meter.Report(At(50_000 + ((second + 1) * 1000), 100_000));
        }

        Assert.Equal(1000d, meter.BytesPerSecond!.Value, 6);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void Reset_forgets_everything_for_the_next_operation()
    {
        (ProgressMeter meter, FakeTimeProvider clock) = Make();
        meter.Report(At(0, 1000));
        clock.Advance(TimeSpan.FromSeconds(2));
        meter.Report(At(500, 1000));

        meter.Reset();

        Assert.Null(meter.Phase);
        Assert.Equal(0, meter.BytesDone);
        Assert.Null(meter.Percent);
        Assert.Null(meter.BytesPerSecond);
    }
}
