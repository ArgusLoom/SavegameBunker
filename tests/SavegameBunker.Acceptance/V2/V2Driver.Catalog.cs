using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public Task<CatalogLoadResult> LoadAsync(string catalogPath) =>
        Pending.Op<Task<CatalogLoadResult>>(Slice.Catalog, nameof(LoadAsync));

    public Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp) =>
        Pending.Op<Task<CatalogSaveOutcome>>(Slice.Catalog, nameof(SaveAsync));

    public string DefaultCatalogPath => Pending.Op<string>(Slice.Catalog, nameof(DefaultCatalogPath));

    public string ResolveCatalogPath(IReadOnlyList<string> args) =>
        Pending.Op<string>(Slice.Catalog, nameof(ResolveCatalogPath));

    public BackupRootResolution ResolveBackupRoot(CatalogLoadResult load) =>
        Pending.Op<BackupRootResolution>(Slice.Catalog, nameof(ResolveBackupRoot));
}
