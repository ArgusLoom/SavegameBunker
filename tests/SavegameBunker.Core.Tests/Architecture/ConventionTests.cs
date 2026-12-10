using System.Runtime.CompilerServices;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// Project conventions that a reviewer would otherwise have to remember: sealed classes (CLAUDE.md)
/// and no registry access in Core (the second layer under ARCH-04's symbol ban).
/// </summary>
public sealed class ConventionTests
{
    [Fact]
    public void Every_concrete_core_class_is_sealed()
    {
        string[] unsealed =
        [
            .. typeof(EngineServices).Assembly.GetTypes()
                .Where(type => type.IsClass
                    && !type.IsAbstract
                    && !type.IsSealed
                    && type.GetCustomAttributes(typeof(CompilerGeneratedAttribute), inherit: false).Length == 0)
                .Select(type => type.FullName ?? type.Name)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(unsealed.Length == 0, "Unsealed classes in Core: " + string.Join(", ", unsealed));
    }

    [Fact]
    public void Core_assembly_references_no_registry_assembly()
    {
        string[] registry =
        [
            .. typeof(EngineServices).Assembly.GetReferencedAssemblies()
                .Select(name => name.Name ?? string.Empty)
                .Where(name => name.StartsWith("Microsoft.Win32.Registry", StringComparison.Ordinal)),
        ];

        Assert.True(registry.Length == 0, "Core references the registry: " + string.Join(", ", registry));
    }
}
