using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// How a catalog file is loaded, seeded, validated and saved, asserted through
/// <see cref="ICatalogDriver"/> only. Two of the project's hard constraints are pinned here as
/// tests: an absent catalog is seeded while a malformed one is reported and left byte for byte
/// alone, and a save never overwrites a file that changed on disk since it was loaded. Every
/// catalog is written into the test's own <see cref="TestWorld"/> or copied there from the fixture
/// corpus first, so a fixture is never loaded or written in place. A dropped entry is identified by
/// its <see cref="CatalogProblemKind"/> and subject; the engine's wording is not part of the contract.
/// </summary>
public abstract class CatalogContract : AcceptanceContract
{
    private const string EmptyCatalog = """{ "games": [] }""";

    private static readonly string FixtureCatalogs = Path.Combine(AppContext.BaseDirectory, "Fixtures", "catalogs");

    private static GameData Game(string id, string displayName, string saveDirTemplate) =>
        new(id, displayName, saveDirTemplate);

    private static CatalogData Catalog(string? backupRoot, params GameData[] games) => new(backupRoot, games);

    private static string[] Ids(CatalogLoadResult load) => [.. load.Data.Games.Select(g => g.Id)];

    private static void AssertSaved(CatalogSaveOutcome outcome) =>
        Assert.True(outcome.Kind == OutcomeKind.Created, outcome.Message);

    /// <summary>Copies a fixture catalog to <c>games.json</c> in the world, so a test never touches the fixture itself.</summary>
    private static string CopyFixture(TestWorld world, string fixtureName)
    {
        var target = world.Root.Combine("games.json");
        File.Copy(Path.Combine(FixtureCatalogs, fixtureName), target);
        return target;
    }

