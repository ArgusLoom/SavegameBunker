using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The Windows <see cref="IPathCanonicalizer"/>: it asks the file system for the final path of a handle,
/// which resolves junctions, directory symlinks, <c>subst</c> drives, 8.3 short names and on-disk case
/// in one step (STACK finding 7; <c>LinkTarget</c> alone misses the last three) (CONT-09).
/// </summary>
/// <remarks>
/// The handle is opened with desired access 0 and full sharing (read, write and delete) on an existing
/// object only, so it can neither change the file nor block any other program (T-02-19);
/// <c>FILE_FLAG_BACKUP_SEMANTICS</c> is what lets the same call open a directory. A path that does not
/// exist yet resolves its nearest existing ancestor through that ancestor's own handle and appends the
/// remaining segments, so a junctioned parent with a missing leaf yields the target plus the leaf, never
/// the unresolved ancestor string. The appended segments keep the caller's spelling.
///
/// Only "file not found" and "path not found" mean "missing, walk up". Every other open failure (a link
/// cycle, access denied, a bad network name) returns <see langword="null"/>, because treating it as
/// missing would let a link hide an overlap. A missing path that is itself a dangling link is followed to
/// its target, bounded by <see cref="PortablePathCanonicalizer.MaxLinkHops"/> like the portable walk.
/// </remarks>
internal sealed class WindowsPathCanonicalizer : IPathCanonicalizer
{
    private const uint ShareAll = 0x1 | 0x2 | 0x4; // FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000; // FILE_FLAG_BACKUP_SEMANTICS: lets a directory be opened
    private const uint FileNameNormalized = 0x0;
    private const uint VolumeNameDos = 0x0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;

    private enum Attempt
    {
        Resolved,
        Missing,
        Failed,
    }

