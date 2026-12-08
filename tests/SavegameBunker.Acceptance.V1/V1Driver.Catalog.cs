using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

// Catalog slice. Every member below is replaced by plan 01-09; no contract calls them before then.
public sealed partial class V1Driver
{
    public Task<CatalogLoadResult> LoadAsync(string catalogPath) =>
        throw new NotImplementedException("V1Driver.LoadAsync is implemented by plan 01-09.");

    public Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp) =>
        throw new NotImplementedException("V1Driver.SaveAsync is implemented by plan 01-09.");

    public string ResolveCatalogPath(IReadOnlyList<string> args) =>
        throw new NotImplementedException("V1Driver.ResolveCatalogPath is implemented by plan 01-09.");

    public BackupRootResolution ResolveBackupRoot(CatalogLoadResult load) =>
        throw new NotImplementedException("V1Driver.ResolveBackupRoot is implemented by plan 01-09.");
}
