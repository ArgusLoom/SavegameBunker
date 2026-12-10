using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public Task<RestoreOutcome> RestoreAsync(
        string catalogPath,
        string gameId,
        string archivePath,
        Func<PromptInfo, bool> confirm,
        IProgress<int>? progress = null,
        CancellationToken ct = default) =>
        Pending.Op<Task<RestoreOutcome>>(Slice.Restore, nameof(RestoreAsync));
}
