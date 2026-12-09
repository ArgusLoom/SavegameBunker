using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace SavegameBunker.Acceptance.World;

/// <summary>
/// A short, unique folder under the system temp path that one test owns. Cleanup walks the tree
/// itself and never lets a delete follow a junction or symlink: a recursive delete through a
/// link would remove the link's target, which may be outside the root (v1 helpers unlinked
/// junctions first for the same reason). Anything that cannot be removed after retries is
/// recorded in <see cref="Leftovers"/> instead of failing an unrelated test, and the first
/// <see cref="Create"/> in a process sweeps such folders from earlier runs (<see cref="SweepOnce"/>).
/// </summary>
public sealed class TempRoot : IDisposable
{
    private const string FolderPrefix = "sbk-";
    private const int DeleteAttempts = 3;

    private static readonly Regex OwnFolderName = new("^sbk-[0-9a-f]{8}$", RegexOptions.CultureInvariant);

    /// <summary>Older than any plausible run (the CI job times out after 30 minutes), so a concurrent run's roots are safe.</summary>
    private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(6);

    private static int s_sweepState; // 0 = this process has not swept yet, 1 = it has

    private readonly List<string> _leftovers = [];
    private bool _disposed;

    private TempRoot(string path) => Path = path;

    /// <summary>The root folder's full path.</summary>
    public string Path { get; }

    /// <summary>Paths that survived every delete attempt; empty after a clean <see cref="Dispose"/>.</summary>
    public IReadOnlyList<string> Leftovers => _leftovers;

