using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Backup;

/// <summary>What relocating one game's archives did.</summary>
/// <param name="Game">The game.</param>
/// <param name="Copied">How many archives were copied, verified and published at the new folder.</param>
/// <param name="AlreadyPresent">How many archives the new folder already held with identical bytes.</param>
/// <param name="Problems">What went wrong per archive or for the game's folder; the rest of the game still ran.</param>
public sealed record GameRelocation(GameId Game, int Copied, int AlreadyPresent, IReadOnlyList<OperationError> Problems);

/// <summary>What a relocation did, one entry per requested game in the order requested.</summary>
/// <param name="Games">The per-game outcomes.</param>
public sealed record RelocationReport(IReadOnlyList<GameRelocation> Games);

/// <summary>
/// Copies archives from one backup folder to another (BAK-15). Phase 7's "change backup folder" calls it.
/// </summary>
public sealed class ArchiveRelocator
{
    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly ArchiveStore _store;
    private readonly ArchiveVerifier _verifier;

    internal ArchiveRelocator(IFileOperations files, TimeProvider clock, ArchiveStore store, ArchiveVerifier verifier)
    {
        _files = files;
        _clock = clock;
        _store = store;
        _verifier = verifier;
    }

    /// <summary>Not implemented yet.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "RED stub; the GREEN step uses the instance.")]
    public Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken ct) =>
        Task.FromResult(Result.Ok(new RelocationReport([])));
}
