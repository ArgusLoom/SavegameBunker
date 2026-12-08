using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// What a restore does to the current saves, the only destructive operation of the app: the order of
/// its steps as observable state after each failure point, the safety copy, the question it asks, the
/// three progress steps and the limits on an archive. Asserted through <see cref="IRestoreDriver"/>
/// only; archives to restore come from <see cref="IBackupDriver.BackupAsync"/> or from the fixture
/// corpus, and a test never extracts one. A declined restore is <see cref="OutcomeKind.Declined"/> and
/// carries the question it asked, so it can never be mistaken for a restore that changed nothing.
/// Message wording is not part of the contract: a failure is a <see cref="RestoreFailureCode"/> plus
/// the <see cref="RestoreOutcome.Subject"/> and <see cref="RestoreOutcome.Detail"/> the message names.
/// Every test runs inside its own <see cref="TestWorld"/>, never against real save data.
/// </summary>
public abstract class RestoreContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    // ------------------------------------------------------------------ the round trip

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-001")]
    [Trait("Slice", "Restore")]
    public async Task Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);

        Directory.Delete(game.SaveDir, recursive: true);
        Directory.CreateDirectory(game.SaveDir);
        File.WriteAllText(Path.Combine(game.SaveDir, "mutated.dat"), "mutated");

        var outcome = await driver.RestoreAsync(game.CatalogPath, GameId, archive, _ => true, ct: TestContext.Current.CancellationToken);

        AssertRestored(outcome);
        Assert.False(File.Exists(Path.Combine(game.SaveDir, "mutated.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        Assert.Equal("nested-payload", File.ReadAllText(Path.Combine(game.SaveDir, "nested", "inner.dat")));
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

    /// <summary>A game whose save folder holds <c>save.dat</c> and <c>nested/inner.dat</c>, so a test can pin the folder structure.</summary>
    private static Setup WithNestedSaves(TestWorld world)
    {
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        world.WriteFile(Path.Combine("saves", GameId, "nested", "inner.dat"), "nested-payload");
        return game;
    }

    /// <summary>
    /// Writes the archive a restore will restore. Always a new archive (<c>AllowReuse: false</c>) so the
    /// helper stays independent of OD8, and always through the driver, so the archive is one this engine
    /// wrote itself.
    /// </summary>
    private static async Task<string> BackUpAsync(IEngineDriver driver, Setup game)
    {
        var outcome = await driver.BackupAsync(
            game.CatalogPath, GameId, new BackupRequest(AllowReuse: false), ct: TestContext.Current.CancellationToken);
        Assert.True(
            outcome.Kind is OutcomeKind.Created or OutcomeKind.Partial,
            $"The set-up backup ended {outcome.Kind} ({outcome.Failure}).");
        return outcome.ArchivePath!;
    }

    /// <summary>Succeeds only for a restore that replaced the saves, and says what happened otherwise.</summary>
    private static void AssertRestored(RestoreOutcome outcome) =>
        Assert.True(
            outcome.Kind == OutcomeKind.Restored,
            $"Expected a restored save folder but the restore ended {outcome.Kind} ({outcome.Failure}: {outcome.Detail}).");
}
