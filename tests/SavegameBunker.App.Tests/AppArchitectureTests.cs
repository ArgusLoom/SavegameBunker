using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The App keeps the "no registry" rule (CLAUDE.md): launching, uninstalling and installation
/// detection are out of scope, so nothing in the App may reference a registry assembly.
/// </summary>
public sealed class AppArchitectureTests
{
    [Fact]
    public void App_assembly_references_no_registry_assembly()
    {
        string[] registry =
        [
            .. typeof(AppComposition).Assembly.GetReferencedAssemblies()
                .Select(name => name.Name ?? string.Empty)
                .Where(name => name.StartsWith("Microsoft.Win32.Registry", StringComparison.Ordinal)),
        ];

        Assert.True(registry.Length == 0, "App references the registry: " + string.Join(", ", registry));
    }
}
