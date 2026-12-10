using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Layout;

/// <summary>
/// The overlap rule (CAT-03, OD1): the backup root, every archive folder <c>&lt;root&gt;/&lt;id&gt;</c> and
/// a game's save folder must not be equal to, inside, or contain one another. Every side is compared on
/// its resolved path, so a junction, a <c>subst</c> drive or a mapped share cannot hide an overlap; a
/// path that does not resolve in time or at all gives Unknown, never Disjoint (CAT-04).
/// </summary>
/// <remarks>
/// Another game's archive folder counts (MILESTONE-CONTEXT F1): it can be a link to anywhere. Two save
/// folders that overlap each other are not an overlap; that is the user's layout, and backing them up
/// copies nothing into itself. Same volume is fine: only the folders are compared.
/// </remarks>
public sealed class LayoutChecker
{
    /// <summary>
    /// How long one path may take to resolve before its verdict is Unknown. Spike 02 measured local and
    /// loopback resolves at 15 ms or less and a dead share at 21 s, so the default of 3 s stands.
    /// </summary>
    public static readonly TimeSpan ResolveTimeLimit = TimeSpan.FromSeconds(3);

    private readonly BoundedCanonicalizer _canonicalizer;

    internal LayoutChecker(BoundedCanonicalizer canonicalizer) => _canonicalizer = canonicalizer;

    /// <summary>
    /// The verdict for every game in <paramref name="games"/>. With no backup root there is nothing a save
    /// folder can overlap, so every game is Disjoint. A load reports these verdicts and never fails or
    /// drops a game on an Overlap or an Unknown (CAT-04).
    /// </summary>
    /// <param name="backupRoot">The expanded backup root, or null when none is configured or it did not expand.</param>
    /// <param name="games">Every game of the catalog; each one's archive folder is part of the backup side.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    public Task<IReadOnlyList<GameLayout>> CheckAsync(string? backupRoot, IReadOnlyList<LayoutGame> games, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        return CheckSomeAsync(backupRoot, games, games, cancellationToken);
    }

    /// <summary>
    /// The check Phases 4 and 5 run right before a backup or a restore swap (CAT-03). Ok carries the
    /// resolved save folder; an Overlap fails with <see cref="ErrorCode.LayoutSaveFolderContainsBackup"/>
    /// or <see cref="ErrorCode.LayoutSaveFolderInsideBackup"/>, and an Unknown with
    /// <see cref="ErrorCode.LayoutUnknown"/>, because an action never runs on a layout it could not check.
    /// </summary>
    /// <param name="backupRoot">The expanded backup root.</param>
    /// <param name="games">Every game of the catalog, so every archive folder is checked.</param>
    /// <param name="gameId">The game the action is for; it must be in <paramref name="games"/>.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    public async Task<Result<string>> RequireDisjointAsync(
        string backupRoot,
        IReadOnlyList<LayoutGame> games,
        GameId gameId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupRoot);
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(gameId);
        var game = games.FirstOrDefault(g => g.Id == gameId)
            ?? throw new ArgumentException("The game is not in the list, so its archive folder would go unchecked.", nameof(gameId));

        var cache = new Dictionary<string, string?>(StringComparer.Ordinal);
        var backupSide = await ResolveBackupSideAsync(backupRoot, games, cache, cancellationToken).ConfigureAwait(false);
        var (verdict, canonicalSave) = await CheckOneAsync(game, backupSide, cache, cancellationToken).ConfigureAwait(false);
        return verdict.Match(
            _ => Result.Ok(canonicalSave!),
            overlap => Result.Fail<string>(OperationError.Of(
                overlap.Relation == OverlapRelation.SaveFolderContainsBackup
                    ? ErrorCode.LayoutSaveFolderContainsBackup
                    : ErrorCode.LayoutSaveFolderInsideBackup,
                overlap.BackupFolder)),
            unknown => Result.Fail<string>(OperationError.Of(ErrorCode.LayoutUnknown, unknown.Path)));
    }

    /// <summary>
    /// The verdicts for <paramref name="toCheck"/> only, with the archive folders of all of
    /// <paramref name="games"/> on the backup side. A save checks just the games it adds or changes.
    /// </summary>
    internal async Task<IReadOnlyList<GameLayout>> CheckSomeAsync(
        string? backupRoot,
        IReadOnlyList<LayoutGame> games,
        IReadOnlyList<LayoutGame> toCheck,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(backupRoot))
        {
            return [.. toCheck.Select(g => new GameLayout(g.Id, new LayoutDisjoint()))];
        }

        var cache = new Dictionary<string, string?>(StringComparer.Ordinal);
        var backupSide = await ResolveBackupSideAsync(backupRoot, games, cache, cancellationToken).ConfigureAwait(false);
        var layouts = new List<GameLayout>(toCheck.Count);
        foreach (var game in toCheck)
        {
            var (verdict, _) = await CheckOneAsync(game, backupSide, cache, cancellationToken).ConfigureAwait(false);
            layouts.Add(new GameLayout(game.Id, verdict));
        }

        return layouts;
    }

    /// <summary>The backup root first, then every archive folder, each with its resolved form (null when it did not resolve).</summary>
    private async Task<List<(string Input, string? Canonical)>> ResolveBackupSideAsync(
        string backupRoot,
        IReadOnlyList<LayoutGame> games,
        Dictionary<string, string?> cache,
        CancellationToken cancellationToken)
    {
        var side = new List<(string, string?)>(games.Count + 1)
        {
            (backupRoot, await ResolveAsync(backupRoot, cache, cancellationToken).ConfigureAwait(false)),
        };
        foreach (var game in games)
        {
            var archiveFolder = Path.Combine(backupRoot, game.Id.Value);
            side.Add((archiveFolder, await ResolveAsync(archiveFolder, cache, cancellationToken).ConfigureAwait(false)));
        }

        return side;
    }

    private async Task<(LayoutVerdict Verdict, string? CanonicalSave)> CheckOneAsync(
        LayoutGame game,
        List<(string Input, string? Canonical)> backupSide,
        Dictionary<string, string?> cache,
        CancellationToken cancellationToken)
    {
        if (game.SaveFolder is null)
        {
            return (new LayoutUnknown(game.Id.Value), null);
        }

        var save = await ResolveAsync(game.SaveFolder, cache, cancellationToken).ConfigureAwait(false);
        if (save is null)
        {
            return (new LayoutUnknown(game.SaveFolder), null);
        }

        string? unresolved = null;
        foreach (var (input, canonical) in backupSide)
        {
            if (canonical is null)
            {
                unresolved ??= input;
                continue;
            }

            if (WindowsPathComparer.IsSameOrInside(canonical, save))
            {
                return (new LayoutOverlap(OverlapRelation.SaveFolderContainsBackup, game.SaveFolder, input), save);
            }

            if (WindowsPathComparer.IsSameOrInside(save, canonical))
            {
                return (new LayoutOverlap(OverlapRelation.SaveFolderInsideBackup, game.SaveFolder, input), save);
            }
        }

        return unresolved is null ? (new LayoutDisjoint(), save) : (new LayoutUnknown(unresolved), save);
    }

    /// <summary>Resolves once per check: the same path is not resolved twice, and a relative or unusable one is Unknown.</summary>
    private async Task<string?> ResolveAsync(string path, Dictionary<string, string?> cache, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(path, out var known))
        {
            return known;
        }

        string? canonical = null;
        if (Path.IsPathFullyQualified(path))
        {
            canonical = await _canonicalizer.CanonicalizeAsync(path, cancellationToken).ConfigureAwait(false);
        }

        cache[path] = canonical;
        return canonical;
    }
}
