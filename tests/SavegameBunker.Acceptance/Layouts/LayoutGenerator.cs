using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Layouts;

/// <summary>
/// One method per filesystem layout the engine has to survive. Every generator writes only below
/// the <see cref="TempRoot"/> it is given (the link or entry it creates is checked against it), so
/// a layout can never reach into real user data. A generator does not probe: callers ask
/// <see cref="Capabilities"/> first and skip with its reason, and a generator that cannot build its
/// layout throws so a caller that forgot the probe fails instead of passing.
/// </summary>
public static class LayoutGenerator
{
    /// <summary>
    /// Creates the directory junction <paramref name="linkName"/> under <paramref name="root"/>
    /// pointing at <paramref name="targetDir"/> and returns the link path. The target is not
    /// constrained: cleanup tests deliberately point it outside the root.
    /// </summary>
    public static string Junction(TempRoot root, string linkName, string targetDir)
    {
        var link = root.Combine(linkName);
        CreateJunction(link, targetDir);
        return link;
    }

    /// <summary>
    /// Creates the file symbolic link <paramref name="linkName"/> under <paramref name="root"/>
    /// pointing at <paramref name="targetFile"/>. Needs the symlink capability; throws otherwise.
    /// </summary>
    public static string FileSymlink(TempRoot root, string linkName, string targetFile)
    {
        var link = root.Combine(linkName);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        File.CreateSymbolicLink(link, targetFile);
        return link;
    }

    /// <summary>
    /// Creates a save folder that is itself a link, as a junction or as a directory symlink, and
    /// returns the link path. The target is expected to exist and may lie outside the root.
    /// </summary>
    public static string LinkedSaveFolder(TempRoot root, string linkName, string targetDir, LinkKind kind)
    {
        var link = root.Combine(linkName);
        switch (kind)
        {
            case LinkKind.Junction:
                CreateJunction(link, targetDir);
                break;
            case LinkKind.DirectorySymlink:
                Directory.CreateDirectory(Path.GetDirectoryName(link)!);
                Directory.CreateSymbolicLink(link, targetDir);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        return link;
    }

    /// <summary>Opens <paramref name="path"/> with <see cref="FileShare.None"/>, so any other open fails with a sharing violation.</summary>
    public static FileHold LockedFile(string path) => FileHold.Open(path, FileShare.None);

    /// <summary>
    /// A writer that holds the file open for write while still sharing read and write (UD-3).
    /// v1 opens source files with <c>FileShare.Read</c>, which a writer-open file refuses; no
    /// acceptance test consumes this in Phase 1 because no decision covers the change.
    /// </summary>
    public static FileHold WriterOpenFile(string path) =>
        FileHold.Open(path, FileShare.ReadWrite, FileAccess.Write);

    /// <summary>
    /// Locks <paramref name="path"/> exclusively and releases it only when <paramref name="release"/>
    /// is set (on a worker thread), so a retry loop can be seen to succeed without any timer. A hold
    /// that is disposed first, or never released within a minute, lets go on its own. No acceptance
    /// test consumes it in Phase 1; it is kept for the retry work UD-3 anticipates. Whichever way the
    /// hold ends, the cancellation source is disposed when the hold is released and the event when
    /// the worker is done with it.
    /// </summary>
    public static FileHold TransientSharingViolation(string path, out ManualResetEventSlim release)
    {
        var gate = new ManualResetEventSlim(initialState: false);
        var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        var hold = FileHold.Open(path, FileShare.None, () =>
        {
            // Runs once, when the hold is let go: wake a worker still waiting, then free the source.
            cancel.Cancel();
            cancel.Dispose();
        });

        var worker = new Thread(() =>
        {
            try
            {
                gate.Wait(TimeSpan.FromMinutes(1), token);
            }
            catch (OperationCanceledException)
            {
                // The hold was disposed before anyone set the event; nothing left to release.
            }
            finally
            {
                hold.Release();
                gate.Dispose();
            }
        })
        {
            IsBackground = true,
            Name = "transient-sharing-violation",
        };
        worker.Start();

        release = gate;
        return hold;
    }

    /// <summary>
    /// Creates <paramref name="subfolder"/> below <paramref name="saveDir"/> with one file in it and
    /// denies read on that subfolder only, so the parent lists fine but the files under the child
    /// cannot be read. Returns the subfolder path.
    /// </summary>
    public static string DenyReadSubfolderOnly(string saveDir, string subfolder)
    {
        var child = Path.GetFullPath(Path.Combine(saveDir, subfolder));
        EnsureInsideTestRoot(child);
        if (!child.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(saveDir)) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"'{subfolder}' is not below '{saveDir}'.", nameof(subfolder));

        Directory.CreateDirectory(child);
        File.WriteAllText(Path.Combine(child, "hidden.dat"), "unreadable");
        DenyRead(child);
        return child;
    }

