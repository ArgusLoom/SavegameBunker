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
public sealed class ApiBanFixtureTests
{
    /// <summary>Fixture project, source file, line of the violation, and the symbol text in the message.</summary>
    public static TheoryData<string, string, int, string> Violations() => new()
    {
        { "MemberWithParameters", "MemberWithParameters.cs", 9, "File.Delete" },
    };

    [Theory]
    [MemberData(nameof(Violations))]
    public void Violating_fixture_fails_with_RS0030_at_its_line(string fixture, string file, int line, string symbol)
    {
        FixtureBuildResult result = FixtureBuild.Build(fixture);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Matches(
            new Regex($@"{Regex.Escape(file)}\({line},\d+\): error RS0030: .*{Regex.Escape(symbol)}", RegexOptions.CultureInvariant),
            result.Output);
    }

    [Theory]
    [InlineData("Compliant")]
    public void Compliant_control_builds_clean(string fixture)
    {
        FixtureBuildResult result = FixtureBuild.Build(fixture);

        Assert.True(result.ExitCode == 0, $"{fixture} should build clean:{Environment.NewLine}{result.Output}");
    }
}
