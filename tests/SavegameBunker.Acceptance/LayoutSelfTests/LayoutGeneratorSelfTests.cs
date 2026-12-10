using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.LayoutSelfTests;

/// <summary>
/// Proves each layout generator builds what its name says. A layout the machine cannot build is a
/// skip with the probe's <c>platform:</c> reason, never an early return: v1 returned silently in 32
/// places and each of those was a pass that proved nothing. These are infrastructure tests, so they
/// carry no Behavior trait.
/// </summary>
public sealed class LayoutGeneratorSelfTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [Fact]
    public void Junction_is_a_reparse_point_whose_target_lists_the_targets_files()
    {
        using var root = TempRoot.Create();
        if (Capabilities.Junction(root.Path) is { } why) Assert.Skip(why);
        var target = root.Combine("target");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "a.dat"), "x");

        var link = LayoutGenerator.Junction(root, "link", target);

        Assert.True(File.GetAttributes(link).HasFlag(FileAttributes.ReparsePoint));
        Assert.Equal(["a.dat"], Directory.GetFiles(link).Select(Path.GetFileName));
    }

    [Fact]
    public void Junction_refuses_a_link_name_that_leaves_the_root()
    {
        using var root = TempRoot.Create();

        Assert.Throws<InvalidOperationException>(() => LayoutGenerator.Junction(root, Path.Combine("..", "escape"), root.Path));
    }

    [Fact]
    public void FileSymlink_is_a_link_that_reads_the_targets_content()
    {
        using var root = TempRoot.Create();
        if (Capabilities.Symlink(root.Path) is { } why) Assert.Skip(why);
        var target = root.Combine("target.dat");
        File.WriteAllText(target, "payload");

        var link = LayoutGenerator.FileSymlink(root, "link.dat", target);

        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.Equal("payload", File.ReadAllText(link));
    }

    [Fact]
    public void LinkedSaveFolder_as_a_junction_is_a_link_that_lists_the_targets_files()
    {
        using var root = TempRoot.Create();
        if (Capabilities.Junction(root.Path) is { } why) Assert.Skip(why);
        var target = root.Combine("real-saves");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "slot1.dat"), "x");

        var link = LayoutGenerator.LinkedSaveFolder(root, "saves", target, LinkKind.Junction);

        Assert.True(File.GetAttributes(link).HasFlag(FileAttributes.ReparsePoint));
        Assert.Equal(["slot1.dat"], Directory.GetFiles(link).Select(Path.GetFileName));
    }

    [Fact]
    public void LinkedSaveFolder_as_a_directory_symlink_is_a_link_that_lists_the_targets_files()
    {
        using var root = TempRoot.Create();
        if (Capabilities.Symlink(root.Path) is { } why) Assert.Skip(why);
        var target = root.Combine("real-saves");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "slot1.dat"), "x");

        var link = LayoutGenerator.LinkedSaveFolder(root, "saves", target, LinkKind.DirectorySymlink);

        Assert.NotNull(new DirectoryInfo(link).LinkTarget);
        Assert.Equal(["slot1.dat"], Directory.GetFiles(link).Select(Path.GetFileName));
    }

    [Fact]
    public void LockedFile_blocks_a_second_exclusive_open_until_released()
    {
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");

        using var hold = LayoutGenerator.LockedFile(path);

        Assert.Throws<IOException>(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None));
        hold.Release();
        using var after = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Fact]
    public void A_hold_is_released_on_dispose_even_when_the_test_body_throws()
    {
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");

        Assert.Throws<InvalidOperationException>((Action)(() =>
        {
            using var hold = LayoutGenerator.LockedFile(path);
            throw new InvalidOperationException("the body failed while the file was held");
        }));

        using var after = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Fact]
    public void A_hold_can_be_released_and_disposed_more_than_once()
    {
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");
        var hold = LayoutGenerator.LockedFile(path);

        hold.Release();
        hold.Release();
        hold.Dispose();

        using var after = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Fact]
    public void TransientSharingViolation_opens_only_after_the_release_event_is_set()
    {
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");

        using var hold = LayoutGenerator.TransientSharingViolation(path, out var release);

        Assert.Throws<IOException>(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None));
        release.Set();
        Assert.True(SpinWait.SpinUntil(() => TryOpenExclusive(path), Patience), "the lock was never released");
    }

    [Fact]
    public void TransientSharingViolation_lets_go_when_the_hold_is_disposed_before_the_event_is_set()
    {
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");

        var hold = LayoutGenerator.TransientSharingViolation(path, out _);
        hold.Dispose();

        Assert.True(TryOpenExclusive(path));
    }

    [Fact]
    public void WriterOpenFile_refuses_a_reader_that_shares_only_read_as_v1_does_and_admits_one_that_shares_writes()
    {
        if (Capabilities.WindowsOnly("file-lock", "Windows share-mode semantics") is { } windowsOnly) Assert.Skip(windowsOnly);
        using var root = TempRoot.Create();
        if (Capabilities.FileLock(root.Path) is { } why) Assert.Skip(why);
        var path = root.Combine("save.dat");
        File.WriteAllText(path, "x");

        using var hold = LayoutGenerator.WriterOpenFile(path);

        // v1 reads sources with File.OpenRead (FileShare.Read): a writer's handle conflicts with it (UD-3).
        Assert.Throws<IOException>(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read));
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
        }

        hold.Release();
        using var after = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    [Fact]
    public void DenyRead_makes_the_folder_throw_on_enumeration()
    {
        using var root = TempRoot.Create();
        if (Capabilities.DenyAcl(root.Path) is { } why) Assert.Skip(why);
        var denied = root.Combine("denied");
        Directory.CreateDirectory(denied);
        File.WriteAllText(Path.Combine(denied, "a.dat"), "x");

        LayoutGenerator.DenyRead(denied);

        Assert.Throws<UnauthorizedAccessException>(() => Directory.EnumerateFiles(denied).ToList());
    }

    [Fact]
    public void DenyReadSubfolderOnly_denies_the_child_and_leaves_the_parent_and_its_siblings_readable()
    {
        using var root = TempRoot.Create();
        if (Capabilities.DenyAcl(root.Path) is { } why) Assert.Skip(why);
        var saveDir = root.Combine("saves");
        Directory.CreateDirectory(saveDir);
        File.WriteAllText(Path.Combine(saveDir, "open.dat"), "readable");

        var child = LayoutGenerator.DenyReadSubfolderOnly(saveDir, "slots");

        Assert.Throws<UnauthorizedAccessException>(() => Directory.EnumerateFiles(child).ToList());
        Assert.Throws<UnauthorizedAccessException>(() => File.ReadAllText(Path.Combine(child, "hidden.dat")));
        Assert.Equal("readable", File.ReadAllText(Path.Combine(saveDir, "open.dat")));
        Assert.Contains(Directory.GetDirectories(saveDir), d => Path.GetFileName(d) == "slots");
    }

    [Fact]
    public void DenyReadSubfolderOnly_refuses_a_subfolder_that_leaves_the_save_folder()
    {
        using var root = TempRoot.Create();
        var saveDir = root.Combine("saves");
        Directory.CreateDirectory(saveDir);

        Assert.Throws<ArgumentException>(() => LayoutGenerator.DenyReadSubfolderOnly(saveDir, Path.Combine("..", "other")));
    }

    [Fact]
    public void A_generator_that_changes_a_folder_by_path_refuses_one_outside_a_temp_root()
    {
        if (Capabilities.WindowsOnly("deny-acl", "deny ACEs are only built on Windows") is { } why) Assert.Skip(why);
        var outside = Path.Combine(Path.GetTempPath(), "notsbk-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(outside);
        try
        {
            Assert.Throws<InvalidOperationException>(() => LayoutGenerator.DenyRead(outside));
            Assert.Throws<InvalidOperationException>(() => LayoutGenerator.EmptySubfolders(outside, "x"));
            Assert.Empty(Directory.GetDirectories(outside));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [Fact]
    public void A_generator_that_changes_a_folder_by_path_refuses_to_go_through_a_link()
    {
        using var root = TempRoot.Create();
        if (Capabilities.Junction(root.Path) is { } why) Assert.Skip(why);
        using var elsewhere = TempRoot.Create();
        var link = LayoutGenerator.Junction(root, "link", elsewhere.Path);

        Assert.Throws<InvalidOperationException>(() => LayoutGenerator.EmptySubfolders(link, "x"));
        Assert.Throws<InvalidOperationException>(() => LayoutGenerator.DenyRead(Path.Combine(link, "sub")));
        Assert.Empty(Directory.GetDirectories(elsewhere.Path));
    }

    [Fact]
    public void EmptySubfolders_creates_directories_with_no_files_and_they_stay_on_disk()
    {
        using var root = TempRoot.Create();
        var saveDir = root.Combine("saves");
        Directory.CreateDirectory(saveDir);

        LayoutGenerator.EmptySubfolders(saveDir, "a", Path.Combine("b", "c"));

        Assert.True(Directory.Exists(Path.Combine(saveDir, "a")));
        Assert.True(Directory.Exists(Path.Combine(saveDir, "b", "c")));
        Assert.Empty(Directory.EnumerateFiles(saveDir, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Overlap_Equal_gives_the_same_folder_for_save_and_backup()
    {
        using var root = TempRoot.Create();

        var layout = LayoutGenerator.Overlap(root, OverlapKind.Equal);

        Assert.Equal(layout.SaveDir, layout.BackupRoot);
        Assert.True(File.Exists(Path.Combine(layout.SaveDir, "save.dat")));
    }

    [Fact]
    public void Overlap_BackupInsideSave_puts_the_backup_root_below_the_save_folder()
    {
        using var root = TempRoot.Create();

        var layout = LayoutGenerator.Overlap(root, OverlapKind.BackupInsideSave);

        Assert.True(IsInside(layout.SaveDir, layout.BackupRoot));
        Assert.False(IsInside(layout.BackupRoot, layout.SaveDir));
        Assert.True(Directory.Exists(layout.BackupRoot));
    }

    [Fact]
    public void Overlap_SaveInsideBackup_puts_the_save_folder_below_the_backup_root()
    {
        using var root = TempRoot.Create();

        var layout = LayoutGenerator.Overlap(root, OverlapKind.SaveInsideBackup);

        Assert.True(IsInside(layout.BackupRoot, layout.SaveDir));
        Assert.False(IsInside(layout.SaveDir, layout.BackupRoot));
        Assert.True(File.Exists(Path.Combine(layout.SaveDir, "save.dat")));
    }

    [Fact]
    public void Overlap_PrefixSibling_is_Backup_next_to_Backups_and_the_backup_root_is_not_inside_the_save_folder()
    {
        using var root = TempRoot.Create();

        var layout = LayoutGenerator.Overlap(root, OverlapKind.PrefixSibling);

        Assert.Equal("Backup", Path.GetFileName(layout.SaveDir));
        Assert.Equal("Backups", Path.GetFileName(layout.BackupRoot));
        Assert.Equal(Path.GetDirectoryName(layout.SaveDir), Path.GetDirectoryName(layout.BackupRoot));
        // The trap this layout exists for: the plain string prefix says "inside", the path says "no".
        Assert.StartsWith(layout.SaveDir, layout.BackupRoot, StringComparison.OrdinalIgnoreCase);
        Assert.False(IsInside(layout.SaveDir, layout.BackupRoot));
        Assert.False(IsInside(layout.BackupRoot, layout.SaveDir));
    }

    [Fact]
    public void Overlap_builds_every_kind_under_its_own_root_only()
    {
        foreach (var kind in Enum.GetValues<OverlapKind>())
        {
            using var root = TempRoot.Create();

            var layout = LayoutGenerator.Overlap(root, kind);

            Assert.True(root.Contains(layout.SaveDir), kind.ToString());
            Assert.True(root.Contains(layout.BackupRoot), kind.ToString());
        }
    }

    [Fact]
    public void CloudPlaceholder_is_never_buildable_and_always_skips_with_a_platform_reason_UD_2()
    {
        using var root = TempRoot.Create();

        var reason = Capabilities.CloudPlaceholder(root.Path);

        Assert.NotNull(reason);
        Assert.StartsWith("platform: cloud-placeholder", reason, StringComparison.Ordinal);
        var thrown = Assert.Throws<InvalidOperationException>(() => LayoutGenerator.CloudPlaceholder(root, "placeholder.dat"));
        Assert.Equal(reason, thrown.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
        Assert.Skip(Capabilities.CloudPlaceholder(root.Path)!);
    }

    [Fact]
    public void Every_probe_answers_null_or_a_platform_reason_for_its_own_capability_and_never_throws()
    {
        using var root = TempRoot.Create();

        AssertNullOrReason(Capabilities.Symlink(root.Path), "symlink");
        AssertNullOrReason(Capabilities.Junction(root.Path), "junction");
        AssertNullOrReason(Capabilities.DenyAcl(root.Path), "deny-acl");
        AssertNullOrReason(Capabilities.FileLock(root.Path), "file-lock");
        AssertNullOrReason(Capabilities.CloudPlaceholder(root.Path), "cloud-placeholder");
    }

    [Fact]
    public void A_probe_leaves_nothing_behind_in_the_folder_it_was_asked_about()
    {
        using var root = TempRoot.Create();

        // The cached probes may already have run in this process and would create nothing here,
        // so run the probe bodies again.
        _ = Capabilities.RunAllUncached(root.Path);

        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }

    [Fact]
    public void Reason_text_names_the_capability_and_the_exception_type_and_hresult_in_hex()
    {
        var reason = Capabilities.Reason("symlink", "privilege not held", new IOException("x", unchecked((int)0x80070522)));

        Assert.Equal("platform: symlink privilege not held (IOException 0x80070522)", reason);
    }

    private static void AssertNullOrReason(string? reason, string capability)
    {
        if (reason is not null)
            Assert.StartsWith($"platform: {capability} ", reason, StringComparison.Ordinal);
    }

    private static bool TryOpenExclusive(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool IsInside(string parent, string child)
    {
        var relative = Path.GetRelativePath(parent, child);
        return relative != "." && !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }
}
