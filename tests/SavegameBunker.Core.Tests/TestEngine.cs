using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests;

/// <summary>
/// The one way Core tests build the engine: through <see cref="EngineServices.Create"/>, the same
/// wiring function App and the acceptance driver use (CONT-11), with portable implementations and a
/// fake clock unless a test passes its own.
/// </summary>
internal static class TestEngine
{
    /// <summary>Builds an engine over <paramref name="folders"/> with real file operations on a fake clock.</summary>
    public static EngineServices Create(KnownFolderValues folders) => Create(folders, fileOperations: null, new FakeTimeProvider());

    /// <summary>
    /// Builds an engine over <paramref name="folders"/>. A null <paramref name="fileOperations"/> means
    /// <see cref="PhysicalFileOperations"/> over <paramref name="clock"/>; a null <paramref name="locations"/>
    /// means folders under the system temp path. A null <paramref name="canonicalizer"/> means
    /// <see cref="PortablePathCanonicalizer"/>; a test passes its own to hold a resolve open or count calls.
    /// </summary>
    public static EngineServices Create(
        KnownFolderValues folders,
        IFileOperations? fileOperations,
        TimeProvider clock,
        AppLocations? locations = null,
        IPathCanonicalizer? canonicalizer = null) =>
        EngineServices.Create(
            folders,
            locations ?? new AppLocations(
                Path.Combine(Path.GetTempPath(), "sgb-core-tests-app"),
                Path.Combine(Path.GetTempPath(), "sgb-core-tests-data")),
            fileOperations ?? new PhysicalFileOperations(clock),
            canonicalizer ?? new PortablePathCanonicalizer(),
            clock);
}
