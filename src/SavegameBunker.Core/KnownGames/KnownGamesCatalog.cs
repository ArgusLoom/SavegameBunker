using System.Text.Json;

namespace SavegameBunker.Core.KnownGames;

/// <summary>
/// The bundled known-games table: a hand-curated list of popular titles mapping a display name and
/// its aliases to a <c>saveDirTemplate</c>, so the Add Game dialog can fill the save folder for a
/// user who does not know where their game keeps its saves (BHV-UI-038, BHV-SCAN-001).
/// </summary>
/// <remarks>
/// The table ships as an embedded resource, inside the assembly and not as a second file beside it,
/// so there is nothing next to the executable to edit and no filesystem access to fail. A missing or
/// unreadable resource degrades the dialog to plain browsing rather than surfacing an error the user
/// cannot act on. Copied from v1 (ARCH-07); the one API change is <see cref="FindExact"/>, which
/// returns the entry or null where v1 used an <c>out</c> parameter.
/// </remarks>
public static class KnownGamesCatalog
{
    private const string ResourceName = "SavegameBunker.Core.KnownGames.known-games.json";

    // Declared before Entries: static fields initialise in textual order and Load needs this one.
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly IReadOnlyList<KnownGame> Entries = Load();

    /// <summary>Every entry in the table, in file order.</summary>
    public static IReadOnlyList<KnownGame> All => Entries;

    /// <summary>
    /// Case-insensitive substring match of <paramref name="query"/> against every entry's display
    /// name and aliases, ordered by how early the match starts (earliest first) and then
    /// alphabetically by display name, capped at <paramref name="max"/> results. A blank query
    /// returns no suggestions: the popup has nothing to show until the user types something.
    /// </summary>
    public static IReadOnlyList<KnownGame> Find(string query, int max)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Rank(Entries, query, max);
    }

    /// <summary>
    /// The one entry whose display name or an alias equals <paramref name="query"/>
    /// (OrdinalIgnoreCase), or null. Ambiguous ties (two entries sharing the same alias) return null
    /// so the dialog does not guess; substring hits are not exact and stay in <see cref="Find"/>.
    /// </summary>
    public static KnownGame? FindExact(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        KnownGame? found = null;
        foreach (var entry in Entries)
        {
            if (!IsExactNameOrAlias(entry, trimmed))
            {
                continue;
            }

            if (found is not null)
            {
                return null;
            }

            found = entry;
        }

        return found;
    }

    /// <summary>Same ranking as <see cref="Find"/> over an explicit table, so the order can be asserted without pinning the bundled one.</summary>
    internal static IReadOnlyList<KnownGame> Rank(IReadOnlyList<KnownGame> table, string query, int max)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return [];
        }

        return table
            .Select(game => (Game: game, Index: EarliestMatch(game, trimmed)))
            .Where(x => x.Index >= 0)
            .OrderBy(x => x.Index)
            .ThenBy(x => x.Game.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(x => x.Game)
            .ToList();
    }

    /// <summary>
    /// Test seam: loads from an arbitrary stream rather than the assembly's own manifest resource,
    /// so the degrade-to-empty path can be exercised without reflecting over the real assembly.
    /// </summary>
    internal static IReadOnlyList<KnownGame> LoadFrom(Stream? stream)
    {
        if (stream is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<KnownGame>>(stream, ReadOptions) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            return [];
        }
    }

    private static int EarliestMatch(KnownGame game, string query)
    {
        var best = game.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase);

        foreach (var alias in game.Aliases)
        {
            var index = alias.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (index >= 0 && (best < 0 || index < best))
            {
                best = index;
            }
        }

        return best;
    }

    private static bool IsExactNameOrAlias(KnownGame game, string query)
    {
        if (string.Equals(game.DisplayName, query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var alias in game.Aliases)
        {
            if (string.Equals(alias, query, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<KnownGame> Load()
    {
        // A corrupt embedded resource must not crash the dialog: LoadFrom degrades it to empty.
        using var stream = typeof(KnownGamesCatalog).Assembly.GetManifestResourceStream(ResourceName);
        return LoadFrom(stream);
    }
}
