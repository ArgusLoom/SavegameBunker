using SavegameBunker.Acceptance.Driver;
using CoreBackup = SavegameBunker.Core.Backup;
using CoreCatalog = SavegameBunker.Core.Catalog;
using CoreDomain = SavegameBunker.Core.Domain;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public Task<BackupOutcome> BackupAsync(
        string catalogPath,
        string gameId,
        BackupRequest request,
        IProgress<long>? progress = null,
        CancellationToken ct = default) =>
        Pending.Op<Task<BackupOutcome>>(Slice.Backup, nameof(BackupAsync));

    public Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId) =>
        Pending.Op<Task<ArchiveListing>>(Slice.Backup, nameof(ListArchivesAsync));

    public Task<DeleteOutcome> DeleteArchiveAsync(string archivePath) =>
        Pending.Op<Task<DeleteOutcome>>(Slice.Backup, nameof(DeleteArchiveAsync));

    public bool IsBackupRootReachable(string catalogPath) =>
        Pending.Op<bool>(Slice.Backup, nameof(IsBackupRootReachable));

    /// <summary>The size a backup would archive; 0 for a catalog or game that cannot be used, as v1 answers.</summary>
    public async Task<long> ComputeSaveDataSizeAsync(string catalogPath, string gameId)
    {
        var load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null
            || CoreDomain.GameId.Create(gameId) is not { } id
            || !load.Data.Games.Any(game => game.Id == gameId))
        {
            return 0;
        }

        return await _engine.SaveFolders.ComputeSaveDataSizeAsync(load, id, CancellationToken.None);
    }

    public long? TryGetAvailableFreeSpace(string path) => CoreBackup.FreeSpace.TryGet(path);

    // Not named LoadAsync: the Catalog partial already has a public LoadAsync with a different result type.
    private async Task<CoreCatalog.CatalogLoad> OpenCatalogAsync(string catalogPath) =>
        (await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None)).Current;
}
