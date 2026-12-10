using System.Text.RegularExpressions;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// Pins every way RS0030 (the banned-API rule) can be switched off to an allowlist (ARCH-05, T-02-12).
/// A ban that one stray <c>.editorconfig</c> section, pragma or <c>NoWarn</c> can silence is not a ban,
/// so a second exemption fails here with the offending file named instead of slipping through review.
/// </summary>
public sealed partial class BanExemptionTests
{
    private const string Key = "dotnet_diagnostic.RS0030.severity";

    /// <summary>
    /// The guards name RS0030, the ban lists and the exemption sections as data, so their own sources
    /// are the one place the id may appear in a <c>.cs</c> file.
    /// </summary>
    private const string GuardSources = "tests/SavegameBunker.Core.Tests/Guards/";

    /// <summary>
    /// The sections that may set RS0030 to anything but <c>error</c>, each as "file | section".
    /// </summary>
    private static readonly string[] AllowedExemptions =
    [
        // The one IFileOperations implementation is the single place that may call the mutating
        // filesystem and ZIP APIs (ARCH-04).
        "src/.editorconfig | SavegameBunker.Core/IO/PhysicalFileOperations.cs",

        // Views and the dispatcher-marshalling infrastructure legitimately use System.Windows.Data and
        // System.Windows.Threading; AppExemptFolderScanTests closes the gap this opens for the other
        // lists (A2).
        "src/.editorconfig | SavegameBunker.App/{Views,Infrastructure}/**.cs",

        // The control that proves an exemption stops at its own file and never reaches a sibling.
        "tests/fixtures/api-bans/.editorconfig | ExemptControl/PhysicalFileOperations.cs",
    ];

