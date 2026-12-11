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

    /// <summary>
    /// Lists through the Core store. A catalog, game or backup root that cannot be used is reported as not
    /// readable, as v1 does: nothing was looked at.
    /// </summary>
    public async Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId)
    {
        var load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null
            || CoreDomain.GameId.Create(gameId) is not { } id
            || !load.Data.Games.Any(game => game.Id == gameId)
            || _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path) is not { IsSuccess: true } root)
        {
            return new ArchiveListing(false, []);
        }

        var listing = _engine.Archives.List(root.Value, id);
        return new ArchiveListing(
            listing.Readable,
            [.. listing.Archives.Select(archive => new ArchiveInfo(archive.FullPath, archive.TakenAt, archive.SizeBytes, NameKindOf(archive)))]);
    }

    public async Task<DeleteOutcome> DeleteArchiveAsync(string archivePath) =>
        new((await _engine.Archives.DeleteAsync(archivePath, CancellationToken.None)).IsSuccess ? OutcomeKind.Deleted : OutcomeKind.Failed);

    /// <summary>The catalog is read synchronously because the interface member is; the test host has no synchronization context to deadlock on.</summary>
    public bool IsBackupRootReachable(string catalogPath)
    {
        var load = OpenCatalogAsync(catalogPath).GetAwaiter().GetResult();
        return load.Fatal is null
            && _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path) is { IsSuccess: true } root
            && _engine.Archives.IsRootReachable(root.Value);
    }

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

    // A safety copy wins over partial, as restore treats it as the safety copy first.
    private static ArchiveNameKind NameKindOf(CoreBackup.StoredArchive archive) =>
        archive.IsLegacySafetyCopy ? ArchiveNameKind.PreRestore
        : archive.Kind == CoreDomain.ArchiveKind.Partial ? ArchiveNameKind.Partial
        : ArchiveNameKind.Plain;

    // Not named LoadAsync: the Catalog partial already has a public LoadAsync with a different result type.
    private async Task<CoreCatalog.CatalogLoad> OpenCatalogAsync(string catalogPath) =>
        (await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None)).Current;
}
