using System.IO.Compression;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// The never-throw error contract (CLAUDE.md: services return a result, never an exception) made
/// executable across every slice. Each test hands the driver input a hand-edited <c>games.json</c>, a
/// confused user or a damaged disk can really produce, and holds two things: the call returns an
/// outcome instead of throwing, and nothing outside the test's save folder and backup folder changes.
/// The hostile archive and the malformed catalog come from the fixture corpus and are only ever
/// restored or loaded as copies inside a <see cref="TestWorld"/>. A game id that is absent from a valid
/// catalog is not tested here: the neutral outcome types have no code for it and v1's services never
/// receive an id, so the v1 driver reports it as a test-set-up error (see robustness.md).
/// </summary>
public abstract class RobustnessContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    /// <summary>
    /// Save-folder templates a hand-edited catalog can hold and the engine cannot use: an unknown
    /// variable, a relative path, invalid file-name characters, a wildcard character. None resolves to
    /// a folder that exists, so no operation below can reach real user data.
    /// </summary>
    public static TheoryData<string> HostileSaveTemplates => new()
    {
        "%NOT_A_REAL_VARIABLE%/saves",
        "relative/dir",
        "C:/savegame-bunker-robustness/a|b<c>d",
        "C:/savegame-bunker-robustness/bad?name",
    };

    /// <summary>Strings that reach the path operations: blank, unresolved, relative, invalid characters, very long.</summary>
    public static IEnumerable<object?[]> HostileStrings =>
        new string?[]
        {
            null,
            "",
            "   ",
            "%NOT_A_REAL_VARIABLE%/x",
            "%%",
            "relative/dir",
            "C:/a|b<c>d",
            "C:/bad?name",
            "\0",
            "x/" + new string('a', 400),
            "C:/" + new string('a', 400),
        }.Select(value => new object?[] { value });

    /// <summary>Catalog file contents that are not a catalog, each of which must be reported and left alone.</summary>
    public static TheoryData<string> NotACatalog => new()
    {
        "{",
        "",
        "   ",
        "[]",
        "null",
        "{\"games\": null}",
        "{\"games\": [1]}",
        "\u0001\u0002 not json",
    };

    // ------------------------------------------------------------------ paths

    [Theory]
    [MemberData(nameof(HostileStrings))]
    [Trait("Behavior", "BHV-ROBUST-001")]
    [Trait("Slice", "Paths")]
    public void Path_operations_return_instead_of_throwing_on_hostile_strings(string? hostile)
    {
        var driver = CreateDriver();

        foreach (var baseDir in new string?[] { null, "C:/base" })
        {
            var resolution = driver.Resolve(hostile, baseDir);
            if (resolution.Ok)
            {
                Assert.NotNull(resolution.Path);
                Assert.Null(resolution.Failure);

                // What a caller holds after a resolution: a path it may compare and write back as a template.
                Assert.True(driver.IsSameOrInside(resolution.Path, resolution.Path));
                Assert.NotNull(driver.ToTemplate(resolution.Path));
            }
            else
            {
                Assert.Null(resolution.Path);
                Assert.NotNull(resolution.Failure);
            }
        }

        Assert.NotNull(driver.DeriveId(hostile ?? ""));
        Assert.False(driver.IsSafeId(hostile ?? ""));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-002")]
    [Trait("Slice", "Paths")]
    public void A_drive_root_and_an_existing_folder_convert_to_a_template_instead_of_throwing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();

        Assert.NotNull(driver.ToTemplate(world.Root.Path));
        Assert.NotNull(driver.ToTemplate(Path.GetPathRoot(Path.GetFullPath(world.Root.Path))!));
    }

    // ------------------------------------------------------------------ catalog

    [Theory]
    [MemberData(nameof(NotACatalog))]
    [Trait("Behavior", "BHV-ROBUST-003")]
    [Trait("Slice", "Catalog")]
    public async Task A_file_that_is_not_a_catalog_is_reported_and_left_byte_for_byte_alone(string content)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteRawCatalog(content);
        var before = File.ReadAllBytes(path);
        var outside = OutsideSnapshot(world);

        var load = await driver.LoadAsync(path);

        Assert.Equal(CatalogFatalKind.Malformed, load.Fatal);
        Assert.NotNull(load.FatalMessage);
        Assert.Empty(load.Data.Games);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(outside, OutsideSnapshot(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-004")]
    [Trait("Slice", "Catalog")]
    public async Task The_malformed_fixture_catalog_is_reported_and_left_byte_for_byte_alone()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.Root.Combine("games.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "catalogs", "malformed.json"), path);
        var before = File.ReadAllBytes(path);
        var outside = OutsideSnapshot(world);

        var load = await driver.LoadAsync(path);

        Assert.Equal(CatalogFatalKind.Malformed, load.Fatal);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(outside, OutsideSnapshot(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-005")]
    [Trait("Slice", "Catalog")]
    public async Task A_folder_where_the_catalog_file_belongs_is_reported_and_a_save_into_it_fails()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var folder = world.Root.Combine("catalog-dir");
        Directory.CreateDirectory(folder);
        var outside = OutsideSnapshot(world);

        var load = await driver.LoadAsync(folder);
        var save = await driver.SaveAsync(folder, new CatalogData(null, []), stamp: null);
        var staleSave = await driver.SaveAsync(folder, new CatalogData(null, []), new LoadStamp(DateTime.MinValue));

        Assert.NotNull(load.Fatal);
        Assert.NotNull(load.FatalMessage);
        Assert.Equal(OutcomeKind.Failed, save.Kind);
        Assert.Equal(OutcomeKind.Failed, staleSave.Kind);
        Assert.True(Directory.Exists(folder));
        Assert.Equal(outside, OutsideSnapshot(world));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData("con")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [Trait("Behavior", "BHV-ROBUST-006")]
    [Trait("Slice", "Catalog")]
    public async Task A_game_with_a_hostile_id_is_dropped_with_a_problem_and_the_rest_still_loads(string hostileId)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var path = world.WriteCatalog(
            world.BackupRoot,
            (hostileId, "Hostile Game", "C:/savegame-bunker-robustness/hostile"),
            ("good-game", "Good Game", "C:/savegame-bunker-robustness/good"));
        var before = File.ReadAllBytes(path);

        var load = await driver.LoadAsync(path);

        Assert.Null(load.Fatal);
        Assert.Equal(["good-game"], load.Data.Games.Select(game => game.Id));
        var problem = Assert.Single(load.Problems);
        Assert.Equal(
            string.IsNullOrWhiteSpace(hostileId) ? CatalogProblemKind.MissingId : CatalogProblemKind.UnsafeId,
            problem.Kind);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-007")]
    [Trait("Slice", "Catalog")]
    public void Hostile_command_line_arguments_and_backup_folders_resolve_to_an_outcome()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();

        foreach (var args in new string[][] { [], [""], ["   "] })
            Assert.False(string.IsNullOrWhiteSpace(driver.ResolveCatalogPath(args)));

        foreach (var template in new[] { "%NOT_A_REAL_VARIABLE%/b", "", "   ", "C:/savegame-bunker-robustness/a|b<c>d" })
        {
            var load = new CatalogLoadResult(
                world.Root.Combine("games.json"), false, null, new CatalogData(template, []), [], null);

            var resolution = driver.ResolveBackupRoot(load);

            Assert.Equal(resolution.Ok, resolution.Path is not null);
            Assert.Equal(!resolution.Ok, resolution.Failure is not null);
        }
    }

    // ------------------------------------------------------------------ backup

    [Theory]
    [MemberData(nameof(HostileSaveTemplates))]
    [Trait("Behavior", "BHV-ROBUST-008")]
    [Trait("Slice", "Backup")]
    public async Task A_backup_of_a_save_template_that_cannot_be_used_fails_and_writes_nothing(string template)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, template, withSave: false);
        var outside = OutsideSnapshot(world, world.BackupRoot);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, new BackupRequest(), ct: TestContext.Current.CancellationToken);
        var size = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);
        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.NotNull(outcome.Failure);
        Assert.Null(outcome.ArchivePath);
        Assert.Equal(0, size);
        Assert.Empty(listing.Archives);
        Assert.Empty(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        Assert.Equal(outside, OutsideSnapshot(world, world.BackupRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-009")]
    [Trait("Slice", "Backup")]
    public async Task A_backup_folder_that_is_a_file_fails_the_backup_and_is_not_reachable()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var notADirectory = world.WriteFile("file-not-dir", "x");
        var game = NewGame(world, backupRoot: notADirectory);
        var outside = OutsideSnapshot(world, game.SaveDir);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, new BackupRequest(), ct: TestContext.Current.CancellationToken);
        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.BackupRootUnavailable, outcome.Failure);
        Assert.False(driver.IsBackupRootReachable(game.CatalogPath));
        Assert.Empty(listing.Archives);
        Assert.Equal("x", File.ReadAllText(notADirectory));
        Assert.Equal(outside, OutsideSnapshot(world, game.SaveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-010")]
    [Trait("Slice", "Backup")]
    public void A_catalog_without_a_usable_backup_folder_reports_it_unreachable_and_free_space_never_throws()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var withoutRoot = world.WriteCatalog(null, (GameId, DisplayName, "C:/savegame-bunker-robustness/x"));
        Assert.False(driver.IsBackupRootReachable(withoutRoot));

        var gone = Path.Combine(world.Root.Path, "gone");
        var missingRoot = world.WriteCatalog(gone, (GameId, DisplayName, "C:/savegame-bunker-robustness/x"));
        Assert.False(driver.IsBackupRootReachable(missingRoot));

        Assert.Null(driver.TryGetAvailableFreeSpace(""));
        Assert.Null(driver.TryGetAvailableFreeSpace("   "));
        _ = driver.TryGetAvailableFreeSpace("relative/dir");
        _ = driver.TryGetAvailableFreeSpace(gone);

        // Asking about a folder never creates it.
        Assert.False(Directory.Exists(gone));
        Assert.False(Directory.Exists(Path.GetFullPath("relative/dir")));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-011")]
    [Trait("Slice", "Backup")]
    public async Task A_failed_backup_leaves_the_same_driver_working()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");

        var failing = NewGame(world, "%NOT_A_REAL_VARIABLE%/saves", withSave: false);
        var failed = await driver.BackupAsync(failing.CatalogPath, GameId, new BackupRequest(), ct: TestContext.Current.CancellationToken);
        Assert.Equal(OutcomeKind.Failed, failed.Kind);

        var working = NewGame(world, saveDir, withSave: false);
        var succeeded = await driver.BackupAsync(working.CatalogPath, GameId, new BackupRequest(), ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Created, succeeded.Kind);
        var listing = await driver.ListArchivesAsync(working.CatalogPath, GameId);
        Assert.Single(listing.Archives);
    }

    // The archive operations that take a path, not a game, so a vanished or locked file is reachable.
    [Fact]
    [Trait("Behavior", "BHV-ROBUST-012")]
    [Trait("Slice", "Backup")]
    public async Task Deleting_an_archive_removes_exactly_that_file_and_a_missing_one_fails_instead_of_throwing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var first = await BackUpAsync(driver, game);
        await driver.NextBackupMomentAsync();
        var second = await BackUpAsync(driver, game);

        var deleted = await driver.DeleteArchiveAsync(first);
        var again = await driver.DeleteArchiveAsync(first);
        var blank = await driver.DeleteArchiveAsync("");

        Assert.Equal(OutcomeKind.Deleted, deleted.Kind);
        Assert.Equal(OutcomeKind.Failed, again.Kind);
        Assert.Equal(OutcomeKind.Failed, blank.Kind);
        Assert.Equal([second], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-013")]
    [Trait("Slice", "Backup")]
    public async Task Deleting_an_archive_another_program_holds_open_fails_and_keeps_the_file()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.WindowsOnly("file-lock", "only Windows refuses to delete a file another handle holds open") is { } windowsOnly)
            Assert.Skip(windowsOnly);
        if (Capabilities.FileLock(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);

        DeleteOutcome outcome;
        using (LayoutGenerator.LockedFile(archive))
        {
            outcome = await driver.DeleteArchiveAsync(archive);
        }

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.True(File.Exists(archive));
    }

    // ------------------------------------------------------------------ status

    [Theory]
    [MemberData(nameof(HostileSaveTemplates))]
    [Trait("Behavior", "BHV-ROBUST-014")]
    [Trait("Slice", "Status")]
    public async Task The_status_of_a_save_template_that_cannot_be_used_is_reported_not_thrown(string template)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, template, withSave: false);
        var outside = OutsideSnapshot(world, world.BackupRoot);

        var status = await driver.GetStatusAsync(game.CatalogPath, GameId);

        Assert.NotEqual(SaveKind.Found, status.SaveKind);
        Assert.Equal(0, status.FileCount);
        Assert.True(Enum.IsDefined(status.Comparison));
        Assert.Equal(outside, OutsideSnapshot(world, world.BackupRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-ROBUST-015")]
    [Trait("Slice", "Status")]
    public void Comparing_a_path_error_or_an_empty_folder_with_no_backups_returns_a_verdict()
    {
        var driver = CreateDriver();

        var pathError = driver.Compare(new SaveSnapshot(SaveKind.PathError, 0, 0, null, false), true, []);
        var unreachable = driver.Compare(new SaveSnapshot(SaveKind.NoSaves, 0, 0, null, false), false, []);

        Assert.True(Enum.IsDefined(pathError.Kind));
        Assert.True(Enum.IsDefined(unreachable.Kind));
    }

    // ------------------------------------------------------------------ scan

    [Theory]
    [MemberData(nameof(HostileSaveTemplates))]
    [Trait("Behavior", "BHV-ROBUST-016")]
    [Trait("Slice", "Scan")]
    public void A_known_game_whose_template_cannot_be_used_is_not_a_hit_and_does_not_throw(string template)
    {
        var driver = CreateDriver();
        var table = new[] { new KnownGameData("known-game", "Known Game", [], template) };

        var outcome = driver.Scan(table, [new GameData("other-game", "Other Game", "")]);

        Assert.Empty(outcome.Hits);
        Assert.Empty(driver.Scan([], []).Hits);
        Assert.Empty(driver.SharedTemplates([]));
    }

    // ------------------------------------------------------------------ restore

    [Theory]
    [InlineData("%NOT_A_REAL_VARIABLE%/saves")]
    [InlineData("relative/dir")]
    [Trait("Behavior", "BHV-ROBUST-017")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_into_a_save_template_that_cannot_be_used_fails_and_changes_nothing(string template)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, template, withSave: false);
        var archive = SeedFixtureArchive(game.ArchiveDir, "archives/v1/plain.zip");
        var outside = OutsideSnapshot(world);

        var outcome = await driver.RestoreAsync(
            game.CatalogPath, GameId, archive, _ => true, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(RestoreFailureCode.PathUnresolvable, outcome.Failure);
        Assert.Empty(outcome.Prompts);
        Assert.Equal(outside, OutsideSnapshot(world));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-ROBUST-018")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_of_an_archive_that_does_not_exist_never_replaces_the_saves(bool insideBackupFolder)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var missing = insideBackupFolder
            ? Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip")
            : world.Root.Combine("elsewhere", "missing-archive.zip");
        var saveBefore = SnapshotTree(game.SaveDir);
        var outside = OutsideSnapshot(world, game.SaveDir, world.BackupRoot);

        var outcome = await driver.RestoreAsync(
            game.CatalogPath, GameId, missing, _ => false, ct: TestContext.Current.CancellationToken);

        Assert.True(outcome.Kind is OutcomeKind.Failed or OutcomeKind.Declined, $"The restore ended {outcome.Kind}.");
        Assert.Equal(saveBefore, SnapshotTree(game.SaveDir));
        Assert.Equal(outside, OutsideSnapshot(world, game.SaveDir, world.BackupRoot));
        Assert.Empty(SiblingFolders(game.SaveDir));
    }

    // The fixture holds six entry names no NTFS file name can carry: a reserved device, a trailing dot,
    // a trailing space, a drive-relative name, a parent-relative name and an alternate data stream.
    // Restore may refuse the archive or restore it without those entries; it may never create any of them.
    [Fact]
    [Trait("Behavior", "BHV-ROBUST-019")]
    [Trait("Slice", "Restore")]
    public async Task Restoring_the_hostile_names_archive_creates_no_device_drive_relative_parent_relative_or_stream_entry()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = SeedFixtureArchive(game.ArchiveDir, "archives/crafted/hostile-names.zip");
        var saveBefore = SnapshotTree(game.SaveDir);
        var outside = OutsideSnapshot(world, game.SaveDir, world.BackupRoot);
        var driveRelative = Path.GetFullPath("C:x");
        var driveRelativeBefore = File.Exists(driveRelative) ? File.GetLastWriteTimeUtc(driveRelative) : (DateTime?)null;

        try
        {
            var outcome = await driver.RestoreAsync(
                game.CatalogPath, GameId, archive, _ => true, ct: TestContext.Current.CancellationToken);

            Assert.True(outcome.Kind is OutcomeKind.Failed or OutcomeKind.Restored, $"The restore ended {outcome.Kind}.");
            if (outcome.Kind == OutcomeKind.Failed)
                Assert.Equal(saveBefore, SnapshotTree(game.SaveDir));

            var hostile = new HashSet<string>(["CON", "a", "a.", "a ", "x", "b", "C:x", "a:b"], StringComparer.OrdinalIgnoreCase);
            var created = Directory.GetFileSystemEntries(world.Root.Path, "*", SearchOption.AllDirectories)
                .Where(path => !Inside(path, world.BackupRoot))
                .Where(path => hostile.Contains(Path.GetFileName(path)))
                .ToList();
            Assert.Empty(created);
            Assert.Equal(outside, OutsideSnapshot(world, game.SaveDir, world.BackupRoot));
            Assert.Empty(SiblingFolders(game.SaveDir));

            // The drive-relative entry "C:x" resolves to the process's current directory on drive C, outside the
            // world. A file that was not there before must not be there now; one that was must be untouched.
            if (driveRelativeBefore is null)
                Assert.False(File.Exists(driveRelative), $"The restore wrote '{driveRelative}' outside the test world.");
            else
                Assert.Equal(driveRelativeBefore, File.GetLastWriteTimeUtc(driveRelative));
        }
        finally
        {
            // A regression leaves the stray file behind; remove only a file this test did not find.
            if (driveRelativeBefore is null && File.Exists(driveRelative))
                File.Delete(driveRelative);
        }
    }

    // Two entries with one name (exactly, or differing only in case) cannot both be extracted to a
    // case-insensitive volume, and an archive with no entries leaves nothing to put in place. The
    // restore reports the archive as unusable or restores it; it never throws, and a failed restore
    // leaves the saves as they were.
    [Theory]
    [InlineData("two entries named dup.dat")]
    [InlineData("archives/crafted/case-pair.zip")]
    [InlineData("archives/crafted/empty.zip")]
    [Trait("Behavior", "BHV-ROBUST-020")]
    [Trait("Slice", "Restore")]
    public async Task Restoring_a_crafted_archive_that_cannot_be_extracted_as_it_stands_returns_an_outcome_and_keeps_the_saves(string source)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var archive = Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip");
        if (source.EndsWith(".zip", StringComparison.Ordinal))
        {
            archive = SeedFixtureArchive(game.ArchiveDir, source);
        }
        else
        {
            using var zip = ZipFile.Open(archive, ZipArchiveMode.Create);
            for (var copy = 0; copy < 2; copy++)
            {
                using var writer = new StreamWriter(zip.CreateEntry("dup.dat").Open());
                writer.Write($"copy {copy}");
            }
        }

        var saveBefore = SnapshotTree(game.SaveDir);
        var outside = OutsideSnapshot(world, game.SaveDir, world.BackupRoot);

        var outcome = await driver.RestoreAsync(
            game.CatalogPath, GameId, archive, _ => true, ct: TestContext.Current.CancellationToken);

        Assert.True(outcome.Kind is OutcomeKind.Failed or OutcomeKind.Restored, $"The restore ended {outcome.Kind}.");
        if (outcome.Kind == OutcomeKind.Failed)
            Assert.Equal(saveBefore, SnapshotTree(game.SaveDir));
        Assert.Equal(outside, OutsideSnapshot(world, game.SaveDir, world.BackupRoot));
        Assert.Empty(SiblingFolders(game.SaveDir));
    }

    // ------------------------------------------------------------------ helpers

    private sealed record Setup(string CatalogPath, string SaveDir, string BackupRoot)
    {
        /// <summary>Where this game's archives go: one folder per game id under the backup root.</summary>
        public string ArchiveDir => Path.Combine(BackupRoot, GameId);
    }

    /// <summary>A game in the world's catalog; its save folder holds one file unless <paramref name="withSave"/> is false.</summary>
    private static Setup NewGame(TestWorld world, string? saveDirTemplate = null, string? backupRoot = null, bool withSave = true)
    {
        var saveDir = world.SaveDir(GameId);
        var root = backupRoot ?? world.BackupRoot;
        var catalog = world.WriteCatalog(root, (GameId, DisplayName, saveDirTemplate ?? saveDir));
        if (withSave)
            world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        return new Setup(catalog, saveDir, root);
    }

    private static Setup WithSaveFile(TestWorld world) => NewGame(world);

    private static async Task<string> BackUpAsync(IEngineDriver driver, Setup game)
    {
        var outcome = await driver.BackupAsync(
            game.CatalogPath, GameId, new BackupRequest(AllowReuse: false), ct: TestContext.Current.CancellationToken);
        Assert.True(
            outcome.Kind is OutcomeKind.Created or OutcomeKind.Partial,
            $"The set-up backup ended {outcome.Kind} ({outcome.Failure}).");
        return outcome.ArchivePath!;
    }

    /// <summary>
    /// Copies a fixture archive into the game's archive folder under the name v1 gave an archive of
    /// that moment, so the engine finds it where it looks. The fixture itself is never opened for
    /// writing and never extracted by the test.
    /// </summary>
    private static string SeedFixtureArchive(string archiveDir, string relativeFixture)
    {
        Directory.CreateDirectory(archiveDir);
        var path = Path.Combine(archiveDir, "2026-12-08_100341.zip");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", relativeFixture), path);
        return path;
    }

    private static bool Inside(string path, string folder) =>
        string.Equals(Path.GetFullPath(path), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)
        || Path.GetFullPath(path).StartsWith(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Everything below the world's root except the given folders: files with their size and write time,
    /// folders by name only (a folder's own write time moves whenever a child comes or goes). "Unchanged
    /// outside the save and backup folders" is one comparison of two of these.
    /// </summary>
    private static List<string> OutsideSnapshot(TestWorld world, params string[] excluded) =>
        Directory.GetFileSystemEntries(world.Root.Path, "*", SearchOption.AllDirectories)
            .Where(path => !excluded.Any(folder => Inside(path, folder)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(path => File.Exists(path)
                ? $"{Path.GetRelativePath(world.Root.Path, path)}|{new FileInfo(path).Length}|{File.GetLastWriteTimeUtc(path).Ticks}"
                : Path.GetRelativePath(world.Root.Path, path) + "/")
            .ToList();

    /// <summary>Every entry below <paramref name="dir"/> with its size, so "unchanged" is one comparison.</summary>
    private static List<string> SnapshotTree(string dir) =>
        Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(path => File.Exists(path)
                ? $"{Path.GetRelativePath(dir, path)}|{File.ReadAllText(path)}"
                : Path.GetRelativePath(dir, path) + "/")
            .ToList();

    /// <summary>The folders beside the save folder, which is where a restore keeps its staging and its old copy.</summary>
    private static List<string> SiblingFolders(string saveDir) =>
        Directory.GetDirectories(Path.GetDirectoryName(saveDir)!)
            .Where(dir => !string.Equals(
                Path.GetFullPath(dir), Path.GetFullPath(saveDir), StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Compares lists of paths by what they name, whatever their slash style or letter case.</summary>
    private static readonly IEqualityComparer<string> PathComparer = new SamePathComparer();

    private sealed class SamePathComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) =>
            x is not null
            && y is not null
            && string.Equals(Path.GetFullPath(x), Path.GetFullPath(y), StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(string value) => StringComparer.OrdinalIgnoreCase.GetHashCode(Path.GetFullPath(value));
    }
}
