using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

// Scan slice: the known-games scan over v1's KnownGamesScanner.
public sealed partial class V1Driver
{
    /// <summary>
    /// Runs v1's scan over a table and a catalog the test built under its own temp root. v1's scanner
    /// reports no free-text outcome (a skipped game is an entry in a list or a count), so unlike the
    /// backup and restore slices this one needs no message rule table: every field of
    /// <see cref="ScanOutcome"/> is mapped straight from the matching field of v1's
    /// <see cref="ScanResult"/>. Hits keep v1's order (display name, as the Find Games window lists
    /// them), so a contract that cares about that order can assert it; the others compare as sets.
    /// </summary>
    public ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog)
    {
        var result = new KnownGamesScanner().Scan(
            table.Select(ToKnownGame).ToList(),
            catalog.Select(ToGame).ToList());

        return new ScanOutcome(
            result.Hits
                .Select(hit => new ScanHitData(hit.Game.Id, hit.ResolvedPath, hit.FileCount, hit.TotalBytes))
                .ToList(),
            result.SkippedShared.Select(entry => entry.Id).ToList(),
            result.SkippedAlreadyKnown);
    }

    /// <summary>The save folder templates held by more than one table entry, as v1 groups them.</summary>
    public IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGameData> table) =>
        KnownGamesScanner.SharedTemplates(table.Select(ToKnownGame).ToList());

    private static KnownGame ToKnownGame(KnownGameData data) => new()
    {
        Id = data.Id,
        DisplayName = data.DisplayName,
        Aliases = [.. data.Aliases],
        SaveDirTemplate = data.SaveDirTemplate,
    };

    private static Game ToGame(GameData data) => new()
    {
        Id = data.Id,
        DisplayName = data.DisplayName,
        SaveDirTemplate = data.SaveDirTemplate,
    };
}
