using System.Collections.Concurrent;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Backup;

/// <summary>Scaffolding for the RED commit; the real cache replaces it.</summary>
public sealed class ProvenEqualCache
{
    private readonly ConcurrentDictionary<GameId, string> _nothing = new();

    internal ProvenEqualCache()
    {
    }

    internal int Count => _nothing.Count;

    internal void Remember(GameId game, StoredArchive archive, Snapshot live) => _nothing.Clear();

    /// <summary>Scaffolding.</summary>
    public bool IsProvenEqual(GameId game, StoredArchive archive, Snapshot live) => _nothing.ContainsKey(game);
}
