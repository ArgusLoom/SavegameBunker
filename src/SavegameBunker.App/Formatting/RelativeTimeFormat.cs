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
/// of user-facing text. The steps are those of UI-SPEC section 12.3 (G5, owner decision 2026-12-12), which
/// replace v1's "days up to 29, then yyyy-MM-dd".
/// </remarks>
internal static class RelativeTimeFormat
{
    /// <summary>
    /// Describes how long before <paramref name="now"/> the moment <paramref name="then"/> was: "just now"
    /// under a minute, whole minutes under an hour, hours within the same calendar day, "yesterday" for the
    /// day before at any time, days up to 6, weeks up to 4 (days 7 to 34), calendar months up to 11 and
    /// "over a year ago" after that. Days, weeks and months are counted on local dates, so a backup at
    /// 23:00 reads "yesterday" at 01:00. A negative span (clock skew, or an archive carried between machines)
    /// renders as the absolute date, never as a negative number.
    /// </summary>
    /// <param name="then">The moment, local wall clock.</param>
    /// <param name="now">The clock's local wall clock.</param>
    /// <param name="culture">The culture for the absolute date a future moment falls back to.</param>
    internal static string Describe(DateTime then, DateTime now, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        TimeSpan span = now - then;

        if (span < TimeSpan.Zero)
            return Absolute(then, culture);

        if (span.TotalSeconds < 60)
            return Strings.RelativeTime_JustNow;
        if (span.TotalMinutes < 60)
            return Plural((int)span.TotalMinutes, Strings.RelativeTime_MinuteAgo, Strings.RelativeTime_MinutesAgo);

        int days = (now.Date - then.Date).Days;
        if (days == 0)
            return Plural((int)span.TotalHours, Strings.RelativeTime_HourAgo, Strings.RelativeTime_HoursAgo);
        if (days == 1)
            return Strings.RelativeTime_Yesterday;
        if (days < 7)
            return Number(days, Strings.RelativeTime_DaysAgo);
        if (days < 35)
            return Plural(days / 7, Strings.RelativeTime_WeekAgo, Strings.RelativeTime_WeeksAgo);

        int months = ((now.Year - then.Year) * 12) + now.Month - then.Month - (now.Day < then.Day ? 1 : 0);
        return months >= 12
            ? Strings.RelativeTime_OverAYearAgo
            : Plural(months, Strings.RelativeTime_MonthAgo, Strings.RelativeTime_MonthsAgo);
    }

    /// <summary>
    /// The exact moment as "25 Nov 2026, 21:14": the date of <see cref="Date"/>, then the culture's short time. It appears next
    /// to a relative time (UI-SPEC section 12.3).
    /// </summary>
    internal static string Absolute(DateTime value, CultureInfo culture) =>
        Date(value, culture) + ", " + value.ToString("t", culture);

    /// <summary>
    /// Day, abbreviated month and year in the order the culture's short date uses (day first, month first or year first):
    /// "25 Nov 2026", "Nov 25, 2026".
    /// </summary>
    internal static string Date(DateTime value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string shortDate = culture.DateTimeFormat.ShortDatePattern;
        int day = shortDate.IndexOf('d', StringComparison.Ordinal);
        int month = shortDate.IndexOf('M', StringComparison.Ordinal);
        int year = shortDate.IndexOf('y', StringComparison.Ordinal);

        string pattern = year < day && year < month ? "yyyy MMM d" : month < day ? "MMM d, yyyy" : "d MMM yyyy";
        return value.ToString(pattern, culture);
    }

    /// <summary>Picks the singular or plural authored sentence; neither is composed here.</summary>
    private static string Plural(int count, string singular, string plural) =>
        count == 1 ? singular : Number(count, plural);

    private static string Number(int count, string template) =>
        string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(template), count.ToString(CultureInfo.InvariantCulture));
}
