using System.Globalization;

namespace SavegameBunker.Acceptance.Infrastructure;

/// <summary>
/// Builds the skip reason of a test that a decision changed. The reason is matched textually by
/// the skip gate (CONVENTIONS section 4), so a test changed by two decisions must always read the
/// same, whatever order its traits arrive in.
/// </summary>
public static class DecisionSkipReason
{
    /// <summary>
    /// Returns <c>decision:OD&lt;a&gt;[,OD&lt;b&gt;...]</c> with distinct ids sorted by the number after
    /// <c>OD</c> (so OD8 precedes OD13) and no spaces.
    /// </summary>
    /// <exception cref="ArgumentException">No id was given: a skip with no reason would be unexplained.</exception>
    public static string For(IEnumerable<string> decisionIds)
    {
        ArgumentNullException.ThrowIfNull(decisionIds);

        var ordered = decisionIds
            .Distinct(StringComparer.Ordinal)
            .OrderBy(NumericPart)
            .ThenBy(id => id, StringComparer.Ordinal)
            .ToList();

        if (ordered.Count == 0)
        {
            throw new ArgumentException("At least one decision id is required.", nameof(decisionIds));
        }

        return "decision:" + string.Join(",", ordered);
    }

    private static int NumericPart(string id)
    {
        var digits = new string(id.Where(char.IsAsciiDigit).ToArray());
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;
    }
}
