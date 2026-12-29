using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Restore;

/// <summary>What the user asked to restore.</summary>
/// <param name="Catalog">
/// The caller's loaded catalog, exactly as <see cref="EnsureBackupRequest"/> carries it: the engine passes this same load to
/// <see cref="IBackupEngine.EnsureBackupAsync"/> for the safety copy and never opens the catalog itself.
/// </param>
/// <param name="Game">The game whose saves are replaced.</param>
/// <param name="Archive">The archive to restore from, as the listing returned it, so a hand-renamed <c>.zip</c> is restorable (BAK-11).</param>
/// <param name="Operation">The operation the call belongs to.</param>
/// <remarks>
/// The journal is a separate record, <see cref="RestorePlan"/>, which the engine writes itself; this request has no second
/// shape for it. The engine uses only <see cref="StoredArchive.FullPath"/> of <paramref name="Archive"/> and re-derives the
/// kind, the time and the manifest from the disk, so a caller cannot pass a record that lies about the file.
/// </remarks>
public sealed record RestoreRequest(CatalogLoad Catalog, GameId Game, StoredArchive Archive, OperationId Operation);

/// <summary>What the confirmation question is about; the UI words it and Core words nothing (CONT-04).</summary>
/// <param name="Game">The game whose saves would be replaced.</param>
/// <param name="Archive">The archive that would be restored, as the listing reads it from disk, never the caller's record.</param>
/// <param name="SaveFolder">The cataloged save folder, the expansion the user knows.</param>
/// <param name="Target">The folder the swap acts on; it differs from <paramref name="SaveFolder"/> only for a link.</param>
/// <param name="LiveNewestWriteUtc">
/// The newest last-write time of any file in the live save folder, which feeds the "restoring undoes everything you played
/// since" warning; null when no save file exists.
/// </param>
/// <param name="ArchiveIsComplete">
/// What the archive's manifest says, which a renamed file cannot change: false when files were skipped as it was written, so
/// the restored folder will lack them. When no manifest speaks for it (a legacy archive, or one that could not be read at the
/// question), false when its name says "partial" and otherwise null.
/// </param>
/// <param name="ArchiveHasStaleManifest">
/// The archive carries a list of files that does not match its files. The engine ignores that list, so the files cannot be
/// checked against it, and the user must be told before saying yes. A v1 backup of saves restored from a v2 archive is one
/// way such an archive comes about.
/// </param>
public sealed record RestorePrompt(
    GameId Game,
    StoredArchive Archive,
    string SaveFolder,
    string Target,
    DateTime? LiveNewestWriteUtc,
    bool? ArchiveIsComplete,
    bool ArchiveHasStaleManifest = false);

/// <summary>
/// The result of a restore: a closed union of five cases built only through the static factories,
/// read through <see cref="Match{T}"/> (see <see cref="EnsureBackupResult"/> for why Match replaces a switch).
/// </summary>
public abstract class RestoreOutcome : GameOutcome
{
    private protected RestoreOutcome()
    {
    }

    /// <summary>
    /// The saves were replaced. <paramref name="safetyCopy"/> names the archive that protected the
    /// previous saves, or is null when there was nothing to protect. <paramref name="leftoverPath"/>
    /// is the folder that could not be cleaned up after the swap, or null when cleanup finished
    /// (RST-12). <paramref name="foundLeftovers"/> lists the sibling leftovers of this save folder that still
    /// exist after the restore (RST-10). <paramref name="safetyCopyOverRestoreLimits"/> carries the limits of the restore when
    /// the safety copy is over one of them, so no restore of this app can bring it back. <paramref name="archiveIsComplete"/>
    /// is what <see cref="RestoreRestored.ArchiveIsComplete"/> says.
    /// </summary>
    public static RestoreOutcome Restored(
        BackupArchiveRef? safetyCopy,
        string? leftoverPath,
        IReadOnlyList<LeftoverFolder> foundLeftovers,
        RestoreLimits? safetyCopyOverRestoreLimits = null,
        bool? archiveIsComplete = null)
    {
        ArgumentNullException.ThrowIfNull(foundLeftovers);
        return new RestoreRestored(safetyCopy, leftoverPath, foundLeftovers)
        {
            SafetyCopyOverRestoreLimits = safetyCopyOverRestoreLimits,
            ArchiveIsComplete = archiveIsComplete,
        };
    }

