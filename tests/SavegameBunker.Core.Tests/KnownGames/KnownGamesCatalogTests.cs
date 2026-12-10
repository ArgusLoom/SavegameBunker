using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.KnownGames;

/// <summary>
/// The v1.0.2 <c>KnownGamesCatalogTests</c> ported to the v2 types (ARCH-07; BHV-UI-038,
/// BHV-SCAN-001). Method names and assertions are v1's; only the calls changed:
/// <c>FindExact</c> for <c>TryExactMatch</c>, <see cref="GameId.IsValid"/> for <c>IdSlug.IsSafe</c>
/// and the injected <see cref="PathResolver"/> for v1's static resolver. The last test is new and
/// pins the embedded table to the reviewed legacy file (T-02-28).
/// </summary>
public sealed class KnownGamesCatalogTests
{
    // v1.0.2 expected a mixed list here. The shipped table has since grown, so eight entries now tie at
    // match index 0 and the alphabetical tie-break fills the page; the position-first rule is asserted
    // below over an explicit table (adapted from the old table, intent unchanged).
    private static readonly string[] WarRanking =
    [
        "Total War: WARHAMMER II", // alias "Warhammer 2" matches at index 0
        "Warcraft I Remastered",
        "Warcraft II Remastered",
        "Warcraft III: Reforged",
        "Warcraft III: Reign of Chaos",
        "Wargame: Red Dragon",
        "Warhammer 40,000: Battle Sister",
        "Warhammer 40,000: Boltgun - Words of Vengeance",
    ];

    private static readonly string[] SingleAlias = ["TG"];

    [Fact]
    public void All_has_at_least_fifty_entries()
    {
        Assert.True(KnownGamesCatalog.All.Count >= 50);
    }

