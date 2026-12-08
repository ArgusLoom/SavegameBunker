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
    /// Makes <paramref name="dir"/> unreadable for the current user (a Deny ACE on list and read,
    /// inherited by everything below) and confirms that enumeration now throws, because an ACE that
    /// an elevated or bypass context ignores would turn the layout into a no-op.
    /// </summary>
    public static void DenyRead(string dir)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Deny ACEs are only built on Windows.");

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
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(15_000))
        {
            process.Kill();
            throw new IOException("mklink /J did not finish within 15 seconds.");
        }

        if (process.ExitCode != 0 || !Directory.Exists(link))
            throw new IOException($"mklink /J failed with exit code {process.ExitCode}: {error}{output}".Trim());
    }
}
