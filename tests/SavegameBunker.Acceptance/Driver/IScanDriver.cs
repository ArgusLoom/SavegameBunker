namespace SavegameBunker.Acceptance.Driver;

/// <summary>One entry of the known-games table the scan looks for.</summary>
/// <param name="Id">The game's identifier.</param>
/// <param name="DisplayName">The name shown to the user.</param>
/// <param name="Aliases">Other names the same game goes by.</param>
/// <param name="SaveDirTemplate">Where the game keeps its saves, as a path template.</param>
public sealed record KnownGameData(
    string Id,
    string DisplayName,
    IReadOnlyList<string> Aliases,
    string SaveDirTemplate);

/// <summary>One game the scan found saves for.</summary>
/// <param name="GameId">The known game's identifier.</param>
/// <param name="ResolvedPath">The save folder the template expanded to.</param>
/// <param name="FileCount">How many files it holds.</param>
/// <param name="TotalBytes">Their combined size.</param>
public sealed record ScanHitData(string GameId, string ResolvedPath, int FileCount, long TotalBytes);

/// <summary>What a scan found and what it deliberately did not offer.</summary>
/// <param name="Hits">Games with saves on this machine that are not yet in the catalog.</param>
/// <param name="SkippedSharedIds">Games left out because their save folder is shared with another game.</param>
/// <param name="SkippedAlreadyKnown">How many matches were left out because the catalog already holds them.</param>
public sealed record ScanOutcome(
    IReadOnlyList<ScanHitData> Hits,
    IReadOnlyList<string> SkippedSharedIds,
    int SkippedAlreadyKnown);

/// <summary>The Find-games scan behaviours of the engine as user-visible outcomes.</summary>
public interface IScanDriver
{
    /// <summary>Looks for saves of the table's games, leaving out those the catalog already has.</summary>
    ScanOutcome Scan(IReadOnlyList<KnownGameData> table, IReadOnlyList<GameData> catalog);

    /// <summary>The save folder templates that more than one table entry uses.</summary>
    IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGameData> table);
}
