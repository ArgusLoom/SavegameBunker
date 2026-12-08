using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

// Scan slice. Every member below is replaced by plan 01-11; no contract calls them before then.
public sealed partial class V1Driver
{
    public ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog) =>
        throw new NotImplementedException("V1Driver.Scan is implemented by plan 01-11.");

    public IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGameData> table) =>
        throw new NotImplementedException("V1Driver.SharedTemplates is implemented by plan 01-11.");
}
