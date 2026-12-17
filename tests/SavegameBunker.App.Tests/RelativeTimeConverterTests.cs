using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Views.Converters;

namespace SavegameBunker.App.Tests;

/// <summary>
/// UI-SPEC section 12.3 (G5): relative times count calendar days, weeks and months on local dates, and
/// every boundary is one row. A null value, a non-<see cref="DateTime"/> value and a future timestamp
/// must all render as readable text, never a negative number or a blank cell. Each case drives a fixed
/// clock instead of reading the machine's. The v1 rule (days up to 29, then <c>yyyy-MM-dd</c>) is
/// superseded by G5, 2026-12-17.
/// </summary>
public sealed class RelativeTimeConverterTests
{
    // The fake provider's local zone is UTC, so GetLocalNow().DateTime is exactly this value.
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Unspecified);

    private static string ConvertAt(string now, object? value, CultureInfo? culture = null)
    {
        RelativeTimeConverter converter = new()
        {
            Clock = new FakeTimeProvider(new DateTimeOffset(DateTime.Parse(now, CultureInfo.InvariantCulture), TimeSpan.Zero)),
        };
        return (string)converter.Convert(value, typeof(string), null, culture ?? CultureInfo.InvariantCulture)!;
    }

    private static string Convert(object? value, CultureInfo? culture = null) =>
        ConvertAt("2026-12-10 12:00:00", value, culture);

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

    // BHV-UI-110: one row per boundary of the section 12.3 table, "now" and "then" as local wall-clock text.
    [Theory]
    [Trait("Behavior", "BHV-UI-110")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 11:59:01", "just now")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 12:00:00", "just now")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 11:59:00", "1 minute ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 11:55:00", "5 minutes ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 11:00:01", "59 minutes ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 11:00:00", "1 hour ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-10 09:00:00", "3 hours ago")]
    [InlineData("2026-12-10 23:59:00", "2026-12-10 00:00:00", "23 hours ago")]
    [InlineData("2026-12-10 00:40:00", "2026-12-09 23:50:00", "50 minutes ago")]
    [InlineData("2026-12-10 01:00:00", "2026-12-09 23:00:00", "yesterday")]
    [InlineData("2026-12-10 12:00:00", "2026-12-09 12:00:00", "yesterday")]
    [InlineData("2026-12-10 12:00:00", "2026-12-09 00:30:00", "yesterday")]
    [InlineData("2026-12-10 12:00:00", "2026-12-08 23:59:00", "2 days ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-04 12:00:00", "6 days ago")]
    [InlineData("2026-12-10 12:00:00", "2026-12-03 12:00:00", "1 week ago")]
    [InlineData("2026-12-10 12:00:00", "2026-11-26 12:00:00", "2 weeks ago")]
    [InlineData("2026-12-10 12:00:00", "2026-11-06 12:00:00", "4 weeks ago")]
    [InlineData("2026-12-10 12:00:00", "2026-11-05 12:00:00", "1 month ago")]
    [InlineData("2026-12-10 12:00:00", "2026-09-10 12:00:00", "3 months ago")]
    [InlineData("2026-12-10 12:00:00", "2025-12-11 00:00:00", "11 months ago")]
    [InlineData("2026-12-10 12:00:00", "2025-12-10 12:00:00", "over a year ago")]
    [InlineData("2026-12-10 12:00:00", "2020-01-01 12:00:00", "over a year ago")]
    public void Relative_times_follow_the_section_12_3_table_at_every_boundary(string now, string then, string expected)
    {
        DateTime value = DateTime.Parse(then, CultureInfo.InvariantCulture);

        Assert.Equal(expected, ConvertAt(now, value));
    }

    // BHV-UI-111: the absolute date reads in the day, month, year and time order of the culture. Month
    // names and the space before PM come from the platform's culture data, so the expectation is
    // composed from the same culture and the table rows pin the order.
    [Theory]
    [Trait("Behavior", "BHV-UI-111")]
    [InlineData("de-DE", "25 Nov 2026, 21:14")]
    [InlineData("en-US", "Nov 25, 2026, 9:14 PM")]
    [InlineData("en-GB", "25 Nov 2026, 21:14")]
    public void A_time_in_the_future_reads_as_the_absolute_date_in_the_cultures_order(string cultureName, string expected)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        DateTime future = new(2026, 11, 25, 21, 14, 0, DateTimeKind.Unspecified);

        string text = ConvertAt("2026-11-20 12:00:00", future, culture);

        Assert.Equal(Normalize(expected, culture), Normalize(text, culture));
    }

    // Not every platform spells "Nov" and a narrow space the same: both sides are cut to what the culture says.
    private static string Normalize(string text, CultureInfo culture) =>
        text.Replace('\u202f', ' ')
            .Replace(culture.DateTimeFormat.GetAbbreviatedMonthName(11), "Nov", StringComparison.Ordinal)
            .Replace("Nov.", "Nov", StringComparison.Ordinal);

    [Fact]
    public void A_future_timestamp_renders_as_readable_text_not_a_negative_number()
    {
        DateTime value = Now.AddHours(2);
        string result = Convert(value, CultureInfo.GetCultureInfo("en-GB"));

        Assert.DoesNotContain("ago", result, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"^-", result);
        Assert.Equal("10 Dec 2026, 14:00", result);
    }

    [Fact]
    public void ConvertBack_is_not_supported()
    {
        RelativeTimeConverter converter = new();
        Assert.Throws<NotSupportedException>(
            () => converter.ConvertBack(null, typeof(DateTime?), null, CultureInfo.InvariantCulture));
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
