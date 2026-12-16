using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SavegameBunker.Core.Tests.IO;
using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// RST-12, D-03: the exception type and HResult that each failure of the restore swap ends with, on a real file
/// system through the real <see cref="PhysicalFileOperations"/> (after its current retries). Plan 05-03 keys the retry
/// classifier on these pairs, so a change on a runner must turn a test red with both values. Windows-only: the
/// values are Win32 error codes, and every scenario skips elsewhere with a <c>platform:</c> reason.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class RestoreSwapHResultProbeTests : IDisposable
{
    private const string IoException = "System.IO.IOException";

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static void RequireWindows(string capability)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip($"platform: {capability} the swap's Win32 error codes exist only on Windows");
        }
    }

    private static PhysicalFileOperations Operations() => new(TimeProvider.System);

    /// <summary>
    /// Records the scenario's outcome in the test output and asserts the pinned (type, HResult) pair. For a move
    /// scenario, <paramref name="folderMoveRetried"/> also asserts what the folder-move classifier of plan 05-03 says
    /// about the recorded exception, so the retry set and the recorded values cannot drift apart (RST-12, D-03).
    /// </summary>
    private static void RecordAndPin(string scenario, Exception actual, string expectedType, uint expectedHResult, bool? folderMoveRetried = null)
    {
        string observed = $"{actual.GetType().FullName} 0x{unchecked((uint)actual.HResult):X8}";
        TestContext.Current.TestOutputHelper!.WriteLine($"{scenario} | {observed}");

        Assert.Equal($"{scenario}: {expectedType} 0x{expectedHResult:X8}", $"{scenario}: {observed}");
        if (folderMoveRetried is { } expectedRetry)
        {
            IOException io = Assert.IsAssignableFrom<IOException>(actual);
            Assert.Equal(expectedRetry, PhysicalFileOperations.IsTransientFolderMoveLock(io));
        }
    }

    private string MakeFolderWithFile(string name, string fileName = "slot.sav")
    {
        string folder = _temp.Combine(name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), "save data");
        return folder;
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task A_file_held_open_inside_the_folder_fails_the_move_with_access_denied()
    {
        RequireWindows("file-lock");
        string folder = MakeFolderWithFile("live");
        using FileStream held = new(
            Path.Combine(folder, "slot.sav"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        Exception ex = await Assert.ThrowsAnyAsync<Exception>(
            () => Operations().MoveDirectoryAsync(folder, _temp.Combine("aside"), CancellationToken.None));

        RecordAndPin("a held file, move", ex, IoException, 0x80070005, folderMoveRetried: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task A_child_process_working_inside_the_folder_fails_the_move_with_a_sharing_violation()
    {
        RequireWindows("file-lock");
        string folder = MakeFolderWithFile("live");
        ProcessStartInfo start = new("cmd.exe")
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (string argument in new[] { "/d", "/c", "ping", "-n", "30", "127.0.0.1" })
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        try
        {
            // The working directory is taken during the child's own start-up, after Process.Start has returned; ping's
            // first output line proves the start-up is over, so the move below meets a held directory every time.
            await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)
                .AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

            Exception ex = await Assert.ThrowsAnyAsync<Exception>(
                () => Operations().MoveDirectoryAsync(folder, _temp.Combine("aside"), CancellationToken.None));

            RecordAndPin("a process cwd inside, move", ex, IoException, 0x80070020, folderMoveRetried: true);
        }
        finally
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task A_parent_folder_that_denies_the_current_user_fails_the_move_with_access_denied()
    {
        RequireWindows("deny-acl");
        string parent = _temp.Combine("parent");
        Directory.CreateDirectory(parent);
        string live = Path.Combine(parent, "live");
        Directory.CreateDirectory(live);
        await File.WriteAllTextAsync(Path.Combine(live, "slot.sav"), "save data", TestContext.Current.CancellationToken);

        using DenyScope deny = new(parent);
        Exception ex = await Assert.ThrowsAnyAsync<Exception>(
            () => Operations().MoveDirectoryAsync(live, Path.Combine(parent, "aside"), CancellationToken.None));

        RecordAndPin("parent ACL deny, move", ex, IoException, 0x80070005, folderMoveRetried: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task A_held_file_behind_a_directory_symlink_fails_the_move_of_the_resolved_target_with_access_denied()
    {
        RequireWindows("symlink");
        string real = MakeFolderWithFile("real");
        string link = _temp.Combine("save");
        try
        {
            Directory.CreateSymbolicLink(link, real);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }

        string target = Directory.ResolveLinkTarget(link, returnFinalTarget: true)!.FullName;
        using FileStream held = new(
            Path.Combine(real, "slot.sav"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        Exception ex2 = await Assert.ThrowsAnyAsync<Exception>(
            () => Operations().MoveDirectoryAsync(target, _temp.Combine("aside"), CancellationToken.None));

        RecordAndPin("a symlink target with a held file, move", ex2, IoException, 0x80070005, folderMoveRetried: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task Moving_staging_onto_a_recreated_live_folder_fails_with_already_exists()
    {
        RequireWindows("windows-paths");
        string staging = MakeFolderWithFile("staging");
        string live = MakeFolderWithFile("live");

        Exception ex = await Assert.ThrowsAnyAsync<Exception>(
            () => Operations().MoveDirectoryAsync(staging, live, CancellationToken.None));

        RecordAndPin("recreated live, move-in", ex, IoException, 0x800700B7, folderMoveRetried: false);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-048")]
    public async Task Deleting_a_tree_with_a_held_second_file_fails_with_a_sharing_violation_and_leaves_it_half_deleted()
    {
        RequireWindows("file-lock");
        string tree = MakeFolderWithFile("trash", "a.sav");
        string second = Path.Combine(tree, "b.sav");
        await File.WriteAllTextAsync(second, "save data", TestContext.Current.CancellationToken);
        using FileStream held = new(second, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Exception ex = await Assert.ThrowsAnyAsync<Exception>(
            () => Operations().DeleteDirectoryAsync(tree, CancellationToken.None));

        RecordAndPin("a held second file, delete", ex, IoException, 0x80070020);
        Assert.False(File.Exists(Path.Combine(tree, "a.sav")));
        Assert.True(File.Exists(second));
    }

    /// <summary>
    /// Denies the current user adding children and deleting children of one folder (not inherited, so the folder's
    /// own children keep their rules) and lifts the rule on dispose, so the scratch folder can be deleted.
    /// </summary>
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
                FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.WriteData | FileSystemRights.AppendData,
                InheritanceFlags.None,
                PropagationFlags.None,
                AccessControlType.Deny);
            DirectoryInfo info = new(path);
            DirectorySecurity security = info.GetAccessControl();
            security.AddAccessRule(_rule);
            info.SetAccessControl(security);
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
