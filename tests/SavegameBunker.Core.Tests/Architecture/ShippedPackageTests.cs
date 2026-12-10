using System.Xml.Linq;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// The shipping app carries exactly two NuGet packages (CLAUDE.md hard constraint). The evaluated
/// <c>PackageReference</c> items are compared with an expected-set map per <c>src/</c> project, so
/// a reference injected through a props file or a condition counts too (T-02-05), and a project
/// that is not in the map fails the test instead of slipping past the rule.
/// </summary>
public sealed class ShippedPackageTests
{
    /// <summary>
    /// Project folder name to the packages it ships as <c>Name Version</c>.
    /// </summary>
    private static readonly Dictionary<string, string[]> Expected = new(StringComparer.Ordinal)
    {
        ["SavegameBunker.Core"] = [],
        ["SavegameBunker.App"] = ["CommunityToolkit.Mvvm 8.4.2", "WPF-UI 4.3.0"],
    };

    /// <summary>
    /// The build-only analyzers, the one exception the hard constraint allows. They count as unshipped only
    /// by name and only with <c>PrivateAssets=all</c>: that metadata alone does not keep a library out of an
    /// executable's output, so a third runtime package marked with it must still count (code review WR-09).
    /// </summary>
    private static readonly HashSet<string> BuildOnlyAnalyzers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.CodeAnalysis.BannedApiAnalyzers",
    };

    private static readonly string[] TestOnlyPackagePrefixes =
    [
        "xunit",
        "Microsoft.NET.Test.Sdk",
        "Microsoft.Extensions.TimeProvider.Testing",
    ];

    public static TheoryData<string> SrcProjects()
    {
        TheoryData<string> data = [];
        foreach (string project in RepoPaths.SrcProjectFiles())
            data.Add(RepoPaths.Relative(project));
        return data;
    }

    [Theory]
    [MemberData(nameof(SrcProjects))]
    public void Shipped_packages_equal_the_expected_set(string project)
    {
        string folderName = Path.GetFileName(Path.GetDirectoryName(Path.Combine(RepoPaths.Root, project)))!;
        Assert.True(Expected.TryGetValue(folderName, out string[]? expected),
            $"{project} has no row in the expected-package map of {nameof(ShippedPackageTests)}; add one so a new shipped project cannot bypass the two-package rule.");

        string[] shipped =
        [
            .. MsBuildProbe.GetItems(Path.Combine(RepoPaths.Root, project), "PackageReference")
                .Where(item => !(BuildOnlyAnalyzers.Contains(item.Identity)
                    && string.Equals(item.Get("PrivateAssets"), "all", StringComparison.OrdinalIgnoreCase)))
                .Select(item => item.Identity + " " + item.Get("Version"))
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal([.. expected!.Order(StringComparer.Ordinal)], shipped);
    }

    [Fact]
    public void Test_packages_appear_only_in_projects_under_tests()
    {
        string[] offending =
        [
            .. RepoPaths.SrcProjectFiles()
                .SelectMany(project => XDocument.Load(project).Descendants("PackageReference")
                    .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)
                    .Where(name => TestOnlyPackagePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    .Select(name => RepoPaths.Relative(project) + ": " + name)),
        ];

        Assert.True(offending.Length == 0, "Test packages in shipping projects: " + string.Join("; ", offending));
    }
}
