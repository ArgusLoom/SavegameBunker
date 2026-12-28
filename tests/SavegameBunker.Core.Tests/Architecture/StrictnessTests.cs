namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// ARCH-03 / OD21: strictness is on for every project under <c>src/</c> and <c>tests/</c>, proven from what
/// MSBuild evaluates rather than from the props file text. A new project outside <c>src/</c> and
/// <c>tests/</c>, or a props file that stops importing the root first, makes a row fail here.
/// </summary>
public sealed class StrictnessTests
{
    public static TheoryData<string> V2Projects()
    {
        TheoryData<string> data = [];
        foreach (string project in RepoPaths.V2ProjectFiles())
            data.Add(RepoPaths.Relative(project));
        return data;
    }

    [Fact]
    public void V2_project_set_is_not_empty()
    {
        // A theory over an empty set passes vacuously; this fact makes a broken locator loud.
        Assert.NotEmpty(RepoPaths.V2ProjectFiles());
    }

    [Theory]
    [MemberData(nameof(V2Projects))]
    public void Every_v2_project_evaluates_strict(string project)
    {
        IReadOnlyDictionary<string, string> values = MsBuildProbe.GetProperties(
            Path.Combine(RepoPaths.Root, project), "TreatWarningsAsErrors", "AnalysisLevel");

        Assert.Equal("true", values["TreatWarningsAsErrors"]);
        Assert.Equal("10.0-all", values["AnalysisLevel"]);
    }

    [Fact]
    public void Root_props_stay_free_of_strictness()
    {
        // Strictness is decided per tree, in src/ and tests/. A value in the root file would also reach every
        // project outside both, which nobody decided.
        string rootProps = File.ReadAllText(Path.Combine(RepoPaths.Root, "Directory.Build.props"));

        Assert.DoesNotContain("TreatWarningsAsErrors", rootProps, StringComparison.Ordinal);
        Assert.DoesNotContain("AnalysisLevel", rootProps, StringComparison.Ordinal);
    }
}
