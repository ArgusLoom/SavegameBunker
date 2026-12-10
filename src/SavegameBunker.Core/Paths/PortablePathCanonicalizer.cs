namespace SavegameBunker.Core.Paths;

/// <summary>
/// The portable <see cref="IPathCanonicalizer"/>: it resolves symbolic links and junctions with the
/// read APIs the BCL offers on every OS, so Core.Tests and the acceptance driver can run it on both
/// Windows and Linux (CONT-09).
/// </summary>
/// <remarks>
/// It does <b>not</b> resolve <c>subst</c> drives, 8.3 short names or on-disk case; only the final-path
/// API does (STACK finding 7), which is why the App has its own implementation
/// (<c>WindowsPathCanonicalizer</c>) and the same contract runs against both.
///
/// The walk goes from the root one segment at a time. A segment that is a link is replaced by its
/// immediate target and the walk restarts on the new path, so a link inside a link target resolves
/// too; at most <see cref="MaxLinkHops"/> hops are taken, so a link cycle returns
/// <see langword="null"/> instead of hanging a status sweep (T-02-20). The first segment that does
/// not exist ends the walk, and the rest is appended unchanged. <c>.</c> and <c>..</c> are removed
/// lexically before the walk, as the OS does for a Win32 path.
///
/// On Linux a Windows-literal input such as <c>C:\x</c> is not fully qualified and returns
/// <see langword="null"/>: that is the fail-closed contract, not a defect.
/// </remarks>
public sealed class PortablePathCanonicalizer : IPathCanonicalizer
{
    /// <summary>The most links one path may cross before the walk gives up and returns <see langword="null"/>.</summary>
    public const int MaxLinkHops = 40;

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    /// <inheritdoc />
    public string? Canonicalize(string path)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path))
            return null;

        try
        {
            return Resolve(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Every failure refuses (fail closed): the input is never returned as if it were resolved.
            return null;
        }
    }

    private static string? Resolve(string fullPath)
    {
        string current = fullPath;
        int hops = 0;

        while (true)
        {
            string? root = Path.GetPathRoot(current);
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                return null;

            string[] segments = current[root.Length..].Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            string walked = root;
            bool restarted = false;

            for (int i = 0; i < segments.Length; i++)
            {
                string candidate = Path.Join(walked, segments[i]);

                // Link detection comes before the existence check: a cyclic or dangling link does not
                // "exist", and treating it as a missing segment would append onto the link itself.
                var info = new DirectoryInfo(candidate);
                if (info.LinkTarget is not null)
                {
                    FileSystemInfo target = info.ResolveLinkTarget(returnFinalTarget: false)
                        ?? throw new IOException("A link reported a target but resolving it returned none.");

                    if (++hops > MaxLinkHops)
                        return null;

                    string[] parts = [target.FullName, .. segments[(i + 1)..]];
                    current = Path.GetFullPath(Path.Join(parts));
                    restarted = true;
                    break;
                }

                if (!Directory.Exists(candidate) && !File.Exists(candidate))
                {
                    string[] parts = [walked, .. segments[i..]];
                    return Path.Join(parts);
                }

                walked = candidate;
            }

            if (!restarted)
                return walked;
        }
    }
}
