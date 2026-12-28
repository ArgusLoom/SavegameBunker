using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.Core;

/// <summary>
/// Where the app lives and keeps its own files, which only the host can know.
/// </summary>
/// <param name="ExeDirectory">The folder of the running program; a relative <c>backupRoot</c> and the default catalog resolve here.</param>
/// <param name="LocalDataRoot">The per-user folder for journals, logs, settings and the remembered content proofs.</param>
public sealed record AppLocations(string ExeDirectory, string LocalDataRoot);

/// <summary>
/// The engine's composition point: the one wiring function that App, the acceptance driver and
/// Core integration tests all build the engine through (CONT-11, ARCHITECTURE 9), so none of them
/// constructs a service by hand and the wiring cannot drift between them.
/// </summary>
/// <remarks>
/// <see cref="Create"/> is a static factory and not a container: it takes what only the host can
/// supply and builds everything else the same way every time. <see cref="Paths"/> and <see cref="Queue"/>
/// are public because the acceptance suite and the UI reach Core through them (RESEARCH A13); the
/// locations, the file seam, the canonicalizer and the clock stay internal for the facades phases 3 to 5 add.
/// </remarks>
public sealed class EngineServices
{
    private EngineServices(
        PathResolver paths,
        OperationQueue queue,
        AppLocations locations,
        IFileOperations fileOperations,
        IPathCanonicalizer pathCanonicalizer,
        TimeProvider clock)
    {
        Paths = paths;
        Queue = queue;
        Locations = locations;
        FileOperations = fileOperations;
        Canonicalizer = pathCanonicalizer;
        Clock = clock;
        // One bounded canonicalizer for the catalog path, every overlap check and the leftover scan, so a volume marked
        // slow by one is short-circuited for the others (CAT-04).
        var bounded = new BoundedCanonicalizer(pathCanonicalizer, clock, LayoutChecker.ResolveTimeLimit);
        Layout = new LayoutChecker(bounded);
        Catalog = new CatalogService(paths, locations, fileOperations, bounded, Layout);
        SaveFolders = new SaveFolders(paths, Catalog);
        Archives = new ArchiveStore(fileOperations, clock);
        ProvenEqual = new ProvenEqualCache(fileOperations, Path.Combine(locations.LocalDataRoot, "proven-equal.txt"));
        Backup = new BackupEngine(Catalog, paths, Layout, SaveFolders, Archives, fileOperations, clock, ProvenEqual);
        Status = new StatusEngine(paths, Catalog, SaveFolders, Archives, ProvenEqual, clock);
        Scanner = new KnownGamesScanner(paths, SaveFolders);
        Relocator = new ArchiveRelocator(fileOperations, clock, Archives, new ArchiveVerifier(fileOperations, clock), bounded);
        Journals = new JournalStore(fileOperations, Path.Combine(locations.LocalDataRoot, "journals"));
        ActiveRestores = new ActiveRestores();
        Restore = new RestoreEngine(Catalog, paths, Layout, SaveFolders, Archives, Backup, Journals, ActiveRestores, fileOperations, clock);
        Recovery = new RestoreRecovery(Journals, fileOperations, Archives, clock, ActiveRestores, SaveFolders);
        Leftovers = new LeftoverScanner(Catalog, paths, bounded, Journals);
    }

    /// <summary>Expands and reverses catalog path templates.</summary>
    public PathResolver Paths { get; }

    /// <summary>The single-slot operation queue and the one source of UI state during an operation.</summary>
    public OperationQueue Queue { get; }

    /// <summary>Chooses, opens and resolves the catalog; the sessions it opens are the one catalog writer (CAT-01, CAT-05).</summary>
    public CatalogService Catalog { get; }

    /// <summary>The overlap rule on resolved paths; Phases 4 and 5 call its pre-action check before every backup and restore swap (CAT-03).</summary>
    public LayoutChecker Layout { get; }

    /// <summary>Resolves a game's folders and reads the save folder: the walk, and its size. Everything here only reads.</summary>
    public SaveFolders SaveFolders { get; }

    /// <summary>Lists, reads and deletes a game's archives; every v1 archive lists with no migration (BAK-11).</summary>
    public ArchiveStore Archives { get; }

    /// <summary>What was proven equal to a stored archive by content, in this session or an earlier one, so a later check need not read the files again (BAK-10, OD24).</summary>
    public ProvenEqualCache ProvenEqual { get; }

    /// <summary>The backup side of the engine: <c>EnsureBackup</c>, the one function behind the Backup button and the restore safety copy.</summary>
    public IBackupEngine Backup { get; }

    /// <summary>The status check: one metadata-only walk, the right baseline archive and one verdict for the row, the bulk run and the startup reminder (BAK-09, BAK-10, BAK-14).</summary>
    public StatusEngine Status { get; }

    /// <summary>The known-games scan: which entries of the bundled table have saves on this machine (BAK-13).</summary>
    public KnownGamesScanner Scanner { get; }

    /// <summary>Copies a backup folder's archives to a new one, verifying each copy and never overwriting; Phase 7's "change backup folder" calls it (BAK-15).</summary>
    public ArchiveRelocator Relocator { get; }

    /// <summary>
    /// Publishes, lists and deletes the restore journals in <c>&lt;LocalDataRoot&gt;/journals</c> (RST-06). The folder
    /// comes through <see cref="AppLocations"/>, so the host and every test choose it with no sixth <see cref="Create"/>
    /// parameter (D-11).
    /// </summary>
    internal JournalStore Journals { get; }

    /// <summary>
    /// The restore side of the engine: asks first, takes a safety copy, journals, extracts, verifies and swaps the save
    /// folder, and never deletes an archive (RST-01 to RST-06, OD13, OD15). It never throws across the boundary.
    /// </summary>
    public IRestoreEngine Restore { get; }

    /// <summary>
    /// The ids of the restores running in this process, so startup recovery never acts on the journal of a restore that is
    /// still running here (RST-06, plan 05-09).
    /// </summary>
    internal ActiveRestores ActiveRestores { get; }

    /// <summary>
    /// Startup recovery: lists interrupted restores, decides through the recovery table and runs the chosen action
    /// (RST-07, RST-09). It reads the journal and the disk and never the catalog.
    /// </summary>
    public RestoreRecovery Recovery { get; }

    /// <summary>
    /// The startup report of leftover folders beside cataloged save folders (RST-10). It only reads.
    /// </summary>
    public LeftoverScanner Leftovers { get; }

    internal AppLocations Locations { get; }

    internal IFileOperations FileOperations { get; }

    internal IPathCanonicalizer Canonicalizer { get; }

    internal TimeProvider Clock { get; }

    /// <summary>Builds the engine from what the host resolved from its machine (or invented, in a test).</summary>
    /// <param name="knownFolders">The Windows Known Folders the path templates expand against.</param>
    /// <param name="locations">Where the app lives and keeps its own files.</param>
    /// <param name="fileOperations">The only way the engine changes the disk.</param>
    /// <param name="canonicalizer">Resolves a path to the location it really names.</param>
    /// <param name="timeProvider">The clock; Core never reads the system clock itself.</param>
    public static EngineServices Create(
        KnownFolderValues knownFolders,
        AppLocations locations,
        IFileOperations fileOperations,
        IPathCanonicalizer canonicalizer,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(locations);
        ArgumentNullException.ThrowIfNull(fileOperations);
        ArgumentNullException.ThrowIfNull(canonicalizer);
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new EngineServices(
            new PathResolver(knownFolders),
            new OperationQueue(timeProvider),
            locations,
            fileOperations,
            canonicalizer,
            timeProvider);
    }
}
