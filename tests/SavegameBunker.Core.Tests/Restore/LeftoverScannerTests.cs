using System.Diagnostics;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>The startup leftover report (RST-10). It names folders and never changes them.</summary>
public sealed class LeftoverScannerTests : IDisposable
{
    private readonly RecoveryWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-117")]
    public async Task Leftovers_beside_a_cataloged_save_folder_are_reported_and_left_byte_for_byte()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        string save = _world.SaveFolder;
        Directory.CreateDirectory(save);
        string old = Sibling(save, RestorePlan.OldMarker);
        string staging = Sibling(save, RestorePlan.StagingMarker);
        RecoveryWorld.WriteTree(old, new Dictionary<string, string>(StringComparer.Ordinal) { ["slot.dat"] = "old" });
        RecoveryWorld.WriteTree(staging, new Dictionary<string, string>(StringComparer.Ordinal) { ["slot.dat"] = "tmp" });
        string other = Path.Combine(Path.GetDirectoryName(save)!, "other" + RestorePlan.OldMarker + Guid.NewGuid().ToString("N"));
        RecoveryWorld.WriteTree(other, new Dictionary<string, string>(StringComparer.Ordinal) { ["slot.dat"] = "stranger" });
        SortedDictionary<string, string?> oldBefore = RecoveryWorld.Tree(old);
        SortedDictionary<string, string?> stagingBefore = RecoveryWorld.Tree(staging);

        IReadOnlyList<GameLeftover> found = await _world.Engine().Leftovers.FindAsync(load, Ct);

