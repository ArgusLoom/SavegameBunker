using System.Text.Json;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.LayoutSelfTests;

/// <summary>
/// Infrastructure tests for the guarded temp root. Every behaviour test stands on it, so cleanup
/// that follows a junction or leaves a denied folder behind would damage the machine or poison
/// the next run. These tests carry no Behavior trait: they pin the test harness, not the engine.
/// </summary>
public sealed class TempRootSelfTests
{
    [Fact]
    public void Create_makes_an_sbk_folder_with_eight_hex_digits_directly_under_the_temp_path()
    {
        using var root = TempRoot.Create();

        var name = Path.GetFileName(root.Path);
        Assert.Matches("^sbk-[0-9a-f]{8}$", name);
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),
            Path.GetDirectoryName(root.Path));
        Assert.True(Directory.Exists(root.Path));
    }

    [Fact]
    public async Task Roots_created_in_parallel_get_distinct_folders()
    {
        var roots = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(TempRoot.Create, TestContext.Current.CancellationToken)));
        try
        {
            Assert.Equal(16, roots.Select(r => r.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
        finally
        {
            foreach (var root in roots)
                root.Dispose();
        }
    }

    [Fact]
    public void Combine_joins_under_the_root_and_refuses_a_path_that_escapes_it()
    {
        using var root = TempRoot.Create();

        Assert.Equal(Path.Combine(root.Path, "a", "b.txt"), root.Combine("a", "b.txt"));
        Assert.Throws<InvalidOperationException>(() => root.Combine("..", "elsewhere"));
    }

    [Fact]
    public void Dispose_of_an_empty_root_removes_the_folder_without_error()
    {
        var root = TempRoot.Create();

        root.Dispose();

        Assert.False(Directory.Exists(root.Path));
        Assert.Empty(root.Leftovers);
    }

    [Fact]
    public void Dispose_twice_is_a_no_op_the_second_time()
    {
        var root = TempRoot.Create();
        File.WriteAllText(root.Combine("a.txt"), "x");

        root.Dispose();
        root.Dispose();

        Assert.False(Directory.Exists(root.Path));
    }

    [Fact]
    public void Dispose_removes_read_only_files_and_nested_folders()
    {
        var root = TempRoot.Create();
        var nested = root.Combine("a", "b");
        Directory.CreateDirectory(nested);
        var file = Path.Combine(nested, "locked-by-attribute.txt");
        File.WriteAllText(file, "x");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        root.Dispose();

        Assert.False(Directory.Exists(root.Path));
        Assert.Empty(root.Leftovers);
    }

    [Fact]
    public void Dispose_removes_a_folder_under_a_deny_acl_after_resetting_it()
    {
        var root = TempRoot.Create();
        if (Capabilities.DenyAcl(root.Path) is { } why)
        {
            root.Dispose();
            Assert.Skip(why);
        }

        var denied = root.Combine("denied");
        Directory.CreateDirectory(denied);
        File.WriteAllText(Path.Combine(denied, "a.txt"), "x");
        LayoutGenerator.DenyRead(denied);

        root.Dispose();

        Assert.False(Directory.Exists(root.Path));
        Assert.Empty(root.Leftovers);
    }

    [Fact]
    public void Dispose_unlinks_a_junction_and_leaves_a_target_outside_the_root_untouched()
    {
        using var outside = TempRoot.Create();
        var root = TempRoot.Create();
        if (Capabilities.Junction(root.Path) is { } why)
        {
            root.Dispose();
            Assert.Skip(why);
        }

        var target = outside.Combine("target");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "keep.txt"), "must survive");
        LayoutGenerator.Junction(root, "link", target);

        root.Dispose();

        Assert.False(Directory.Exists(root.Path));
        Assert.Equal("must survive", File.ReadAllText(Path.Combine(target, "keep.txt")));
    }

    [Fact]
    public void Dispose_records_a_held_file_as_a_leftover_instead_of_throwing()
    {
        if (Capabilities.WindowsOnly("file-lock", "Windows share-mode semantics") is { } why) Assert.Skip(why);
        var root = TempRoot.Create();
        var held = root.Combine("held.txt");
        File.WriteAllText(held, "x");
        try
        {
            using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                root.Dispose();
            }

            Assert.Contains(root.Leftovers, p => string.Equals(p, held, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(root.Path))
                Directory.Delete(root.Path, recursive: true);
        }
    }

    [Fact]
    public void SweepStale_removes_only_old_folders_shaped_like_a_temp_root_and_a_second_run_finds_nothing()
    {
        // Sweeps a scratch folder this test made, not the machine's temp path: the sweep deletes by name
        // and age, so a run over the real temp path would also remove another process's old folders.
        using var scratch = TempRoot.Create();
        var stale = scratch.Combine("sbk-0a1b2c3d");
        var fresh = scratch.Combine("sbk-4e5f6a7b");
        var lookalike = scratch.Combine("sbk-notes");
        var unrelated = scratch.Combine("keep-me");
        foreach (var dir in new[] { stale, fresh, lookalike, unrelated })
            Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(stale, "old.txt"), "x");
        foreach (var dir in new[] { stale, lookalike, unrelated })
            Directory.SetCreationTimeUtc(dir, DateTime.UtcNow.AddHours(-3));

        var first = TempRoot.SweepStale(scratch.Path, TimeSpan.FromHours(1));
        var second = TempRoot.SweepStale(scratch.Path, TimeSpan.FromHours(1));

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        Assert.False(Directory.Exists(stale));
        Assert.True(Directory.Exists(fresh));
        Assert.True(Directory.Exists(lookalike));
        Assert.True(Directory.Exists(unrelated));
    }

    [Fact]
    public void SweepOnce_sweeps_a_stale_root_on_the_first_call_and_leaves_a_later_one_for_the_next_process()
    {
        using var scratch = TempRoot.Create();
        var firstStale = scratch.Combine("sbk-0a1b2c3d");
        var laterStale = scratch.Combine("sbk-4e5f6a7b");
        var recent = scratch.Combine("sbk-8c9d0e1f");
        Directory.CreateDirectory(firstStale);
        Directory.SetCreationTimeUtc(firstStale, DateTime.UtcNow.AddHours(-7));
        Directory.CreateDirectory(recent);
        Directory.SetCreationTimeUtc(recent, DateTime.UtcNow.AddHours(-2));
        var state = 0;

        TempRoot.SweepOnce(scratch.Path, ref state);
        Directory.CreateDirectory(laterStale);
        Directory.SetCreationTimeUtc(laterStale, DateTime.UtcNow.AddHours(-7));
        TempRoot.SweepOnce(scratch.Path, ref state);

        Assert.False(Directory.Exists(firstStale));
        Assert.True(Directory.Exists(recent)); // younger than the sweep threshold: a concurrent run may own it
        Assert.True(Directory.Exists(laterStale)); // the second call is a no-op
    }

    [Fact]
    public void Create_runs_the_stale_sweep_once_per_process()
    {
        using var root = TempRoot.Create();

        Assert.True(TempRoot.HasSweptThisProcess);
    }

    [Fact]
    public void TestWorld_gives_each_game_a_save_folder_and_one_backup_folder_inside_its_root()
    {
        using var world = TestWorld.Create();

        var saveDir = world.SaveDir("witcher3");

        Assert.True(Directory.Exists(saveDir));
        Assert.True(Directory.Exists(world.BackupRoot));
        Assert.StartsWith(world.Root.Path, saveDir, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(world.Root.Path, world.BackupRoot, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TestWorld_WriteFile_creates_parents_and_sets_the_requested_last_write_time()
    {
        using var world = TestWorld.Create();
        var when = new DateTime(2024, 3, 5, 12, 30, 10, DateTimeKind.Utc);

        var path = world.WriteFile("saves/g/sub/slot1.dat", "payload", when);

        Assert.Equal("payload", File.ReadAllText(path));
        Assert.Equal(when, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void TestWorld_WriteCatalog_writes_forward_slash_templates_and_parseable_json()
    {
        using var world = TestWorld.Create();

        var path = world.WriteCatalog(
            "E:\\Backups\\Bunker",
            ("witcher3", "The Witcher 3", "%DOCUMENTS%\\W3\\saves"),
            ("hades", "Hades", "%SAVEDGAMES%/Hades"));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("E:/Backups/Bunker", doc.RootElement.GetProperty("backupRoot").GetString());
        var games = doc.RootElement.GetProperty("games").EnumerateArray().ToList();
        Assert.Equal(2, games.Count);
        Assert.Equal("witcher3", games[0].GetProperty("id").GetString());
        Assert.Equal("The Witcher 3", games[0].GetProperty("displayName").GetString());
        Assert.Equal("%DOCUMENTS%/W3/saves", games[0].GetProperty("saveDirTemplate").GetString());
        Assert.DoesNotContain('\\', File.ReadAllText(path).Replace("\\n", "", StringComparison.Ordinal).Replace("\\r", "", StringComparison.Ordinal));
    }

    [Fact]
    public void TestWorld_WriteCatalog_without_a_backup_root_omits_the_key()
    {
        using var world = TestWorld.Create();

        var path = world.WriteCatalog(null, ("a", "A", "%APPDATA%/A"));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Assert.False(doc.RootElement.TryGetProperty("backupRoot", out _));
    }

    [Fact]
    public void TestWorld_WriteRawCatalog_writes_the_text_verbatim()
    {
        using var world = TestWorld.Create();

        var path = world.WriteRawCatalog("{ not json");

        Assert.Equal("{ not json", File.ReadAllText(path));
    }

    [Fact]
    public async Task RecordingProgress_keeps_every_report_made_from_many_threads()
    {
        var progress = new RecordingProgress<int>();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 100; i++)
                progress.Report(t * 100 + i);
        }, TestContext.Current.CancellationToken)));

        Assert.Equal(800, progress.Values.Count);
        Assert.Equal(800, progress.Values.Distinct().Count());
    }

    [Fact]
    public void RecordingProgress_is_synchronous_so_a_report_is_visible_immediately()
    {
        var progress = new RecordingProgress<string>();

        progress.Report("a");

        Assert.Equal(["a"], progress.Values);
    }
}
