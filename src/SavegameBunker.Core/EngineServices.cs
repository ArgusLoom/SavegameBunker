using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core;

/// <summary>
/// The engine's composition point: the one wiring function that App, the acceptance driver and
/// Core integration tests all build the engine through (CONT-11), so none of them constructs a
/// service by hand and the wiring cannot drift between them.
/// </summary>
/// <remarks>
/// Plan 02-12 widens <see cref="Create"/> to the final signature
/// <c>Create(KnownFolderValues, AppLocations, IFileOperations, IPathCanonicalizer, TimeProvider)</c>.
/// <see cref="Paths"/> is public so the Paths slice of the acceptance suite reaches Core through
/// this function; it is not one of the four facades the architecture names (RESEARCH A13).
/// </remarks>
public sealed class EngineServices
{
    private EngineServices(PathResolver paths)
    {
        Paths = paths;
    }

    /// <summary>Expands and reverses catalog path templates.</summary>
    public PathResolver Paths { get; }

    /// <summary>Builds the engine over the known folders the caller resolved from its machine (or invented, in a test).</summary>
    public static EngineServices Create(KnownFolderValues knownFolders)
    {
        ArgumentNullException.ThrowIfNull(knownFolders);
        return new EngineServices(new PathResolver(knownFolders));
    }
}
