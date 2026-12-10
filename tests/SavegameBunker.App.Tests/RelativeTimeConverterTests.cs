using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Views.Converters;

namespace SavegameBunker.App.Tests;

/// <summary>
/// Exercises every threshold boundary and both guard branches of the converter: a null value, a
/// non-<see cref="DateTime"/> value, and a future timestamp must all render as readable text, never
/// a negative number or a blank cell. Ported from v1.0.2; each case drives a fixed clock instead of
/// reading the machine's.
/// </summary>
public sealed class RelativeTimeConverterTests
{
    // The fake provider's local zone is UTC, so GetLocalNow().DateTime is exactly this value.
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Unspecified);

    private static readonly RelativeTimeConverter Converter = new()
    {
        Clock = new FakeTimeProvider(new DateTimeOffset(Now, TimeSpan.Zero)),
    };

    private static string Convert(object? value) =>
        (string)Converter.Convert(value, typeof(string), null, CultureInfo.InvariantCulture)!;

    [Fact]
    public void Null_value_renders_as_an_empty_string()
    {
        Assert.Equal("", Convert(null));
    }

    [Fact]
    public void A_non_date_value_renders_as_an_empty_string()
    {
        Assert.Equal("", Convert("not a date"));
    }

    [Fact]
    public void Just_under_a_minute_ago_reads_just_now()
    {
        Assert.Equal("just now", Convert(Now.AddSeconds(-30)));
    }

    [Fact]
    public void A_few_minutes_ago_reads_minutes_ago()
    {
        Assert.Equal("5 minutes ago", Convert(Now.AddMinutes(-5)));
    }

    [Fact]
    public void A_few_hours_ago_reads_hours_ago()
    {
        Assert.Equal("3 hours ago", Convert(Now.AddHours(-3)));
    }

    [Fact]
    public void A_few_days_ago_reads_days_ago()
    {
        Assert.Equal("5 days ago", Convert(Now.AddDays(-5)));
    }

    [Fact]
    public void Beyond_thirty_days_falls_back_to_the_absolute_date()
    {
        DateTime value = Now.AddDays(-45);
        Assert.Equal(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Convert(value));
    }

    [Fact]
    public void A_future_timestamp_renders_as_readable_text_not_a_negative_number()
    {
        DateTime value = Now.AddHours(2);
        string result = Convert(value);

        Assert.DoesNotContain("minutes ago", result, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"^-", result);
        Assert.Equal(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), result);
    }

    [Fact]
    public void ConvertBack_is_not_supported()
    {
        Assert.Throws<NotSupportedException>(
            () => Converter.ConvertBack(null, typeof(DateTime?), null, CultureInfo.InvariantCulture));
    }

    // Core hands out UTC times (FileEntry.LastWriteUtc) next to local ones (ArchiveName.TakenAt). Under a
    // clock two hours east of UTC, a UTC value five minutes old must not read as two hours old.
    [Fact]
    public void A_utc_value_is_compared_in_the_clocks_local_zone()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2"));
        RelativeTimeConverter converter = new() { Clock = clock };
        DateTime fiveMinutesAgoUtc = new(2026, 12, 10, 11, 55, 0, DateTimeKind.Utc);

        string text = (string)converter.Convert(fiveMinutesAgoUtc, typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("5 minutes ago", text);
    }
}
