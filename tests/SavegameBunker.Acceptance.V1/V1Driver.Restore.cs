using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

// Restore slice. Every member below is replaced by plan 01-14; no contract calls them before then.
public sealed partial class V1Driver
{
    public Task<RestoreOutcome> RestoreAsync(
        string catalogPath,
        string gameId,
        string archivePath,
        Func<PromptInfo, bool> confirm,
        IProgress<int>? progress = null,
        CancellationToken ct = default) =>
        throw new NotImplementedException("V1Driver.RestoreAsync is implemented by plan 01-14.");
}