    /// <summary>The user declined the question; nothing was written.</summary>
    public static RestoreOutcome Declined() => new RestoreDeclined();

    /// <summary>
    /// The safety copy did not allow the restore to continue (<see cref="RestoreGate"/> refused it),
    /// so the saves were left as they were.
    /// </summary>
    public static RestoreOutcome Stopped(EnsureBackupResult safetyCopyResult)
    {
        ArgumentNullException.ThrowIfNull(safetyCopyResult);
        return new RestoreStopped(safetyCopyResult);
    }

    /// <summary>The restore failed for the reason <paramref name="error"/> names, and no journal is left to recover from.</summary>
    public static RestoreOutcome Failed(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new RestoreFailed(error, recoveryPending: false);
    }

    /// <summary>
    /// The restore failed after it changed a folder, so its journal is still on disk and the startup recovery acts on it
    /// (RST-06, RST-07). The caller shows <paramref name="error"/> and the next start offers the recovery.
    /// </summary>
    public static RestoreOutcome FailedPendingRecovery(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new RestoreFailed(error, recoveryPending: true);
    }

    /// <summary>
    /// The caller cancelled the operation. <paramref name="recoveryPending"/> is true when the cleanup of the cancelled
    /// attempt failed, so its journal is still on disk and refuses the next restore of this folder until recovery ran.
    /// </summary>
    public static RestoreOutcome Cancelled(bool recoveryPending = false) => new RestoreCancelled(recoveryPending);

    /// <summary>Calls the function that belongs to this outcome's case and returns its value.</summary>
    public abstract T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled);
}

/// <summary>The saves were replaced by the archive's content.</summary>
public sealed class RestoreRestored : RestoreOutcome
{
    internal RestoreRestored(BackupArchiveRef? safetyCopy, string? leftoverPath, IReadOnlyList<LeftoverFolder> foundLeftovers)
    {
        SafetyCopy = safetyCopy;
        LeftoverPath = leftoverPath;
        FoundLeftovers = foundLeftovers;
    }

    /// <summary>The archive that protected the previous saves; null when there was nothing to protect.</summary>
    public BackupArchiveRef? SafetyCopy { get; }

    /// <summary>
    /// The limits of the restore when <see cref="SafetyCopy"/> is over one of them (<see cref="EnsureBackupResult.OverRestoreLimits"/>),
    /// otherwise null. The old saves are then only in an archive that the app refuses and that has to be unzipped by hand.
    /// </summary>
    public RestoreLimits? SafetyCopyOverRestoreLimits { get; internal init; }

    /// <summary>
    /// The folder left beside the save folder when cleanup after the swap failed, or null when cleanup finished. A name with
    /// the trash marker is a cleanup that failed after the safety copy was proven to hold the folder; a name with the old
    /// marker may hold saves the safety copy lacks (05-04 step 17a). No text may call either safe to delete, and the same
    /// holds for a trash folder the startup report finds, because its safety copy may be gone by then.
    /// </summary>
    public string? LeftoverPath { get; }

    /// <summary>
    /// The sibling leftovers of this save folder that still exist after the restore. Report-only: the restore deletes none of
    /// them (RST-10).
    /// </summary>
    public IReadOnlyList<LeftoverFolder> FoundLeftovers { get; }

    /// <summary>
    /// False when the restored archive's manifest records skipped files, so the folder lacks them, or when an archive
    /// without a manifest of its own is named partial. Null for any other legacy archive. It repeats the question's answer and fills it in when the archive could only be
    /// read afterwards.
    /// </summary>
    public bool? ArchiveIsComplete { get; internal init; }

    // What the engine knows only outside the swap: how complete the restored archive is, and whether the safety copy is too large.
    internal RestoreRestored With(bool? complete, RestoreLimits? safetyCopyOver) =>
        new(SafetyCopy, LeftoverPath, FoundLeftovers) { ArchiveIsComplete = complete, SafetyCopyOverRestoreLimits = safetyCopyOver };