    // ---------------------------------------------------------------------------------------------
    // Loading and seeding.
    // ---------------------------------------------------------------------------------------------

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

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-002")]
    [Trait("Slice", "Catalog")]
    public async Task Loads_games_and_backup_root()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "backupRoot": "E:/SavegameBunkerBackups",
              "games": [
                { "id": "witcher3", "displayName": "The Witcher 3", "saveDirTemplate": "%DOCUMENTS%/W3" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Problems);
        Assert.False(load.Seeded);
        Assert.Equal("E:/SavegameBunkerBackups", load.Data.BackupRootTemplate);
        var game = Assert.Single(load.Data.Games);
        Assert.Equal("witcher3", game.Id);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-003")]
    [Trait("Slice", "Catalog")]
    public async Task Comments_and_trailing_commas_are_accepted()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            // a comment
            {
              "games": [
                { "id": "a", "displayName": "A", "saveDirTemplate": "%APPDATA%/A" },
              ],
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Single(load.Data.Games);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-004")]
    [Trait("Slice", "Catalog")]
    public async Task Seeded_template_loads_cleanly_on_the_next_start()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.Root.Combine("absent.json");
        await driver.LoadAsync(path);

        var reloaded = await driver.LoadAsync(path);

        Assert.False(reloaded.Seeded);
        Assert.Null(reloaded.Fatal);
        Assert.Empty(reloaded.Problems);
        Assert.Empty(reloaded.Data.Games);
    }

    // ---------------------------------------------------------------------------------------------
    // A catalog that cannot be used is reported and never touched.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-005")]
    [Trait("Slice", "Catalog")]
    public async Task Malformed_file_is_reported_and_left_byte_for_byte_alone()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("{ this is not json");
        var before = File.ReadAllBytes(path);

        var load = await driver.LoadAsync(path);

        Assert.Equal(CatalogFatalKind.Malformed, load.Fatal);
        Assert.Contains(path, load.FatalMessage, StringComparison.Ordinal);
        Assert.Empty(load.Data.Games);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-006")]
    [Trait("Slice", "Catalog")]
    public async Task Games_null_is_reported_as_fatal_not_a_crash()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""{ "games": null }""");
        var before = File.ReadAllBytes(path);

        var load = await driver.LoadAsync(path);

        Assert.Equal(CatalogFatalKind.Malformed, load.Fatal);
        Assert.Empty(load.Data.Games);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    // ---------------------------------------------------------------------------------------------
    // Entries that are dropped while the rest of the catalog still loads.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-007")]
    [Trait("Slice", "Catalog")]
    public async Task A_null_entry_in_games_is_named_and_dropped_not_a_crash()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "id": "good", "displayName": "Good", "saveDirTemplate": "%APPDATA%/Good" },
                null
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Single(load.Data.Games);
        var problem = Assert.Single(load.Problems);
        Assert.Equal(CatalogProblemKind.NullEntry, problem.Kind);
        Assert.Equal("entry 2", problem.Subject);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-008")]
    [Trait("Slice", "Catalog")]
    public async Task Entry_with_a_missing_field_is_named_and_dropped()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "id": "good", "displayName": "Good", "saveDirTemplate": "%APPDATA%/Good" },
                { "id": "nosaves", "displayName": "No Saves" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Single(load.Data.Games);
        var problem = Assert.Single(load.Problems);
        Assert.Equal(CatalogProblemKind.MissingSaveDir, problem.Kind);
        Assert.Equal("No Saves", problem.Subject);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-009")]
    [Trait("Slice", "Catalog")]
    public async Task Duplicate_id_is_reported_and_the_second_entry_dropped()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "id": "dup", "displayName": "First", "saveDirTemplate": "%APPDATA%/A" },
                { "id": "dup", "displayName": "Second", "saveDirTemplate": "%APPDATA%/B" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        var game = Assert.Single(load.Data.Games);
        Assert.Equal("First", game.DisplayName);
        Assert.Equal(CatalogProblemKind.DuplicateId, Assert.Single(load.Problems).Kind);
    }

    [Theory]
    [InlineData("Witcher3")]
    [InlineData("../escape")]
    [InlineData("with space")]
    [InlineData("with_underscore")]
    [Trait("Behavior", "BHV-CATALOG-010")]
    [Trait("Slice", "Catalog")]
    public async Task Unsafe_id_is_rejected_because_it_names_a_backup_folder(string id)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog($$"""
            {
              "games": [
                { "id": "{{id}}", "displayName": "Bad", "saveDirTemplate": "%APPDATA%/Bad" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Empty(load.Data.Games);
        Assert.Equal(CatalogProblemKind.UnsafeId, Assert.Single(load.Problems).Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-011")]
    [Trait("Slice", "Catalog")]
    public async Task Unresolvable_backup_root_is_reported_without_dropping_the_games()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "backupRoot": "%NOT_A_REAL_VARIABLE%/backups",
              "games": [
                { "id": "a", "displayName": "A", "saveDirTemplate": "%APPDATA%/A" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Single(load.Data.Games);
        var problem = Assert.Single(load.Problems);
        Assert.Equal(CatalogProblemKind.UnresolvablePath, problem.Kind);
        Assert.Equal("backupRoot", problem.Subject);
    }

    // ---------------------------------------------------------------------------------------------
    // The backup folder a catalog points at.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-012")]
    [Trait("Slice", "Catalog")]
    public async Task Relative_backup_root_resolves_next_to_the_catalog_file()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "backupRoot": "SavegameBunkerBackups",
              "games": []
            }
            """);

        var load = await driver.LoadAsync(path);
        var resolution = driver.ResolveBackupRoot(load);

        Assert.True(resolution.Ok);
        Assert.Null(resolution.Failure);
        Assert.Equal(Path.Combine(world.Root.Path, "SavegameBunkerBackups"), resolution.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-013")]
    [Trait("Slice", "Catalog")]
    public async Task Absent_backup_root_is_not_a_problem_but_does_not_resolve()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);

        var load = await driver.LoadAsync(path);

        Assert.Empty(load.Problems);
        Assert.Null(load.Data.BackupRootTemplate);
        Assert.False(driver.ResolveBackupRoot(load).Ok);
    }

    // ---------------------------------------------------------------------------------------------
    // Saving: order, round trips and the write itself.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-014")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_writes_games_ordered_by_display_name_case_insensitively()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var catalog = Catalog(
            "E:/SavegameBunkerBackups",
            Game("b", "B", "%APPDATA%/B"),
            Game("a", "A", "%APPDATA%/A"));

        AssertSaved(await driver.SaveAsync(path, catalog, null));
        var reloaded = await driver.LoadAsync(path);

        Assert.Equal("E:/SavegameBunkerBackups", reloaded.Data.BackupRootTemplate);
        Assert.Equal(["a", "b"], Ids(reloaded));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-015")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_orders_a_lowercase_name_among_uppercase_ones_by_letter()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var catalog = Catalog(
            null,
            Game("zebra", "Zebra", "%APPDATA%/Zebra"),
            Game("apple", "apple", "%APPDATA%/apple"),
            Game("banana", "Banana", "%APPDATA%/Banana"));

        AssertSaved(await driver.SaveAsync(path, catalog, null));
        var reloaded = await driver.LoadAsync(path);

        Assert.Equal(["apple", "banana", "zebra"], Ids(reloaded));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-016")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_keeps_equal_display_names_in_the_order_they_were_passed_in()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var catalog = Catalog(
            null,
            Game("first", "Same", "%APPDATA%/first"),
            Game("second", "Same", "%APPDATA%/second"));

        AssertSaved(await driver.SaveAsync(path, catalog, null));
        var reloaded = await driver.LoadAsync(path);

        Assert.Equal(["first", "second"], Ids(reloaded));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-017")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_keeps_case_only_display_name_ties_in_their_relative_order()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var catalog = Catalog(
            null,
            Game("upper", "Doom", "%APPDATA%/upper"),
            Game("lower", "doom", "%APPDATA%/lower"));

        AssertSaved(await driver.SaveAsync(path, catalog, null));
        var reloaded = await driver.LoadAsync(path);

        Assert.Equal(["upper", "lower"], Ids(reloaded));
        Assert.Equal(2, reloaded.Data.Games.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-018")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_does_not_reorder_the_caller_s_games_list()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var catalog = Catalog(
            null,
            Game("b", "B", "%APPDATA%/B"),
            Game("a", "A", "%APPDATA%/A"));

        AssertSaved(await driver.SaveAsync(path, catalog, null));

        Assert.Equal(["b", "a"], catalog.Games.Select(g => g.Id));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-019")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_round_trips_an_empty_catalog_and_a_single_game_without_error()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var emptyPath = world.WriteRawCatalog(EmptyCatalog);
        AssertSaved(await driver.SaveAsync(emptyPath, Catalog(null), null));
        var emptyReload = await driver.LoadAsync(emptyPath);
        Assert.Empty(emptyReload.Data.Games);
        Assert.Null(emptyReload.Fatal);

        var onePath = world.WriteFile("one.json", EmptyCatalog);
        AssertSaved(await driver.SaveAsync(onePath, Catalog(null, Game("only", "Only", "%APPDATA%/Only")), null));
        var oneReload = await driver.LoadAsync(onePath);
        Assert.Equal(["only"], Ids(oneReload));
        Assert.Null(oneReload.Fatal);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-020")]
    [Trait("Slice", "Catalog")]
    public async Task LoadAsync_returns_an_unsorted_file_in_file_order_and_does_not_write()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "id": "b", "displayName": "B", "saveDirTemplate": "%APPDATA%/B" },
                { "id": "a", "displayName": "A", "saveDirTemplate": "%APPDATA%/A" }
              ]
            }
            """);
        var before = File.GetLastWriteTimeUtc(path);

        var load = await driver.LoadAsync(path);

        Assert.Equal(["b", "a"], Ids(load));
        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-021")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_leaves_no_temp_file_behind_on_success()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);

        var result = await driver.SaveAsync(path, Catalog(null), null);

        AssertSaved(result);
        Assert.DoesNotContain(Directory.GetFiles(world.Root.Path), f => f.EndsWith(".tmp", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------------------------------------
    // The changed-on-disk guard.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-022")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_with_a_stamp_refuses_when_the_file_changed_on_disk_since_it_was_loaded()
    {
        // Simulates a second SavegameBunker.exe pointed at the same catalog: nothing inside one
        // process stops another process's write landing between this process's load and its save.
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(
            """{ "games": [{ "id": "existing", "displayName": "Existing", "saveDirTemplate": "%APPDATA%/Existing" }] }""");
        var load = await driver.LoadAsync(path);
        Assert.NotNull(load.Stamp);

        // The other process writes its own change. Its write time is set apart explicitly: the v1 test
        // waited 20 ms and relied on the volume's timestamp granularity, a sleep a contract must not hold.
        var loadedAt = File.GetLastWriteTimeUtc(path);
        await File.WriteAllTextAsync(
            path,
            """{ "games": [{ "id": "from-elsewhere", "displayName": "From Elsewhere", "saveDirTemplate": "%APPDATA%/Elsewhere" }] }""",
            TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(path, loadedAt.AddSeconds(10));
        var theirBytes = File.ReadAllBytes(path);

        var newGame = Game("new", "New", "%APPDATA%/New");
        var result = await driver.SaveAsync(path, Catalog(null, [.. load.Data.Games, newGame]), load.Stamp);

        Assert.Equal(OutcomeKind.Failed, result.Kind);
        Assert.Equal(CatalogSaveFailure.ChangedOnDisk, result.Failure);
        // The other process's write survives untouched: this save never happened.
        Assert.Equal(theirBytes, File.ReadAllBytes(path));
        var stillOnDisk = await driver.LoadAsync(path);
        var game = Assert.Single(stillOnDisk.Data.Games);
        Assert.Equal("from-elsewhere", game.Id);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-023")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_with_a_stamp_succeeds_when_nothing_changed_the_file_since_it_was_loaded()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var load = await driver.LoadAsync(path);

        var result = await driver.SaveAsync(path, Catalog(null, Game("a", "A", "%APPDATA%/A")), load.Stamp);

        AssertSaved(result);
        Assert.Null(result.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-024")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_with_a_null_stamp_never_checks_and_always_overwrites()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        await File.WriteAllTextAsync(
            path,
            """{ "games": [{ "id": "from-elsewhere", "displayName": "From Elsewhere", "saveDirTemplate": "%APPDATA%/Elsewhere" }] }""",
            TestContext.Current.CancellationToken);

        var result = await driver.SaveAsync(path, Catalog(null), stamp: null);

        AssertSaved(result);
    }

    // ---------------------------------------------------------------------------------------------
    // Failures to write.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-025")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_to_a_missing_directory_fails_and_names_the_path()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.Root.Combine("missing-subdir", "games.json");

        var result = await driver.SaveAsync(path, Catalog(null), null);

        Assert.Equal(OutcomeKind.Failed, result.Kind);
        Assert.Equal(CatalogSaveFailure.WriteFailed, result.Failure);
        Assert.Contains(path, result.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-026")]
    [Trait("Slice", "Catalog")]
    public async Task Saving_over_a_hand_edited_catalog_drops_comments_but_keeps_every_entry()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            // hand-edited
            {
              "games": [
                { "id": "a", "displayName": "A", "saveDirTemplate": "%APPDATA%/A" },
              ],
            }
            """);

        var load = await driver.LoadAsync(path);
        AssertSaved(await driver.SaveAsync(path, load.Data, null));

        var rawText = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("//", rawText, StringComparison.Ordinal);
        var reloaded = await driver.LoadAsync(path);
        var game = Assert.Single(reloaded.Data.Games);
        Assert.Equal("a", game.Id);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-027")]
    [Trait("Slice", "Catalog")]
    public async Task SaveAsync_writes_the_file_even_when_the_destination_was_deleted_externally()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        await driver.LoadAsync(path);
        File.Delete(path);

        var result = await driver.SaveAsync(path, Catalog(null, Game("a", "A", "%APPDATA%/A")), null);

        AssertSaved(result);
        Assert.True(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-028")]
    [Trait("Slice", "Catalog")]
    public async Task Failed_save_leaves_the_existing_catalog_byte_for_byte_unchanged()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var originalBytes = File.ReadAllBytes(path);

        // Holding the destination open with no shared access makes the write fail.
        using (FileHold.Open(path, FileShare.None))
        {
            var result = await driver.SaveAsync(path, Catalog(null, Game("a", "A", "%APPDATA%/A")), null);

            Assert.Equal(OutcomeKind.Failed, result.Kind);
            Assert.Equal(CatalogSaveFailure.WriteFailed, result.Failure);
        }

        Assert.Equal(originalBytes, File.ReadAllBytes(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-029")]
    [Trait("Slice", "Catalog")]
    public async Task Concurrent_saves_all_succeed_and_leave_one_readable_catalog()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);

        // "Add game" and "Change backup folder" can both reach a save once their dialogs close;
        // nothing upstream serialises them. With a shared staging name they raced over one file and
        // published each other's bytes.
        var saves = Enumerable.Range(0, 8).Select(i => driver.SaveAsync(
            path,
            Catalog($"D:/Backups/{i}", Game($"game-{i}", $"Game {i}", $"%APPDATA%/Game{i}")),
            null));

        var results = await Task.WhenAll(saves);

        Assert.All(results, AssertSaved);

        // Last writer wins, but the survivor must be one complete catalog, not a torn blend of
        // several, and no staging file may be left behind.
        var load = await driver.LoadAsync(path);
        Assert.Null(load.Fatal);
        Assert.Empty(load.Problems);
        var game = Assert.Single(load.Data.Games);
        Assert.Equal($"D:/Backups/{game.Id.Split('-')[1]}", load.Data.BackupRootTemplate);
        Assert.Empty(Directory.GetFiles(world.Root.Path, "*.tmp"));
    }

    // ---------------------------------------------------------------------------------------------
    // Which catalog is used.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-030")]
    [Trait("Slice", "Catalog")]
    public void Command_line_argument_wins_over_the_default_location()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var explicitPath = world.Root.Combine("retro.json");

        Assert.Equal(explicitPath, driver.ResolveCatalogPath([explicitPath]));
        Assert.Equal(driver.DefaultCatalogPath, driver.ResolveCatalogPath([]));
        Assert.Equal(driver.DefaultCatalogPath, driver.ResolveCatalogPath(["   "]));
    }

    // ---------------------------------------------------------------------------------------------
    // The fixture corpus. Each fixture is copied into the world first; none is loaded in place.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-031")]
    [Trait("Slice", "Catalog")]
    public async Task The_comments_fixture_loads_its_game_and_relative_backup_root()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = CopyFixture(world, "comments.json");

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Problems);
        Assert.Equal("backups", load.Data.BackupRootTemplate);
        var game = Assert.Single(load.Data.Games);
        Assert.Equal(new GameData("fixture-game", "Fixture Game", "%DOCUMENTS%/Fixture Game/Saves"), game);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-032")]
    [Trait("Slice", "Catalog")]
    public async Task The_trailing_commas_fixture_loads_both_games()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = CopyFixture(world, "trailing-commas.json");

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Problems);
        Assert.Equal(["fixture-game", "second-game"], Ids(load));
        Assert.Equal("%LOCALAPPDATA%/Second Game", load.Data.Games[1].SaveDirTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-033")]
    [Trait("Slice", "Catalog")]
    public async Task The_forward_slashes_fixture_keeps_every_template_as_written()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = CopyFixture(world, "forward-slashes.json");

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Problems);
        Assert.Equal("D:/Backups/Savegames", load.Data.BackupRootTemplate);
        Assert.Equal(
            ["%SAVEDGAMES%/Fixture Game", "C:/Games/Second Game/saves"],
            load.Data.Games.Select(g => g.SaveDirTemplate));
        Assert.True(driver.ResolveBackupRoot(load).Ok);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-034")]
    [Trait("Slice", "Catalog")]
    public async Task The_malformed_fixture_is_reported_and_left_byte_for_byte_alone()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = CopyFixture(world, "malformed.json");
        var fixtureBytes = File.ReadAllBytes(Path.Combine(FixtureCatalogs, "malformed.json"));

        var load = await driver.LoadAsync(path);

        Assert.Equal(CatalogFatalKind.Malformed, load.Fatal);
        Assert.Empty(load.Data.Games);
        Assert.Equal(fixtureBytes, File.ReadAllBytes(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-035")]
    [Trait("Slice", "Catalog")]
    public async Task The_empty_games_fixture_loads_with_no_games_and_a_backup_root_beside_the_catalog()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = CopyFixture(world, "empty-games.json");

        var load = await driver.LoadAsync(path);
        var resolution = driver.ResolveBackupRoot(load);

        Assert.Null(load.Fatal);
        Assert.False(load.Seeded);
        Assert.Empty(load.Problems);
        Assert.Empty(load.Data.Games);
        Assert.True(resolution.Ok);
        Assert.Equal(Path.Combine(world.Root.Path, "backups"), resolution.Path);
    }

    // ---------------------------------------------------------------------------------------------
    // Behaviour v1 has but its tests never pinned.
    // ---------------------------------------------------------------------------------------------

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-036")]
    [Trait("Slice", "Catalog")]
    public async Task A_catalog_that_cannot_be_read_is_reported_unreadable_and_left_alone()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(EmptyCatalog);
        var before = File.ReadAllBytes(path);

        CatalogLoadResult load;
        using (FileHold.Open(path, FileShare.None))
        {
            load = await driver.LoadAsync(path);
        }

        Assert.Equal(CatalogFatalKind.Unreadable, load.Fatal);
        Assert.Contains(path, load.FatalMessage, StringComparison.Ordinal);
        Assert.Empty(load.Data.Games);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-037")]
    [Trait("Slice", "Catalog")]
    public async Task An_entry_without_an_id_is_named_and_dropped()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "displayName": "No Id", "saveDirTemplate": "%APPDATA%/NoId" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Data.Games);
        var problem = Assert.Single(load.Problems);
        Assert.Equal(CatalogProblemKind.MissingId, problem.Kind);
        Assert.Equal("No Id", problem.Subject);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-038")]
    [Trait("Slice", "Catalog")]
    public async Task An_entry_without_a_display_name_is_named_by_its_id_and_dropped()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog("""
            {
              "games": [
                { "id": "nameless", "saveDirTemplate": "%APPDATA%/Nameless" }
              ]
            }
            """);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Empty(load.Data.Games);
        var problem = Assert.Single(load.Problems);
        Assert.Equal(CatalogProblemKind.MissingDisplayName, problem.Kind);
        Assert.Equal("nameless", problem.Subject);
    }
}
