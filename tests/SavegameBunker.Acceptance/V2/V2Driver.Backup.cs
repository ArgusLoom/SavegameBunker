using SavegameBunker.Acceptance.Driver;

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

    public Task<long> ComputeSaveDataSizeAsync(string catalogPath, string gameId) =>
        Pending.Op<Task<long>>(Slice.Backup, nameof(ComputeSaveDataSizeAsync));

    public long? TryGetAvailableFreeSpace(string path) =>
        Pending.Op<long?>(Slice.Backup, nameof(TryGetAvailableFreeSpace));
}
