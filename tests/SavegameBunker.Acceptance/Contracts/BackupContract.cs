using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// What a backup writes and what it tells the user: archive contents, verification, the warning for
/// paths that were left out, empty and unreadable save folders, how links are handled, and how a
/// game's archives are listed. Asserted through <see cref="IBackupDriver"/> only. Archive contents are
/// compared as sets of entry names at the archive root through <see cref="ArchiveInspector"/>, which
/// ignores a <c>.savegamebunker/</c> folder, so an engine that adds a manifest (OD12) holds the same
/// assertions. No test reads entry order, compression, archive size, or the number of a collision suffix.
/// </summary>
public abstract class BackupContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    private static readonly BackupRequest Default = new();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-001")]
    [Trait("Slice", "Backup")]
    public async Task Backup_writes_to_the_configured_folder_on_an_ordinary_fixed_volume()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        AssertEntries(archive, "save.dat");
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>One game under test: its catalog, its save folder and the backup folder it writes to.</summary>
    private sealed record Setup(string CatalogPath, string SaveDir, string BackupRoot)
    {
        /// <summary>Where this game's archives go: one folder per game id under the backup root.</summary>
        public string ArchiveDir => Path.Combine(BackupRoot, GameId);
    }

    /// <summary>A game with an empty save folder, backing up into the world's <c>backups</c> folder.</summary>
    private static Setup NewGame(TestWorld world, string? saveDirTemplate = null, string? backupRoot = null)
    {
        var saveDir = world.SaveDir(GameId);
        var root = backupRoot ?? world.BackupRoot;
        var catalog = world.WriteCatalog(root, (GameId, DisplayName, saveDirTemplate ?? saveDir));
        return new Setup(catalog, saveDir, root);
    }

    /// <summary>A game whose save folder holds one file.</summary>
    private static Setup WithSaveFile(TestWorld world, string fileName = "save.dat", string content = "payload")
    {
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, fileName), content);
        return game;
    }

    /// <summary>The archive holds exactly these file entries, in any order, ignoring a <c>.savegamebunker/</c> folder.</summary>
    private static void AssertEntries(string archive, params string[] expected)
    {
        var actual = ArchiveInspector.EntryNames(archive);
        Assert.True(
            actual.SetEquals(expected),
            $"Expected entries [{string.Join(", ", expected.Order())}] but the archive holds [{string.Join(", ", actual.Order())}].");
    }

    /// <summary>Succeeds only for a backup that wrote an archive, and says what happened otherwise.</summary>
    private static void AssertWritten(BackupOutcome outcome) =>
        Assert.True(
            outcome.Kind is OutcomeKind.Created or OutcomeKind.Partial,
            $"Expected a written archive but the backup ended {outcome.Kind} ({outcome.Failure}).");
}
