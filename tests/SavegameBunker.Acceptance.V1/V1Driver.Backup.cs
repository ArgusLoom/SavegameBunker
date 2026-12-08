using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

// Backup slice. Every member below is replaced by plan 01-10; no contract calls them before then.
public sealed partial class V1Driver
{
    public Task<BackupOutcome> BackupAsync(
        string catalogPath,
        string gameId,
        BackupRequest request,
        IProgress<long>? progress = null,
        CancellationToken ct = default) =>
        throw new NotImplementedException("V1Driver.BackupAsync is implemented by plan 01-10.");

    public Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId) =>
        throw new NotImplementedException("V1Driver.ListArchivesAsync is implemented by plan 01-10.");

    public Task<DeleteOutcome> DeleteArchiveAsync(string archivePath) =>
        throw new NotImplementedException("V1Driver.DeleteArchiveAsync is implemented by plan 01-10.");

    public bool IsBackupRootReachable(string catalogPath) =>
        throw new NotImplementedException("V1Driver.IsBackupRootReachable is implemented by plan 01-10.");
}