    /// <summary>Creates <c>sbk-&lt;8 hex digits&gt;</c> directly under the temp path.</summary>
    public static TempRoot Create()
    {
        var temp = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()));
        SweepOnce(temp, ref s_sweepState);
        while (true)
        {
            var path = System.IO.Path.Combine(temp, FolderPrefix + Guid.NewGuid().ToString("N")[..8]);
            if (Directory.Exists(path))
                continue; // eight hex digits can collide; try again rather than share a root

            Directory.CreateDirectory(path);
            return new TempRoot(path);
        }
    }

    /// <summary>
    /// Joins <paramref name="parts"/> under the root. A result that leaves the root throws, because
    /// a test that builds a path outside its root is the bug cleanup must never paper over.
    /// </summary>
    public string Combine(params string[] parts)
    {
        var combined = System.IO.Path.GetFullPath(System.IO.Path.Combine([Path, .. parts]));
        EnsureInside(Path, combined);
        return combined;
    }

    /// <summary>True when <paramref name="fullPath"/> is the root or lies below it (lexical check, no link following).</summary>
    public bool Contains(string fullPath) => IsInside(Path, fullPath);

    /// <summary>Removes the whole tree without following links; idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        _leftovers.AddRange(RemoveTree(Path, Path));
    }

    /// <summary>
    /// Runs <see cref="SweepStale(string, TimeSpan)"/> over <paramref name="temp"/> the first time it is called with
    /// <paramref name="state"/> still 0, and never again for that state. <see cref="Create"/> calls it, so a test
    /// process that created any root first clears the roots a killed earlier host left behind (a host that never
    /// reached <see cref="Dispose"/> keeps a held-open or Deny-ACL root forever otherwise). The
    /// <see cref="StaleAfter"/> age keeps it away from a concurrent run, and a failed sweep is not a failed test.
    /// </summary>
    internal static void SweepOnce(string temp, ref int state)
    {
        if (Interlocked.Exchange(ref state, 1) != 0)
            return;

        try
        {
            SweepStale(temp, StaleAfter);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: the next process sweeps again.
        }
    }

    /// <summary>True once this process has run its one sweep of the system temp path.</summary>
    internal static bool HasSweptThisProcess => Volatile.Read(ref s_sweepState) == 1;

    /// <summary>
    /// Deletes every <c>sbk-&lt;8 hex digits&gt;</c> folder directly under the temp path whose creation time is older
    /// than <paramref name="olderThan"/>, through the same link-safe walk. Returns how many folders
    /// are gone, so a second run over the same state returns 0.
    /// </summary>
    public static int SweepStale(TimeSpan olderThan) =>
        SweepStale(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()), olderThan);

    /// <summary>
    /// <see cref="SweepStale(TimeSpan)"/> over <paramref name="temp"/> instead of the system temp path,
    /// so a self-test can sweep a folder it made itself. Only folders shaped exactly like the ones
    /// <see cref="Create"/> makes (<c>sbk-</c> and 8 lower-case hex digits) are candidates: a folder
    /// that merely starts with <c>sbk-</c> may belong to the user or another tool.
    /// </summary>
    internal static int SweepStale(string temp, TimeSpan olderThan)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        var removed = 0;

        foreach (var dir in Directory.EnumerateDirectories(temp, FolderPrefix + "*"))
        {
            if (!OwnFolderName.IsMatch(System.IO.Path.GetFileName(dir)))
                continue;

            if (Directory.GetCreationTimeUtc(dir) >= cutoff)
                continue;

            RemoveTree(dir, dir);
            if (!Directory.Exists(dir))
                removed++;
        }

        return removed;
    }

    /// <summary>
    /// Link-safe removal of <paramref name="path"/>, which must lie inside <paramref name="boundary"/>.
    /// Shared with the capability probes so their scratch folders go the same way. Returns the paths
    /// that could not be removed.
    /// </summary>
    internal static IReadOnlyList<string> RemoveTree(string boundary, string path)
    {
        var leftovers = new List<string>();
        var full = System.IO.Path.GetFullPath(path);
        EnsureInside(boundary, full);
        if (Directory.Exists(full) || File.Exists(full))
            RemoveEntry(boundary, full, leftovers);
        return leftovers;
    }

    private static void RemoveEntry(string boundary, string path, List<string> leftovers)
    {
        EnsureInside(boundary, path);

        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return; // already gone
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            leftovers.Add(path);
            return;
        }

        var isDirectory = attributes.HasFlag(FileAttributes.Directory);

        // A link is removed as an entry and never entered, so its target is not touched.
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            Retry(path, leftovers, () =>
            {
                if (isDirectory)
                    Directory.Delete(path, recursive: false);
                else
                    File.Delete(path);
            });
            return;
        }

        PrepareForDelete(path, isDirectory);

        if (isDirectory)
        {
            IEnumerable<string> children;
            try
            {
                children = Directory.EnumerateFileSystemEntries(path).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                leftovers.Add(path);
                return;
            }

            foreach (var child in children)
                RemoveEntry(boundary, child, leftovers);
        }

        Retry(path, leftovers, () =>
        {
            if (isDirectory)
                Directory.Delete(path, recursive: false);
            else
                File.Delete(path);
        });
    }

    private static void Retry(string path, List<string> leftovers, Action delete)
    {
        for (var attempt = 1; attempt <= DeleteAttempts; attempt++)
        {
            try
            {
                delete();
                return;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == DeleteAttempts)
                {
                    leftovers.Add(path);
                    return;
                }

                Thread.Sleep(25 * attempt);
            }
        }
    }

    private static void PrepareForDelete(string path, bool isDirectory)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.ReadOnly))
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The delete that follows reports the real failure.
        }

        if (OperatingSystem.IsWindows())
            ResetAcl(path, isDirectory);
    }

    /// <summary>
    /// Drops explicit deny rules and turns inheritance back on. A denied folder cannot even be
    /// listed until this has run, which is why it precedes every delete.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static void ResetAcl(string path, bool isDirectory)
    {
        try
        {
            FileSystemSecurity security = isDirectory
                ? new DirectoryInfo(path).GetAccessControl()
                : new FileInfo(path).GetAccessControl();

            security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
            foreach (var rule in security.GetAccessRules(true, false, typeof(SecurityIdentifier))
                         .Cast<FileSystemAccessRule>()
                         .Where(r => r.AccessControlType == AccessControlType.Deny))
                security.RemoveAccessRule(rule);

            if (isDirectory)
                new DirectoryInfo(path).SetAccessControl((DirectorySecurity)security);
            else
                new FileInfo(path).SetAccessControl((FileSecurity)security);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidOperationException or PlatformNotSupportedException)
        {
            // Not an NTFS ACL volume, or not ours to change: the delete decides the outcome.
        }
    }

    private static bool IsInside(string boundary, string fullPath)
    {
        var root = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(boundary));
        var candidate = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(fullPath));
        return string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase)
               || candidate.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureInside(string boundary, string fullPath)
    {
        if (!IsInside(boundary, fullPath))
            throw new InvalidOperationException($"Refusing to touch '{fullPath}': it is outside '{boundary}'.");
    }
}
