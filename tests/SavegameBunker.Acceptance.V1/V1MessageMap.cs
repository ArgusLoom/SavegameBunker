using System.Text.RegularExpressions;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// One known v1 message and the code it maps to. A rule matches by <paramref name="Exact"/> text
/// (ordinal) or by <paramref name="Pattern"/> (a regular expression that must match the whole message).
/// </summary>
/// <param name="Code">The neutral code the message means.</param>
/// <param name="Exact">The literal v1 message, or null when the rule uses a pattern.</param>
/// <param name="Pattern">A regular expression for messages with variable parts, or null.</param>
/// <param name="Source">The v1 line that produces the message, written <c>path#Lx@v1.0.2</c>.</param>
public sealed record MessageRule<TCode>(TCode Code, string? Exact, string? Pattern, string Source);

/// <summary>
/// Raised when a v1 message maps to no rule or to more than one. It is a test failure on purpose:
/// the driver must never guess what unfamiliar v1 text means.
/// </summary>
public sealed class UnmappedV1MessageException : Exception
{
    /// <summary>Creates the exception for a message that matched <paramref name="matchCount"/> rules.</summary>
    public UnmappedV1MessageException(string? v1Message, int matchCount)
        : base(Describe(v1Message, matchCount))
    {
        V1Message = v1Message;
        MatchCount = matchCount;
    }

    /// <summary>The message that could not be mapped.</summary>
    public string? V1Message { get; }

    /// <summary>How many rules matched it: 0 for unknown text, more than 1 for an ambiguous table.</summary>
    public int MatchCount { get; }

    private static string Describe(string? message, int matchCount) =>
        matchCount == 0
            ? $"No rule maps the v1 message \"{message}\". Add a rule that cites its v1 source line, or fix the driver."
            : $"{matchCount} rules map the v1 message \"{message}\". Make the rules disjoint.";
}

/// <summary>
/// The known-message matching engine of <see cref="V1Driver"/> (KNOW-05). The rules themselves live
/// in each slice's <c>V1Driver.&lt;Slice&gt;.cs</c>; this file is only the engine.
/// </summary>
/// <remarks>
/// Derivation order in the driver: an exception is a test failure and is never mapped, then
/// <c>Cancelled</c>, then <c>Success</c>/<c>HasWarning</c>/the archive suffix/skipped paths, then
/// filesystem state, and only then this map. v1 reports some failures as prose only, so the map is
/// the last resort, and it fails closed: unknown, empty, case-variant and ambiguous text all throw.
/// </remarks>
public static class V1MessageMap
{
    /// <summary>Returns the code of the single rule that matches <paramref name="message"/>.</summary>
    /// <exception cref="UnmappedV1MessageException">No rule, or more than one rule, matches.</exception>
    public static TCode Map<TCode>(IReadOnlyList<MessageRule<TCode>> rules, string? message)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (string.IsNullOrEmpty(message))
        {
            throw new UnmappedV1MessageException(message, 0);
        }

        var matches = rules.Where(rule => Matches(rule, message)).ToList();
        return matches.Count == 1
            ? matches[0].Code
            : throw new UnmappedV1MessageException(message, matches.Count);
    }

    private static bool Matches<TCode>(MessageRule<TCode> rule, string message) =>
        (rule.Exact is not null && string.Equals(rule.Exact, message, StringComparison.Ordinal))
        || (rule.Pattern is not null
            && Regex.IsMatch(message, @"\A(?:" + rule.Pattern + @")\z", RegexOptions.CultureInvariant | RegexOptions.Singleline));
}
