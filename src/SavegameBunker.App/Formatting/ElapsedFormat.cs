using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.Formatting;

/// <summary>
/// The one elapsed-time wording rule, shared by the Verdict column's "restoring now would undo
/// about ..." sentence and the restore confirmation's newer-saves warning: two call sites, one rule,
/// so the two sentences can never disagree about how long ago something happened.
/// </summary>
internal static class ElapsedFormat
{
    /// <summary>
    /// Renders the single largest whole unit, never a combination; this app does not combine units
    /// anywhere else. Truncates rather than rounds, so 119 minutes is "1 hour", not "2 hours". A
    /// negative or zero span falls into the below-one-minute branch: an inverted comparison across
    /// machines is an accepted limitation and must produce readable text, never a negative number.
    /// </summary>
    internal static string Describe(TimeSpan elapsed)
    {
        if (elapsed.TotalMinutes < 1)
            return Strings.Elapsed_LessThanMinute;

        if (elapsed.TotalHours < 1)
            return Plural(
                (int)elapsed.TotalMinutes,
                Strings.Elapsed_Minute,
                Strings.Elapsed_Minutes);

        if (elapsed.TotalDays < 1)
            return Plural(
                (int)elapsed.TotalHours,
                Strings.Elapsed_Hour,
                Strings.Elapsed_Hours);

        return Plural(
                (int)elapsed.TotalDays,
                Strings.Elapsed_Day,
                Strings.Elapsed_Days);
    }

    /// <summary>Picks the singular or plural authored text; the number is formatted invariantly.</summary>
    private static string Plural(int count, string singular, string plural) =>
        count == 1
            ? singular
            : string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(plural), count.ToString(CultureInfo.InvariantCulture));
}
