using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Tests.Domain;

/// <summary>
/// CONT-01: a <see cref="GameId"/> can only name one direct child folder of the backup root. The
/// acceptance contract (BHV-IDS-001..007) pins the same rule through the driver; these tests pin
/// it at unit level, including the encoding corner cases the contract does not list.
/// </summary>
public sealed class GameIdTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "bunker-root");

    public static TheoryData<string> ValidIds =>
    [
        "witcher3", "a", "a-b", "2077", "console", "nulled", "com10", "lpt10", "con-fig", "-", "--a--",
    ];

    public static TheoryData<string> ReservedIds =>
    [
        "con", "prn", "aux", "nul", "com0", "com1", "com9", "lpt0", "lpt1", "lpt9",
    ];

    public static TheoryData<string> RejectedCharacters =>
    [
        "Witcher3", "../escape", "a/b", @"a\b", "with space", "with_underscore", "a.b", "a:b", "wîtcher", "a\u0000b", "a\tb",
    ];

    /// <summary>Look-alikes and non-BMP text; each must be rejected whole.</summary>
    public static TheoryData<string> EncodingCorpus =>
    [
        "\u00E9",
        "e\u0301",
        "\uFF21",
        "\uFF41bc",
        "\u212A",
        "\u0130stanbul",
        "\u0663",
        "game\u0663",
        "\U0001F3AE",
        "game-\U0001F3AE",
    ];

    public static TheoryData<string> EntryNameCorpus =>
    [
        "CON", "a.", "a ", @"C:x", @"..\x", "a:b",
    ];

    [Theory]
    [MemberData(nameof(ValidIds))]
    public void A_well_formed_id_is_created(string id)
    {
        GameId? created = GameId.Create(id);

        Assert.NotNull(created);
        Assert.Equal(id, created.Value);
        Assert.Equal(id, created.ToString());
        Assert.True(GameId.IsValid(id));
    }

    [Theory]
    [MemberData(nameof(RejectedCharacters))]
    public void An_id_with_a_character_outside_the_set_is_rejected(string id)
    {
        Assert.Null(GameId.Create(id));
        Assert.False(GameId.IsValid(id));
    }

    [Theory]
    [MemberData(nameof(ReservedIds))]
    public void A_reserved_device_name_is_rejected_even_though_its_characters_are_valid(string id)
    {
        Assert.Null(GameId.Create(id));
    }

    [Fact]
    public void Null_and_empty_ids_are_not_created()
    {
        Assert.Null(GameId.Create(null));
        Assert.Null(GameId.Create(string.Empty));
        Assert.False(GameId.IsValid(null));
        Assert.False(GameId.IsValid(string.Empty));
    }

    [Theory]
    [MemberData(nameof(EncodingCorpus))]
    public void Look_alike_and_non_ascii_text_is_rejected_by_Create(string id)
    {
        Assert.Null(GameId.Create(id));
    }

    [Theory]
    [MemberData(nameof(EncodingCorpus))]
    public void Derive_of_look_alike_and_non_ascii_text_is_empty_or_valid(string displayName)
    {
        string derived = GameId.Derive(displayName);

        Assert.True(derived.Length == 0 || GameId.IsValid(derived), $"Derive produced '{derived}'.");
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt", "the-witcher-3-wild-hunt")]
    [InlineData("  Cyberpunk 2077  ", "cyberpunk-2077")]
    [InlineData("A -- B", "a-b")]
    [InlineData("!!!", "")]
    [InlineData("", "")]
    public void Derive_lowercases_and_collapses_everything_outside_a_z_and_0_9(string displayName, string expected)
    {
        Assert.Equal(expected, GameId.Derive(displayName));
    }

    // Not a theory row: xUnit would round-trip a lone surrogate through its serializer and replace it.
    [Fact]
    public void An_unpaired_surrogate_is_rejected_and_derives_to_nothing()
    {
        Assert.Null(GameId.Create("\uD83C"));
        Assert.Null(GameId.Create("a\uDC00"));
        Assert.Equal("a", GameId.Derive("a\uD83C"));
    }

    [Fact]
    public void Derive_of_a_reserved_name_is_not_a_valid_id()
    {
        string derived = GameId.Derive("CON");

        Assert.Equal("con", derived);
        Assert.False(GameId.IsValid(derived));
    }

    [Fact]
    public void Derive_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => GameId.Derive(null!));
    }

    [Fact]
    public void Ids_with_equal_values_are_equal()
    {
        Assert.Equal(GameId.Create("abc"), GameId.Create("abc"));
    }

    // T-02-21: Path.Combine(root, id) must name a direct child of root for every id that passes
    // Create, whichever way it was obtained.
    [Fact]
    public void A_created_id_always_names_a_direct_child_of_the_root()
    {
        string[] candidates =
        [
            .. ValidIds.Select(row => row.Data),
            .. EncodingCorpus.Select(row => row.Data).Select(GameId.Derive),
            .. EntryNameCorpus.Select(row => row.Data).Select(GameId.Derive),
            .. EntryNameCorpus.Select(row => row.Data),
            .. RejectedCharacters.Select(row => row.Data).Select(GameId.Derive),
        ];

        int created = 0;
        foreach (string candidate in candidates)
        {
            GameId? id = GameId.Create(candidate);
            if (id is null)
            {
                continue;
            }

            created++;
            string combined = Path.Combine(Root, id.Value);
            Assert.Equal(Root, Path.GetDirectoryName(combined));
        }

        Assert.True(created >= ValidIds.Count, "The valid ids themselves must be created.");
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-030")]
    public void A_very_long_name_derives_an_id_that_can_be_a_folder_name()
    {
        string derived = GameId.Derive(new string('a', 99) + " " + new string('b', 300));

        Assert.Equal(new string('a', 99), derived);
        Assert.True(GameId.IsValid(derived));
    }
}
