using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>One leftover folder beside a cataloged save folder (RST-10).</summary>
/// <param name="Game">The game the save folder belongs to.</param>
/// <param name="DisplayName">The name the catalog shows for that game.</param>
/// <param name="Folder">The sibling, and which marker it carries.</param>
public sealed record GameLeftover(GameId Game, string DisplayName, LeftoverFolder Folder);

/// <summary>
/// The startup report of leftover restore folders beside cataloged save folders (RST-10). It creates, moves and deletes
/// nothing. Recovery does not use it: recovery must not depend on the catalog, and this report must.
/// </summary>
/// <remarks>
/// A sibling a valid journal already names is left out, because recovery owns it. v1 moved a link itself, so a leftover
/// can sit beside the cataloged path rather than beside the resolved target; both places are looked at, and a folder
/// found from both is reported once.
/// </remarks>
public sealed class LeftoverScanner
{
    private readonly CatalogService _catalogs;
    private readonly PathResolver _paths;
    private readonly BoundedCanonicalizer _canonicalizer;
    private readonly JournalStore _journals;

    internal LeftoverScanner(CatalogService catalogs, PathResolver paths, BoundedCanonicalizer canonicalizer, JournalStore journals)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(canonicalizer);
        ArgumentNullException.ThrowIfNull(journals);
        _catalogs = catalogs;
        _paths = paths;
        _canonicalizer = canonicalizer;
        _journals = journals;
    }

    /// <summary>
    /// The leftover siblings of every cataloged save folder that no valid or conflicting journal names. A game whose save folder does
    /// not resolve is skipped; the rest are still reported.
    /// </summary>
    public async Task<IReadOnlyList<GameLeftover>> FindAsync(CatalogLoad catalog, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        List<GameLeftover> found = [];
        if (await OwnedByJournalsAsync(ct).ConfigureAwait(false) is not { } owned)
        {
            return found;
        }

        foreach (CatalogGame game in catalog.Data.Games)
        {
            ct.ThrowIfCancellationRequested();
            if (GameId.Create(game.Id) is not { } id)
            {
                continue;
            }

            Result<ResolvedGame> resolved = GameResolution.Resolve(catalog, id, _paths, _catalogs);
            if (!resolved.IsSuccess)
            {
                continue;
            }

            // A null is a path that did not resolve, including one that ran out of time. The overlap check is not used:
            // it throws when the backup root is null, and a v1 leftover can exist without one.
            string? target = await _canonicalizer.CanonicalizeAsync(resolved.Value!.SaveFolder, ct).ConfigureAwait(false);
            if (target is null)
            {
                continue;
            }

            HashSet<string> seen = new(WindowsPathComparer.Instance);
            Add(found, seen, owned, id, game.DisplayName, LeftoverFinder.FindSiblings(target, string.Empty));
            // A trailing separator would make the save folder its own parent and hide the siblings beside it.
            string cataloged = Path.TrimEndingDirectorySeparator(resolved.Value.SaveFolder);
            if (!WindowsPathComparer.Instance.Equals(cataloged, target))
            {
                Add(found, seen, owned, id, game.DisplayName, LeftoverFinder.FindSiblings(cataloged, string.Empty));
            }
        }

        return found;
    }

    // Null when the journals cannot be listed or one cannot be read: no folder can then be called a leftover, because recovery may own it.
    private async Task<HashSet<string>?> OwnedByJournalsAsync(CancellationToken ct)
    {
        JournalListing listing = await _journals.ListAsync(ct).ConfigureAwait(false);
        if (!listing.Readable || listing.Entries.Any(entry => entry.Unreadable))
        {
            return null;
        }

        HashSet<string> owned = new(WindowsPathComparer.Instance);

        foreach (JournalEntry entry in listing.Entries)
        {
            if (entry.Condition is JournalCondition.Valid or JournalCondition.Conflicting && entry.Plan is { } plan)
            {
                owned.Add(plan.Staging);
                owned.Add(plan.Old);
                owned.Add(plan.Trash);
            }
        }

        return owned;
    }

    private static void Add(
        List<GameLeftover> found,
        HashSet<string> seen,
        HashSet<string> owned,
        GameId game,
        string displayName,
        IReadOnlyList<LeftoverFolder> siblings)
    {
        foreach (LeftoverFolder folder in siblings)
        {
            if (owned.Contains(folder.Path) || !seen.Add(folder.Path))
            {
                continue;
            }

            found.Add(new GameLeftover(game, displayName, folder));
        }
    }
}
