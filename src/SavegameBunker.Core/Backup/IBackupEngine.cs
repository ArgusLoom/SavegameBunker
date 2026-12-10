using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The backup side of the engine the UI uses (ARCHITECTURE 9). Phase 2 declares the one member whose
/// shape is already fixed; listing, verifying, relocating and deleting archives are added, with their
/// implementations, in phases 4, 7 and 8.
/// </summary>
public interface IBackupEngine
{
    /// <summary>
    /// The one function behind the Backup button and the restore safety copy (ARCHITECTURE 5.2):
    /// make sure the current save folder of <paramref name="game"/> is on the backup volume, by
    /// reusing a matching archive or writing a verified new one. Never throws across the boundary;
    /// every failure and a cancellation come back as a case of the result.
    /// </summary>
    /// <param name="game">The game to protect.</param>
    /// <param name="options">Whether a matching archive may be reused and a partial one written; use one of the named presets.</param>
    /// <param name="progress">Receives progress reports, or null.</param>
    /// <param name="cancellationToken">Cancels the operation; the result is then <c>Cancelled</c> and no archive is published.</param>
    Task<EnsureBackupResult> EnsureBackupAsync(
        GameId game,
        EnsureBackupOptions options,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken);
}