    /// <summary>Creates the folders given relative to <paramref name="saveDir"/> with no file in any of them.</summary>
    public static void EmptySubfolders(string saveDir, params string[] relative)
    {
        EnsureInsideTestRoot(saveDir);
        foreach (var sub in relative)
        {
            var path = Path.GetFullPath(Path.Combine(saveDir, sub));
            EnsureInsideTestRoot(path);
            Directory.CreateDirectory(path);
        }
    }

    /// <summary>
    /// Builds a save folder and a backup root that overlap in the given way, both under
    /// <paramref name="root"/>, and returns both paths. The save folder holds one file. For
    /// <see cref="OverlapKind.PrefixSibling"/> the save folder is <c>Backup</c> and the backup root
    /// <c>Backups</c>: a plain string-prefix check wrongly calls the second inside the first.
    /// </summary>
    public static OverlapLayout Overlap(TempRoot root, OverlapKind kind)
    {
        string saveDir;
        string backupRoot;
        switch (kind)
        {
            case OverlapKind.Equal:
                saveDir = backupRoot = root.Combine("shared");
                break;
            case OverlapKind.BackupInsideSave:
                saveDir = root.Combine("save");
                backupRoot = root.Combine("save", "backups");
                break;
            case OverlapKind.SaveInsideBackup:
                backupRoot = root.Combine("backups");
                saveDir = root.Combine("backups", "save");
                break;
            case OverlapKind.PrefixSibling:
                saveDir = root.Combine("Backup");
                backupRoot = root.Combine("Backups");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        Directory.CreateDirectory(saveDir);
        Directory.CreateDirectory(backupRoot);
        File.WriteAllText(Path.Combine(saveDir, "save.dat"), "payload");
        return new OverlapLayout(saveDir, backupRoot);
    }

    /// <summary>
    /// Not buildable (UD-2): throws with the same text <see cref="Capabilities.CloudPlaceholder"/>
    /// returns, so a caller that skipped the probe fails loudly instead of passing.
    /// </summary>
    public static string CloudPlaceholder(TempRoot root, string name) =>
        throw new InvalidOperationException(CloudPlaceholderProbe.Reason);

    /// <summary>
    /// Makes <paramref name="dir"/> unreadable for the current user (a Deny ACE on list and read,
    /// inherited by everything below) and confirms that enumeration now throws, because an ACE that
    /// an elevated or bypass context ignores would turn the layout into a no-op.
    /// </summary>
    public static void DenyRead(string dir)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Deny ACEs are only built on Windows.");

        EnsureInsideTestRoot(dir);
        ApplyDenyRead(dir);

        try
        {
            _ = Directory.EnumerateFiles(dir).ToList();
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        throw new InvalidOperationException($"The deny ACE on '{dir}' did not block enumeration.");
    }

    /// <summary>
    /// Generators that change a folder they were handed by path (an ACL, new subfolders) refuse
    /// anything outside a <c>sbk-*</c> folder under the temp path, so a wrong argument cannot
    /// deny access to, or litter, real user data.
    /// </summary>
    private static void EnsureInsideTestRoot(string path)
    {
        var temp = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(temp + Path.DirectorySeparatorChar + "sbk-", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to build a layout at '{full}': it is not inside a TempRoot.");

        // The check above is lexical. A junction or symlink inside the root (the suite creates these on
        // purpose) would carry a Deny ACE or new folders to its target outside the root, so every
        // existing component from the sbk-* folder down must be a plain directory or file.
        var rootEnd = full.IndexOf(Path.DirectorySeparatorChar, temp.Length + 1);
        var rootPath = rootEnd < 0 ? full : full[..rootEnd];
        for (var p = full; p.Length > rootPath.Length; p = Path.GetDirectoryName(p)!)
        {
            if ((Directory.Exists(p) || File.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidOperationException($"Refusing to build a layout through the link '{p}'.");
        }
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyDenyRead(string dir)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var sid = identity.User ?? throw new InvalidOperationException("The current user has no SID.");

        var info = new DirectoryInfo(dir);
        var security = info.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(
            sid,
            FileSystemRights.ListDirectory | FileSystemRights.Read,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Deny));
        info.SetAccessControl(security);
    }

    /// <summary>
    /// Denies creating files or subfolders in <paramref name=\"dir\"/> for the current user, without
    /// denying read of files already there. Used when a restore must still inspect an archive but the
    /// safety copy must fail to write.
    /// </summary>
    public static void DenyCreate(string dir)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Deny ACEs are only built on Windows.");

        EnsureInsideTestRoot(dir);
        ApplyDenyCreate(dir);

        var probe = Path.Combine(dir, "sbk-deny-create.tmp");
        try
        {
            File.WriteAllText(probe, "x");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        throw new InvalidOperationException($"The deny ACE on '{dir}' did not block creating a file.");
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyDenyCreate(string dir)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var sid = identity.User ?? throw new InvalidOperationException("The current user has no SID.");

        var info = new DirectoryInfo(dir);
        var security = info.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(
            sid,
            FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.WriteData | FileSystemRights.AppendData,
            InheritanceFlags.None,
            PropagationFlags.None,
            AccessControlType.Deny));
        info.SetAccessControl(security);
    }

    /// <summary>
    /// <c>mklink /J</c> through an argument list, so no path is ever spliced into a shell line.
    /// Junctions need no privilege on NTFS. A path holding a cmd metacharacter is refused because
    /// cmd re-parses its command line even when the arguments are quoted.
    /// </summary>
    internal static void CreateJunction(string link, string target)
    {
        foreach (var path in new[] { link, target })
        {
            if (path.IndexOfAny(['"', '%', '&', '^', '|', '<', '>']) >= 0)
                throw new ArgumentException($"'{path}' holds a character cmd.exe would interpret.", nameof(link));
        }

        var start = new ProcessStartInfo("cmd.exe")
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

        using var process = Process.Start(start) ?? throw new IOException("cmd.exe did not start.");
        // Both pipes are drained concurrently and the wait carries the timeout: a blocking ReadToEnd
        // before WaitForExit would never return from a hung cmd.exe, and reading stdout to the end
        // before stderr can deadlock once stderr fills its buffer.
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15_000))
        {
            process.Kill(entireProcessTree: true);
            throw new IOException("mklink /J did not finish within 15 seconds.");
        }

        Task.WaitAll(outputTask, errorTask);
        var output = outputTask.Result;
        var error = errorTask.Result;

        if (process.ExitCode != 0 || !Directory.Exists(link))
            throw new IOException($"mklink /J failed with exit code {process.ExitCode}: {error}{output}".Trim());
    }
}

/// <summary>How a linked save folder is made: a junction (no privilege) or a directory symlink (privilege or Developer Mode).</summary>
public enum LinkKind
{
    Junction,
    DirectorySymlink,
}

/// <summary>How a backup root relates to a save folder.</summary>
public enum OverlapKind
{
    /// <summary>The same folder.</summary>
    Equal,

    /// <summary>The backup root is inside the save folder.</summary>
    BackupInsideSave,

    /// <summary>The backup root contains the save folder.</summary>
    SaveInsideBackup,

    /// <summary>Siblings whose names share a prefix (<c>Backup</c> and <c>Backups</c>); neither contains the other.</summary>
    PrefixSibling,
}

/// <summary>The two folders an <see cref="OverlapKind"/> produced.</summary>
public sealed record OverlapLayout(string SaveDir, string BackupRoot);
