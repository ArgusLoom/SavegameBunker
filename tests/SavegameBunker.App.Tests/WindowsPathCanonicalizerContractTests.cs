using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Paths;
using SavegameBunker.Tests.SharedContracts;

namespace SavegameBunker.App.Tests;

/// <summary>
/// Runs the shared canonicalizer contract against the Windows implementation and adds the facts only the
/// final-path API can satisfy: junctions, 8.3 short names, on-disk case and <c>subst</c> drives (CONT-09).
/// </summary>
public sealed class WindowsPathCanonicalizerContractTests : PathCanonicalizerContract
{
    protected override IPathCanonicalizer Create() => new WindowsPathCanonicalizer();

    // The form CreateFileW is given. Tested on the string, because whether an unprefixed long path opens
    // depends on the machine (LongPathsEnabled) and the host's manifest, not on this code (re-review WR-04).
    [Theory]
    [InlineData(@"C:\saves\game", @"\\?\C:\saves\game")]
    [InlineData(@"\\server\share\saves", @"\\?\UNC\server\share\saves")]
    [InlineData(@"\\server\share", @"\\?\UNC\server\share")]
    [InlineData(@"\\?\C:\saves", @"\\?\C:\saves")]
    [InlineData(@"\\?\UNC\server\share", @"\\?\UNC\server\share")]
    [InlineData(@"\\.\C:\saves", @"\\.\C:\saves")]
    public void CreateFileW_gets_the_extended_length_form(string fullPath, string expected)
    {
        Assert.Equal(expected, WindowsPathCanonicalizer.ToExtendedLength(fullPath));
    }

    [Fact]
    public void A_path_longer_than_MAX_PATH_resolves_instead_of_being_refused()
    {
        // A deep backup root is legitimate; without the extended-length prefix CreateFileW refused it
        // with ERROR_FILENAME_EXCED_RANGE (code review IN-02). On a machine with LongPathsEnabled this
        // passes either way; the theory above pins the prefix itself.
        using var scratch = new ScratchFolder();
        string deep = scratch.Root;
        while (deep.Length <= 300)
            deep = Path.Combine(deep, new string('d', 40));
        Directory.CreateDirectory(deep);

        string? canonical = Create().Canonicalize(Path.Combine(deep, "save.dat"));

        Assert.NotNull(canonical);
        Assert.EndsWith(Path.Combine(new string('d', 40), "save.dat"), canonical, StringComparison.Ordinal);
        Assert.True(canonical.Length > 300, canonical);
    }

    [Fact]
    public void A_junction_resolves_to_its_target()
    {
        using var scratch = new ScratchFolder();
        string target = scratch.Make("target");
        string junction = Path.Combine(scratch.Root, "junction");
        if (Run("cmd.exe", "/c", "mklink", "/J", junction, target) is { } why)
            Assert.Skip("platform: junction " + why);

        string? canonicalTarget = Create().Canonicalize(target);
        Assert.NotNull(canonicalTarget);

        Assert.Equal(canonicalTarget, Create().Canonicalize(junction));
        Assert.Equal(Path.Combine(canonicalTarget, "not-yet", "save.dat"), Create().Canonicalize(Path.Combine(junction, "not-yet", "save.dat")));
    }

    [Fact]
    public void A_dangling_junction_resolves_to_its_missing_target_plus_the_rest()
    {
        using var scratch = new ScratchFolder();
        string missing = Path.Combine(scratch.Root, "gone");
        string junction = Path.Combine(scratch.Root, "dangling");
        if (Run("cmd.exe", "/c", "mklink", "/J", junction, missing) is { } why)
            Assert.Skip("platform: junction " + why);

        string? canonicalRoot = Create().Canonicalize(scratch.Root);
        Assert.NotNull(canonicalRoot);

        Assert.Equal(Path.Combine(canonicalRoot, "gone", "x"), Create().Canonicalize(Path.Combine(junction, "x")));
    }

