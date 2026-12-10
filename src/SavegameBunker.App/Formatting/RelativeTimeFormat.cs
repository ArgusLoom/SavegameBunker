using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.Formatting;

/// <summary>
/// The one relative-timestamp wording rule ("2 hours ago"), kept apart from the XAML converter so
/// it runs on two plain <see cref="DateTime"/> values and needs no clock of its own.
/// </summary>
/// <remarks>
/// Singular has its own authored sentence at each step: "1 minutes ago" is the kind of detail that
/// makes an application feel unfinished. The phrases live in <c>Strings.resx</c>, the single source
/// of user-facing text.
/// </remarks>
internal static class RelativeTimeFormat
{
    /// <summary>
    /// Describes how long before <paramref name="now"/> the moment <paramref name="then"/> was: "just now"
    /// under a minute, then whole minutes, hours and days up to 30 days, and the absolute date
    /// beyond that. A negative span (clock skew, or an archive carried between machines) renders as
    /// the absolute date, never as a negative number.
    /// </summary>
    internal static string Describe(DateTime then, DateTime now)
    {
        TimeSpan span = now - then;

        if (span < TimeSpan.Zero)
            return Date(then);

        if (span.TotalSeconds < 60)
            return Strings.RelativeTime_JustNow;
        if (span.TotalMinutes < 60)
            return Plural((int)span.TotalMinutes, Strings.RelativeTime_MinuteAgo, Strings.RelativeTime_MinutesAgo);
        if (span.TotalHours < 24)
            return Plural((int)span.TotalHours, Strings.RelativeTime_HourAgo, Strings.RelativeTime_HoursAgo);
        if (span.TotalDays < 30)
            return Plural((int)span.TotalDays, Strings.RelativeTime_DayAgo, Strings.RelativeTime_DaysAgo);

        return Date(then);
    }

    private static string Date(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Picks the singular or plural authored sentence; neither is composed here.</summary>
    private static string Plural(int count, string singular, string plural) =>
        count == 1
            ? singular
            : string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(plural), count.ToString(CultureInfo.InvariantCulture));
}
