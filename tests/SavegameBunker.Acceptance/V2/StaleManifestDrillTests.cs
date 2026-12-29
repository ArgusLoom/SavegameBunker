using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Acceptance.V2;

/// <summary>
/// The way back to v2 (D-04): a player restored a v2 archive with 1.0.2, played on, backed up with 1.0.2 and opens that backup in
/// v2 again. The archive is the one v1.0.2 itself wrote; it holds the list of files of the v2 archive, which no longer matches. The
/// real engine comes from <see cref="V2Driver"/>, so the drill runs on both platforms. V2 only: the case cannot exist in v1.
/// </summary>
public sealed class StaleManifestDrillTests
{
    private const string Game = "fixture-game";
    private const string V1Name = "2026-12-28_203847.zip";

    // What changed-tree.zip holds outside .savegamebunker/ (see Fixtures/README.md).
    private static readonly string[] ArchiveFiles = ["profile/progress.dat", "slot1.sav", "slot2.sav", "slot3.sav"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    [Trait("Slice", "Restore")]
    public async Task A_backup_1_0_2_made_over_a_restored_v2_archive_is_asked_about_and_restored()
    {
        using TestWorld world = TestWorld.Create();
        V2Driver driver = new();
        string root = world.Root.Combine("backups");
        string save = world.SaveDir(Game);
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "archives", "v1-over-v2", "changed-tree.zip");
        string placed = Path.Combine(root, Game, V1Name);
        Directory.CreateDirectory(Path.GetDirectoryName(placed)!);
        File.Copy(fixture, placed);
        world.WriteFile(Path.Combine("saves", Game, "slot1.sav"), "the saves on disk now");
        CatalogSession session = await driver.Engine.Catalog.OpenAsync(world.WriteCatalog(root, (Game, "Fixture Game", save)), Ct);
        GameId id = GameId.Create(Game)!;
        StoredArchive archive = driver.Engine.Archives.List(root, id).Archives.Single();
        List<RestorePrompt> prompts = [];

        RestoreOutcome outcome = await driver.Engine.Restore.RestoreAsync(
            new RestoreRequest(session.Current, id, archive, new OperationId(1)),
            (prompt, _) =>
            {
                prompts.Add(prompt);
                return ValueTask.FromResult(true);
            },
            onSwapBegin: null,
            progress: null,
            Ct);

        Assert.True(Assert.Single(prompts).ArchiveHasStaleManifest);
        RestoreRestored restored = Assert.IsType<RestoreRestored>(outcome);
        Assert.Equal(
            ArchiveFiles,
            Directory.EnumerateFiles(save, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(save, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal));
        foreach (string name in ArchiveFiles)
        {
            Assert.Equal(ArchiveInspector.ReadEntryBytes(fixture, name), await File.ReadAllBytesAsync(Path.Combine(save, name), Ct));
        }

        Assert.False(Directory.Exists(Path.Combine(save, ".savegamebunker")));
        Assert.NotNull(restored.SafetyCopy);
        Assert.Equal("the saves on disk now"u8.ToArray(), ArchiveInspector.ReadEntryBytes(restored.SafetyCopy.FullPath, "slot1.sav"));
    }
}
