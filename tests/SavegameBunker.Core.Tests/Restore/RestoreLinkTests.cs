using System.Diagnostics;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// Linked save folders are swapped at the resolved target, never by moving the link (RST-04). The link helpers stay in
/// this file: <see cref="RestoreWorld"/> is left unchanged for plan 05-09.
/// </summary>
public sealed class RestoreLinkTests : IDisposable
{
    private const string Extract = nameof(IFileOperations.ExtractArchiveAsync);

    private readonly RestoreWorld _world = new();

    public void Dispose() => _world.Dispose();

    private sealed record LinkSetup(CatalogLoad Load, StoredArchive Archive, string Link, string Target);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-100")]
    public async Task A_junction_save_folder_is_restored_at_its_target_and_stays_a_junction()
    {
        LinkSetup setup = await ArrangeLinkAsync(_world, junction: true);
        await RestoreTwiceAndAssertLinkAsync(setup);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-100")]
    public async Task A_directory_symlink_save_folder_is_restored_at_its_target_and_stays_a_link()
    {
        LinkSetup setup = await ArrangeLinkAsync(_world, junction: false);
        await RestoreTwiceAndAssertLinkAsync(setup);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-101")]
    public async Task No_mutating_call_of_a_link_restore_receives_the_link_path()
    {
        LinkSetup setup = await ArrangeLinkAsync(_world, junction: false);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.None);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotEmpty(files.CallLog);
        foreach (CallLogEntry call in files.CallLog)
        {
            foreach (string path in call.Paths)
            {
                Assert.False(
                    WindowsPathComparer.Instance.Equals(path, setup.Link) || WindowsPathComparer.IsSameOrInside(path, setup.Link),
                    $"{call.Member} received '{path}', which is the unresolved link or inside it.");
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-102")]
    public async Task Retargeting_the_link_after_extraction_returns_SaveFolderChanged_and_both_targets_keep_their_files()
    {
        int extract = await ExtractIndexAsync(junction: false);
        LinkSetup setup = await ArrangeLinkAsync(_world, junction: false);
        string other = _world.Backup.Combine("other-target");
        Directory.CreateDirectory(other);
        Put(Path.Combine(other, "kept.dat"), "kept");
        SortedDictionary<string, string> beforeTarget = FilesOf(setup.Target);
        SortedDictionary<string, string> beforeOther = FilesOf(other);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.RunAfter(extract, () =>
        {
            Directory.Delete(setup.Link);
            Directory.CreateSymbolicLink(setup.Link, other);
        }));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), setup.Load, setup.Archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.SaveFolderChanged, failed.Error.Code);
        Assert.Equal(beforeTarget, FilesOf(setup.Target));
        Assert.Equal(beforeOther, FilesOf(other));
        Assert.Empty(MarkerSiblings(setup.Target));
        Assert.Empty(MarkerSiblings(other));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-103")]
    public async Task A_dangling_link_is_restored_into_its_target_and_then_resolves()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(load);
        string link = _world.SaveFolder;
        string target = _world.Backup.Combine("dangling-target");
        Directory.Delete(link, recursive: true);
        Assert.False(Directory.Exists(target));
        Assert.True(Directory.Exists(Path.GetDirectoryName(target)));
        CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(link, target));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal("archived", Text(Path.Combine(target, "slot.dat")));
        Assert.True(WindowsPathComparer.Instance.Equals(target, NormalizedLinkTarget(link)));
        Assert.True(new DirectoryInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-103")]
    public async Task A_save_folder_below_a_linked_ancestor_is_restored_at_the_resolved_path()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(load);
        string saves = Path.GetDirectoryName(_world.SaveFolder)!;
        string real = saves + "-real";
        Directory.Move(saves, real);
        if (OperatingSystem.IsWindows())
        {
            if (!TryCreateJunction(saves, real))
            {
                Assert.Skip("platform: junction could not be created (mklink failed)");
            }
        }
        else
        {
            CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(saves, real));
        }

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        string resolved = Path.Combine(real, Path.GetFileName(_world.SaveFolder));
        Assert.Equal("archived", Text(Path.Combine(resolved, "slot.dat")));
        Assert.True(WindowsPathComparer.Instance.Equals(real, NormalizedLinkTarget(saves)));
        Assert.True(new DirectoryInfo(saves).Attributes.HasFlag(FileAttributes.ReparsePoint));
        Assert.Empty(MarkerSiblings(resolved));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-104")]
    public async Task A_save_folder_whose_parent_is_missing_fails_before_the_question()
    {
        CatalogLoad prepared = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(prepared);
        string missing = _world.Backup.Combine("absent-parent", "saves");
        Assert.False(Directory.Exists(Path.GetDirectoryName(missing)));
        CatalogLoad load = await _world.Backup.LoadTextAsync(BackupWorld.CatalogText(_world.Backup.BackupFolder, missing));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.SaveFolderParentMissing, failed.Error.Code);
        Assert.Empty(run.Prompts);
        Assert.False(Directory.Exists(Path.GetDirectoryName(missing)));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-104")]
    public async Task A_volume_root_save_folder_fails_before_the_question_and_touches_no_drive()
    {
        CatalogLoad prepared = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(prepared);
        string volume = Path.GetPathRoot(_world.SaveFolder)!;
        HashSet<string> markersBefore = MarkerNames(volume);
        CatalogLoad load = await _world.Backup.LoadTextAsync(BackupWorld.CatalogText(_world.Backup.BackupFolder, volume));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.SaveFolderNoSibling, failed.Error.Code);
        Assert.Empty(run.Prompts);
        Assert.Equal(markersBefore, MarkerNames(volume));
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-105")]
    public async Task A_layout_check_that_fails_before_the_swap_keeps_its_own_error()
    {
        int extract = await PlainExtractIndexAsync();
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(load);
        _world.Backup.WriteSave("slot.dat", "live");
        SortedDictionary<string, string> before = FilesOf(_world.SaveFolder);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.RunAfter(extract, MakeBackupUnresolvable));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.NotEqual(ErrorCode.SaveFolderChanged, failed.Error.Code);
        Assert.Equal(ErrorCode.LayoutUnknown, failed.Error.Code);
        Assert.Equal(before, FilesOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-147")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_link_inside_the_save_folder_keeps_the_old_folder_so_no_link_is_lost(bool otherSaves)
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await _world.BackUpAsync(load);
        if (!otherSaves)
        {
            // Only a link is left, so there is nothing to protect and no safety copy.
            File.Delete(Path.Combine(_world.SaveFolder, "slot.dat"));
        }

        string outside = _world.Backup.Combine("profiles-elsewhere");
        Directory.CreateDirectory(outside);
        Put(Path.Combine(outside, "profile.dat"), "profile");
        CreateInnerLink(Path.Combine(_world.SaveFolder, "profiles"), outside);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(
            (await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive)).Outcome);

        Assert.Contains(RestorePlan.OldMarker, restored.LeftoverPath, StringComparison.Ordinal);
        string kept = Path.Combine(restored.LeftoverPath!, "profiles");
        Assert.True(new DirectoryInfo(kept).Attributes.HasFlag(FileAttributes.ReparsePoint), "The link was not kept.");
        Assert.Equal("profile", Text(Path.Combine(kept, "profile.dat")));
        Assert.Equal("archived", Text(Path.Combine(_world.SaveFolder, "slot.dat")));
        Assert.Empty(_world.JournalFiles());
    }

