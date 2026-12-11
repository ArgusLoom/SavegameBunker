using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// Everything an action needs to know about one game's folders, resolved once so backup, status,
/// restore and the size display cannot disagree about where a game lives.
/// </summary>
/// <param name="Game">The catalog entry.</param>
/// <param name="SaveFolder">The expanded save folder; always absolute.</param>
/// <param name="BackupRoot">The expanded backup root, or null when none is configured or it does not expand.</param>
/// <param name="ArchiveFolder">The game's folder under the backup root, or null when there is no backup root.</param>
/// <param name="LayoutGames">Every valid game of the catalog with its expanded save folder, for the overlap check (CAT-03).</param>
internal sealed record ResolvedGame(
    CatalogGame Game,
    string SaveFolder,
    string? BackupRoot,
    string? ArchiveFolder,
    IReadOnlyList<LayoutGame> LayoutGames);

/// <summary>
/// Turns a loaded catalog and a game id into the folders an action works on. The save folder expands
/// with no base directory, as <c>CatalogSession</c> expands it for the overlap verdicts, and the backup
/// root resolves next to the catalog file (SPEC "Backup destination"), so a layout check and an action
/// can never look at different paths.
/// </summary>
internal static class GameResolution
{
    /// <summary>
    /// Resolves <paramref name="game"/> in <paramref name="catalog"/>. A save folder that does not
    /// expand fails with the path error that says why; a backup root that is unset or does not expand
    /// is not a failure here, because status and the size display need no backup root. A game that is not
    /// in the catalog (a stale row after a reload) fails with <see cref="ErrorCode.GameNotInCatalog"/>
    /// instead of throwing, because the engines behind the UI's commands must never throw across their
    /// boundary; <see cref="LayoutChecker"/> keeps its own throw for the same case.
    /// </summary>
    public static Result<ResolvedGame> Resolve(CatalogLoad catalog, GameId game, PathResolver paths, CatalogService catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(catalogs);

        CatalogGame? entry = null;
        List<LayoutGame> layoutGames = new(catalog.Data.Games.Count);
        foreach (CatalogGame candidate in catalog.Data.Games)
        {
            // A game whose id is not a folder name has no archive folder to compare; the load drops it anyway.
            if (GameId.Create(candidate.Id) is not { } id)
            {
                continue;
            }

            Result<string> expanded = paths.Resolve(candidate.SaveDirTemplate, null);
            layoutGames.Add(new LayoutGame(id, expanded.IsSuccess ? expanded.Value : null));
            if (id == game)
            {
                entry = candidate;
            }
        }

        if (entry is null)
        {
            return Result.Fail<ResolvedGame>(OperationError.Of(ErrorCode.GameNotInCatalog, game.Value));
        }

        Result<string> saveFolder = paths.Resolve(entry.SaveDirTemplate, null);
        if (!saveFolder.IsSuccess)
        {
            return Result.Fail<ResolvedGame>(saveFolder.Error!);
        }

        Result<string> backupRoot = catalogs.ResolveBackupRoot(catalog.Data.BackupRootTemplate, catalog.Path);
        string? root = backupRoot.IsSuccess ? backupRoot.Value : null;
        string? archiveFolder = root is null ? null : Path.Combine(root, game.Value);
        return Result.Ok(new ResolvedGame(entry, saveFolder.Value!, root, archiveFolder, layoutGames));
    }
}
