using System.Text.RegularExpressions;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// Pins the native calls of <c>src/</c> to an allowlist (ARCH-05, T-02-13). P/Invoke bypasses every
/// symbol ban: <c>MoveFileExW</c> or <c>DeleteFileW</c> declared in Core would mutate the disk without
/// the analyzer seeing a banned member, so each (file, entry point) pair is listed and Core may
/// declare none.
/// </summary>
public sealed partial class PInvokeInventoryTests
{
    /// <summary>
    /// Every native entry point in <c>src/</c>, as "file | entry point". Plan 02-06 added
    /// <c>CreateFileW</c> and <c>GetFinalPathNameByHandleW</c> for the path canonicalizer.
    /// </summary>
    private static readonly string[] Allowed =
    [
        // Known Folder resolution for the %SAVEDGAMES% pseudo-variable (the App hands Core data).
        "src/SavegameBunker.App/Infrastructure/KnownFolders.cs | CoTaskMemFree",
        "src/SavegameBunker.App/Infrastructure/KnownFolders.cs | SHGetKnownFolderPath",

        // APP-09: the place of the window is checked against each screen, which WPF does not name.
        "src/SavegameBunker.App/Infrastructure/Screens.cs | EnumDisplayMonitors",

        // CONT-09: the path canonicalizer opens an access-0 handle and asks for its final path.
        "src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs | CreateFileW",
        "src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs | GetFinalPathNameByHandleW",

        // OD22: the one message shown before any window exists, wrapped in a single file.
        "src/SavegameBunker.App/StartupErrorBox.cs | MessageBoxW",
    ];

    [Fact]
    public void Pinvoke_declarations_in_src_equal_the_allowlist()
    {
        IReadOnlyList<string> found =
        [
            .. SourceScan.Files(RepoPaths.Src, "*.cs")
                .SelectMany(file => EntryPoints(CodeText(file)).Select(entry => SourceScan.Relative(file) + " | " + entry))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        IReadOnlyList<string> expected = [.. Allowed.Order(StringComparer.Ordinal)];
        Assert.True(
            expected.SequenceEqual(found, StringComparer.Ordinal),
            "The native entry points of src/ differ from the allowlist."
            + Environment.NewLine + "Found:" + Environment.NewLine + string.Join(Environment.NewLine, found)
            + Environment.NewLine + "Allowed:" + Environment.NewLine + string.Join(Environment.NewLine, expected));
    }

    [Fact]
    public void Core_declares_no_native_call_and_loads_no_native_code()
    {
        IReadOnlyList<string> hits =
        [
            .. SourceScan.Files(Path.Combine(RepoPaths.Src, "SavegameBunker.Core"), "*.cs")
                .SelectMany(file => SourceScan.CodeLines(file)
                    .Where(line => NativeUse().IsMatch(line.Text))
                    .Select(line => SourceScan.Relative(file) + ":" + line.Line.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + line.Text.Trim())),
        ];

        Assert.True(hits.Count == 0, "Core reaches native code (P/Invoke bypasses the symbol bans):" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void The_scanner_reads_dllimport_libraryimport_and_bare_extern_declarations()
    {
        const string Sample = """
            [DllImport("a.dll")]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            internal static extern int Plain(int x);

            [DllImport("b.dll", EntryPoint = "RealName", SetLastError = true)]
            internal static extern int Renamed(int x);

            [LibraryImport("c.dll")]
            internal static partial int Generated(int x);

            internal static extern void Bare();
            """;

        Assert.Equal(["Bare", "Generated", "Plain", "RealName"], EntryPoints(Sample).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_native_use_pattern_matches_the_ways_to_reach_native_code()
    {
        Assert.Matches(NativeUse(), "[DllImport(\"x.dll\")]");
        Assert.Matches(NativeUse(), "[LibraryImport(\"x.dll\")]");
        Assert.Matches(NativeUse(), "static extern int F();");
        Assert.Matches(NativeUse(), "IntPtr h = NativeLibrary.Load(path);");
        Assert.Matches(NativeUse(), "delegate* unmanaged<int> f;");
        Assert.DoesNotMatch(NativeUse(), "string text = \"external\";");
    }

    private static string CodeText(string file) => string.Join('\n', SourceScan.CodeLines(file).Select(line => line.Text));

    /// <summary>
    /// The entry points declared in <paramref name="code"/>: the <c>EntryPoint</c> argument of each
    /// <c>DllImport</c> or <c>LibraryImport</c>, else the method name, plus any <c>extern</c> method no
    /// such attribute introduced.
    /// </summary>
    private static List<string> EntryPoints(string code)
    {
        HashSet<string> attributed = new(StringComparer.Ordinal);
        List<string> entries = [];
        foreach (Match match in AttributedImport().Matches(code))
        {
            attributed.Add(match.Groups["name"].Value);
            Match entry = EntryPointArgument().Match(match.Groups["args"].Value);
            entries.Add(entry.Success ? entry.Groups["entry"].Value : match.Groups["name"].Value);
        }

        foreach (Match match in ExternMethod().Matches(code))
        {
            string name = match.Groups["name"].Value;
            if (!attributed.Contains(name))
                entries.Add(name);
        }

        return entries;
    }

    [GeneratedRegex(
        @"\[\s*(?:[\w.]+\.)?(?:DllImport|LibraryImport)(?:Attribute)?\s*\((?<args>[^\]]*?)\)\s*\](?:\s*\[[^\]]*\])*[^;{()]*?\b(?<name>\w+)\s*\(",
        RegexOptions.CultureInvariant)]
    private static partial Regex AttributedImport();

    [GeneratedRegex("EntryPoint\\s*=\\s*\"(?<entry>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex EntryPointArgument();

    [GeneratedRegex(@"\bextern\b[^;{()]*?\b(?<name>\w+)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ExternMethod();

    [GeneratedRegex(@"\b(?:DllImport|LibraryImport|NativeLibrary)\b|\bextern\b|delegate\s*\*", RegexOptions.CultureInvariant)]
    private static partial Regex NativeUse();
}
