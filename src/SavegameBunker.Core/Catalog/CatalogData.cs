using System.Text.Json;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// What a catalog file says: where backups go and which games exist, with every path still in
/// template form. The catalog is the user's whole configuration (SPEC "Catalog"), so this is the
/// unit a load returns and a save writes.
/// </summary>
/// <param name="BackupRootTemplate">The <c>backupRoot</c> value as written, or null when none is configured yet.</param>
/// <param name="Games">The valid games, in file order; ordering happens only at the write (BHV-CATALOG-020).</param>
public sealed record CatalogData(string? BackupRootTemplate, IReadOnlyList<CatalogGame> Games)
{
    /// <summary>The fields of the file this app does not know, written back as they were; null when there is none (BHV-CATALOG-068).</summary>
    internal Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>One game as the catalog file holds it, its save folder not yet expanded.</summary>
/// <param name="Id">The folder-safe id; it names the game's archive folder under the backup root.</param>
/// <param name="DisplayName">The name shown to the user; the write orders games by it.</param>
/// <param name="SaveDirTemplate">The save folder as written, with forward slashes and path variables kept.</param>
public sealed record CatalogGame(string Id, string DisplayName, string SaveDirTemplate)
{
    /// <summary>The fields of the entry this app does not know, written back as they were; null when there is none (BHV-CATALOG-068).</summary>
    internal Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>Why one catalog entry was dropped or one setting rejected while the rest still loaded.</summary>
public enum CatalogProblemKind
{
    /// <summary>A second entry uses an id an earlier entry already has (compared ignoring case).</summary>
    DuplicateId,

    /// <summary>The id is not a valid folder name (CONT-01), so it could name a folder outside the backup root.</summary>
    UnsafeId,

    /// <summary>The entry has no <c>id</c>.</summary>
    MissingId,

    /// <summary>The entry has no <c>displayName</c>.</summary>
    MissingDisplayName,

    /// <summary>The entry has no <c>saveDirTemplate</c>.</summary>
    MissingSaveDir,

    /// <summary>
    /// The <c>backupRoot</c> template does not expand. Reported but not a damaged entry: a save keeps
    /// the template unchanged, so it does not block a write (D-06).
    /// </summary>
    UnresolvableBackupRoot,

    /// <summary>The games list holds a null, or a value that is not a game object, where a game belongs.</summary>
    NullEntry,
}

/// <summary>
/// One dropped entry or rejected setting. Core names the parts and composes no sentence fragment:
/// the App turns <see cref="Position"/> into "entry 2" and <see cref="Line"/> into "line 14"
/// (UI-SPEC §9), so the wording lives in one resource file.
/// </summary>
/// <param name="Kind">What is wrong.</param>
/// <param name="Subject">
/// The label the problem leads with: the entry's display name, its id when the display name is the
/// missing part, or the JSON key <c>backupRoot</c>. Null when the entry has nothing to name it by.
/// </param>
/// <param name="Position">The 1-based index of the entry in the games list; 0 for <c>backupRoot</c>.</param>
/// <param name="Line">The 1-based line the entry starts on, or null when it has no line (<c>backupRoot</c>).</param>
public sealed record CatalogProblem(CatalogProblemKind Kind, string? Subject, int Position, int? Line);

/// <summary>The user action a save carries out, so a refusal can name it ("Please add Ember Hollow again", UI-SPEC §9).</summary>
public enum CatalogEditKind
{
    /// <summary>One game added through the Add Game dialog.</summary>
    AddGame,

    /// <summary>Several games added at once from a scan.</summary>
    AddGames,

    /// <summary>A game's save folder changed.</summary>
    ChangeSaveFolder,

    /// <summary>A game removed from the list.</summary>
    RemoveGame,

    /// <summary>The backup folder changed.</summary>
    ChangeBackupFolder,
}

/// <summary>
/// An echo of the act a save performs. It never changes what is written; it only travels back on a
/// refusal so the App can ask the user to repeat that act after the reload (D-02).
/// </summary>
/// <param name="Kind">What the user did.</param>
/// <param name="GameName">The display name of the game involved, or null when the act names none.</param>
/// <param name="Count">How many games the act involved; 1 for a single-game act, 0 when none.</param>
public sealed record CatalogEdit(CatalogEditKind Kind, string? GameName, int Count);
