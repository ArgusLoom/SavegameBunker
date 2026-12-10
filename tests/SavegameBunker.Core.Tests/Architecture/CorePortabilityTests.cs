using System.Xml.Linq;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// ARCH-02: Core stays portable. It must build and run on Linux, so it targets plain
/// <c>net10.0</c> and never touches a Windows UI assembly. Both the compiled references and the
/// csproj text are checked, because the compiler lists only assemblies the code actually uses.
/// </summary>
public sealed class CorePortabilityTests
{
    private static readonly string[] ForbiddenAssemblyPrefixes =
    [
        "System.Windows",
        "PresentationFramework",
        "PresentationCore",
        "WindowsBase",
    ];

    [Fact]
    public void Core_assembly_references_no_windows_ui_assembly()
    {
        string[] offending =
        [
            .. typeof(EngineServices).Assembly.GetReferencedAssemblies()
                .Select(name => name.Name ?? string.Empty)
                .Where(name => ForbiddenAssemblyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))),
        ];

        Assert.True(offending.Length == 0, "Core references Windows assemblies: " + string.Join(", ", offending));
    }

    [Fact]
    public void Core_project_targets_plain_net10_without_wpf_or_the_app()
    {
        XDocument csproj = XDocument.Load(Path.Combine(RepoPaths.Src, "SavegameBunker.Core", "SavegameBunker.Core.csproj"));

        string?[] frameworks = [.. csproj.Descendants("TargetFramework").Select(e => e.Value.Trim())];
        Assert.Equal(["net10.0"], frameworks);
        Assert.Empty(csproj.Descendants("TargetFrameworks"));
        Assert.Empty(csproj.Descendants("UseWPF"));
        Assert.Empty(csproj.Descendants("UseWindowsForms"));

        string[] appReferences =
        [
            .. csproj.Descendants("ProjectReference")
                .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
                .Where(include => include.Contains("SavegameBunker.App", StringComparison.OrdinalIgnoreCase)),
        ];
        Assert.True(appReferences.Length == 0, "Core references the App: " + string.Join(", ", appReferences));
    }
}
