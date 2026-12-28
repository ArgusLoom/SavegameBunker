using SavegameBunker.Core.KnownGames;

namespace SavegameBunker.Core.Tests.KnownGames;

/// <summary>
/// The order and the text folding of the Add a game type-ahead (06-UI-SPEC section 10, APP-13).
/// Every test but the first two builds its own table, so the bundled one can grow without breaking them.
/// </summary>
public sealed class KnownGamesRankingTests
{
    private static readonly IReadOnlySet<string> NoneFound = new HashSet<string>();

    private static KnownGame Entry(string id, string name, params string[] aliases) => new()
    {
        Id = id,
        DisplayName = name,
        Aliases = aliases,
    };

    private static string[] Ids(RankedGames ranked) => [.. ranked.Shown.Select(match => match.Game.Id)];

    [Theory]
    [InlineData("witcher")]
    [InlineData("witcher 3 wild")]
    [InlineData("  The WITCHER 3: Wild ")]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void A_leading_article_punctuation_and_case_are_ignored(string query)
    {
        RankedGames ranked = KnownGamesRanking.Rank(KnownGamesCatalog.All, query, NoneFound, 8);

        RankedGame match = Assert.Single(ranked.Shown, shown => shown.Game.DisplayName == "The Witcher 3: Wild Hunt");
        Assert.True(match.StartsWith);
        Assert.Null(match.MatchedAlias);
    }

    [Theory]
    [InlineData("spider man")]
    [InlineData("Spider-Man")]
    [InlineData("spiderman")]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void A_hyphen_may_be_typed_as_it_is_as_a_space_or_left_out(string query)
    {
        KnownGame[] table = [Entry("friend-or-foe", "Spider-Man: Friend or Foe"), Entry("other", "Spider Solitaire")];

        RankedGame match = Assert.Single(KnownGamesRanking.Rank(table, query, NoneFound, 8).Shown);

        Assert.Equal("friend-or-foe", match.Game.Id);
        Assert.True(match.StartsWith);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void Half_of_a_surrogate_pair_in_the_text_is_ignored()
    {
        KnownGame[] table = [Entry("abzu", "Abzu")];

        Assert.Single(KnownGamesRanking.Rank(table, "ab\uD83D", NoneFound, 8).Shown);
        Assert.Empty(KnownGamesRanking.Rank(table, "\uD83D", NoneFound, 8).Shown);
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt", "witcher 3 wild hunt")]
    [InlineData("A  Plague\tTale\u2122", "plague tale")]
    [InlineData("An Untitled + Game", "untitled game")]
    [InlineData("Theatre Anno", "theatre anno")]
    [InlineData("The", "the")]
    [InlineData("!!!", "")]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void Normalise_folds_a_text_to_what_is_compared(string text, string expected) =>
        Assert.Equal(expected, KnownGamesRanking.Normalise(text));

    [Fact]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void Accents_are_compared_without_regard_to_case_or_Unicode_form_and_are_not_folded()
    {
        KnownGame[] table = [Entry("pokemon-like", "Pok\u00e9mon")];

        Assert.Empty(KnownGamesRanking.Rank(table, "pokemon", NoneFound, 8).Shown);
        Assert.Single(KnownGamesRanking.Rank(table, "POK\u00c9MON", NoneFound, 8).Shown);
        Assert.Single(KnownGamesRanking.Rank(table, "poke\u0301mon", NoneFound, 8).Shown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void A_match_through_an_alias_reports_the_alias_as_the_table_writes_it_and_the_name_wins()
    {
        KnownGame[] table = [Entry("tw", "Total War: WARHAMMER II", "Mortal Empires", "The Warhammer 2!")];

        RankedGame byAlias = Assert.Single(KnownGamesRanking.Rank(table, "warhammer 2", NoneFound, 8).Shown);
        RankedGame byName = Assert.Single(KnownGamesRanking.Rank(table, "warhammer", NoneFound, 8).Shown);

        Assert.Equal("The Warhammer 2!", byAlias.MatchedAlias);
        Assert.True(byAlias.StartsWith);
        Assert.Null(byName.MatchedAlias);
        Assert.False(byName.StartsWith);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-106")]
    public void Of_several_matching_aliases_the_one_that_starts_with_the_text_is_reported()
    {
        KnownGame[] table = [Entry("x", "Some Name", "Old quest", "Quest for Glory")];

        RankedGame match = Assert.Single(KnownGamesRanking.Rank(table, "quest", NoneFound, 8).Shown);

        Assert.Equal("Quest for Glory", match.MatchedAlias);
        Assert.True(match.StartsWith);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-107")]
    public void Games_found_on_this_PC_come_first_then_names_that_start_with_the_text_then_the_rest()
    {
        KnownGame[] table =
        [
            Entry("contains", "Ancient Star"),
            Entry("starts", "Starfield"),
            Entry("found-contains", "Lone Star"),
            Entry("found-starts", "Stardew Valley"),
            Entry("no-match", "Portal"),
        ];

        RankedGames ranked = KnownGamesRanking.Rank(table, "star", new HashSet<string> { "found-contains", "found-starts", "no-match" }, 8);

        Assert.Equal(["found-starts", "found-contains", "starts", "contains"], Ids(ranked));
        Assert.Equal([true, true, false, false], ranked.Shown.Select(match => match.Found));
        Assert.Equal([true, false, true, false], ranked.Shown.Select(match => match.StartsWith));
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-107")]
    public void Equal_rank_is_ordered_by_name_ignoring_case_and_then_by_id()
    {
        KnownGame[] table =
        [
            Entry("charlie", "Charlie save"),
            Entry("alpha-b", "alpha save"),
            Entry("bravo", "Bravo save"),
            Entry("alpha-a", "Alpha save"),
        ];

        RankedGames ranked = KnownGamesRanking.Rank(table, "save", NoneFound, 8);

        Assert.Equal(["alpha-a", "alpha-b", "bravo", "charlie"], Ids(ranked));
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-108")]
    public void No_more_than_the_requested_number_is_shown_and_the_total_counts_every_match()
    {
        KnownGame[] table = [.. Enumerable.Range(10, 20).Select(number => Entry($"g{number}", $"Game {number}"))];

        RankedGames ranked = KnownGamesRanking.Rank(table, "game", NoneFound, 8);

        Assert.Equal(["g10", "g11", "g12", "g13", "g14", "g15", "g16", "g17"], Ids(ranked));
        Assert.Equal(20, ranked.Total);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [Trait("Behavior", "BHV-SCAN-108")]
    public void A_text_with_nothing_to_compare_gives_nothing(string query)
    {
        RankedGames ranked = KnownGamesRanking.Rank([Entry("x", "Some Game!!!")], query, NoneFound, 8);

        Assert.Empty(ranked.Shown);
        Assert.Equal(0, ranked.Total);
    }
}
