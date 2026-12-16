using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Tests.Domain;

/// <summary>
/// <see cref="ArchiveInstant"/>: a legacy name carries a local wall-clock stamp only, so it becomes an
/// instant through the clock's zone with one rule for the two hours a year the stamp is not unique or
/// does not exist (ROADMAP Phase 4 Process, RESEARCH Pitfall 8). The zone is a custom one with a DST
/// rule, so the rows give the same answer on Windows and Linux whatever zone the host is in.
/// </summary>
public sealed class ArchiveInstantTests
{
    // UTC+1 with DST (+2) from 2024-03-31 02:00 (clocks jump to 03:00) to 2024-10-27 03:00 (clocks return to 02:00),
    // and the same dates every year: the rule of Central Europe.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone(
        "sgb-test-dst",
        TimeSpan.FromHours(1),
        "sgb test zone",
        "sgb test standard",
        "sgb test daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 31),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 27)),
        ]);

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void A_stamp_in_standard_time_takes_the_standard_offset()
    {
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(new DateTime(2024, 1, 15, 12, 0, 0), Zone);

        Assert.Equal(TimeSpan.FromHours(1), instant.Offset);
        Assert.Equal(new DateTime(2024, 1, 15, 11, 0, 0, DateTimeKind.Utc), instant.UtcDateTime);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void A_stamp_in_daylight_time_takes_the_daylight_offset()
    {
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(new DateTime(2024, 7, 1, 12, 0, 0), Zone);

        Assert.Equal(TimeSpan.FromHours(2), instant.Offset);
        Assert.Equal(new DateTime(2024, 7, 1, 10, 0, 0, DateTimeKind.Utc), instant.UtcDateTime);
    }

    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(2, 30, 0)]
    [InlineData(2, 59, 59)]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void An_ambiguous_fall_back_stamp_resolves_to_the_earlier_instant(int hour, int minute, int second)
    {
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(new DateTime(2024, 10, 27, hour, minute, second), Zone);

        // The earlier of the two instants is the one still on daylight time: the larger offset.
        Assert.Equal(TimeSpan.FromHours(2), instant.Offset);
        Assert.Equal(new DateTime(2024, 10, 27, hour, minute, second), instant.DateTime);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void The_first_stamp_after_the_fall_back_overlap_is_not_ambiguous()
    {
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(new DateTime(2024, 10, 27, 3, 0, 0), Zone);

        Assert.Equal(TimeSpan.FromHours(1), instant.Offset);
        Assert.Equal(new DateTime(2024, 10, 27, 2, 0, 0, DateTimeKind.Utc), instant.UtcDateTime);
    }

    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(2, 30, 0)]
    [InlineData(2, 59, 59)]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void A_spring_forward_gap_stamp_moves_forward_one_hour(int hour, int minute, int second)
    {
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(new DateTime(2024, 3, 31, hour, minute, second), Zone);

        Assert.Equal(new DateTime(2024, 3, 31, hour + 1, minute, second), instant.DateTime);
        Assert.Equal(TimeSpan.FromHours(2), instant.Offset);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-5)]
    [Trait("Behavior", "BHV-BACKUP-345")]
    public void A_stamp_whose_offset_would_leave_the_date_range_is_read_as_utc_instead_of_throwing(int offsetHours)
    {
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("sgb-edge", TimeSpan.FromHours(offsetHours), "edge", "edge");

        // UTC+1 pushes the first stamp below year 1, and UTC-5 pushes the last one past year 9999.
        DateTime stamp = offsetHours > 0 ? DateTime.MinValue : new DateTime(9999, 12, 31, 23, 59, 59);
        DateTimeOffset instant = ArchiveInstant.FromLocalStamp(stamp, zone);

        Assert.Equal(TimeSpan.Zero, instant.Offset);
        Assert.Equal(stamp, instant.DateTime);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-245")]
    public void The_kind_of_the_stamp_is_ignored()
    {
        DateTimeOffset local = ArchiveInstant.FromLocalStamp(new DateTime(2024, 7, 1, 12, 0, 0, DateTimeKind.Local), Zone);
        DateTimeOffset utc = ArchiveInstant.FromLocalStamp(new DateTime(2024, 7, 1, 12, 0, 0, DateTimeKind.Utc), Zone);

        Assert.Equal(local, utc);
        Assert.Equal(TimeSpan.FromHours(2), local.Offset);
    }
}
