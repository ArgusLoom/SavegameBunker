using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Backup;

/// <summary>What <see cref="Hasher.FillAsync"/> found.</summary>
/// <param name="Filled">The snapshot with its hashes, or null when a hash differed or a file could not be read.</param>
/// <param name="Mismatch">True when a file's hash differed from the expected one.</param>
/// <param name="Unreadable">The files that could not be opened or read.</param>
internal sealed record HashResult(Snapshot? Filled, bool Mismatch, IReadOnlyList<UnreadablePath> Unreadable);

internal sealed class Hasher(IFileOperations files)
{
    private readonly IFileOperations _files = files;

    public Task<HashResult> FillAsync(
        Snapshot snapshot,
        IReadOnlyCollection<string>? only,
        IReadOnlyDictionary<string, string>? expected,
        IProgress<long>? bytes,
        CancellationToken ct) => Task.FromResult(new HashResult(null, _files is null, []));
}
