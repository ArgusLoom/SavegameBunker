namespace SavegameBunker.Acceptance.Driver;

/// <summary>One game as a catalog file holds it, with its save folder still in template form.</summary>
/// <param name="Id">The game's folder-safe identifier.</param>
/// <param name="DisplayName">The name shown to the user.</param>
/// <param name="SaveDirTemplate">The save folder as written in the catalog, not yet expanded.</param>
public sealed record GameData(string Id, string DisplayName, string SaveDirTemplate);

/// <summary>The content of a catalog file: where backups go and which games exist.</summary>
/// <param name="BackupRootTemplate">The backup folder as written, or null when none is configured yet.</param>
/// <param name="Games">The games, in catalog order.</param>
public sealed record CatalogData(string? BackupRootTemplate, IReadOnlyList<GameData> Games);

/// <summary>Why a catalog could not be used at all.</summary>
public enum CatalogFatalKind
{
    /// <summary>The file exists but is not valid catalog content; it is left untouched.</summary>
    Malformed,

    /// <summary>The file exists but could not be read.</summary>
    Unreadable,
}

/// <summary>Why one catalog entry was dropped while the rest of the catalog still loaded.</summary>
public enum CatalogProblemKind
{
    DuplicateId,
    UnsafeId,
    MissingId,
    MissingDisplayName,
    MissingSaveDir,
    UnresolvablePath,

    /// <summary>The games list holds a null where a game object belongs.</summary>
    NullEntry,
}

/// <summary>
/// One dropped entry or rejected setting. <paramref name="Subject"/> is the label the problem leads
/// with: the entry's display name (or its id when the display name is the missing part), the
/// position <c>entry N</c> when the entry has no name to show, or <c>backupRoot</c>.
/// </summary>
public sealed record CatalogProblem(CatalogProblemKind Kind, string? Subject);

/// <summary>
/// Proof of what a catalog looked like when it was loaded, handed back on save so a change made
/// meanwhile is noticed. Opaque because V1 compares a write time and V2 will compare bytes.
/// </summary>
public sealed record LoadStamp(object Token);

/// <summary>What loading a catalog produced.</summary>
/// <param name="Path">The catalog file that was read.</param>
/// <param name="Seeded">True when the file was absent and a commented template was written.</param>
/// <param name="Fatal">Set when the catalog could not be used; the file is left untouched.</param>
/// <param name="Data">The valid games and the backup folder template.</param>
/// <param name="Problems">The entries that were dropped, and why.</param>
/// <param name="Stamp">Pass this to <see cref="ICatalogDriver.SaveAsync"/>; null when nothing was read.</param>
/// <param name="FatalMessage">
/// The engine's own report of why the catalog could not be used, set exactly when
/// <paramref name="Fatal"/> is. Its wording is not part of the contract; the contract only requires
/// that it names the catalog file.
/// </param>
public sealed record CatalogLoadResult(
    string Path,
    bool Seeded,
    CatalogFatalKind? Fatal,
    CatalogData Data,
    IReadOnlyList<CatalogProblem> Problems,
    LoadStamp? Stamp,
    string? FatalMessage = null);

/// <summary>Why a catalog save did not happen.</summary>
public enum CatalogSaveFailure
{
    /// <summary>The file changed since it was loaded, so saving would discard someone's edit.</summary>
    ChangedOnDisk,

    /// <summary>The file could not be written.</summary>
    WriteFailed,
}

/// <summary>The result of saving a catalog.</summary>
/// <param name="Kind"><see cref="OutcomeKind.Created"/> when the file was written, otherwise <see cref="OutcomeKind.Failed"/>.</param>
/// <param name="Failure">Why nothing was written; null on success.</param>
/// <param name="Message">
/// The engine's own report, which on a failure to write must name the catalog file. Its wording is
/// not part of the contract.
/// </param>
public sealed record CatalogSaveOutcome(OutcomeKind Kind, CatalogSaveFailure? Failure, string? Message = null);

/// <summary>The backup folder a catalog points at, after template expansion.</summary>
/// <param name="Ok">True when the template expanded to a usable folder.</param>
/// <param name="Path">The absolute backup folder when <paramref name="Ok"/> is true.</param>
/// <param name="Failure">Why expansion failed when <paramref name="Ok"/> is false.</param>
public sealed record BackupRootResolution(bool Ok, string? Path, PathFailureKind? Failure);

/// <summary>
/// The catalog behaviours of the engine as user-visible outcomes. Addressing is by catalog path so
/// fixtures stay on disk and a contract never holds an engine object.
/// </summary>
public interface ICatalogDriver
{
    /// <summary>Loads a catalog; an absent file is seeded, a malformed one is reported and left alone.</summary>
    Task<CatalogLoadResult> LoadAsync(string catalogPath);

    /// <summary>Saves a catalog unless the file changed since <paramref name="stamp"/> was taken.</summary>
    Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp);

    /// <summary>The catalog used when no path is given on the command line: <c>games.json</c> beside the program.</summary>
    string DefaultCatalogPath { get; }

    /// <summary>Picks the catalog path from command-line arguments, falling back to <see cref="DefaultCatalogPath"/>.</summary>
    string ResolveCatalogPath(IReadOnlyList<string> args);

    /// <summary>Expands the loaded catalog's backup folder template; a relative one resolves next to the catalog file.</summary>
    BackupRootResolution ResolveBackupRoot(CatalogLoadResult load);
}
