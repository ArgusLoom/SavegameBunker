using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    /// <summary>
    /// Maps the neutral table and catalog to Core types and runs the scan. The driver member is synchronous
    /// and the test host has no SynchronizationContext, so waiting on the task here cannot deadlock.
    /// </summary>
    public ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog)
    {
        ScanResult result = _engine.Scanner
            .ScanAsync(
                [.. table.Select(ToKnownGame)],
                [.. catalog.Select(game => new CatalogGame(game.Id, game.DisplayName, game.SaveDirTemplate))],
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        return new ScanOutcome(
            [.. result.Hits.Select(hit => new ScanHitData(hit.GameId, hit.ResolvedPath, hit.FileCount, hit.TotalBytes))],
            result.SkippedSharedIds,
            result.SkippedAlreadyKnown);
    }

    public IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGameData> table) =>
        KnownGamesScanner.SharedTemplates([.. table.Select(ToKnownGame)]);

    private static KnownGame ToKnownGame(KnownGameData data) => new()
    {
        Id = data.Id,
        DisplayName = data.DisplayName,
        Aliases = [.. data.Aliases],
        SaveDirTemplate = data.SaveDirTemplate,
    };
}
