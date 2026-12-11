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
    /// make sure the current save folder of the requested game is on the backup volume, by
    /// reusing a matching archive or writing a verified new one. Never throws across the boundary;
    /// every failure and a cancellation come back as a case of the result, a game that is not in the
    /// catalog as <see cref="Outcomes.ErrorCode.GameNotInCatalog"/>.
    /// </summary>
    /// <param name="request">
    /// The call: the catalog, the game, the options and the operation. It carries the whole catalog and not
    /// only the game because the backup root resolves next to the catalog file, and every game's archive
    /// folder enters the overlap check (CAT-03). The options are one of the named presets.
    /// </param>
    /// <param name="progress">Receives progress reports, or null.</param>
    /// <param name="cancellationToken">Cancels the operation; the result is then <c>Cancelled</c> and no archive is published.</param>
    Task<EnsureBackupResult> EnsureBackupAsync(
        EnsureBackupRequest request,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken);
}
