using System.Security.Cryptography;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>What <see cref="Hasher.FillAsync"/> found.</summary>
/// <param name="Filled">The snapshot with its hashes, or null when a hash differed or a file could not be read.</param>
/// <param name="Mismatch">True when a file's hash differed from the expected one.</param>
/// <param name="Unreadable">The files that could not be opened or read, with the reason.</param>
internal sealed record HashResult(Snapshot? Filled, bool Mismatch, IReadOnlyList<UnreadablePath> Unreadable);

/// <summary>
/// Fills the SHA-256 of a snapshot's files, the second reader every action shares after the walk
/// (ARCHITECTURE 5.1 item 3). Hashing is a separate step so a status sweep never reads content.
/// </summary>
/// <remarks>
/// Every file is read through <see cref="IFileOperations.OpenSharedReadAsync"/>, which shares with a
/// game that still holds the file. An open that fails is recorded with its classified reason and is
/// never retried: a live save tree that stays locked would otherwise cost MaxAttempts times 200 ms per
/// file, and a lock that clears is a matter for the next run, not this one (RESEARCH F13; only archive
/// opens retry, in 04-04). Opening an online-only OneDrive file downloads it; that is accepted (OD18).
/// </remarks>
internal sealed class Hasher(IFileOperations files)
{
    private const int BufferSize = 81920;

    private readonly IFileOperations _files = files;

    /// <summary>
    /// Hashes the files of <paramref name="snapshot"/> and returns it filled.
    /// </summary>
    /// <param name="snapshot">The walk to fill.</param>
    /// <param name="only">The relative paths to hash, compared with <see cref="WindowsPathComparer"/>; null hashes every file. The others keep the hash they have.</param>
    /// <param name="expected">Relative path to the hash a file must have; the fill stops at the first file that differs. Null checks nothing.</param>
    /// <param name="bytes">Receives the cumulative number of bytes read across all files.</param>
    /// <param name="ct">Cancels the fill; an open stream is closed first.</param>
    public async Task<HashResult> FillAsync(
        Snapshot snapshot,
        IReadOnlyCollection<string>? only,
        IReadOnlyDictionary<string, string>? expected,
        IProgress<long>? bytes,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        HashSet<string>? wanted = only is null ? null : new(only, WindowsPathComparer.Instance);
        Dictionary<string, string>? expectedHashes = expected is null ? null : new(expected, WindowsPathComparer.Instance);
        List<FileEntry> filled = new(snapshot.Files.Count);
        List<UnreadablePath> unreadable = [];
        long total = 0;

        foreach (FileEntry file in snapshot.Files)
        {
            ct.ThrowIfCancellationRequested();
            if (wanted is not null && !wanted.Contains(file.RelativePath))
            {
                filled.Add(file);
                continue;
            }

            string hash;
            try
            {
                (hash, total) = await HashOneAsync(snapshot.Root, file.RelativePath, total, bytes, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unreadable.Add(new UnreadablePath(file.RelativePath, UnreadableClassifier.Classify(ex)));
                filled.Add(file);
                continue;
            }

            if (expectedHashes is not null
                && expectedHashes.TryGetValue(file.RelativePath, out string? wantedHash)
                && !string.Equals(wantedHash, hash, StringComparison.Ordinal))
            {
                return new HashResult(null, true, unreadable);
            }

            filled.Add(file with { Sha256Hex = hash });
        }

        if (unreadable.Count > 0)
        {
            return new HashResult(null, false, unreadable);
        }

        Snapshot result = Snapshot.Create(snapshot.Root, snapshot.Presence, filled, snapshot.EmptyDirectories, snapshot.Unreadable);
        return new HashResult(result, false, unreadable);
    }

    private async Task<(string Hash, long Total)> HashOneAsync(string root, string relativePath, long total, IProgress<long>? bytes, CancellationToken ct)
    {
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Stream stream = await _files.OpenSharedReadAsync(path, ct).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[BufferSize];
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                total += read;
                bytes?.Report(total);
            }

            return (Convert.ToHexStringLower(hash.GetHashAndReset()), total);
        }
    }
}
