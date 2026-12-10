using System.Text.RegularExpressions;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// One collection, no parallelism: every test here starts a nested <c>dotnet build</c>, and two of
/// them at once would race on NuGet and <c>obj/</c> state (ARCH-05).
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ApiBanFixtureGroup
{
    /// <summary>The collection name the fixture tests join.</summary>
    public const string Name = "ApiBanFixtures";
}

/// <summary>
/// Proves each ban syntax category fires: every violating fixture project must fail its own
/// nested build with <c>error RS0030</c> at its documented line naming the banned symbol, and the
/// compliant controls must build clean under the same lists and strictness, which shows the
/// failures come from the bans and not from a broken fixture (ARCH-04, ARCH-05).
/// </summary>
[Collection(ApiBanFixtureGroup.Name)]
public sealed partial class ApiBanFixtureTests
{
    /// <summary>Fixture project, source file, line of the violation, and the symbol text in the message.</summary>
    public static TheoryData<string, string, int, string> Violations() => new()
    {
        { "MemberWithParameters", "MemberWithParameters.cs", 9, "File.Delete" },
        { "MemberWithoutParameters", "MemberWithoutParameters.cs", 9, "Path.GetTempFileName" },
        { "MethodGroup", "MethodGroup.cs", 9, "File.Delete" },
        { "PropertyGet", "PropertyGet.cs", 9, "DateTime.Now" },
        { "PropertySet", "PropertySet.cs", 9, "FileSystemInfo.LastWriteTimeUtc" },
        { "TypeBan", "TypeBan.cs", 9, "FileStream" },
        { "Constructor", "Constructor.cs", 9, "StreamWriter.StreamWriter" },
        { "AsyncZip", "AsyncZip.cs", 9, "ZipFile.CreateFromDirectoryAsync" },
        { "TimeDelay", "TimeDelay.cs", 9, "Task.Delay" },
        { "CoreEnvironment", "CoreEnvironment.cs", 9, "Environment.GetFolderPath" },
        { "MessageBox", "MessageBox.cs", 9, "MessageBox" },
        { "NamespaceBan", "NamespaceBan.cs", 9, "System.Windows.Threading" },
    };

    [Theory]
    [MemberData(nameof(Violations))]
    public void Violating_fixture_fails_with_RS0030_at_its_line(string fixture, string file, int line, string symbol) =>
        AssertFailsWithRs0030(fixture, file, line, symbol);

    /// <summary>
    /// BHV-BUILD-001: the one behaviour that proves docs/wiki/invariants/no-registry.md. No black-box
    /// test can show a registry read did not happen, so the proof is that writing one does not build.
    /// </summary>
    [Fact]
    [Trait("Behavior", "BHV-BUILD-001")]
    public void A_registry_call_fails_the_build() =>
        AssertFailsWithRs0030("Registry", "Registry.cs", 9, "Registry");

    [Theory]
    [InlineData("Compliant")]
    [InlineData("CompliantApp")]
    public void Compliant_control_builds_clean(string fixture)
    {
        FixtureBuildResult result = FixtureBuild.Build(fixture);

        Assert.True(result.ExitCode == 0, $"{fixture} should build clean:{Environment.NewLine}{result.Output}");
    }

    [Fact]
    public void Exemption_covers_one_file_and_not_its_sibling_in_the_same_folder()
    {
        FixtureBuildResult result = FixtureBuild.Build("ExemptControl");

        // MSBuild prints each error twice (inline and in the summary), so count distinct locations.
        string[] locations =
        [
            .. LocationPattern().Matches(result.Output)
                .Select(match => match.Groups["file"].Value + ":" + match.Groups["line"].Value)
                .Distinct(StringComparer.Ordinal),
        ];

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal(["Sibling.cs:8"], locations);
    }

    private static void AssertFailsWithRs0030(string fixture, string file, int line, string symbol)
    {
        FixtureBuildResult result = FixtureBuild.Build(fixture);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Matches(
            new Regex($@"{Regex.Escape(file)}\({line},\d+\): error RS0030: The symbol '[^']*{Regex.Escape(symbol)}", RegexOptions.CultureInvariant),
            result.Output);
    }

    [GeneratedRegex(@"(?<file>[^\s(\\/]+\.cs)\((?<line>\d+),\d+\): error RS0030", RegexOptions.CultureInvariant)]
    private static partial Regex LocationPattern();
}
