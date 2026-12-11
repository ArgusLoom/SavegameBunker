using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// What the Find Games scan offers: which known games have saves on this machine, which it leaves
/// out because their save folder is shared or the catalog already holds them, and what it reports
/// about each hit. Asserted through <see cref="IScanDriver"/> only. Every known-games table is built
/// by the test with templates that point into its own <see cref="TestWorld"/> root (absolute paths,
/// forward slashes), so the user's real known-games table and real save folders are never read.
/// Results compare as sets of game ids; the two tests that pin the order the window lists games in
/// say so where they do.
/// </summary>
public abstract class ScanContract : AcceptanceContract
{
    [Fact]
    [Trait("Behavior", "BHV-SCAN-001")]
    [Trait("Slice", "Scan")]
    public void A_directory_holding_one_file_produces_exactly_one_hit_matching_the_fixture_tree()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("elden-ring", "save.dat"), "abc");
        var table = new[] { EntryFor("elden-ring", "Elden Ring", Slashes(world.Root.Combine("elden-ring"))) };

        var outcome = driver.Scan(table, []);

        var hit = Assert.Single(outcome.Hits);
        Assert.Equal(1, hit.FileCount);
        Assert.Equal(3, hit.TotalBytes);
        Assert.Equal(Path.GetFullPath(Path.Combine(world.Root.Path, "elden-ring")), hit.ResolvedPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-002")]
    [Trait("Slice", "Scan")]
    public void A_hits_game_carries_the_table_entrys_stored_id_unchanged()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("hades-2", "save.dat"), "x");
        var table = new[] { EntryFor("hades-2", "Hades II", Slashes(world.Root.Combine("hades-2"))) };

        var outcome = driver.Scan(table, []);

        var hit = Assert.Single(outcome.Hits);
        Assert.Equal("hades-2", hit.GameId);
    }

    // The one order the contract pins: the Find Games window lists hits by display name, whatever
    // order the table is in. The ids run opposite to the display names (and the table order is neither),
    // so an engine that sorted by id or kept the table order would fail.
    [Fact]
    [Trait("Behavior", "BHV-SCAN-003")]
    [Trait("Slice", "Scan")]
    public void Hits_are_sorted_by_display_name_regardless_of_the_tables_own_order()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("c", "save.dat"), "x");
        world.WriteFile(Path.Combine("b", "save.dat"), "x");
        world.WriteFile(Path.Combine("a", "save.dat"), "x");
        var table = new[]
        {
            EntryFor("first", "Charlie Game", FixtureDir(world, "c")),
            EntryFor("third", "Alpha Game", FixtureDir(world, "a")),
            EntryFor("second", "Bravo Game", FixtureDir(world, "b")),
        };

        var outcome = driver.Scan(table, []);

        Assert.Equal(["third", "second", "first"], outcome.Hits.Select(hit => hit.GameId));
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-004")]
    [Trait("Slice", "Scan")]
    public void An_existing_directory_holding_no_file_anywhere_in_its_tree_yields_zero_hits()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var table = new[] { EntryFor("empty-game", "Empty Game", FixtureDir(world, "empty")) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-005")]
    [Trait("Slice", "Scan")]
    public void A_directory_holding_zero_files_but_one_empty_subdirectory_still_yields_zero_hits()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var template = FixtureDir(world, "with-empty-subdir");
        Directory.CreateDirectory(world.Root.Combine("with-empty-subdir", "sub"));
        var table = new[] { EntryFor("empty-sub-game", "Empty Sub Game", template) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-006")]
    [Trait("Slice", "Scan")]
    public void A_template_pointing_at_a_directory_that_does_not_exist_yields_zero_hits()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var table = new[] { EntryFor("missing-game", "Missing Game", Slashes(world.Root.Combine("does-not-exist"))) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-007")]
    [Trait("Slice", "Scan")]
    public void A_template_with_an_unknown_variable_yields_zero_hits_and_does_not_abort_the_other_entries()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("good", "save.dat"), "x");
        var table = new[]
        {
            EntryFor("bad-game", "Bad Game", "%NOSUCHVAR%/x"),
            EntryFor("good-game", "Good Game", FixtureDir(world, "good")),
        };

        var outcome = driver.Scan(table, []);

        var hit = Assert.Single(outcome.Hits);
        Assert.Equal("good-game", hit.GameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-008")]
    [Trait("Slice", "Scan")]
    public void A_table_entry_with_an_empty_id_is_skipped_even_though_its_directory_holds_files()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("blank-id", "save.dat"), "x");
        var table = new[] { EntryFor("", "Blank Id Game", FixtureDir(world, "blank-id")) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-009")]
    [Trait("Slice", "Scan")]
    public void A_table_entry_with_a_traversal_id_is_skipped_even_though_its_directory_holds_files()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("escape-id", "save.dat"), "x");
        var table = new[] { EntryFor("../escape", "Escape Game", FixtureDir(world, "escape-id")) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-010")]
    [Trait("Slice", "Scan")]
    public void A_table_entry_with_an_uppercase_and_spaced_id_is_skipped_for_the_same_reason()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("elden-ring-id", "save.dat"), "x");
        var table = new[] { EntryFor("Elden Ring", "Elden Ring", FixtureDir(world, "elden-ring-id")) };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-011")]
    [Trait("Slice", "Scan")]
    public void A_table_with_two_independent_collision_groups_and_one_lone_entry_hits_only_the_lone_entry()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("shared-a", "save.dat"), "x");
        world.WriteFile(Path.Combine("shared-b", "save.dat"), "x");
        world.WriteFile(Path.Combine("lone", "save.dat"), "x");
        var sharedTemplateA = FixtureDir(world, "shared-a");
        var sharedTemplateB = FixtureDir(world, "shared-b");
        var table = new[]
        {
            EntryFor("shared-a-1", "Shared A One", sharedTemplateA),
            EntryFor("shared-a-2", "Shared A Two", sharedTemplateA),
            EntryFor("shared-b-1", "Shared B One", sharedTemplateB),
            EntryFor("shared-b-2", "Shared B Two", sharedTemplateB),
            EntryFor("shared-b-3", "Shared B Three", sharedTemplateB),
            EntryFor("lone-game", "Lone Game", FixtureDir(world, "lone")),
        };

        var outcome = driver.Scan(table, []);

        var hit = Assert.Single(outcome.Hits);
        Assert.Equal("lone-game", hit.GameId);
        AssertSameIds(["shared-a-1", "shared-a-2", "shared-b-1", "shared-b-2", "shared-b-3"], outcome.SkippedSharedIds);
    }

    // The second pinned order: the window's [Details] disclosure lists skipped games by display name.
    // Ids run opposite to the display names here too.
    [Fact]
    [Trait("Behavior", "BHV-SCAN-012")]
    [Trait("Slice", "Scan")]
    public void SkippedShared_comes_back_sorted_by_display_name_regardless_of_the_tables_own_order()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var sharedTemplate = FixtureDir(world, "shared-order");
        var table = new[]
        {
            EntryFor("first", "Charlie Game", sharedTemplate),
            EntryFor("second", "Bravo Game", sharedTemplate),
            EntryFor("third", "Alpha Game", sharedTemplate),
        };

        var outcome = driver.Scan(table, []);

        Assert.Equal(["third", "second", "first"], outcome.SkippedSharedIds);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-013")]
    [Trait("Slice", "Scan")]
    public void Two_entries_whose_templates_differ_only_by_letter_case_are_both_treated_as_shared()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var template = FixtureDir(world, "shared-case");
        var table = new[]
        {
            EntryFor("shared-case-1", "Shared Case One", template),
            EntryFor("shared-case-2", "Shared Case Two", template.ToUpperInvariant()),
        };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
        AssertSameIds(["shared-case-1", "shared-case-2"], outcome.SkippedSharedIds);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-014")]
    [Trait("Slice", "Scan")]
    public void A_shared_template_entry_whose_directory_does_not_exist_is_still_reported_as_skipped()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var template = Slashes(world.Root.Combine("shared-missing"));
        var table = new[]
        {
            EntryFor("shared-missing-1", "Shared Missing One", template),
            EntryFor("shared-missing-2", "Shared Missing Two", template),
        };

        var outcome = driver.Scan(table, []);

        Assert.Empty(outcome.Hits);
        AssertSameIds(["shared-missing-1", "shared-missing-2"], outcome.SkippedSharedIds);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-015")]
    [Trait("Slice", "Scan")]
    public void A_table_entry_whose_resolved_path_matches_a_catalog_entrys_resolved_path_is_already_known()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("already-known-path", "save.dat"), "x");
        var dirPath = world.Root.Combine("already-known-path");
        var catalog = new[] { GameFor("existing-game", "Existing Game", dirPath.Replace('/', '\\')) };
        var table = new[] { EntryFor("new-id", "New Game", Slashes(dirPath)) };

        var outcome = driver.Scan(table, catalog);

        Assert.Empty(outcome.Hits);
        Assert.Equal(1, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-016")]
    [Trait("Slice", "Scan")]
    public void A_trailing_separator_on_either_side_does_not_prevent_the_already_known_match()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("trailing-sep", "save.dat"), "x");
        var dirPath = world.Root.Combine("trailing-sep");
        var catalog = new[] { GameFor("existing-trailing", "Existing Trailing", Slashes(dirPath) + "/") };
        var table = new[] { EntryFor("new-trailing", "New Trailing", Slashes(dirPath)) };

        var outcome = driver.Scan(table, catalog);

        Assert.Empty(outcome.Hits);
        Assert.Equal(1, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-017")]
    [Trait("Slice", "Scan")]
    public void A_table_entry_whose_id_matches_a_catalog_entrys_id_case_insensitively_is_already_known()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("elden-ring-dir", "save.dat"), "x");
        var template = FixtureDir(world, "elden-ring-dir");
        var catalog = new[] { GameFor("Elden-Ring", "Elden Ring", FixtureDir(world, "catalog-elden-ring")) };
        var table = new[] { EntryFor("elden-ring", "Elden Ring", template) };

        var outcome = driver.Scan(table, catalog);

        Assert.Empty(outcome.Hits);
        Assert.Equal(1, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-018")]
    [Trait("Slice", "Scan")]
    public void An_entry_matching_by_both_path_and_id_counts_once_not_twice()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("both-match", "save.dat"), "x");
        var template = FixtureDir(world, "both-match");
        var catalog = new[] { GameFor("both-match-game", "Both Match Game", template) };
        var table = new[] { EntryFor("both-match-game", "Both Match Game", template) };

        var outcome = driver.Scan(table, catalog);

        Assert.Empty(outcome.Hits);
        Assert.Equal(1, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-019")]
    [Trait("Slice", "Scan")]
    public void A_catalog_entry_whose_own_template_does_not_resolve_does_not_suppress_unrelated_hits()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("unrelated-hit", "save.dat"), "x");
        var template = FixtureDir(world, "unrelated-hit");
        var catalog = new[] { GameFor("broken-catalog-entry", "Broken", "%NOSUCHVAR%/x") };
        var table = new[] { EntryFor("unrelated-game", "Unrelated Game", template) };

        var outcome = driver.Scan(table, catalog);

        var hit = Assert.Single(outcome.Hits);
        Assert.Equal("unrelated-game", hit.GameId);
        Assert.Equal(0, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-020")]
    [Trait("Slice", "Scan")]
    public void An_empty_catalog_suppresses_nothing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("empty-catalog-hit", "save.dat"), "x");
        var table = new[] { EntryFor("empty-catalog-game", "Empty Catalog Game", FixtureDir(world, "empty-catalog-hit")) };

        var outcome = driver.Scan(table, []);

        Assert.Single(outcome.Hits);
        Assert.Equal(0, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-021")]
    [Trait("Slice", "Scan")]
    public void An_entry_that_is_both_shared_and_already_known_is_reported_only_as_shared()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var sharedTemplate = FixtureDir(world, "shared-and-known");
        var catalog = new[] { GameFor("catalog-game", "Catalog Game", sharedTemplate) };
        var table = new[]
        {
            EntryFor("shared-1", "Shared One", sharedTemplate),
            EntryFor("shared-2", "Shared Two", sharedTemplate),
        };

        var outcome = driver.Scan(table, catalog);

        AssertSameIds(["shared-1", "shared-2"], outcome.SkippedSharedIds);
        Assert.Equal(0, outcome.SkippedAlreadyKnown);
    }

    [Fact]
    [Trait("Behavior", "BHV-SCAN-022")]
    [Trait("Slice", "Scan")]
    public void Running_scan_twice_over_unchanged_inputs_returns_an_equal_result()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        world.WriteFile(Path.Combine("idempotent-hit", "save.dat"), "x");
        var hitTemplate = FixtureDir(world, "idempotent-hit");
        var sharedTemplate = FixtureDir(world, "idempotent-shared");
        var catalog = new[] { GameFor("existing", "Existing", FixtureDir(world, "idempotent-existing")) };
        var table = new[]
        {
            EntryFor("hit-game", "Hit Game", hitTemplate),
            EntryFor("shared-1", "Shared One", sharedTemplate),
            EntryFor("shared-2", "Shared Two", sharedTemplate),
            EntryFor("existing", "Existing Dup", FixtureDir(world, "idempotent-existing-2")),
        };

        var first = driver.Scan(table, catalog);
        var second = driver.Scan(table, catalog);

        AssertSameIds(first.Hits.Select(hit => hit.GameId), second.Hits.Select(hit => hit.GameId));
        AssertSameIds(first.SkippedSharedIds, second.SkippedSharedIds);
        Assert.Equal(first.SkippedAlreadyKnown, second.SkippedAlreadyKnown);
    }

    /// <summary>Compares two id collections as sets: same members, same multiplicity, no order.</summary>
    private static void AssertSameIds(IEnumerable<string> expected, IEnumerable<string> actual) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));

    private static KnownGameData EntryFor(string id, string displayName, string template) =>
        new(id, displayName, [], template);

    private static GameData GameFor(string id, string displayName, string template) =>
        new(id, displayName, template);

    /// <summary>Creates a folder under the world's root and returns its path with forward slashes.</summary>
    private static string FixtureDir(TestWorld world, string name)
    {
        var path = world.Root.Combine(name);
        Directory.CreateDirectory(path);
        return Slashes(path);
    }

    private static string Slashes(string path) => path.Replace('\\', '/');
}
