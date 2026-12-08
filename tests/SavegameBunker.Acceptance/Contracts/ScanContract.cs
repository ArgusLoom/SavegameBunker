using SavegameBunker.Acceptance.Driver;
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
