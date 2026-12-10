using System.Xml.Linq;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// ARCH-01 / ARCH-02: v2 never builds on v1. Only the acceptance adapter for v1 may reference code
/// under <c>legacy/</c>; every other v2 project must stay free of it so v1 can be deleted later
/// without touching v2.
/// </summary>
public sealed class ProjectReferenceTests
{
    private const string V1AdapterProject = "tests/SavegameBunker.Acceptance.V1/SavegameBunker.Acceptance.V1.csproj";

    public static TheoryData<string> V2Projects()
    {
        TheoryData<string> data = [];
        foreach (string project in RepoPaths.V2ProjectFiles())
            data.Add(RepoPaths.Relative(project));
        return data;
    }

    [Theory]
    [MemberData(nameof(V2Projects))]
    public void Only_the_v1_acceptance_adapter_references_legacy(string project)
    {
        string projectFile = Path.Combine(RepoPaths.Root, project);
        string projectFolder = Path.GetDirectoryName(projectFile)!;
        string legacyPrefix = RepoPaths.Legacy + Path.DirectorySeparatorChar;

        string[] legacyReferences =
        [
            .. XDocument.Load(projectFile).Descendants("ProjectReference")
                .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)
                .Select(include => Path.GetFullPath(Path.Combine(projectFolder, include.Replace('\\', '/'))))
                .Where(target => target.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase))
                .Select(RepoPaths.Relative),
        ];

        if (string.Equals(project, V1AdapterProject, StringComparison.Ordinal))
        {
            Assert.NotEmpty(legacyReferences);
            return;
        }

        Assert.True(legacyReferences.Length == 0,
            $"{project} references legacy code ({string.Join(", ", legacyReferences)}); only {V1AdapterProject} may.");
    }
}
