using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;
using AcceptanceFolders = SavegameBunker.Acceptance.Driver.KnownFolderValues;
using CoreFolders = SavegameBunker.Core.Paths.KnownFolderValues;

namespace SavegameBunker.Acceptance.V2;

/// <summary>
/// Adapts the v2 engine (<c>SavegameBunker.Core</c>) to the neutral driver interfaces. Core
/// exposes its own types; this is the only place they are mapped to the acceptance vocabulary, and
/// contracts never see a Core type. Each slice lives in its own partial file so the plans that
/// build a slice never edit the same file, and every member whose Core code does not exist yet
/// reports <see cref="Pending"/>.
/// </summary>
public sealed partial class V2Driver : IEngineDriver
{
    private readonly EngineServices _engine;

    public V2Driver()
    {
        Folders = SyntheticFolders();

        // The same wiring function the App uses (CONT-11); the driver maps the folder record, keeps the
        // app locations under the temp root and picks the portable canonicalizer, because it runs on Linux too.
        _engine = EngineServices.Create(
            new CoreFolders(
                Folders.Documents,
                Folders.SavedGames,
                Folders.AppData,
                Folders.LocalAppData,
                Folders.UserProfile),
            new AppLocations(
                Path.Combine(Path.GetTempPath(), "SavegameBunker.V2Engine", "App"),
                // Each driver keeps its own journals: tests run side by side, and one engine's restore journals are no business of
                // another's. A shared folder let one restore read a journal the other was writing or deleting (SwapFailed in CI).
                Path.Combine(Path.GetTempPath(), "SavegameBunker.V2Engine", "Local", Guid.NewGuid().ToString("N"))),
            new PhysicalFileOperations(TimeProvider.System),
            new SavegameBunker.Core.Paths.PortablePathCanonicalizer(),
            TimeProvider.System);
    }

    public DriverKind Kind => DriverKind.V2;

    /// <summary>
    /// The engine this driver built, for a test that tells a story across several services (the upgrade drill) and so cannot
    /// go through the neutral driver interfaces. Internal on purpose: contracts never see a Core type.
    /// </summary>
    internal EngineServices Engine => _engine;

    /// <summary>
    /// A synthetic, deterministic set of known folders under the temp directory: absolute and
    /// host-shaped on every OS, and never the real machine's, because v2 takes its folders as input.
    /// </summary>
    public AcceptanceFolders Folders { get; }

    /// <summary>
    /// Waits until the clock has moved to the next whole second, so two backups cannot share a name stamp.
    /// The test project may use <see cref="Task.Delay(int)"/>; the ban lists cover Core and App only.
    /// </summary>
    public async Task NextBackupMomentAsync()
    {
        var start = TruncateToSecond(DateTime.Now);
        while (TruncateToSecond(DateTime.Now) == start)
        {
            await Task.Delay(10);
        }
    }

    private static DateTime TruncateToSecond(DateTime moment) =>
        new(moment.Ticks - (moment.Ticks % TimeSpan.TicksPerSecond), moment.Kind);

    private static AcceptanceFolders SyntheticFolders()
    {
        var profile = Path.Combine(Path.GetTempPath(), "SavegameBunker.V2Folders", "Users", "Player");
        return new AcceptanceFolders(
            Documents: Path.Combine(profile, "Documents"),
            SavedGames: Path.Combine(profile, "Saved Games"),
            AppData: Path.Combine(profile, "AppData", "Roaming"),
            LocalAppData: Path.Combine(profile, "AppData", "Local"),
            UserProfile: profile);
    }
}
