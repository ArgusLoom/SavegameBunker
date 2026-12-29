using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Catalog;

namespace SavegameBunker.Core.Tests.Layout;

/// <summary>
/// The overlap rule on resolved paths (OD1, CAT-03) and its time limit (CAT-04): a backup root, a game's
/// archive folder and a save folder may not be equal to, inside or contain one another, whatever
/// spelling names them, and a path that cannot be resolved in time is Unknown, never a guess.
/// </summary>
public sealed class LayoutCheckerTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private static LayoutGame Game(string id, string? saveFolder) => new(GameId.Create(id)!, saveFolder);

    /// <summary>Reduces a verdict to one word so a spelled path can be compared with the plain one.</summary>
    private static string Word(LayoutVerdict verdict) => verdict.Match(
        _ => "disjoint",
        overlap => overlap.Relation == OverlapRelation.SaveFolderContainsBackup ? "contains" : "inside",
        _ => "unknown");

    private async Task<string> VerdictAsync(string backupRoot, string saveFolder)
    {
        var layout = await _world.Engine().Layout.CheckAsync(backupRoot, [Game("g", saveFolder)], Ct);
        return Word(Assert.Single(layout).Verdict);
    }

    /// <summary>Makes a folder link, a symlink first and a junction on Windows second, or skips the test.</summary>
    private static void LinkOrSkip(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!OperatingSystem.IsWindows())
            {
                Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
            }
        }

        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "/c", "mklink", "/J", link, target })
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start) ?? throw new InvalidOperationException("The process did not start.");
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                Assert.Skip("platform: junction mklink /J failed (exit " + process.ExitCode + ")");
            }
        }
        catch (Win32Exception)
        {
            Assert.Skip("platform: junction cmd.exe could not run");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-001")]
    public async Task Equal_folders_overlap_as_a_save_folder_containing_the_backup_root()
    {
        var folder = _world.Combine("same");
        Directory.CreateDirectory(folder);

        Assert.Equal("contains", await VerdictAsync(folder, folder));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-002")]
    public async Task A_save_folder_containing_the_backup_root_overlaps()
    {
        var save = _world.Combine("save");
        var root = Path.Combine(save, "backups");
        Directory.CreateDirectory(root);

        Assert.Equal("contains", await VerdictAsync(root, save));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-003")]
    public async Task A_save_folder_inside_the_backup_root_overlaps()
    {
        var root = _world.Combine("backups");
        var save = Path.Combine(root, "game");
        Directory.CreateDirectory(save);

        Assert.Equal("inside", await VerdictAsync(root, save));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-004")]
    public async Task A_save_folder_inside_another_games_archive_folder_that_is_a_link_overlaps()
    {
        var elsewhere = _world.Combine("elsewhere");
        var save = Path.Combine(elsewhere, "save");
        Directory.CreateDirectory(save);
        var root = _world.Combine("backups");
        Directory.CreateDirectory(root);
        LinkOrSkip(Path.Combine(root, "other"), elsewhere);

        var layout = await _world.Engine().Layout.CheckAsync(
            root,
            [Game("other", _world.Combine("far", "other-save")), Game("mine", save)],
            Ct);

        var mine = layout.Single(l => l.Id.Value == "mine");
        var overlap = mine.Verdict.Match<LayoutOverlap?>(_ => null, o => o, _ => null);
        Assert.NotNull(overlap);
        Assert.Equal(OverlapRelation.SaveFolderInsideBackup, overlap.Relation);
        Assert.Equal(Path.Combine(root, "other"), overlap.BackupFolder);
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-005")]
    public async Task A_name_that_only_shares_a_prefix_with_the_backup_folder_is_disjoint()
    {
        var backup = _world.Combine("x", "Backup");
        var backups = _world.Combine("x", "Backups");
        Directory.CreateDirectory(backup);
        Directory.CreateDirectory(backups);

        Assert.Equal("disjoint", await VerdictAsync(backup, backups));
        Assert.Equal("disjoint", await VerdictAsync(backups, backup));
    }

    [Theory]
    [Trait("Behavior", "BHV-LAYOUT-006")]
    [InlineData("nonexistent")]
    [InlineData("trailing-separator")]
    [InlineData("dot-dot")]
    public async Task A_spelling_of_a_folder_gives_the_verdict_of_the_plain_path(string spelling)
    {
        var parent = _world.Combine("parent");
        var backups = Path.Combine(parent, "b");
        var inside = Path.Combine(backups, "x");
        var inner = Path.Combine(backups, "c");
        var other = Path.Combine(parent, "o");
        foreach (var folder in new[] { inside, inner, other })
        {
            Directory.CreateDirectory(folder);
        }

        string Spell(string path) => spelling switch
        {
            // The same layout shifted below a folder that does not exist: nothing there to resolve.
            "nonexistent" => path.Replace(parent, Path.Combine(_world.Root, "ghost", "parent"), StringComparison.Ordinal),
            "trailing-separator" => path + Path.DirectorySeparatorChar,
            _ => Path.Combine(path, "ghost", ".."),
        };

        (string Backup, string Save, string Expected)[] cases =
        [
            (backups, inside, "inside"),
            (inner, backups, "contains"),
            (backups, other, "disjoint"),
        ];
        foreach (var (backup, save, expected) in cases)
        {
            Assert.Equal(expected, await VerdictAsync(backup, save));
            Assert.Equal(expected, await VerdictAsync(Spell(backup), Spell(save)));
            if (spelling != "nonexistent")
            {
                // Shifting only one side would change the layout; the other spellings keep the folder itself.
                Assert.Equal(expected, await VerdictAsync(backup, Spell(save)));
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-007")]
    public async Task A_save_folder_reached_through_a_link_into_the_backup_root_overlaps()
    {
        var root = _world.Combine("backups");
        var inside = Path.Combine(root, "x");
        Directory.CreateDirectory(inside);
        var link = _world.Combine("shortcut");
        LinkOrSkip(link, root);

        Assert.Equal("inside", await VerdictAsync(root, Path.Combine(link, "x")));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-008")]
    public async Task With_no_backup_root_every_game_is_disjoint_and_the_catalog_loads()
    {
        var layout = await _world.Engine().Layout.CheckAsync(null, [Game("a", _world.Combine("a")), Game("b", _world.Combine("b"))], Ct);
        Assert.All(layout, l => Assert.Equal("disjoint", Word(l.Verdict)));

        await _world.WriteAsync(
            $$"""{ "games": [ { "id": "a", "displayName": "A", "saveDirTemplate": "{{CatalogWorld.Slash(_world.Combine("a"))}}" } ] }""",
            Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        Assert.Null(session.Current.Fatal);
        Assert.Single(session.Current.Data.Games);
        Assert.All(session.Current.Layout, l => Assert.Equal("disjoint", Word(l.Verdict)));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-009")]
    public async Task A_resolve_beyond_the_time_limit_is_unknown_and_the_check_completes_without_it()
    {
        using var release = new ManualResetEventSlim();
        var canonicalizer = new ScriptedCanonicalizer((path, _) =>
        {
            release.Wait(TimeSpan.FromSeconds(30));
            return path;
        });
        var clock = new FakeTimeProvider();
        var checker = new LayoutChecker(new BoundedCanonicalizer(canonicalizer, clock, LayoutChecker.ResolveTimeLimit));
        try
        {
            var check = checker.CheckAsync(_world.Combine("backups"), [Game("g", _world.Combine("save"))], Ct);
            await CatalogWorld.AdvanceUntilCompletedAsync(clock, check, Ct);

            Assert.False(release.IsSet);
            Assert.Equal("unknown", Word(Assert.Single(await check).Verdict));
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-010")]
    public async Task A_volume_with_an_outstanding_resolve_is_unknown_without_a_second_call_until_the_first_returns()
    {
        using var release = new ManualResetEventSlim();
        var canonicalizer = new ScriptedCanonicalizer((path, call) =>
        {
            if (call == 1)
            {
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return path;
        });
        var clock = new FakeTimeProvider();
        var checker = new LayoutChecker(new BoundedCanonicalizer(canonicalizer, clock, LayoutChecker.ResolveTimeLimit));
        var games = new[] { Game("g", _world.Combine("save")), Game("h", _world.Combine("save2")) };
        try
        {
            var first = checker.CheckAsync(_world.Combine("backups"), games, Ct);

            // The resolve runs on another thread. On a busy machine the clock could pass the limit before it had started, and the count below
            // would be 0.
            Assert.True(SpinWait.SpinUntil(() => canonicalizer.Calls == 1, TimeSpan.FromSeconds(15)), "the first resolve did not start");
            await CatalogWorld.AdvanceUntilCompletedAsync(clock, first, Ct);

            Assert.All(await first, l => Assert.Equal("unknown", Word(l.Verdict)));
            Assert.Equal(1, canonicalizer.Calls);
        }
        finally
        {
            release.Set();
        }

        // The first resolve has returned, so its volume resolves again; the mark clears on the pool.
        var deadline = DateTime.UtcNow.AddSeconds(15);
        IReadOnlyList<GameLayout> again;
        do
        {
            Assert.True(DateTime.UtcNow < deadline, "the volume stayed marked slow after the resolve returned");
            await Task.Delay(10, Ct);
            again = await checker.CheckAsync(_world.Combine("backups"), games, Ct);
        }
        while (again.Any(l => Word(l.Verdict) == "unknown"));

        Assert.All(again, l => Assert.Equal("disjoint", Word(l.Verdict)));
        Assert.True(canonicalizer.Calls > 1);
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-011")]
    public async Task A_canonicalizer_that_returns_null_gives_unknown()
    {
        var canonicalizer = new ScriptedCanonicalizer((_, _) => null);
        var checker = new LayoutChecker(new BoundedCanonicalizer(canonicalizer, new FakeTimeProvider(), LayoutChecker.ResolveTimeLimit));

        var layout = await checker.CheckAsync(_world.Combine("backups"), [Game("g", _world.Combine("save"))], Ct);

        Assert.Equal("unknown", Word(Assert.Single(layout).Verdict));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-012")]
    public async Task RequireDisjoint_maps_each_verdict_to_its_outcome()
    {
        var layout = _world.Engine().Layout;
        var root = _world.Combine("backups");
        var inside = Path.Combine(root, "x");
        var disjoint = _world.Combine("saves", "y");
        Directory.CreateDirectory(inside);
        Directory.CreateDirectory(disjoint);
        var id = GameId.Create("g")!;

        var contains = await layout.RequireDisjointAsync(inside, [new LayoutGame(id, root)], id, Ct);
        var within = await layout.RequireDisjointAsync(root, [new LayoutGame(id, inside)], id, Ct);
        var unknown = await layout.RequireDisjointAsync(root, [new LayoutGame(id, "relative/save")], id, Ct);
        var ok = await layout.RequireDisjointAsync(root, [new LayoutGame(id, disjoint)], id, Ct);

        Assert.Equal(ErrorCode.LayoutSaveFolderContainsBackup, contains.Error!.Code);
        Assert.Equal(ErrorCode.LayoutSaveFolderInsideBackup, within.Error!.Code);
        Assert.Equal(ErrorCode.LayoutUnknown, unknown.Error!.Code);
        Assert.True(ok.IsSuccess);
        Assert.Equal(disjoint, ok.Value);
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-013")]
    public async Task A_save_refuses_an_added_overlap_and_a_root_change_into_a_save_folder_but_allows_the_rest()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var before = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        var template = CatalogWorld.Slash;

        // An added game whose save folder is inside the backup root.
        var added = new CatalogData(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame("bad", "bad", template(Path.Combine(_world.BackupFolder, "bad")))]);
        var addedResult = await session.SaveAsync(added, new CatalogEdit(CatalogEditKind.AddGame, "bad", 1), Ct);

        // A backup folder that holds a game's save folder.
        var moved = new CatalogData(template(_world.Combine("saves")), session.Current.Data.Games);
        var movedResult = await session.SaveAsync(moved, new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0), Ct);

        Assert.Equal(ErrorCode.LayoutSaveFolderInsideBackup, addedResult.Error!.Code);
        Assert.Equal(ErrorCode.LayoutSaveFolderInsideBackup, movedResult.Error!.Code);
        Assert.Equal(before, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());

        // An Unknown verdict at save time (a variable that does not expand) does not refuse a save.
        var unknown = new CatalogData(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame("odd", "odd", "%SGB_SURELY_UNSET_VARIABLE%/save")]);
        Assert.True((await session.SaveAsync(unknown, new CatalogEdit(CatalogEditKind.AddGame, "odd", 1), Ct)).IsSaved);

        // A disjoint game is added while another game already overlaps: only added or changed games are checked.
        await _world.WriteAsync(
            $$"""
            { "backupRoot": "{{template(_world.BackupFolder)}}", "games": [
              { "id": "over", "displayName": "over", "saveDirTemplate": "{{template(Path.Combine(_world.BackupFolder, "over"))}}" } ] }
            """,
            Ct);
        var overlapping = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        var fine = new CatalogData(
            overlapping.Current.Data.BackupRootTemplate,
            [.. overlapping.Current.Data.Games, new CatalogGame("fine", "fine", template(_world.SaveFolder("fine")))]);
        Assert.True((await overlapping.SaveAsync(fine, new CatalogEdit(CatalogEditKind.AddGame, "fine", 1), Ct)).IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-019")]
    public async Task A_save_that_adds_a_game_whose_archive_folder_is_a_link_into_an_unchanged_games_save_folder_is_refused()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var before = await _world.ReadAsync(Ct);
        Directory.CreateDirectory(_world.SaveFolder("alpha"));
        Directory.CreateDirectory(_world.BackupFolder);
        LinkOrSkip(Path.Combine(_world.BackupFolder, "foo"), _world.SaveFolder("alpha"));
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.Equal("disjoint", Word(session.Current.Layout.Single().Verdict));

        // The added game's own save folder is harmless; its archive folder is what overlaps alpha.
        var added = new CatalogData(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame("foo", "foo", CatalogWorld.Slash(_world.SaveFolder("foo")))]);
        var result = await session.SaveAsync(added, new CatalogEdit(CatalogEditKind.AddGame, "foo", 1), Ct);

        Assert.Equal(ErrorCode.LayoutSaveFolderContainsBackup, result.Error!.Code);
        Assert.Equal(Path.Combine(_world.BackupFolder, "foo"), result.Error.Arguments[0]);
        Assert.Equal(before, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-014")]
    public async Task A_load_reports_an_overlapping_game_and_still_returns_every_game()
    {
        await _world.WriteAsync(
            $$"""
            { "backupRoot": "{{CatalogWorld.Slash(_world.BackupFolder)}}", "games": [
              { "id": "fine", "displayName": "fine", "saveDirTemplate": "{{CatalogWorld.Slash(_world.SaveFolder("fine"))}}" },
              { "id": "over", "displayName": "over", "saveDirTemplate": "{{CatalogWorld.Slash(_world.BackupFolder)}}" } ] }
            """,
            Ct);

        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        Assert.Equal(["fine", "over"], session.Current.Data.Games.Select(g => g.Id).ToArray());
        Assert.Equal("disjoint", Word(session.Current.Layout.Single(l => l.Id.Value == "fine").Verdict));
        Assert.Equal("contains", Word(session.Current.Layout.Single(l => l.Id.Value == "over").Verdict));
    }
}