    /// <inheritdoc />
    public override T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(restored);
        return restored(this);
    }
}

/// <summary>The user declined the confirmation; nothing was written.</summary>
public sealed class RestoreDeclined : RestoreOutcome
{
    internal RestoreDeclined()
    {
    }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(declined);
        return declined(this);
    }
}

/// <summary>The safety copy was Partial, Failed or Cancelled, so the restore stopped before changing anything.</summary>
public sealed class RestoreStopped : RestoreOutcome
{
    internal RestoreStopped(EnsureBackupResult safetyCopyResult) => SafetyCopyResult = safetyCopyResult;

    /// <summary>The safety copy result that <see cref="RestoreGate"/> refused.</summary>
    public EnsureBackupResult SafetyCopyResult { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(stopped);
        return stopped(this);
    }
}

/// <summary>The restore failed.</summary>
public sealed class RestoreFailed : RestoreOutcome
{
    internal RestoreFailed(OperationError error, bool recoveryPending)
    {
        Error = error;
        RecoveryPending = recoveryPending;
    }

    /// <summary>Why it failed.</summary>
    public OperationError Error { get; }

    /// <summary>
    /// True when the failure left a journal on disk, so the startup recovery has work to do for this save folder; false when
    /// the restore failed before it changed anything or put everything back itself.
    /// </summary>
    public bool RecoveryPending { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(failed);
        return failed(this);
    }
}

/// <summary>The caller cancelled the restore.</summary>
public sealed class RestoreCancelled : RestoreOutcome
{
    internal RestoreCancelled(bool recoveryPending) => RecoveryPending = recoveryPending;

    /// <summary>
    /// True when a folder of the cancelled attempt could not be removed, so the journal stayed for the startup recovery.
    /// The live save folder was not touched.
    /// </summary>
    public bool RecoveryPending { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RestoreRestored, T> restored,
        Func<RestoreDeclined, T> declined,
        Func<RestoreStopped, T> stopped,
        Func<RestoreFailed, T> failed,
        Func<RestoreCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(cancelled);
        return cancelled(this);
    }
}

/// <summary>
/// The restore side of the engine the UI uses (ARCHITECTURE 9). It has exactly one member: restore
/// never deletes an archive (OD13), so there is no member that could.
/// </summary>
public interface IRestoreEngine
{
    /// <summary>
    /// Replaces the saves of <paramref name="request"/>'s game with the archive's content. The order
    /// is fixed (CLAUDE.md "Restore order", OD13, OD20): first the question, so a declined restore writes nothing;
    /// then <see cref="IBackupEngine.EnsureBackupAsync"/> with
    /// <see cref="EnsureBackupOptions.ForRestoreSafetyCopy"/>; then <see cref="RestoreGate"/>, which
    /// stops the restore unless the current saves are protected or absent; then the journal is written (RST-06),
    /// the archive is extracted to a sibling folder, the old folder is moved aside, the new one is moved in, and the old
    /// folder is renamed to a trash name (D-01) and deleted. Restore never deletes an archive. Never throws across
    /// the boundary; every failure and a cancellation come back as a case of the outcome.
    /// </summary>
    /// <param name="request">What to restore.</param>
    /// <param name="confirm">
    /// The confirmation question. The operation queue's body supplies a delegate that routes through
    /// <see cref="Operations.OperationContext.AwaitConfirmationAsync{T}"/>, so the UI sees the queue's
    /// awaiting-confirmation phase while the prompt is open and the queue stays the one source of UI
    /// state. It returns true to go on and false to decline.
    /// </param>
    /// <param name="onSwapBegin">
    /// Called once, right before the move-aside, so the queue can call
    /// <see cref="Operations.OperationContext.EnterFinishing"/> (RST-13). From that call on the engine ignores
    /// <paramref name="cancellationToken"/>: a cancel can no longer stop the swap half way. Null when the caller has nothing to do.
    /// </param>
    /// <param name="progress">Receives progress reports, or null.</param>
    /// <param name="cancellationToken">Cancels the operation until <paramref name="onSwapBegin"/> has been called.</param>
    Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken);
}
