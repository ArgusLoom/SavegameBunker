using System.IO;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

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
    /// canonicalizer and the system clock. The queue bridge attaches its observer with
    /// <c>Queue.AttachObserver</c> before the first operation starts.
    /// </summary>
    internal static EngineServices CreateEngine() => CreateEngine(
        KnownFolders.Read(),
        new AppLocations(
            AppContext.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker")),
        TimeProvider.System);

    /// <summary>
    /// Builds the engine over the folders, locations and clock the caller supplies, with the same real file
    /// operations and Windows canonicalizer as the shipped app. The App tests use it to run the real engine
    /// over temp folders, so the one wiring function stays the only place that builds the engine
    /// and the file operations (CONT-11).
    /// </summary>
    internal static EngineServices CreateEngine(KnownFolderValues knownFolders, AppLocations locations, TimeProvider clock) =>
        EngineServices.Create(
            knownFolders,
            locations,
            new PhysicalFileOperations(clock),
            new WindowsPathCanonicalizer(),
            clock);
}
