using System.IO;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The App side of the one wiring function (CONT-11): it supplies what only the App can know, the
/// machine's Known Folders, its own locations and the Windows implementations of the seams, and lets
/// <see cref="EngineServices.Create"/> build everything else.
/// </summary>
internal static class AppComposition
{
    /// <summary>
    /// Builds the engine over this machine: its Known Folders, the folder of the running program, a
    /// per-user data folder under Local AppData, the real file operations, the Windows path
    /// canonicalizer and the system clock. Phase 7's queue bridge attaches its observer with
    /// <c>Queue.AttachObserver</c> before the first operation starts.
    /// </summary>
    internal static EngineServices CreateEngine() => EngineServices.Create(
        KnownFolders.Read(),
        new AppLocations(
            AppContext.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker")),
        new PhysicalFileOperations(TimeProvider.System),
        new WindowsPathCanonicalizer(),
        TimeProvider.System);
}
