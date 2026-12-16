using System.Diagnostics.CodeAnalysis;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The public face of the save-folder readers: where a game's folders are, what a walk of the save
/// folder sees, and how much data it holds. Built once inside <see cref="EngineServices.Create"/>.
/// </summary>
/// <remarks>
/// Everything here only reads. Asking about a folder never creates it, and no layout check runs: the
/// size shown in the UI must not depend on whether a backup folder is configured (BHV-BACKUP-107).
/// </remarks>
public sealed class SaveFolders
{
    private readonly PathResolver _paths;
    private readonly CatalogService _catalogs;

    internal SaveFolders(PathResolver paths, CatalogService catalogs)
    {
        _paths = paths;
        _catalogs = catalogs;
    }

    /// <summary>
    /// Walks <paramref name="root"/> on a pool thread, because a listing over a slow or cloud-backed
    /// folder must not block the caller. A missing folder is a Missing snapshot, not an error.
    /// </summary>
    /// <param name="root">The folder to walk.</param>
    /// <param name="ct">Cancels the walk at the next directory.</param>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "A public service member, kept on the instance so every caller reaches the engine through EngineServices.SaveFolders like every other service.")]
    public Task<WalkResult> WalkAsync(string root, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(root);
        return Task.Run(() => SnapshotWalker.Walk(root, ct), ct);
    }

    /// <summary>
    /// The total length of the files a backup of <paramref name="game"/> would archive, which is what a
    /// progress bar counts against. 0 when the save folder template does not expand or the folder is
    /// missing (BHV-BACKUP-107 and 108); a link the archive walk steps over is not counted (BHV-BACKUP-109).
    /// </summary>
    /// <param name="catalog">The loaded catalog.</param>
    /// <param name="game">The game; one that is not in the catalog counts 0.</param>
    /// <param name="ct">Cancels the walk.</param>
    public async Task<long> ComputeSaveDataSizeAsync(CatalogLoad catalog, GameId game, CancellationToken ct)
    {
        var resolved = GameResolution.Resolve(catalog, game, _paths, _catalogs);
        if (!resolved.IsSuccess)
        {
            return 0;
        }

        var walk = await WalkAsync(resolved.Value!.SaveFolder, ct).ConfigureAwait(false);
        return walk.Snapshot.Files.Sum(file => file.Length);
    }
}
