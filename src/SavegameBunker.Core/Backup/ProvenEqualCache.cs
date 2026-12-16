using System.Collections.Concurrent;
using System.Globalization;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// What this session has proven, by content, to be the same as a stored archive (BAK-10, OD24): the
/// save folder of a game, as it looked when the engine hashed every file of it, equals that archive.
/// Status asks it before it reads anything, so a game whose files were only touched (a new last write time, the
/// same bytes) is not hashed again and again.
/// </summary>
/// <remarks>
/// A proof is remembered only when the engine reused an archive: every live file was hashed and equal to the
/// manifest, and the archive's payload was read back (BAK-06). A new archive, a failure, a cancel and
/// "nothing to protect" never enter it, so a hit always means "equal by content", never "looked equal".
/// The key is the game, the archive (its path, size and moment, so a replaced file is another key) and the live
/// set as the walk saw it: for every file its path, length and last write time, and every empty folder. Paths are
/// normalised the way <see cref="WindowsPathComparer"/> compares them, so a case-only respelling of
/// the same files still hits; an NFC/NFD respelling is another name and a miss. Anything that differs in the live set, even by one tick, is a miss, and a miss costs
/// one re-check.
/// <para>
/// The memory lives for the session only and holds one proof per game and archive; the next launch checks once
/// again, which is accepted (OD24). It holds paths, lengths and times the user's own walk produced and nothing else.
/// </para>
/// </remarks>
public sealed class ProvenEqualCache
{
    private readonly ConcurrentDictionary<(GameId Game, string Archive), string> _proofs = new();

    internal ProvenEqualCache()
    {
    }

    /// <summary>How many proofs are held; the tests read it to show that only a reuse remembers.</summary>
    internal int Count => _proofs.Count;

    /// <summary>Remembers that <paramref name="live"/> was proven equal to <paramref name="archive"/> by content. A later proof for the same archive replaces it.</summary>
    internal void Remember(GameId game, StoredArchive archive, Snapshot live)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(live);
        _proofs[(game, ArchiveKey(archive))] = LiveKey(live);
    }

    /// <summary>True when exactly this live set was proven equal to this archive earlier in the session.</summary>
    /// <param name="game">The game the archive belongs to.</param>
    /// <param name="archive">The archive from the listing.</param>
    /// <param name="live">A walk of the save folder; its hashes are not read.</param>
    public bool IsProvenEqual(GameId game, StoredArchive archive, Snapshot live)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(live);
        return _proofs.TryGetValue((game, ArchiveKey(archive)), out string? remembered)
            && string.Equals(remembered, LiveKey(live), StringComparison.Ordinal);
    }

    private static string ArchiveKey(StoredArchive archive) =>
        string.Create(CultureInfo.InvariantCulture, $"{archive.FullPath}|{archive.SizeBytes}|{archive.Instant.UtcTicks}");

    // Ordinal-sorted lines, one per file and per empty folder; a name never holds NUL or a line feed on Windows.
    private static string LiveKey(Snapshot live)
    {
        List<string> lines =
        [
            .. live.Files.Select(file => string.Create(
                CultureInfo.InvariantCulture,
                $"f\0{WindowsPathComparer.Canonical(file.RelativePath)}\0{file.Length}\0{file.LastWriteUtc.Ticks}")),
            .. live.EmptyDirectories.Select(path => $"d\0{WindowsPathComparer.Canonical(path)}"),
        ];
        lines.Sort(StringComparer.Ordinal);
        return string.Join('\n', lines);
    }
}