    [Fact]
    public void Every_entry_has_a_non_blank_display_name_and_template()
    {
        foreach (var game in KnownGamesCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(game.DisplayName), "A shipped entry has a blank display name.");
            Assert.False(string.IsNullOrWhiteSpace(game.SaveDirTemplate), $"{game.DisplayName} has a blank save folder template.");
        }
    }

    [Fact]
    public void Every_template_resolves_without_an_unresolved_variable_error()
    {
        // Synthetic folders under the host's temp path so the resolved paths are rooted on
        // Windows and on Linux alike; nothing is read from the machine.
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "sgb-known-folders"));
        var paths = EngineServices.Create(new KnownFolderValues(
            Documents: Path.Combine(root, "Documents"),
            SavedGames: Path.Combine(root, "Saved Games"),
            AppData: Path.Combine(root, "AppData", "Roaming"),
            LocalAppData: Path.Combine(root, "AppData", "Local"),
            UserProfile: root)).Paths;

        Assert.NotEmpty(KnownGamesCatalog.All);

        foreach (var game in KnownGamesCatalog.All)
        {
            var resolved = paths.Resolve(game.SaveDirTemplate, null);
            Assert.True(resolved.IsSuccess, $"{game.DisplayName}: \"{game.SaveDirTemplate}\" did not resolve — {resolved.Error?.Code}");
        }
    }

    [Fact]
    public void Every_non_ascii_display_name_has_at_least_one_ascii_only_alias()
    {
        foreach (var game in KnownGamesCatalog.All)
        {
            if (game.DisplayName.All(IsAscii))
            {
                continue;
            }

            Assert.True(
                game.Aliases.Any(alias => alias.All(IsAscii)),
                $"{game.DisplayName} contains a non-ASCII character but has no ASCII-only alias.");
        }
    }

    private static bool IsAscii(char c) => c <= 127;

    [Fact]
    public void Find_matches_a_known_title_by_substring()
    {
        var results = KnownGamesCatalog.Find("witch", 8);

        Assert.Contains(results, g => g.DisplayName == "The Witcher 3: Wild Hunt");
    }

    [Fact]
    public void Find_is_case_insensitive()
    {
        var lower = KnownGamesCatalog.Find("witch", 8);
        var upper = KnownGamesCatalog.Find("WITCH", 8);

        Assert.Equal(lower.Select(g => g.DisplayName), upper.Select(g => g.DisplayName));
        Assert.Contains(upper, g => g.DisplayName == "The Witcher 3: Wild Hunt");
    }

    [Fact]
    public void An_entry_matched_only_through_an_alias_is_returned()
    {
        var results = KnownGamesCatalog.Find("tw3", 8);

        Assert.Contains(results, g => g.DisplayName == "The Witcher 3: Wild Hunt");
    }

    [Fact]
    public void TryExactMatch_hits_a_display_name()
    {
        var game = KnownGamesCatalog.FindExact("The Witcher 3: Wild Hunt");

        Assert.NotNull(game);
        Assert.Equal("The Witcher 3: Wild Hunt", game.DisplayName);
    }

    [Fact]
    public void TryExactMatch_hits_an_alias()
    {
        var game = KnownGamesCatalog.FindExact("Oblivion");

        Assert.NotNull(game);
        Assert.Equal("The Elder Scrolls IV: Oblivion", game.DisplayName);
    }

    [Fact]
    public void TryExactMatch_ignores_a_substring()
    {
        var game = KnownGamesCatalog.FindExact("witch");

        Assert.Null(game);
    }

    [Fact]
    public void Earlier_match_position_ranks_first_and_ties_break_alphabetically()
    {
        var results = KnownGamesCatalog.Find("war", 8).Select(g => g.DisplayName).ToList();

        Assert.Equal(WarRanking, results);

        // Position first, name second, over a table the test controls.
        KnownGame[] table =
        [
            new() { DisplayName = "Zeta war", SaveDirTemplate = "x" },
            new() { DisplayName = "Beta War", SaveDirTemplate = "x" },
            new() { DisplayName = "Alpha game", Aliases = ["a war"], SaveDirTemplate = "x" },
            new() { DisplayName = "War Alpha", SaveDirTemplate = "x" },
            new() { DisplayName = "Unrelated", SaveDirTemplate = "x" },
        ];
        Assert.Equal(
            ["War Alpha", "Alpha game", "Beta War", "Zeta war"],
            KnownGamesCatalog.Rank(table, "war", 8).Select(g => g.DisplayName));
    }

    [Fact]
    public void Find_returns_at_most_max_entries_even_when_more_match()
    {
        var results = KnownGamesCatalog.Find("e", 8);

        Assert.Equal(8, results.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_query_returns_no_suggestions(string query)
    {
        Assert.Empty(KnownGamesCatalog.Find(query, 8));
    }

    [Fact]
    public void Query_matching_nothing_returns_an_empty_list_not_null()
    {
        var results = KnownGamesCatalog.Find("zzzznosuchgame", 8);

        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Fact]
    public void Missing_embedded_resource_degrades_to_an_empty_list()
    {
        var result = KnownGamesCatalog.LoadFrom(null);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void Malformed_resource_stream_degrades_to_an_empty_list_rather_than_throwing()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not valid json"));

        var result = KnownGamesCatalog.LoadFrom(stream);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void Well_formed_stream_deserializes_into_known_games()
    {
        var json = """
            [
              { "displayName": "Test Game", "aliases": ["TG"], "saveDirTemplate": "%DOCUMENTS%/Test Game" }
            ]
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var result = KnownGamesCatalog.LoadFrom(stream);

        var game = Assert.Single(result);
        Assert.Equal("Test Game", game.DisplayName);
        Assert.Equal("%DOCUMENTS%/Test Game", game.SaveDirTemplate);
        Assert.Equal(SingleAlias, game.Aliases);
    }

    [Fact]
    public void Every_entry_has_a_non_blank_id()
    {
        // Opened with NotEmpty: the catalog degrades a corrupt embedded resource to an empty list
        // by design, and a per-entry loop over nothing would otherwise assert nothing and pass
        // vacuously.
        Assert.NotEmpty(KnownGamesCatalog.All);

        foreach (var game in KnownGamesCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(game.Id), $"{game.DisplayName} has a blank id.");
        }
    }

    [Fact]
    public void Every_id_is_safe_because_it_names_a_backup_folder()
    {
        Assert.NotEmpty(KnownGamesCatalog.All);

        foreach (var game in KnownGamesCatalog.All)
        {
            Assert.True(GameId.IsValid(game.Id), $"{game.DisplayName}: \"{game.Id}\" is not a safe id.");

            // GameId.IsValid is a shared rule a future requirement could widen (an underscore, a
            // dot). This shipped table's character set is a narrower promise than "whatever
            // IsValid currently permits": these ids name backup folders on machines this project
            // will never see, so the character set is asserted directly rather than only by
            // delegating to IsValid.
            foreach (var c in game.Id)
            {
                var ok = c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '-';
                Assert.True(ok, $"{game.DisplayName}: \"{game.Id}\" contains a character outside a-z0-9-.");
            }
        }
    }

    [Fact]
    public void Ids_are_unique_across_the_table_ignoring_case()
    {
        Assert.NotEmpty(KnownGamesCatalog.All);

        var collisions = KnownGamesCatalog.All
            .GroupBy(game => game.Id, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => string.Join(", ", group.Select(g => g.DisplayName)))
            .ToList();

        Assert.True(collisions.Count == 0, $"Colliding ids: {string.Join(" | ", collisions)}");
    }

    [Fact]
    public void The_embedded_table_is_byte_identical_to_the_reviewed_legacy_file()
    {
        var legacy = Path.Combine(RepoPaths.Legacy, "SavegameBunker", "Data", "known-games.json");
        using var embedded = typeof(KnownGamesCatalog).Assembly
            .GetManifestResourceStream("SavegameBunker.Core.KnownGames.known-games.json");
        Assert.NotNull(embedded);

        var embeddedHash = Convert.ToHexString(SHA256.HashData(embedded));
        var legacyHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(legacy)));

        Assert.Equal(legacyHash, embeddedHash);
    }
}
