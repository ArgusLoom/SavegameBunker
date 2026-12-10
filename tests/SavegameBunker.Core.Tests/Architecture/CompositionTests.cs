using System.Reflection;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.Guards;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// CONT-11: the engine is built in one place, <see cref="EngineServices.Create"/>, and only by the three
/// hosts that may choose its seams: the App, the acceptance driver and Core's own tests. A second
/// factory or a hand-built engine in another project would let the wiring drift between hosts.
/// </summary>
public sealed class CompositionTests
{
    private const string CreateCall = "EngineServices.Create(";
    private const string FileOperationsConstruction = "new PhysicalFileOperations(";

    [Fact]
    public void EngineServices_has_no_public_constructor_and_one_public_Create_with_the_five_architecture_9_parameters()
    {
        Assert.Empty(typeof(EngineServices).GetConstructors(BindingFlags.Public | BindingFlags.Instance));

        MethodInfo[] factories =
        [
            .. typeof(EngineServices)
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => method.ReturnType == typeof(EngineServices)),
        ];

        MethodInfo create = Assert.Single(factories);
        Assert.Equal("Create", create.Name);
        Assert.Equal(
            [typeof(KnownFolderValues), typeof(AppLocations), typeof(IFileOperations), typeof(IPathCanonicalizer), typeof(TimeProvider)],
            create.GetParameters().Select(parameter => parameter.ParameterType));
    }

    [Fact]
    public void Create_is_called_only_by_the_app_the_acceptance_driver_and_core_tests()
    {
        string[] offenders = Offenders(CreateCall, IsCreateCaller);

        Assert.True(offenders.Length == 0, "The engine is built outside the three hosts: " + string.Join(", ", offenders));
    }

    [Fact]
    public void PhysicalFileOperations_is_constructed_in_src_only_by_the_app_composition()
    {
        string[] offenders = Offenders(FileOperationsConstruction, IsFileOperationsConstructor);

        Assert.True(offenders.Length == 0, "PhysicalFileOperations is constructed outside the composition: " + string.Join(", ", offenders));
    }

    [Fact]
    public void The_scan_finds_the_hosts_so_it_cannot_pass_by_matching_nothing()
    {
        string[] creators = FilesNaming(CreateCall);

        Assert.Contains("src/SavegameBunker.App/Infrastructure/AppComposition.cs", creators);
        Assert.Contains("tests/SavegameBunker.Acceptance/V2/V2Driver.cs", creators);
        Assert.Contains("tests/SavegameBunker.Core.Tests/TestEngine.cs", creators);
        Assert.Contains("src/SavegameBunker.App/Infrastructure/AppComposition.cs", FilesNaming(FileOperationsConstruction));
    }

    [Fact]
    public void The_scan_ignores_comment_lines_and_flags_a_code_line()
    {
        IReadOnlyList<(int Line, string Text)> code = SourceScan.CodeLines(
        [
            "/// Built by EngineServices.Create(...) in the host.",
            "// var x = new PhysicalFileOperations(clock);",
            "var engine = EngineServices.Create(a, b, c, d, e);",
        ]);

        Assert.Equal([3], code.Where(line => line.Text.Contains(CreateCall, StringComparison.Ordinal)).Select(line => line.Line));
        Assert.DoesNotContain(code, line => line.Text.Contains(FileOperationsConstruction, StringComparison.Ordinal));
    }

    private static bool IsCreateCaller(string relative) =>
        relative == "src/SavegameBunker.App/Infrastructure/AppComposition.cs"
        || relative == "tests/SavegameBunker.Acceptance/V2/V2Driver.cs"
        || relative.StartsWith("tests/SavegameBunker.Core.Tests/", StringComparison.Ordinal);

    private static bool IsFileOperationsConstructor(string relative) =>
        relative == "src/SavegameBunker.App/Infrastructure/AppComposition.cs"
        || relative.StartsWith("tests/", StringComparison.Ordinal);

    private static string[] Offenders(string token, Func<string, bool> isAllowed) =>
        [.. FilesNaming(token).Where(relative => !isAllowed(relative))];

    // Repository-relative paths of the C# files under src/ and tests/ (tests/fixtures excluded) that name
    // the token on a code line; comment lines are ignored.
    private static string[] FilesNaming(string token)
    {
        string fixtures = Path.Combine(RepoPaths.Tests, "fixtures") + Path.DirectorySeparatorChar;
        return
        [
            .. SourceScan.Files(RepoPaths.Src, "*.cs")
                .Concat(SourceScan.Files(RepoPaths.Tests, "*.cs"))
                .Where(file => !file.StartsWith(fixtures, StringComparison.OrdinalIgnoreCase))
                .Where(file => SourceScan.CodeLines(file).Any(line => line.Text.Contains(token, StringComparison.Ordinal)))
                .Select(RepoPaths.Relative)
                .Order(StringComparer.Ordinal),
        ];
    }
}