    private static void CreateInnerLink(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            if (!TryCreateJunction(link, target))
            {
                Assert.Skip("platform: junction could not be created (mklink failed)");
            }
        }
        else
        {
            CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(link, target));
        }
    }

    private async Task RestoreTwiceAndAssertLinkAsync(LinkSetup setup)
    {
        EngineServices engine = _world.Backup.Engine();
        RestoreRun first = await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive);
        Assert.IsType<RestoreRestored>(first.Outcome);
        _world.Backup.Clock.Advance(TimeSpan.FromMinutes(1));
        RestoreRun second = await RestoreWorld.RestoreAsync(engine, setup.Load, setup.Archive);

        Assert.IsType<RestoreRestored>(second.Outcome);
        Assert.Equal("archived", Text(Path.Combine(setup.Target, "slot.dat")));
        Assert.False(File.Exists(Path.Combine(setup.Target, "mutated.dat")));
        Assert.True(new DirectoryInfo(setup.Link).Attributes.HasFlag(FileAttributes.ReparsePoint), "The save folder is no longer a link.");
        Assert.True(WindowsPathComparer.Instance.Equals(setup.Target, NormalizedLinkTarget(setup.Link)));
        Assert.Empty(MarkerSiblings(setup.Target));
        Assert.Empty(_world.JournalFiles());
    }

    private static async Task<LinkSetup> ArrangeLinkAsync(RestoreWorld world, bool junction)
    {
        CatalogLoad load = await world.Backup.LoadAsync();
        world.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await world.BackUpAsync(load);
        string link = world.SaveFolder;
        string target = world.Backup.Combine(junction ? "junction-target" : "symlink-target");
        Directory.Delete(link, recursive: true);
        Directory.CreateDirectory(target);
        Put(Path.Combine(target, "mutated.dat"), "mutated");
        if (junction)
        {
            if (!OperatingSystem.IsWindows())
            {
                Assert.Skip("platform: junction NTFS junctions exist only on Windows");
            }

            if (!TryCreateJunction(link, target))
            {
                Assert.Skip("platform: junction could not be created (mklink failed)");
            }
        }
        else
        {
            CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(link, target));
        }

        return new LinkSetup(load, archive, link, target);
    }

    private static async Task<int> ExtractIndexAsync(bool junction)
    {
        using RestoreWorld dry = new();
        LinkSetup setup = await ArrangeLinkAsync(dry, junction);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), setup.Load, setup.Archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        return files.CallLog.Single(call => call.Member == Extract).Index;
    }

    private static async Task<int> PlainExtractIndexAsync()
    {
        using RestoreWorld dry = new();
        CatalogLoad load = await dry.Backup.LoadAsync();
        dry.Backup.WriteSave("slot.dat", "archived");
        StoredArchive archive = await dry.BackUpAsync(load);
        dry.Backup.WriteSave("slot.dat", "live");
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        RestoreRun run = await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), load, archive);
        Assert.IsType<RestoreRestored>(run.Outcome);
        return files.CallLog.Single(call => call.Member == Extract).Index;
    }

    // Renaming the folder away still canonicalizes on a mounted volume, so the path is replaced with a link cycle.
    // The canonicalizer gives up on the cycle and RequireDisjointAsync returns LayoutUnknown, the same code an
    // unplugged volume root produces because that root does not resolve either.
    private void MakeBackupUnresolvable()
    {
        string root = _world.Backup.BackupFolder;
        Directory.Move(root, root + "-held");
        if (OperatingSystem.IsWindows())
        {
            if (!TryCreateJunction(root, root))
            {
                throw new IOException("The backup root could not be turned into a junction cycle.");
            }
        }
        else
        {
            Directory.CreateSymbolicLink(root, root);
        }
    }

    private static void Put(string path, string content) => File.WriteAllText(path, content);

    private static string Text(string path) => File.ReadAllText(path);

    private static SortedDictionary<string, string> FilesOf(string folder)
    {
        SortedDictionary<string, string> files = new(StringComparer.Ordinal);
        if (!Directory.Exists(folder))
        {
            return files;
        }

        foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            files[Path.GetRelativePath(folder, path).Replace('\\', '/')] = Text(path);
        }

        return files;
    }

    private static List<string> MarkerSiblings(string folder)
    {
        string? parent = Path.GetDirectoryName(folder);
        if (parent is null || !Directory.Exists(parent))
        {
            return [];
        }

        return [.. Directory.EnumerateDirectories(parent)
            .Select(path => Path.GetFileName(path))
            .Where(name => name.Contains(".savegamebunker-restore-", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];
    }

    private static HashSet<string> MarkerNames(string directory) =>
        [.. Directory.EnumerateDirectories(directory)
            .Select(path => Path.GetFileName(path))
            .Where(name => name.Contains(".savegamebunker-restore-", StringComparison.Ordinal))];

    private static string? NormalizedLinkTarget(string link)
    {
        string? target = new DirectoryInfo(link).LinkTarget;
        if (target is null)
        {
            return null;
        }

        if (target.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            target = target[4..];
        }

        return Path.GetFullPath(target);
    }

    private static void CreateSymlinkOrSkip(Action create)
    {
        try
        {
            create();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }
    }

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
