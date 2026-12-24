using System.Text;

namespace SavegameBunker.Core.KnownGames;

/// <summary>One game the typed text matches.</summary>
/// <param name="Game">The table entry.</param>
/// <param name="MatchedAlias">The alias the text matched, as the table writes it; null when the name matched.</param>
/// <param name="Found">Whether this PC has save data for the game.</param>
/// <param name="StartsWith">Whether the matched name or alias starts with the typed text.</param>
public sealed record RankedGame(KnownGame Game, string? MatchedAlias, bool Found, bool StartsWith);

/// <summary>The suggestions for a typed text.</summary>
/// <param name="Shown">The first matches in rank order, no more than were asked for.</param>
/// <param name="Total">How many entries match, shown or not.</param>
public sealed record RankedGames(IReadOnlyList<RankedGame> Shown, int Total);

/// <summary>
/// The order of the known-games suggestions under the name of Add a game (06-UI-SPEC section 10, APP-13,
/// BHV-SCAN-106 to 108). <see cref="KnownGamesCatalog.Find"/> keeps v1's order.
/// </summary>
public static class KnownGamesRanking
{
    private static readonly string[] Articles = ["the ", "a ", "an "];

    /// <summary>
    /// The form of a name or a typed text that is compared: Unicode form C, lower case, without punctuation
    /// and symbols, one space between words, without one leading article. Accents stay, because folding them
    /// would merge names that differ on purpose.
    /// </summary>
    /// <param name="text">A name, an alias or a typed text.</param>
    public static string Normalise(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Fold(text, spaced: false);
    }

    // With spaced, punctuation and symbols part words instead of vanishing: "Spider-Man" is "spider man" and not "spiderman".
    private static string Fold(string text, bool spaced)
    {
        // Half of a surrogate pair, which a text field can hold, makes Normalize throw. As a rune it is U+FFFD, a symbol.
        string valid = string.Concat(text.EnumerateRunes());
        var kept = new StringBuilder(valid.Length);
        foreach (char character in valid.Normalize(NormalizationForm.FormC))
        {
            if (!char.IsPunctuation(character) && !char.IsSymbol(character))
            {
                kept.Append(char.ToLowerInvariant(character));
            }
            else if (spaced)
            {
                kept.Append(' ');
            }
        }

        // A null separator splits at every kind of white space.
        string joined = string.Join(' ', kept.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        string? article = Articles.FirstOrDefault(candidate => joined.StartsWith(candidate, StringComparison.Ordinal));
        return article is null ? joined : joined[article.Length..];
    }

    /// <summary>
    /// The entries whose name or one alias contains <paramref name="query"/>: those found on this PC first,
    /// then those that start with it, then by display name ignoring case, then by id. The order is complete,
    /// so the same text always gives the same list and the popup does not reshuffle as the probe of this PC
    /// answers.
    /// </summary>
    /// <param name="table">The known-games table.</param>
    /// <param name="query">The typed text; one with nothing to compare gives no suggestion.</param>
    /// <param name="foundIds">The ids of the games with save data on this PC.</param>
    /// <param name="max">How many to show at most.</param>
    public static RankedGames Rank(IReadOnlyList<KnownGame> table, string query, IReadOnlySet<string> foundIds, int max)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(foundIds);

        string wanted = Normalise(query);
        string wantedSpaced = Fold(query, spaced: true);
        if (wanted.Length == 0)
        {
            return new RankedGames([], 0);
        }

        List<RankedGame> matches = [];
        foreach (KnownGame game in table)
        {
            if (Match(game, wanted, wantedSpaced, foundIds.Contains(game.Id)) is { } match)
            {
                matches.Add(match);
            }
        }

        return new RankedGames(
            [
                .. matches
                    .OrderByDescending(match => match.Found)
                    .ThenByDescending(match => match.StartsWith)
                    .ThenBy(match => match.Game.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(match => match.Game.Id, StringComparer.Ordinal)
                    .Take(max),
            ],
            matches.Count);
    }

    // Where the typed text is in a name, or -1. "spiderman", "spider man" and "spider-man" all find "Spider-Man".
    private static int IndexIn(string name, string wanted, string wantedSpaced)
    {
        int joined = Normalise(name).IndexOf(wanted, StringComparison.Ordinal);
        int spaced = Fold(name, spaced: true).IndexOf(wantedSpaced, StringComparison.Ordinal);
        return joined < 0 ? spaced : spaced < 0 ? joined : Math.Min(joined, spaced);
    }

    // The name wins over an alias. Of several aliases, one that starts with the text wins over one that only contains it.
    private static RankedGame? Match(KnownGame game, string wanted, string wantedSpaced, bool found)
    {
        int inName = IndexIn(game.DisplayName, wanted, wantedSpaced);
        if (inName >= 0)
        {
            return new RankedGame(game, null, found, inName == 0);
        }

        string? containing = null;
        foreach (string alias in game.Aliases)
        {
            int index = IndexIn(alias, wanted, wantedSpaced);
            if (index == 0)
            {
                return new RankedGame(game, alias, found, true);
            }

            if (index > 0)
            {
                containing ??= alias;
            }
        }

        return containing is null ? null : new RankedGame(game, containing, found, false);
    }
}
