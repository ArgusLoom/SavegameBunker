using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog) =>
        Pending.Op<ScanOutcome>(Slice.Scan, nameof(Scan));

    public IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGameData> table) =>
        Pending.Op<IReadOnlySet<string>>(Slice.Scan, nameof(SharedTemplates));
}
