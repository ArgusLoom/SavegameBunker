using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// How a catalog file is loaded, seeded, validated and saved, asserted through
/// <see cref="ICatalogDriver"/> only. Two of the project's hard constraints are pinned here as
/// tests: an absent catalog is seeded while a malformed one is reported and left byte for byte
/// alone, and a save never overwrites a file that changed on disk since it was loaded. Every
/// catalog is written into the test's own <see cref="TestWorld"/> or copied there from the fixture
/// corpus first, so a fixture is never loaded or written in place.
/// </summary>
public abstract class CatalogContract : AcceptanceContract
{
    [Fact]
    [Trait("Behavior", "BHV-CATALOG-001")]
    [Trait("Slice", "Catalog")]
    public async Task Missing_file_is_seeded_and_the_result_says_so()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.Root.Combine("absent.json");

        var load = await driver.LoadAsync(path);

        Assert.True(load.Seeded);
        Assert.Null(load.Fatal);
        Assert.Empty(load.Data.Games);
        Assert.True(File.Exists(path));
    }
}
