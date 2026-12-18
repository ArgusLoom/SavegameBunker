using System.IO;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Settings;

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
    internal static EngineServices CreateEngine() => CreateServices().Engine;

    /// <summary>
    /// Builds the engine with the settings store and the log of this machine: the same file operations and the same locations, so
    /// the log and the settings file live under the per-user data folder next to the journals. The log starts at its default level
    /// and the caller sets the level from the settings once they are read.
    /// </summary>
    internal static AppServices CreateServices() => CreateServices(
        KnownFolders.Read(),
        new AppLocations(AppContext.BaseDirectory, LocalDataRoot),
        TimeProvider.System,
        LogLevel.Info);

    /// <summary>The per-user data folder under Local AppData that the engine keeps its journals and markers in.</summary>
    internal static string LocalDataRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker");

    /// <summary>The folder of the restore journals, where Core's engine puts them; the notice that it cannot be listed names it.</summary>
    internal static string JournalsFolder => Path.Combine(LocalDataRoot, "journals");

    /// <summary>
    /// Builds the engine over the folders, locations and clock the caller supplies, with the same real file
    /// operations and Windows canonicalizer as the shipped app. The App tests use it to run the real engine
    /// over temp folders, so the one wiring function stays the only place that builds the engine
    /// and the file operations (CONT-11).
    /// </summary>
    internal static EngineServices CreateEngine(KnownFolderValues knownFolders, AppLocations locations, TimeProvider clock) =>
        CreateServices(knownFolders, locations, clock, LogLevel.Info).Engine;

    /// <summary>
    /// The one place that creates the file operations: the engine, the settings store and the log all share it. The log gets the
    /// unwrapped operations, so a fault wrapper a crash test puts around the engine never counts a log append.
    /// </summary>
    internal static AppServices CreateServices(KnownFolderValues knownFolders, AppLocations locations, TimeProvider clock, LogLevel level)
    {
        var files = new PhysicalFileOperations(clock);
        EngineServices engine = EngineServices.Create(knownFolders, locations, files, new WindowsPathCanonicalizer(), clock);
        return new AppServices(engine, new SettingsStore(files, locations), new FileLog(files, locations, clock, level));
    }
}