    [Fact]
    public void Exemption_sections_equal_the_allowlist()
    {
        IReadOnlyList<string> found =
        [
            .. ConfigFiles()
                .SelectMany(ParseConfig)
                .Where(setting => string.Equals(setting.Key, Key, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(setting.Value, "error", StringComparison.OrdinalIgnoreCase))
                .Select(setting => setting.File + " | " + setting.Section)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        IReadOnlyList<string> expected = [.. AllowedExemptions.Order(StringComparer.Ordinal)];
        Assert.True(
            expected.SequenceEqual(found, StringComparer.Ordinal),
            "RS0030 is not 'error' in these sections, expected exactly the allowlist."
            + Environment.NewLine + "Found:" + Environment.NewLine + string.Join(Environment.NewLine, found)
            + Environment.NewLine + "Allowed:" + Environment.NewLine + string.Join(Environment.NewLine, expected));
    }

    [Fact]
    public void The_config_parser_reads_sections_keys_and_ignores_comments()
    {
        IReadOnlyList<ConfigSetting> settings = ParseLines(
            "x/.editorconfig",
            ["# a comment", "root = false", "[*.cs]", Key + " = error", "[a/b.cs]", "# why", Key + " =  None  ; trailing"]);

        Assert.Contains(settings, s => s.Section.Length == 0 && s.Key == "root" && s.Value == "false");
        Assert.Contains(settings, s => s.Section == "*.cs" && s.Value == "error");
        Assert.Contains(settings, s => s.Section == "a/b.cs" && s.Key == Key && s.Value == "None");
    }

    [Fact]
    public void No_source_file_silences_RS0030_by_pragma_or_SuppressMessage()
    {
        IReadOnlyList<string> hits =
        [
            .. SourceFilesOutsideGuards()
                .SelectMany(file => SourceScan.CodeLines(file)
                    .Where(line => line.Text.Contains("RS0030", StringComparison.Ordinal) || BlanketPragma().IsMatch(line.Text))
                    .Select(line => SourceScan.Relative(file) + ":" + line.Line.ToString(System.Globalization.CultureInfo.InvariantCulture))),
        ];

        Assert.True(hits.Count == 0, "RS0030 is silenced in source (a pragma without ids disables every rule):" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void A_pragma_without_ids_counts_as_silencing()
    {
        Assert.Matches(BlanketPragma(), "#pragma warning disable");
        Assert.Matches(BlanketPragma(), "    #pragma warning disable // all of it");
        Assert.DoesNotMatch(BlanketPragma(), "#pragma warning disable CA1031");
    }

    [Fact]
    public void No_project_or_props_file_mentions_RS0030()
    {
        // NoWarn and WarningsNotAsErrors both name the id, so a text search covers both.
        IReadOnlyList<string> hits = [.. BuildFiles().Where(file => System.IO.File.ReadAllText(file).Contains("RS0030", StringComparison.Ordinal)).Select(SourceScan.Relative)];

        Assert.True(hits.Count == 0, "RS0030 appears in MSBuild files:" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void Generated_code_is_never_excluded_from_the_ban_analyzer()
    {
        IReadOnlyList<string> hits =
        [
            .. ConfigFiles().Concat(BuildFiles())
                .Where(file => System.IO.File.ReadAllText(file).Contains("exclude_generated_code", StringComparison.OrdinalIgnoreCase))
                .Select(SourceScan.Relative),
        ];

        Assert.True(hits.Count == 0, "dotnet_banned_api_analyzer.exclude_generated_code is set in:" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    // Switches that turn RS0030 off without naming it (code review WR-11): a global or category-wide analyzer
    // severity, analyzers not running at all, and a project that no longer reads its ban lists.

    [Fact]
    public void No_config_lowers_analyzer_diagnostics_globally_or_by_category()
    {
        IReadOnlyList<string> hits =
        [
            .. ConfigFiles()
                .SelectMany(ParseConfig)
                .Where(LowersAnalyzerDiagnostics)
                .Select(setting => setting.File + " | " + setting.Section + " | " + setting.Key + " = " + setting.Value),
        ];

        Assert.True(hits.Count == 0, "These settings lower every analyzer rule, RS0030 included:" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    // Positive control for the guard above: the parser and predicate must flag each bypass form, including a
    // key before any section, odd casing and spacing, and a trailing comment (re-review WR-06).
    [Theory]
    [InlineData("dotnet_analyzer_diagnostic.severity = none")]
    [InlineData("[*.cs]\ndotnet_analyzer_diagnostic.category-ApiDesign.severity = silent")]
    [InlineData("[*]\n  Dotnet_Analyzer_Diagnostic.Severity=SUGGESTION  # quiet")]
    [InlineData("is_global = true\ndotnet_analyzer_diagnostic.category-Usage.severity = default")]
    public void The_severity_guard_flags_every_lowering_form(string config)
    {
        IReadOnlyList<ConfigSetting> settings = ParseLines("probe", config.Split('\n'));

        Assert.Contains(settings, LowersAnalyzerDiagnostics);
    }

    [Theory]
    [InlineData("dotnet_analyzer_diagnostic.severity = error")]
    [InlineData("dotnet_analyzer_diagnostic.category-Usage.severity = warning")]
    [InlineData("dotnet_diagnostic.CA1000.severity = none")]
    public void The_severity_guard_leaves_raising_and_single_rule_settings_alone(string config)
    {
        Assert.DoesNotContain(ParseLines("probe", [config]), LowersAnalyzerDiagnostics);
    }

    public static TheoryData<string> SrcProjects()
    {
        TheoryData<string> data = [];
        foreach (string project in RepoPaths.SrcProjectFiles())
            data.Add(RepoPaths.Relative(project));
        return data;
    }

    [Theory]
    [MemberData(nameof(SrcProjects))]
    public void Analyzers_run_in_every_src_project(string project)
    {
        IReadOnlyDictionary<string, string> properties = MsBuildProbe.GetProperties(
            Path.Combine(RepoPaths.Root, project), "RunAnalyzers", "RunAnalyzersDuringBuild");

        // An empty map would pass the check below without having read anything.
        Assert.Equal(["RunAnalyzers", "RunAnalyzersDuringBuild"], properties.Keys.Order(StringComparer.Ordinal));
        Assert.All(properties, property => Assert.False(
            string.Equals(property.Value, "false", StringComparison.OrdinalIgnoreCase),
            $"{project} sets {property.Key}=false, which switches the ban analyzer off."));
    }

    [Theory]
    [InlineData("src/SavegameBunker.Core/SavegameBunker.Core.csproj", new[] { "CoreEnvironment", "Mutations", "Registry", "Time" })]
    [InlineData("src/SavegameBunker.App/SavegameBunker.App.csproj", new[] { "Mutations", "Registry", "Time", "Ui" })]
    public void Every_src_project_reads_its_ban_lists(string project, string[] lists)
    {
        string[] read =
        [
            .. MsBuildProbe.GetItems(Path.Combine(RepoPaths.Root, project), "AdditionalFiles")
                .Select(item => Path.GetFileName(item.Identity))
                .Where(name => name.StartsWith("BannedSymbols.", StringComparison.Ordinal))
                .Select(name => name["BannedSymbols.".Length..^".txt".Length])
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(lists, read);
    }

    [Fact]
    public void Every_src_project_has_a_row_in_the_ban_list_theory()
    {
        // A new src project must name its lists above, or it would build with no ban at all.
        Assert.Equal(
            ["src/SavegameBunker.App/SavegameBunker.App.csproj", "src/SavegameBunker.Core/SavegameBunker.Core.csproj"],
            RepoPaths.SrcProjectFiles().Select(RepoPaths.Relative).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Od22_the_one_pre_window_message_file_is_StartupErrorBox()
    {
        // OD22: a failure before any window exists is shown by one file that wraps MessageBoxW through
        // P/Invoke. A P/Invoke wrapper needs no RS0030 exemption, so the file is named here instead.
        const string Allowed = "src/SavegameBunker.App/StartupErrorBox.cs";
        IReadOnlyList<string> sources = SourceScan.Files(RepoPaths.Src, "*.cs");

        IReadOnlyList<string> nativeBox = [.. sources.Where(file => CodeText(file).Contains("MessageBoxW", StringComparison.Ordinal)).Select(SourceScan.Relative)];
        Assert.Equal([Allowed], nativeBox);

        IReadOnlyList<string> wpfBox = [.. sources.Where(file => CodeText(file).Contains("System.Windows.MessageBox", StringComparison.Ordinal)).Select(SourceScan.Relative)];
        Assert.True(wpfBox.Count == 0, "System.Windows.MessageBox is named in: " + string.Join(", ", wpfBox));
    }

    private static string CodeText(string file) => string.Join('\n', SourceScan.CodeLines(file).Select(line => line.Text));

    // The repository root counts too: a config there applies to every project below it (re-review WR-06).
    private static IReadOnlyList<string> ConfigFiles() =>
        [.. Directory.EnumerateFiles(RepoPaths.Root, ".editorconfig")
            .Concat(Directory.EnumerateFiles(RepoPaths.Root, "*.globalconfig"))
            .Concat(SourceScan.Files(RepoPaths.Src, ".editorconfig"))
            .Concat(SourceScan.Files(RepoPaths.Src, "*.globalconfig"))
            .Concat(SourceScan.Files(RepoPaths.Tests, ".editorconfig"))
            .Concat(SourceScan.Files(RepoPaths.Tests, "*.globalconfig"))];

    private static IReadOnlyList<string> BuildFiles()
    {
        string[] patterns = ["*.csproj", "*.props", "*.targets"];
        return
        [
            .. patterns.SelectMany(pattern => SourceScan.Files(RepoPaths.Src, pattern).Concat(SourceScan.Files(RepoPaths.Tests, pattern))),
            .. Directory.EnumerateFiles(RepoPaths.Root, "Directory.Build.*"),
        ];
    }

    private static IReadOnlyList<string> SourceFilesOutsideGuards() =>
        [.. SourceScan.Files(RepoPaths.Src, "*.cs")
            .Concat(SourceScan.Files(RepoPaths.Tests, "*.cs"))
            .Where(file => !SourceScan.Relative(file).StartsWith(GuardSources, StringComparison.Ordinal))];

    private static bool LowersAnalyzerDiagnostics(ConfigSetting setting) =>
        setting.Key.StartsWith("dotnet_analyzer_diagnostic.", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(setting.Value, "error", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(setting.Value, "warning", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<ConfigSetting> ParseConfig(string file) =>
        ParseLines(SourceScan.Relative(file), System.IO.File.ReadAllLines(file));

    private static List<ConfigSetting> ParseLines(string file, IEnumerable<string> lines)
    {
        List<ConfigSetting> settings = [];
        string section = string.Empty;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
                continue;

            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1];
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals < 0)
                continue;

            string value = line[(equals + 1)..];
            int comment = value.IndexOfAny(['#', ';']);
            if (comment >= 0)
                value = value[..comment];
            settings.Add(new ConfigSetting(file, section, line[..equals].Trim(), value.Trim()));
        }

        return settings;
    }

    [GeneratedRegex(@"^\s*#pragma\s+warning\s+disable\s*(//.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex BlanketPragma();

    private sealed record ConfigSetting(string File, string Section, string Key, string Value);
}