        Assert.Equal(2, found.Count);
        Assert.Contains(found, item => item.Folder.Kind == LeftoverKind.Old && Same(item.Folder.Path, old));
        Assert.Contains(found, item => item.Folder.Kind == LeftoverKind.Staging && Same(item.Folder.Path, staging));
        Assert.DoesNotContain(found, item => Same(item.Folder.Path, other));
        Assert.All(found, item => Assert.Equal(RecoveryWorld.Game, item.Game.Value));
        Assert.Equal(oldBefore, RecoveryWorld.Tree(old));
        Assert.Equal(stagingBefore, RecoveryWorld.Tree(staging));
        Assert.True(Directory.Exists(other));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-118")]
    public async Task A_sibling_a_valid_journal_names_is_not_reported()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, true, false), true, true);
        string stray = Sibling(scene.Plan.Target, RestorePlan.TrashMarker);
        Directory.CreateDirectory(stray);
        await File.WriteAllTextAsync(Path.Combine(stray, "note.dat"), "stray", Ct);

        IReadOnlyList<GameLeftover> found = await scene.Engine.Leftovers.FindAsync(scene.Load, Ct);

        GameLeftover only = Assert.Single(found);
        Assert.Equal(LeftoverKind.Trash, only.Folder.Kind);
        Assert.True(Same(only.Folder.Path, stray));
        Assert.True(Directory.Exists(scene.Plan.Old));
        Assert.True(Directory.Exists(scene.Plan.Staging));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-118")]
    public async Task A_sibling_two_conflicting_journals_name_is_not_reported()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        await RecoveryWorld.PublishConflictAsync(scene);

        Assert.Empty(await scene.Engine.Leftovers.FindAsync(scene.Load, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-118")]
    public async Task Nothing_is_reported_while_a_journal_cannot_be_read()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "platform: file-lock");
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, true, false), true, true);
        await using FileStream held = new(scene.Entry.Path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Empty(await scene.Engine.Leftovers.FindAsync(scene.Load, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-118")]
    public async Task Nothing_is_reported_while_the_journals_cannot_be_listed()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        Directory.CreateDirectory(_world.SaveFolder);
        Directory.CreateDirectory(Sibling(_world.SaveFolder, RestorePlan.OldMarker));
        EngineServices engine = _world.Engine();
        Directory.CreateDirectory(Path.GetDirectoryName(engine.Journals.Folder)!);
        await File.WriteAllTextAsync(engine.Journals.Folder, "a file where the folder belongs", Ct);

        Assert.Empty(await engine.Leftovers.FindAsync(load, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-117")]
    public async Task A_game_whose_save_folder_does_not_resolve_is_skipped_and_the_rest_are_reported()
    {
        string save = _world.Backup.SaveFolder(RecoveryWorld.Game);
        string json = "{ \"backupRoot\": \"" + Slash(_world.Backup.BackupFolder) + "\", \"games\": ["
            + "{ \"id\": \"alpha\", \"displayName\": \"Alpha Game\", \"saveDirTemplate\": \"" + Slash(save) + "\" },"
            + "{ \"id\": \"beta\", \"displayName\": \"Beta\", \"saveDirTemplate\": \"%NOT_A_KNOWN_FOLDER%/saves\" }"
            + "] }";
        CatalogLoad load = await _world.Backup.LoadTextAsync(json);
        Directory.CreateDirectory(save);
        string old = Sibling(save, RestorePlan.OldMarker);
        Directory.CreateDirectory(old);

        IReadOnlyList<GameLeftover> found = await _world.Engine().Leftovers.FindAsync(load, Ct);

        GameLeftover only = Assert.Single(found);
        Assert.Equal("alpha", only.Game.Value);
        Assert.Equal("Alpha Game", only.DisplayName);
        Assert.Equal(LeftoverKind.Old, only.Folder.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-144")]
    public async Task A_folder_found_beside_both_the_cataloged_path_and_its_resolved_target_is_reported_once()
    {
        string save = _world.SaveFolder;
        Directory.CreateDirectory(save);
        string viaDotDot = Path.Combine(save, "..", Path.GetFileName(save));
        string json = "{ \"backupRoot\": \"" + Slash(_world.Backup.BackupFolder) + "\", \"games\": ["
            + "{ \"id\": \"alpha\", \"displayName\": \"alpha\", \"saveDirTemplate\": \"" + Slash(viaDotDot) + "\" }"
            + "] }";
        CatalogLoad load = await _world.Backup.LoadTextAsync(json);
        string old = Sibling(save, RestorePlan.OldMarker);
        Directory.CreateDirectory(old);
        await File.WriteAllTextAsync(Path.Combine(old, "slot.dat"), "once", Ct);

        IReadOnlyList<GameLeftover> found = await _world.Engine().Leftovers.FindAsync(load, Ct);

        GameLeftover only = Assert.Single(found);
        Assert.Equal(LeftoverKind.Old, only.Folder.Kind);
        Assert.Equal("once", await File.ReadAllTextAsync(Path.Combine(only.Folder.Path, "slot.dat"), Ct));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-144")]
    [InlineData("")]
    [InlineData("/")]
    public async Task A_v1_leftover_beside_a_junction_is_reported_together_with_one_beside_the_target(string suffix)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: junction NTFS junctions exist only on Windows");
        }

        string target = _world.Backup.Combine("real-saves");
        Directory.CreateDirectory(target);
        await File.WriteAllTextAsync(Path.Combine(target, "slot.dat"), "live", Ct);
        string link = _world.Backup.Combine("linked-saves");
        if (!TryCreateJunction(link, target))
        {
            Assert.Skip("platform: junction could not be created (mklink failed)");
        }

        string besideLink = Sibling(link, RestorePlan.OldMarker);
        string besideTarget = Sibling(target, RestorePlan.OldMarker);
        Directory.CreateDirectory(besideLink);
        Directory.CreateDirectory(besideTarget);
        await File.WriteAllTextAsync(Path.Combine(besideLink, "slot.dat"), "v1", Ct);
        await File.WriteAllTextAsync(Path.Combine(besideTarget, "slot.dat"), "resolved", Ct);
        string json = "{ \"games\": [ { \"id\": \"alpha\", \"displayName\": \"alpha\", \"saveDirTemplate\": \"" + Slash(link) + suffix + "\" } ] }";
        CatalogLoad load = await _world.Backup.LoadTextAsync(json);

        IReadOnlyList<GameLeftover> found = await _world.Engine().Leftovers.FindAsync(load, Ct);

        Assert.Equal(2, found.Select(item => item.Folder.Path).Distinct(WindowsPathComparer.Instance).Count());
        Assert.Contains(found, item => Same(item.Folder.Path, besideLink) && item.Folder.Kind == LeftoverKind.Old);
        Assert.Contains(found, item => Same(item.Folder.Path, besideTarget) && item.Folder.Kind == LeftoverKind.Old);
        Assert.Equal("v1", await File.ReadAllTextAsync(Path.Combine(besideLink, "slot.dat"), Ct));
    }

    private static string Sibling(string save, string marker) =>
        save + marker + Guid.NewGuid().ToString("N");

    private static string Slash(string path) => path.Replace('\\', '/');

    private static bool Same(string left, string right) => WindowsPathComparer.Instance.Equals(left, right);

    private static bool TryCreateJunction(string link, string target)
    {
        ProcessStartInfo start = new("cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("mklink");
        start.ArgumentList.Add("/J");
        start.ArgumentList.Add(link);
        start.ArgumentList.Add(target);
        using Process? process = Process.Start(start);
        if (process is null)
        {
            return false;
        }

        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 && Directory.Exists(link);
    }
}
