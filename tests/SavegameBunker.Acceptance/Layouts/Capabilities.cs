using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Layouts;

/// <summary>
/// Capability probes. Each tries the real operation once in a scratch folder under the directory it
/// is given, cleans up, and returns <c>null</c> when the layout can be built here or a
/// <c>platform: &lt;capability&gt; &lt;detail&gt;</c> reason when it cannot. A test turns the reason into a
/// skip (<c>if (Capabilities.X(dir) is { } why) Assert.Skip(why);</c>); v1's helpers returned
/// <c>false</c> and 32 call sites silently passed instead, which this API makes impossible. A probe
/// never throws, and its result is cached for the process.
/// </summary>
public static class Capabilities
{
    private const int PrivilegeNotHeld = unchecked((int)0x80070522);

    private static readonly Probe SymlinkProbe = new("symlink", RunSymlink);
    private static readonly Probe JunctionProbe = new("junction", RunJunction);
    private static readonly Probe DenyAclProbe = new("deny-acl", RunDenyAcl);
    private static readonly Probe FileLockProbe = new("file-lock", RunFileLock);

    /// <summary>File and directory symbolic links (need an elevated token or Developer Mode on Windows).</summary>
    public static string? Symlink(string dir) => SymlinkProbe.Get(dir);

    /// <summary>NTFS directory junctions (no privilege needed, but the volume must support reparse points).</summary>
    public static string? Junction(string dir) => JunctionProbe.Get(dir);

    /// <summary>A deny-read ACE that really blocks enumeration for the current user.</summary>
    public static string? DenyAcl(string dir) => DenyAclProbe.Get(dir);

    /// <summary>An exclusive handle that makes a second open fail with a sharing violation.</summary>
    public static string? FileLock(string dir) => FileLockProbe.Get(dir);

    /// <summary>
    /// Returns <c>null</c> on Windows and the <c>platform: &lt;capability&gt; &lt;detail&gt;</c> reason elsewhere. For a test
    /// whose subject exists only on Windows, so a Linux run reports a vocabulary skip instead of a failure
    /// (R1: Windows semantics are proven on Windows, never by weakening the assertion).
    /// </summary>
    public static string? WindowsOnly(string capability, string detail) =>
        OperatingSystem.IsWindows() ? null : Reason(capability, detail);

    /// <summary>
    /// Windows path syntax (drive letters, UNC roots, backslash separators) is only meaningful on Windows. A
    /// Paths test whose template, base directory or expectation spells such a path skips on other hosts; a
    /// host-neutral Paths test never calls this and stays live everywhere.
    /// </summary>
    public static string? WindowsPaths() =>
        WindowsOnly("windows-paths", "Windows path syntax (drive letters, UNC roots, backslash separators) is only meaningful on Windows");

    /// <summary>
    /// A OneDrive Files On-Demand placeholder. Always returns a reason (UD-2): the layout cannot be
    /// generated, and no Cloud Files API is called to find that out.
    /// </summary>
    public static string? CloudPlaceholder(string dir) => CloudPlaceholderProbe.Probe(dir);

    /// <summary>
    /// Runs every probe once more, bypassing the per-process cache, and returns their results. A self-test
    /// uses it to exercise the probe bodies and their cleanup whatever ran before it in the process.
    /// </summary>
    internal static IReadOnlyList<string?> RunAllUncached(string dir) =>
        [SymlinkProbe.Execute(dir), JunctionProbe.Execute(dir), DenyAclProbe.Execute(dir), FileLockProbe.Execute(dir)];

    /// <summary>Builds the <c>platform: ...</c> text, appending the exception type and HResult in hex when there is one.</summary>
    internal static string Reason(string capability, string detail, Exception? ex = null) =>
        ex is null
            ? $"platform: {capability} {detail}"
            : $"platform: {capability} {detail} ({ex.GetType().Name} 0x{(uint)ex.HResult:X8})";

    private static string? RunSymlink(string scratch)
    {
        var target = Path.Combine(scratch, "target.txt");
        File.WriteAllText(target, "x");
        try
        {
            File.CreateSymbolicLink(Path.Combine(scratch, "link.txt"), target);
            Directory.CreateSymbolicLink(Path.Combine(scratch, "linkdir"), scratch);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Reason(
                "symlink",
                ex.HResult == PrivilegeNotHeld ? "privilege not held" : "could not be created",
                ex);
        }

        return new FileInfo(Path.Combine(scratch, "link.txt")).LinkTarget is null
            ? Reason("symlink", "created a link that reports no target")
            : null;
    }

    private static string? RunJunction(string scratch)
    {
        var target = Path.Combine(scratch, "target");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "probe.txt"), "x");
        var link = Path.Combine(scratch, "link");
        try
        {
            LayoutGenerator.CreateJunction(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidOperationException or PlatformNotSupportedException)
        {
            return Reason("junction", "could not be created", ex);
        }

        return File.Exists(Path.Combine(link, "probe.txt"))
            ? null
            : Reason("junction", "created a junction that does not show its target");
    }

    private static string? RunDenyAcl(string scratch)
    {
        var denied = Path.Combine(scratch, "denied");
        Directory.CreateDirectory(denied);
        File.WriteAllText(Path.Combine(denied, "probe.txt"), "x");
        try
        {
            LayoutGenerator.DenyRead(denied);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidOperationException or PlatformNotSupportedException)
        {
            return Reason("deny-acl", "not enforced", ex);
        }

        return null;
    }

    private static string? RunFileLock(string scratch)
    {
        var path = Path.Combine(scratch, "probe.txt");
        File.WriteAllText(path, "x");
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        try
        {
            using var second = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return Reason("file-lock", "exclusive handle did not block a second open");
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Runs one probe once per process in a scratch folder under the first directory it is asked about.</summary>
    private sealed class Probe(string capability, Func<string, string?> run)
    {
        private readonly object _gate = new();
        private Lazy<string?>? _result;

        public string? Get(string dir)
        {
            lock (_gate)
                _result ??= new Lazy<string?>(() => Execute(dir));
            return _result.Value;
        }

        public string? Execute(string dir)
        {
            var scratch = Path.Combine(Path.GetFullPath(dir), "probe-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                Directory.CreateDirectory(scratch);
                return run(scratch);
            }
            catch (Exception ex)
            {
                return Reason(capability, "probe failed", ex);
            }
            finally
            {
                try
                {
                    TempRoot.RemoveTree(scratch, scratch);
                }
                catch (Exception)
                {
                    // A probe never throws; a leftover scratch folder sits under the caller's root.
                }
            }
        }
    }
}
