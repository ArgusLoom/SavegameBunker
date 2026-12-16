using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="SnapshotWalker"/>: the walk records metadata and opens nothing, keeps access denied
/// apart from empty (BAK-08), never follows a link and leaves out only the top-level
/// <c>.savegamebunker</c> entry (BAK-05). A row whose subject needs a platform capability skips with a
/// <c>platform:</c> reason on the other leg.
/// </summary>
public sealed class SnapshotWalkerTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-220")]
    public void A_missing_root_walks_as_Missing_and_is_provably_empty()
    {
        WalkResult result = SnapshotWalker.Walk(_temp.Combine("never-created"), CancellationToken.None);

        Assert.Equal(Presence.Missing, result.Snapshot.Presence);
        Assert.True(result.Snapshot.IsProvablyEmpty);
        Assert.False(Directory.Exists(_temp.Combine("never-created")));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-220")]
    public void A_root_with_no_file_is_provably_empty_and_lists_its_leaf_folders()
    {
        Directory.CreateDirectory(_temp.Combine("saves", "a", "leaf"));
        Directory.CreateDirectory(_temp.Combine("saves", "b"));

        Snapshot snapshot = SnapshotWalker.Walk(_temp.Combine("saves"), CancellationToken.None).Snapshot;

        Assert.Equal(Presence.Present, snapshot.Presence);
        Assert.True(snapshot.IsProvablyEmpty);
        Assert.Equal(["a/leaf", "b"], snapshot.EmptyDirectories.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-220")]
    public void A_file_is_recorded_with_a_forward_slash_path_its_length_and_its_UTC_write_time()
    {
        string path = _temp.Combine("saves", "sub", "slot.dat");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "payload");
        DateTime stamp = new(2024, 5, 6, 7, 8, 10, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, stamp);

        Snapshot snapshot = SnapshotWalker.Walk(_temp.Combine("saves"), CancellationToken.None).Snapshot;

        FileEntry file = Assert.Single(snapshot.Files);
        Assert.Equal("sub/slot.dat", file.RelativePath);
        Assert.Equal("payload".Length, file.Length);
        Assert.Equal(stamp, file.LastWriteUtc);
        Assert.Equal(DateTimeKind.Utc, file.LastWriteUtc.Kind);
        Assert.Null(file.Sha256Hex);
        Assert.Empty(snapshot.EmptyDirectories);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-222")]
    public void A_root_the_account_cannot_list_is_Present_with_an_unreadable_dot_and_never_empty()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "slot.dat"), "x");

        using (DenyRead(root))
        {
            Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

            Assert.Equal(Presence.Present, snapshot.Presence);
            UnreadablePath unreadable = Assert.Single(snapshot.Unreadable);
            Assert.Equal(".", unreadable.RelativePath);
            Assert.Equal(UnreadableReason.AccessDenied, unreadable.Reason);
            Assert.False(snapshot.IsProvablyEmpty);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-223")]
    public void A_subfolder_the_account_cannot_list_is_recorded_and_the_rest_of_the_walk_continues()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(Path.Combine(root, "locked"));
        File.WriteAllText(Path.Combine(root, "locked", "hidden.dat"), "x");
        File.WriteAllText(Path.Combine(root, "slot.dat"), "x");

        using (DenyRead(Path.Combine(root, "locked")))
        {
            Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

            Assert.Equal("slot.dat", Assert.Single(snapshot.Files).RelativePath);
            UnreadablePath unreadable = Assert.Single(snapshot.Unreadable);
            Assert.Equal("locked", unreadable.RelativePath);
            Assert.Equal(UnreadableReason.AccessDenied, unreadable.Reason);
            Assert.DoesNotContain("locked", snapshot.EmptyDirectories);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-223")]
    public void A_folder_whose_files_sit_only_in_an_unreadable_subfolder_is_not_provably_empty()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(Path.Combine(root, "locked"));
        File.WriteAllText(Path.Combine(root, "locked", "hidden.dat"), "x");

        using (DenyRead(Path.Combine(root, "locked")))
        {
            Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

            Assert.Empty(snapshot.Files);
            Assert.False(snapshot.IsProvablyEmpty);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-224")]
    public void A_file_held_with_no_sharing_is_listed_with_its_true_length_because_the_walk_opens_no_file()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock Linux advisory locks do not block a second open");
        }

        string path = _temp.Combine("saves", "held.dat");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "twelve bytes");
        using FileStream hold = new(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Snapshot snapshot = SnapshotWalker.Walk(_temp.Combine("saves"), CancellationToken.None).Snapshot;

        FileEntry file = Assert.Single(snapshot.Files);
        Assert.Equal("held.dat", file.RelativePath);
        Assert.Equal("twelve bytes".Length, file.Length);
        Assert.Empty(snapshot.Unreadable);
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-225")]
    [InlineData(".savegamebunker")]
    [InlineData(".SaveGameBunker")]
    public void The_top_level_reserved_folder_in_any_case_is_left_out_with_one_note(string name)
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(Path.Combine(root, name));
        File.WriteAllText(Path.Combine(root, name, "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(root, "slot.dat"), "x");

        WalkResult result = SnapshotWalker.Walk(root, CancellationToken.None);

        Assert.Equal("slot.dat", Assert.Single(result.Snapshot.Files).RelativePath);
        Assert.Empty(result.Snapshot.Unreadable);
        BackupNote note = Assert.Single(result.Notes);
        Assert.Equal(BackupNoteKind.LeftOutFolder, note.Kind);
        Assert.Equal(".savegamebunker", note.RelativePath);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-226")]
    public void Only_the_top_level_reserved_entry_is_left_out_a_nested_one_and_a_name_prefix_are_save_data()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(Path.Combine(root, "sub", ".savegamebunker"));
        File.WriteAllText(Path.Combine(root, "sub", ".savegamebunker", "x.dat"), "x");
        Directory.CreateDirectory(Path.Combine(root, ".savegamebunkerx"));
        File.WriteAllText(Path.Combine(root, ".savegamebunkerx", "y.dat"), "y");

        WalkResult result = SnapshotWalker.Walk(root, CancellationToken.None);

        Assert.Equal(
            [".savegamebunkerx/y.dat", "sub/.savegamebunker/x.dat"],
            result.Snapshot.Files.Select(f => f.RelativePath).Order(StringComparer.Ordinal));
        Assert.Empty(result.Notes);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-227")]
    public void A_symlinked_file_and_a_symlinked_folder_are_skipped_and_never_followed()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "real.dat"), "real");
        string fileTarget = _temp.Combine("outside.dat");
        File.WriteAllText(fileTarget, "outside");
        string folderTarget = _temp.Combine("outside-folder");
        Directory.CreateDirectory(folderTarget);
        File.WriteAllText(Path.Combine(folderTarget, "inner.dat"), "inner");
        CreateSymlinkOrSkip(() => File.CreateSymbolicLink(Path.Combine(root, "link.dat"), fileTarget));
        CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(Path.Combine(root, "linkdir"), folderTarget));

        Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

        Assert.Equal("real.dat", Assert.Single(snapshot.Files).RelativePath);
        Assert.Empty(snapshot.Unreadable);
        Assert.Empty(snapshot.EmptyDirectories);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-227")]
    public void A_junction_is_skipped_and_never_followed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: junction NTFS junctions exist only on Windows");
        }

        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "real.dat"), "real");
        string target = _temp.Combine("outside-folder");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "inner.dat"), "inner");
        if (!TryCreateJunction(Path.Combine(root, "junction"), target))
        {
            Assert.Skip("platform: junction could not be created (mklink failed)");
        }

        Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

        Assert.Equal("real.dat", Assert.Single(snapshot.Files).RelativePath);
        Assert.Empty(snapshot.Unreadable);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-228")]
    public void Two_names_that_differ_only_in_case_give_one_file_and_one_unreadable_Other()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "A.dat"), "upper");
        File.WriteAllText(Path.Combine(root, "a.dat"), "lower");
        if (Directory.GetFiles(root).Length != 2)
        {
            Assert.Skip("platform: case-sensitive-fs this file system folds case, so one name cannot exist next to the other");
        }

        Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

        Assert.Single(snapshot.Files);
        UnreadablePath unreadable = Assert.Single(snapshot.Unreadable);
        Assert.Equal(UnreadableReason.Other, unreadable.Reason);
        Assert.Equal(["A.dat", "a.dat"], new[] { snapshot.Files[0].RelativePath, unreadable.RelativePath }.Order(StringComparer.Ordinal));
        Assert.False(snapshot.IsProvablyEmpty);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public void Two_names_that_differ_only_in_normalization_form_are_two_files_and_both_are_listed()
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "\u00e9.dat"), "composed");
        File.WriteAllText(Path.Combine(root, "e\u0301.dat"), "decomposed");
        if (Directory.GetFiles(root).Length != 2)
        {
            Assert.Skip("platform: case-sensitive-fs this file system folds normalization forms, so one name cannot exist next to the other");
        }

        Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

        Assert.Equal(["e\u0301.dat", "\u00e9.dat"], snapshot.Files.Select(file => file.RelativePath).Order(StringComparer.Ordinal));
        Assert.Empty(snapshot.Unreadable);
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-229")]
    [InlineData("trailing.")]
    [InlineData("a:b")]
    public void A_name_the_archive_rules_refuse_is_recorded_unreadable_Other_and_never_listed_as_a_file(string name)
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "slot.dat"), "x");
        try
        {
            File.WriteAllText(Path.Combine(root, name), "x");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: refused-file-name this file system cannot hold the name " + name);
        }

        if (!Directory.GetFiles(root).Select(Path.GetFileName).Contains(name))
        {
            Assert.Skip("platform: refused-file-name this file system rewrites the name " + name);
        }

        Snapshot snapshot = SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;

        Assert.Equal("slot.dat", Assert.Single(snapshot.Files).RelativePath);
        UnreadablePath unreadable = Assert.Single(snapshot.Unreadable);
        Assert.Equal(name, unreadable.RelativePath);
        Assert.Equal(UnreadableReason.Other, unreadable.Reason);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-230")]
    public void A_cancelled_token_stops_the_walk_with_OperationCanceledException()
    {
        Directory.CreateDirectory(_temp.Combine("saves"));
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => SnapshotWalker.Walk(_temp.Combine("saves"), cancelled.Token));
    }

    /// <summary>
    /// Denies the current user listing and reading <paramref name="path"/> and lifts the rule on dispose,
    /// so the scratch folder can be deleted. Skips off Windows, where the mode bits cannot deny the
    /// owner on every host the suite runs on (a root user in a container ignores them).
    /// </summary>
    [SuppressMessage("Performance", "CA1859:Use concrete types when possible for improved performance", Justification = "DenyScope is Windows-only; the interface keeps the call sites free of a platform annotation.")]
    internal static IDisposable DenyRead(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return new DenyScope(path);
        }

        Assert.Skip("platform: deny-acl a deny-read ACE exists only on Windows");
        throw new UnreachableException();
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

    [SupportedOSPlatform("windows")]
    private sealed class DenyScope : IDisposable
    {
        private readonly string _path;
        private readonly FileSystemAccessRule _rule;

        public DenyScope(string path)
        {
            _path = path;
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            _rule = new FileSystemAccessRule(
                identity.User!,
                FileSystemRights.ListDirectory | FileSystemRights.Read,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Deny);
            DirectoryInfo info = new(path);
            DirectorySecurity security = info.GetAccessControl();
            security.AddAccessRule(_rule);
            info.SetAccessControl(security);
            try
            {
                _ = Directory.EnumerateFiles(path).ToList();
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            Dispose();
            Assert.Skip("platform: deny-acl the deny ACE did not block enumeration on this volume");
        }

        public void Dispose()
        {
            DirectoryInfo info = new(_path);
            DirectorySecurity security = info.GetAccessControl();
            security.RemoveAccessRule(_rule);
            info.SetAccessControl(security);
        }
    }
}
