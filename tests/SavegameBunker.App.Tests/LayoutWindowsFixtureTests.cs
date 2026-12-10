using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The overlap verdict for the Windows spellings of one folder (CAT-03), through the real
/// <see cref="WindowsPathCanonicalizer"/> that <see cref="AppComposition"/> wires. The acceptance suite
/// cannot reference the App project, so these spellings are proven here: a junction, a <c>subst</c> drive,
/// an 8.3 short name and the loopback admin share must each give the verdict of the plain path. A spelling
/// the machine cannot make skips with a <c>platform:</c> reason instead of passing vacuously.
/// </summary>
public sealed class LayoutWindowsFixtureTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sgb-layout-win-" + Guid.NewGuid().ToString("N")[..12]);

    public LayoutWindowsFixtureTests() => Directory.CreateDirectory(_root);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover folder under the temp path is harmless; cleanup must not fail the test.
        }
    }

    private string Make(string name)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task<string> VerdictAsync(string backupRoot, string saveFolder)
    {
        var layout = await AppComposition.CreateEngine().Layout.CheckAsync(
            backupRoot,
            [new LayoutGame(GameId.Create("game")!, saveFolder)],
            Ct);
        return Assert.Single(layout).Verdict.Match(
            _ => "disjoint",
            overlap => overlap.Relation == OverlapRelation.SaveFolderContainsBackup ? "contains" : "inside",
            _ => "unknown");
    }

    /// <summary>Asserts the spelled save folder gives the same verdict as the plain one, and that verdict is an overlap.</summary>
    private static async Task AssertSameVerdictAsync(string backupRoot, string plainSave, string spelledSave)
    {
        string plain = await VerdictAsync(backupRoot, plainSave);
        Assert.Equal("inside", plain);
        Assert.Equal(plain, await VerdictAsync(backupRoot, spelledSave));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-015")]
    public async Task A_junction_spelling_gives_the_verdict_of_the_plain_path()
    {
        string backups = Make("backups");
        Directory.CreateDirectory(Path.Combine(backups, "x"));
        string junction = Path.Combine(_root, "junction");
        if (Run("cmd.exe", "/c", "mklink", "/J", junction, backups) is { } why)
            Assert.Skip("platform: junction " + why);

        await AssertSameVerdictAsync(backups, Path.Combine(backups, "x"), Path.Combine(junction, "x"));
        Assert.Equal("disjoint", await VerdictAsync(Make("other"), Path.Combine(junction, "x")));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-020")]
    public void A_verbatim_path_with_a_dot_segment_does_not_resolve()
    {
        string plain = Make("plain");
        var canonicalizer = new WindowsPathCanonicalizer();

        Assert.NotNull(canonicalizer.Canonicalize(@"\\?\" + plain));
        Assert.Null(canonicalizer.Canonicalize(@"\\?\" + Path.Combine(plain, "a", "..", "b")));
        Assert.Null(canonicalizer.Canonicalize(@"\\?\" + Path.Combine(plain, ".", "b")));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-016")]
    public async Task A_subst_spelling_gives_the_verdict_of_the_plain_path()
    {
        string backups = Make("backups");
        Directory.CreateDirectory(Path.Combine(backups, "x"));

        // Starts one letter below the canonicalizer contract test, which takes Z: the two classes run in
        // parallel and a shared letter would make one of them skip.
        char? letter = null;
        for (char candidate = 'Y'; candidate >= 'D'; candidate--)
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
        if (Run("cmd.exe", "/c", "subst", drive, backups) is { } why)
            Assert.Skip("platform: windows-paths subst unavailable " + why);

        try
        {
            await AssertSameVerdictAsync(backups, Path.Combine(backups, "x"), drive + @"\x");
        }
        finally
        {
            Run("cmd.exe", "/c", "subst", drive, "/d");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-017")]
    public async Task An_8_3_spelling_gives_the_verdict_of_the_plain_path()
    {
        string backups = Make("A Long Backup Folder");
        Directory.CreateDirectory(Path.Combine(backups, "x"));
        string shortBackups = ShortPathOf(backups);
        if (string.Equals(shortBackups, backups, StringComparison.OrdinalIgnoreCase))
            Assert.Skip("platform: windows-paths 8.3 names disabled on this volume");

        await AssertSameVerdictAsync(backups, Path.Combine(backups, "x"), Path.Combine(shortBackups, "x"));
    }

    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-018")]
    public async Task A_loopback_admin_share_spelling_gives_the_verdict_of_the_plain_path()
    {
        string backups = Make("backups");
        Directory.CreateDirectory(Path.Combine(backups, "x"));
        string? driveRoot = Path.GetPathRoot(backups);
        if (driveRoot is not { Length: >= 2 } || driveRoot[1] != ':')
            Assert.Skip("platform: windows-paths smb-loopback needs a drive-letter temp path");

        string share = $@"\\localhost\{char.ToUpperInvariant(driveRoot[0])}$";
        if (!Directory.Exists(share))
            Assert.Skip("platform: windows-paths smb-loopback admin share unavailable");

        string spelled = share + backups[2..] + @"\x";

        await AssertSameVerdictAsync(backups, Path.Combine(backups, "x"), spelled);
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

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint GetShortPathNameW(string lpszLongPath, [Out] char[] lpszShortPath, uint cchBuffer);
    }
}
