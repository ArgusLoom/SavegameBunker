using System.Security.AccessControl;
using System.Security.Principal;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-13, T-08-22: the one call of the App that deletes a backup, over the real engine in a temp folder. It deletes only an archive
/// the listing of the game holds now; every other path is refused and the file stays on disk.
/// </summary>
public sealed class DeleteBackupFlowTests : IDisposable
{
    private readonly AppWorld _world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Saga"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Alpha => GameId.Create("alpha")!;

    public void Dispose() => _world.Dispose();

    // A file under the world's folder; a listing reads names and never opens an archive, so any content will do.
    private string Write(params string[] parts)
    {
        string path = Path.Combine([_world.Root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "archive");
        return path;
    }

    private string[] EveryFile() => [.. Directory.EnumerateFiles(_world.Root, "*.*", SearchOption.AllDirectories).Where(path => path.EndsWith(".zip", StringComparison.Ordinal) || path.EndsWith(".txt", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    // The path as the listing spells it, which is what the restore picker hands back.
    private static string Listed(ShellEngine engine, CatalogLoad load, string fileName) =>
        engine.ListArchives(engine.ResolveBackupRoot(load).Value, Alpha).Archives.Single(archive => archive.FileName == fileName).FullPath;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_listed_archive_is_deleted_also_in_another_case_and_its_sibling_stays(bool otherCase)
    {
        string doomed = Write("backups", "alpha", "doomed.zip");
        string kept = Write("backups", "alpha", "kept.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "doomed.zip");

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, otherCase ? listed.ToUpperInvariant() : listed, Ct);

        Assert.True(result.IsSuccess);

        // The engine is given the path of the listing, not the caller's spelling of it.
        Assert.Equal(listed, result.Value);
        Assert.False(File.Exists(doomed));
        Assert.True(File.Exists(kept));
    }

    [Theory]
    [InlineData("another game")]
    [InlineData("up and into another game")]
    [InlineData("beside the backup folder")]
    [InlineData("beside the game folders")]
    [InlineData("below the game folder")]
    [InlineData("not a zip")]
    [InlineData("the game folder")]
    [InlineData("relative")]
    [InlineData("forward slashes")]
    [InlineData("blank")]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_path_the_listing_of_the_game_does_not_hold_is_not_found_and_nothing_is_deleted(string which)
    {
        string mine = Write("backups", "alpha", "mine.zip");
        string theirs = Write("backups", "beta", "theirs.zip");
        string outside = Write("outside.zip");
        string loose = Write("backups", "loose.zip");
        string nested = Write("backups", "alpha", "old", "nested.zip");
        string note = Write("backups", "alpha", "note.txt");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");
        string folder = Path.GetDirectoryName(listed)!;
        string path = which switch
        {
            "another game" => theirs,
            "up and into another game" => Path.Combine(folder, "..", "beta", "theirs.zip"),
            "beside the backup folder" => outside,
            "beside the game folders" => loose,
            "below the game folder" => nested,
            "not a zip" => note,
            "the game folder" => folder,
            "relative" => Path.GetRelativePath(Environment.CurrentDirectory, mine),
            "forward slashes" => listed.Replace('\\', '/'),
            _ => " ",
        };
        string[] before = EveryFile();

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, path, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveNotFound, result.Error!.Code);
        Assert.Equal(before, EveryFile());
        Assert.True(File.Exists(mine));
        Assert.True(File.Exists(theirs));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_game_the_catalog_does_not_hold_keeps_its_archives()
    {
        string orphan = Write("backups", "gone", "orphan.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        GameId gone = GameId.Create("gone")!;
        string listed = Assert.Single(engine.ListArchives(engine.ResolveBackupRoot(load).Value, gone).Archives).FullPath;

        Result<string> result = await engine.DeleteArchiveAsync(load, gone, listed, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveNotFound, result.Error!.Code);
        Assert.True(File.Exists(orphan));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task With_no_backup_folder_chosen_nothing_is_deleted()
    {
        using AppWorld world = AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest"));
        string archive = Path.Combine(world.Root, "backups", "alpha", "mine.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(archive)!);
        await File.WriteAllTextAsync(archive, "archive", Ct);
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        Result<string> root = engine.ResolveBackupRoot(load);
        Assert.False(root.IsSuccess);

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, archive, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(root.Error!.Code, result.Error!.Code);
        Assert.True(File.Exists(archive));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task An_archive_folder_that_cannot_be_listed_is_unreadable_and_nothing_is_deleted()
    {
        string archive = Write("backups", "alpha", "mine.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");

        var folder = new DirectoryInfo(Path.GetDirectoryName(listed)!);
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        DirectorySecurity security = folder.GetAccessControl();
        security.AddAccessRule(deny);
        folder.SetAccessControl(security);
        Result<string> result;
        try
        {
            Assert.False(engine.ListArchives(engine.ResolveBackupRoot(load).Value, Alpha).Readable);
            result = await engine.DeleteArchiveAsync(load, Alpha, listed, Ct);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            folder.SetAccessControl(security);
        }

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveUnreadable, result.Error!.Code);
        Assert.True(File.Exists(archive));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_delete_cancelled_before_it_starts_keeps_the_archive()
    {
        string archive = Write("backups", "alpha", "mine.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, listed, cancel.Token);

        Assert.True(result.IsCancelled);
        Assert.True(File.Exists(archive));
    }
}
