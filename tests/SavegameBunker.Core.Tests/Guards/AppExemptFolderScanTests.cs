using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// A source scan of the App folders where RS0030 is off (A2, T-02-14). <c>src/.editorconfig</c> exempts
/// <c>SavegameBunker.App/{Views,Infrastructure}</c> because they use <c>System.Windows.Data</c> and
/// <c>System.Windows.Threading</c>, but RS0030 is one rule id, so the exemption also lifts the mutation,
/// time and registry lists there. This scan closes that gap with the tokens the lists forbid. A token
/// scan can be evaded by an alias such as <c>using F = System.IO.File;</c>; the assembly-reference tests
/// are the other layer, and the residual risk is accepted for two folders of views and dispatcher code.
/// </summary>
public sealed class AppExemptFolderScanTests
{
    private static readonly string[] FixedTokens =
    [
        "FileStream",
        "FileInfo",
        "DirectoryInfo",
        "StreamWriter",
        "ZipFile",
        "ZipArchive",
        "Registry",
        "MessageBox.Show",
        "DateTime.Now",
        "DateTime.UtcNow",
        "DateTimeOffset.Now",
        "DateTimeOffset.UtcNow",
        "Thread.Sleep",
        "Stopwatch",
    ];

    [Fact]
    public void The_exempt_App_folders_name_no_mutating_time_registry_or_message_box_api()
    {
        IReadOnlyList<string> files = ExemptFiles();
        Assert.NotEmpty(files);

        IReadOnlyList<string> tokens = Tokens();
        IReadOnlyList<string> hits =
        [
            .. files.SelectMany(file => Violations(SourceScan.CodeLines(file), tokens)
                .Select(hit => SourceScan.Relative(file) + ":" + hit.Line.ToString(System.Globalization.CultureInfo.InvariantCulture) + " names '" + hit.Token + "'")),
        ];

        Assert.True(hits.Count == 0, "RS0030 is off in these folders, so the scan forbids:" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void The_token_list_is_derived_from_the_mutation_list()
    {
        IReadOnlyList<string> tokens = Tokens();

        // File.Delete and Directory.Delete are in BannedSymbols.Mutations.txt, so the scan carries them
        // without anyone typing them here; a new ban in the list extends the scan.
        Assert.Contains("File.Delete(", tokens);
        Assert.Contains("Directory.Delete(", tokens);
        Assert.Contains("File.WriteAllText(", tokens);
        Assert.Contains("FileStream", tokens);
    }

    [Fact]
    public void The_scan_finds_a_token_in_code_and_ignores_it_in_comments_and_longer_names()
    {
        IReadOnlyList<string> tokens = ["File.Delete(", "Stopwatch"];

        string[] code =
        [
            "// File.Delete(path);",
            "/// <see cref=\"Stopwatch\"/>",
            "/* Stopwatch",
            "   File.Delete(path) */",
            "MyFile.Delete(path);",
            "System.IO.File.Delete(path);",
            "var timer = new Stopwatch();",
        ];

        IReadOnlyList<(int Line, string Token)> hits = Violations(SourceScan.CodeLines(code), tokens);

        Assert.Equal([(6, "File.Delete("), (7, "Stopwatch")], hits);
    }

    private static IReadOnlyList<string> ExemptFiles() =>
        [.. SourceScan.Files(Path.Combine(RepoPaths.Src, "SavegameBunker.App", "Views"), "*.cs")
            .Concat(SourceScan.Files(Path.Combine(RepoPaths.Src, "SavegameBunker.App", "Infrastructure"), "*.cs"))];

    /// <summary>
    /// The fixed tokens plus <c>File.&lt;Member&gt;(</c> and <c>Directory.&lt;Member&gt;(</c> for every
    /// static member the mutation list bans on those two types.
    /// </summary>
    private static IReadOnlyList<string> Tokens()
    {
        IEnumerable<string> members = BanEntry.LoadAll("BannedSymbols.Mutations.txt")
            .Where(entry => entry.Kind == 'M' && entry.TypePart is "System.IO.File" or "System.IO.Directory")
            .Select(entry => entry.TypePart[(entry.TypePart.LastIndexOf('.') + 1)..] + "." + entry.MemberName + "(");

        return [.. FixedTokens.Concat(members).Distinct(StringComparer.Ordinal)];
    }

    private static IReadOnlyList<(int Line, string Token)> Violations(IEnumerable<(int Line, string Text)> lines, IReadOnlyList<string> tokens) =>
        [.. lines.SelectMany(line => tokens.Where(token => SourceScan.ContainsToken(line.Text, token)).Select(token => (line.Line, token)))];
}
