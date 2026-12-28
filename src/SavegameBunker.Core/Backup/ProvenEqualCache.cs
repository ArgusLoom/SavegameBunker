using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// What was proven, by content, to be the same as a stored archive (BAK-10, OD24): the
/// save folder of a game, as it looked when the engine hashed every file of it, equals that archive.
/// Status asks it before it reads anything, so a game whose files were only touched (a new last write time, the
/// same bytes) is not hashed again and again.
/// </summary>
/// <remarks>
/// A proof is remembered only when the engine reused an archive although a file time differs: every live file was hashed and equal to the
/// manifest, and the archive's payload was read back (BAK-06). A new archive, a failure, a cancel and
/// "nothing to protect" never enter it, so a hit always means "equal by content", never "looked equal".
/// The key is the game, the archive (its path, size and moment, so a replaced file is another key) and the live
/// set as the walk saw it: for every file its path, length and last write time, and every empty folder. Paths are
/// normalised the way <see cref="WindowsPathComparer"/> compares them, so a case-only respelling of
/// the same files still hits; an NFC/NFD respelling is another name and a miss. Anything that differs in the live set, even by one tick, is a miss, and a miss costs
/// one re-check.
/// <para>
/// The proofs outlive the session (owner decision 2026-12-24, which changes OD24): a game whose files a sync client only
/// touched would otherwise read "Changed" at every start, although Back up has nothing to write. The file holds one line per
/// game and archive, two SHA-256 values and no path or name, and at most <see cref="MaxProofs"/> of them. It is a memory and
/// not a record: a file that is missing, damaged or cannot be written costs one re-check and is never reported.
/// </para>
/// </remarks>
public sealed class ProvenEqualCache
{
    /// <summary>How many proofs are kept; the oldest go first. One game needs one, so this is far more than a games list holds.</summary>
    internal const int MaxProofs = 1000;

    // Two SHA-256 values in hex and the space between them.
    private const int LineLength = 129;

    private readonly IFileOperations _files;
    private readonly string _path;
    private readonly Lock _lock = new();

    // Oldest first; null until the file was read.
    private List<(string Archive, string Live)>? _proofs;

    internal ProvenEqualCache(IFileOperations files, string path)
    {
        _files = files;
        _path = path;
    }

    /// <summary>How many proofs are held; the tests read it to show that only a reuse remembers.</summary>
    internal int Count
    {
        get
        {
            lock (_lock)
            {
                return Proofs().Count;
            }
        }
    }

    /// <summary>
    /// Remembers that <paramref name="live"/> was proven equal to <paramref name="archive"/> by content. A later proof for the
    /// same archive replaces it. A file that cannot be written leaves the proof to this session.
    /// </summary>
    internal async Task RememberAsync(GameId game, StoredArchive archive, Snapshot live)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(live);
        string key = ArchiveKey(game, archive);
        string proof = LiveKey(live);
        string content;
        lock (_lock)
        {
            List<(string Archive, string Live)> proofs = Proofs();
            proofs.RemoveAll(known => known.Archive == key);
            proofs.Add((key, proof));
            proofs.RemoveRange(0, Math.Max(0, proofs.Count - MaxProofs));
            content = string.Concat(proofs.Select(known => $"{known.Archive} {known.Live}\n"));
        }

        // Backups run one at a time (the queue has one slot), so two writes never meet.
        await WriteAsync(Encoding.ASCII.GetBytes(content)).ConfigureAwait(false);
    }

    /// <summary>True when exactly this live set was proven equal to this archive earlier.</summary>
    /// <param name="game">The game the archive belongs to.</param>
    /// <param name="archive">The archive from the listing.</param>
    /// <param name="live">A walk of the save folder; its hashes are not read.</param>
    public bool IsProvenEqual(GameId game, StoredArchive archive, Snapshot live)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(live);
        string key = ArchiveKey(game, archive);
        string? remembered;
        lock (_lock)
        {
            remembered = Proofs().Find(known => known.Archive == key).Live;
        }

        return remembered is not null && remembered == LiveKey(live);
    }

    // Under the lock. A line that is not two hashes is left out: it can match nothing.
    private List<(string Archive, string Live)> Proofs()
    {
        if (_proofs is null)
        {
            _proofs = [];
            try
            {
                foreach (string line in File.Exists(_path) ? File.ReadLines(_path).Take(MaxProofs) : [])
                {
                    if (line.Length == LineLength && line[LineLength / 2] == ' ')
                    {
                        _proofs.Add((line[..(LineLength / 2)], line[(LineLength / 2 + 1)..]));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nothing remembered: every game is checked once again.
            }
        }

        return _proofs;
    }

    private async Task WriteAsync(byte[] content)
    {
        string temp = CatalogService.TempPathFor(_path);
        try
        {
            await _files.CreateDirectoryAsync(Path.GetDirectoryName(_path)!, CancellationToken.None).ConfigureAwait(false);
            await _files.WriteDurableAsync(temp, content, CancellationToken.None).ConfigureAwait(false);
            if (File.Exists(_path))
            {
                await _files.ReplaceFileAsync(temp, _path, CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                await _files.PublishNewAsync(temp, _path, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                await _files.DeleteFileAsync(temp, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
            {
                // A leftover hidden temp is harmless.
            }
        }
    }

    private static string ArchiveKey(GameId game, StoredArchive archive) =>
        Hash(string.Create(CultureInfo.InvariantCulture, $"{game.Value.ToUpperInvariant()}|{archive.FullPath}|{archive.SizeBytes}|{archive.Instant.UtcTicks}"));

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
        return Hash(string.Join('\n', lines));
    }

    // UTF-16 as it is in memory: UTF-8 would turn two names with different broken surrogates into one.
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.Unicode.GetBytes(text)));
}
