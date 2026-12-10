using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Restore;

/// <summary>What the user asked to restore.</summary>
/// <param name="Game">The game whose saves are replaced.</param>
/// <param name="Archive">The archive to restore from.</param>
/// <remarks>
/// <c>RestorePlan</c> (the journal: ids, staging and aside names, safety archive) arrives in phase 5
/// as an extension of this request; phase 5 adds no second request shape.
/// </remarks>
public sealed record RestoreRequest(GameId Game, ArchiveName Archive);

/// <summary>What the confirmation question is about; the UI words it.</summary>
/// <param name="Game">The game whose saves would be replaced.</param>
/// <param name="Archive">The archive that would be restored.</param>
public sealed record RestorePrompt(GameId Game, ArchiveName Archive);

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
    /// (RST-12).
    /// </summary>
    public static RestoreOutcome Restored(BackupArchiveRef? safetyCopy, string? leftoverPath) =>
        new RestoreRestored(safetyCopy, leftoverPath);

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

    /// <summary>The restore failed for the reason <paramref name="error"/> names.</summary>
    public static RestoreOutcome Failed(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new RestoreFailed(error);
    }

    /// <summary>The caller cancelled the operation.</summary>
    public static RestoreOutcome Cancelled() => new RestoreCancelled();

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
    internal RestoreRestored(BackupArchiveRef? safetyCopy, string? leftoverPath)
    {
        SafetyCopy = safetyCopy;
        LeftoverPath = leftoverPath;
    }

    /// <summary>The archive that protected the previous saves; null when there was nothing to protect.</summary>
    public BackupArchiveRef? SafetyCopy { get; }

    /// <summary>The folder left behind when cleanup after the swap failed; null when cleanup finished.</summary>
    public string? LeftoverPath { get; }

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
    internal RestoreFailed(OperationError error) => Error = error;

    /// <summary>Why it failed.</summary>
    public OperationError Error { get; }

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
    internal RestoreCancelled()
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
    /// is fixed (CLAUDE.md, OD13, OD20): first the question, so a declined restore writes nothing;
    /// then <see cref="IBackupEngine.EnsureBackupAsync"/> with
    /// <see cref="EnsureBackupOptions.ForRestoreSafetyCopy"/>; then <see cref="RestoreGate"/>, which
    /// stops the restore unless the current saves are protected or absent; then extract to a
    /// sibling folder, move the old folder aside, move the new one in. Restore never deletes an
    /// archive. Recovery from an interrupted restore is added in phase 5. Never throws across the
    /// boundary; every failure and a cancellation come back as a case of the outcome.
    /// </summary>
    /// <param name="request">What to restore. Phase 5 extends this request with the restore plan (the journal); it adds no second shape.</param>
    /// <param name="confirm">
    /// The confirmation question. The operation queue's body supplies a delegate that routes through
    /// <see cref="Operations.OperationContext.AwaitConfirmationAsync{T}"/>, so the UI sees the queue's
    /// awaiting-confirmation phase while the prompt is open and the queue stays the one source of UI
    /// state. It returns true to go on and false to decline.
    /// </param>
    /// <param name="progress">Receives progress reports, or null.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken);
}