    /// <inheritdoc />
    public string? Canonicalize(string path)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path) || HasDotSegmentInVerbatimPath(path))
            return null;

        try
        {
            string full = Path.GetFullPath(path);
            string? resolved = Resolve(LoopbackAdminShareToLocal(full) ?? full);
            if (resolved is null || !IsLoopbackUnc(resolved))
                return resolved;

            // A handle opened through a loopback share can report its final path as UNC, which would not
            // compare equal to the same folder's drive path. Map an admin share back to its drive once;
            // any other loopback share has no known local target, so it fails closed (CAT-03).
            string? local = LoopbackAdminShareToLocal(resolved);
            if (local is null)
                return null;

            string? again = Resolve(local);
            return again is null || IsLoopbackUnc(again) ? null : again;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Every failure refuses (fail closed): the input is never returned as if it were resolved.
            return null;
        }
    }

    /// <summary>
    /// <c>\\server\X$\rest</c> on a loopback server (localhost, 127.0.0.1, ::1 or this machine's name) as
    /// <c>X:\rest</c>; null when the path is not on a loopback admin share. Spike 02 could not observe
    /// which form Windows returns, so the mapping stays as a fail-closed rule that costs nothing when the
    /// spelling does not occur.
    /// </summary>
    internal static string? LoopbackAdminShareToLocal(string path)
    {
        if (!TrySplitLoopbackUnc(path, out string share, out string rest))
            return null;

        if (share.Length != 2 || share[1] != '$' || !char.IsAsciiLetter(share[0]))
            return null;

        return char.ToUpperInvariant(share[0]) + @":\" + rest;
    }

    /// <summary>
    /// True for a <c>\\?\</c> or <c>\\.\</c> path that holds a <c>.</c> or <c>..</c> segment. Such a path
    /// is passed through <c>Path.GetFullPath</c> unchanged and Windows takes the segment literally, so the
    /// open would fail as "missing" and the walk would judge the lexical path, not the folder it names
    /// (code review IN-03). It fails closed like any other path that cannot be resolved.
    /// </summary>
    private static bool HasDotSegmentInVerbatimPath(string path)
    {
        if (!path.StartsWith(@"\\?\", StringComparison.Ordinal) && !path.StartsWith(@"\\.\", StringComparison.Ordinal))
            return false;

        return path[4..].Split('\\').Any(segment => segment is "." or "..");
    }

    private static bool IsLoopbackUnc(string path) => TrySplitLoopbackUnc(path, out _, out _);

    private static bool TrySplitLoopbackUnc(string path, out string share, out string rest)
    {
        share = string.Empty;
        rest = string.Empty;
        if (!path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith(@"\\?\", StringComparison.Ordinal)
            || path.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = path[2..].Split('\\', 3);
        if (parts.Length < 2 || !IsLoopbackServer(parts[0]) || parts[1].Length == 0)
            return false;

        share = parts[1];
        rest = parts.Length == 3 ? parts[2] : string.Empty;
        return true;
    }

    private static bool IsLoopbackServer(string server) =>
        server.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || server.Equals("127.0.0.1", StringComparison.Ordinal)
        || server.Equals("::1", StringComparison.Ordinal)
        || server.Equals("[::1]", StringComparison.Ordinal)
        || server.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);

    private static string? Resolve(string fullPath)
    {
        string current = fullPath;
        int hops = 0;

        while (true)
        {
            string probe = current;
            List<string> tail = [];

            while (true)
            {
                Attempt attempt = TryFinalPath(probe, out string? final);
                if (attempt == Attempt.Resolved)
                    return Append(final!, tail);

                if (attempt == Attempt.Failed)
                    return null;

                // Missing: a dangling link is missing too, but it points somewhere, so follow it
                // instead of appending onto the link.
                if (ImmediateLinkTarget(probe) is { } target)
                {
                    if (++hops > PortablePathCanonicalizer.MaxLinkHops)
                        return null;

                    current = Path.GetFullPath(Append(target.FullName, tail));
                    break;
                }

                string? parent = Path.GetDirectoryName(probe);
                if (parent is null)
                    return null; // walked past the root: nothing on this path exists

                tail.Insert(0, Path.GetFileName(probe));
                probe = parent;
            }
        }
    }

    /// <summary>
    /// The immediate target of a link at <paramref name="path"/>, or <see langword="null"/> when nothing there is a link
    /// (including a path that does not exist). Any other failure propagates and makes the caller refuse.
    /// </summary>
    private static FileSystemInfo? ImmediateLinkTarget(string path)
    {
        try
        {
            return Directory.ResolveLinkTarget(path, returnFinalTarget: false)
                ?? File.ResolveLinkTarget(path, returnFinalTarget: false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static string Append(string resolved, List<string> tail)
    {
        string[] parts = [resolved, .. tail];
        return Path.Join(parts);
    }

    private static Attempt TryFinalPath(string path, out string? final)
    {
        final = null;
        using SafeFileHandle handle = NativeMethods.CreateFileW(
            ToExtendedLength(path), 0, ShareAll, IntPtr.Zero, OpenExisting, FileFlagBackupSemantics, IntPtr.Zero);

        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            return error is ErrorFileNotFound or ErrorPathNotFound ? Attempt.Missing : Attempt.Failed;
        }

        char[] buffer = new char[512];
        for (int round = 0; round < 4; round++)
        {
            uint length = NativeMethods.GetFinalPathNameByHandleW(
                handle, buffer, (uint)buffer.Length, FileNameNormalized | VolumeNameDos);

            if (length == 0)
                return Attempt.Failed;

            if (length < buffer.Length)
            {
                final = StripNamespacePrefix(new string(buffer, 0, (int)length));
                return Attempt.Resolved;
            }

            // Too small: the return value is the size needed, terminating null included.
            buffer = new char[length];
        }

        return Attempt.Failed;
    }

    // The extended-length form lets CreateFileW open a path over MAX_PATH whether or not the machine has
    // LongPathsEnabled set. It turns off Win32 normalisation, which is safe here: a path that reaches
    // this point has been through Path.GetFullPath, and a \\?\ or \\.\ input, which GetFullPath leaves
    // alone, is refused earlier when it holds a dot segment (code review IN-02, IN-03).
    internal static string ToExtendedLength(string fullPath)
    {
        if (fullPath.StartsWith(@"\\?\", StringComparison.Ordinal) || fullPath.StartsWith(@"\\.\", StringComparison.Ordinal))
            return fullPath;

        return fullPath.StartsWith(@"\\", StringComparison.Ordinal)
            ? @"\\?\UNC\" + fullPath[2..]
            : @"\\?\" + fullPath;
    }

    private static string StripNamespacePrefix(string finalPath)
    {
        const string Unc = @"\\?\UNC\";
        const string Dos = @"\\?\";

        if (finalPath.StartsWith(Unc, StringComparison.Ordinal))
            return @"\\" + finalPath[Unc.Length..];

        return finalPath.StartsWith(Dos, StringComparison.Ordinal) ? finalPath[Dos.Length..] : finalPath;
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern SafeFileHandle CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle hFile,
            [Out] char[] lpszFilePath,
            uint cchFilePath,
            uint dwFlags);
    }
}
