namespace SavegameBunker.Core.KnownGames;

public sealed record RankedGame(KnownGame Game, string? MatchedAlias, bool Found, bool StartsWith);

public sealed record RankedGames(IReadOnlyList<RankedGame> Shown, int Total);

public static class KnownGamesRanking
{
    public static string Normalise(string text) => text;

    public static RankedGames Rank(IReadOnlyList<KnownGame> table, string query, IReadOnlySet<string> foundIds, int max) =>
        new([], 0);
}