    [Fact]
    public void A_junction_cycle_returns_null()
    {
        using var scratch = new ScratchFolder();
        string a = Path.Combine(scratch.Root, "a");
        string b = Path.Combine(scratch.Root, "b");
        if (Run("cmd.exe", "/c", "mklink", "/J", a, b) is { } first)
            Assert.Skip("platform: junction " + first);
        if (Run("cmd.exe", "/c", "mklink", "/J", b, a) is { } second)
            Assert.Skip("platform: junction " + second);

        Assert.Null(Create().Canonicalize(Path.Combine(a, "x")));
        Assert.Null(Create().Canonicalize(a));
    }

    [Fact]
    public void An_8_3_short_path_resolves_to_the_long_path()
    {
        using var scratch = new ScratchFolder();
        const string LongName = "A Long Directory Name";
        string longPath = scratch.Make(LongName);
        string shortPath = ShortPathOf(longPath);
        if (string.Equals(shortPath, longPath, StringComparison.OrdinalIgnoreCase))
            Assert.Skip("platform: windows-paths 8.3 names disabled on this volume");

        string? result = Create().Canonicalize(shortPath);

        Assert.NotNull(result);
        Assert.Equal(LongName, Path.GetFileName(result));
        Assert.Equal(Create().Canonicalize(longPath), result);
    }

    [Fact]
    public void A_path_typed_with_different_case_resolves_to_the_on_disk_case()
    {
        using var scratch = new ScratchFolder();
        string onDisk = scratch.Make("MixedCase");
        string typed = Path.Combine(scratch.Root, "mixedcase");

        string? result = Create().Canonicalize(typed);

        Assert.NotNull(result);
        Assert.Equal("MixedCase", Path.GetFileName(result));
        Assert.Equal(Create().Canonicalize(onDisk), result);
    }

    [Fact]
    public void A_subst_drive_resolves_to_the_mapped_folder()
    {
        using var scratch = new ScratchFolder();
        string folder = scratch.Make("mapped");
        Directory.CreateDirectory(Path.Combine(folder, "inner"));

        char? letter = null;
        for (char candidate = 'Z'; candidate >= 'D'; candidate--)
        {
            if (!Directory.Exists(candidate + @":\"))
            {
                letter = candidate;
                break;
            }
        }

        if (letter is null)
            Assert.Skip("platform: windows-paths subst unavailable, no free drive letter");

        string drive = letter + ":";
        if (Run("cmd.exe", "/c", "subst", drive, folder) is { } why)
            Assert.Skip("platform: windows-paths subst unavailable " + why);

        try
        {
            string? canonicalFolder = Create().Canonicalize(folder);
            Assert.NotNull(canonicalFolder);

            Assert.Equal(canonicalFolder, Create().Canonicalize(drive + @"\"));
            Assert.Equal(Path.Combine(canonicalFolder, "inner"), Create().Canonicalize(drive + @"\inner"));
            Assert.Equal(Path.Combine(canonicalFolder, "not-yet"), Create().Canonicalize(drive + @"\not-yet"));
        }
        finally
        {
            Run("cmd.exe", "/c", "subst", drive, "/d");
        }
    }

    /// <summary>Runs a console tool; returns <see langword="null"/> on success and a reason on failure.</summary>
    private static string? Run(string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        try
        {
            using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("The process did not start.");
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15_000))
            {
                process.Kill();
                return "timed out";
            }

            return process.ExitCode == 0 ? null : $"failed (exit {process.ExitCode}: {output.Trim()})";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return $"could not run ({ex.GetType().Name})";
        }
    }

    private static string ShortPathOf(string longPath)
    {
        char[] buffer = new char[1024];
        uint length = NativeMethods.GetShortPathNameW(longPath, buffer, (uint)buffer.Length);
        return length == 0 || length >= buffer.Length ? longPath : new string(buffer, 0, (int)length);
    }

    private sealed class ScratchFolder : IDisposable
    {
        public ScratchFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "sgb-canon-win-" + Guid.NewGuid().ToString("N")[..12]);
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string Make(string name)
        {
            string path = Path.Combine(Root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A leftover folder under the temp path is harmless; cleanup must not fail the test.
            }
        }
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint GetShortPathNameW(string lpszLongPath, [Out] char[] lpszShortPath, uint cchBuffer);
    }
}
