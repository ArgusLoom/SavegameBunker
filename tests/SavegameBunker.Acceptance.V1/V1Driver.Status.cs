using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

// Status slice. Every member below is replaced by plan 01-15; no contract calls them before then.
public sealed partial class V1Driver
{
    public Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null) =>
        throw new NotImplementedException("V1Driver.GetStatusAsync is implemented by plan 01-15.");

    public bool NeedsBackup(ComparisonKind kind) =>
        throw new NotImplementedException("V1Driver.NeedsBackup is implemented by plan 01-15.");
}
