using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// The result of one recovery action: a closed union of four cases built only through the static factories,
/// read through <see cref="Match{T}"/> (the same shape as <see cref="RestoreOutcome"/>).
/// </summary>
/// <remarks>
/// <see cref="StateChanged"/> means the disk is not the disk the caller assessed, so nothing was changed and the
/// journal stays for the next look. <see cref="Completed"/> may still name a folder that could not be removed
/// (RST-10, RST-12). A <see cref="Failed"/> action kept the journal, so the next start decides again.
/// </remarks>
public abstract class RecoveryOutcome : GameOutcome
{
    private protected RecoveryOutcome()
    {
    }

    /// <summary>
    /// The action finished. <paramref name="leftoverPath"/> is the folder that stayed behind, or null when nothing did.
    /// </summary>
    public static RecoveryOutcome Completed(string? leftoverPath) => new RecoveryCompleted(leftoverPath);

    /// <summary>The folders or the safety archive changed since the assessment; nothing was written.</summary>
    public static RecoveryOutcome StateChanged() => new RecoveryStateChanged();

    /// <summary>The action failed for the reason <paramref name="error"/> names, and the journal is still on disk.</summary>
    public static RecoveryOutcome Failed(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new RecoveryFailed(error);
    }

    /// <summary>The caller cancelled before the first folder move; nothing was written after that point.</summary>
    public static RecoveryOutcome Cancelled() => new RecoveryCancelled();

    /// <summary>Calls the function that belongs to this outcome's case and returns its value.</summary>
    public abstract T Match<T>(
        Func<RecoveryCompleted, T> completed,
        Func<RecoveryStateChanged, T> stateChanged,
        Func<RecoveryFailed, T> failed,
        Func<RecoveryCancelled, T> cancelled);
}

/// <summary>The recovery action finished.</summary>
public sealed class RecoveryCompleted : RecoveryOutcome
{
    internal RecoveryCompleted(string? leftoverPath) => LeftoverPath = leftoverPath;

    /// <summary>The folder left under its marker name, or null when cleanup finished.</summary>
    public string? LeftoverPath { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RecoveryCompleted, T> completed,
        Func<RecoveryStateChanged, T> stateChanged,
        Func<RecoveryFailed, T> failed,
        Func<RecoveryCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(completed);
        return completed(this);
    }
}

/// <summary>The disk changed since the assessment, so the action wrote nothing.</summary>
public sealed class RecoveryStateChanged : RecoveryOutcome
{
    internal RecoveryStateChanged()
    {
    }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RecoveryCompleted, T> completed,
        Func<RecoveryStateChanged, T> stateChanged,
        Func<RecoveryFailed, T> failed,
        Func<RecoveryCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(stateChanged);
        return stateChanged(this);
    }
}

/// <summary>The recovery action failed and the journal is still on disk.</summary>
public sealed class RecoveryFailed : RecoveryOutcome
{
    internal RecoveryFailed(OperationError error) => Error = error;

    /// <summary>Why it failed.</summary>
    public OperationError Error { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RecoveryCompleted, T> completed,
        Func<RecoveryStateChanged, T> stateChanged,
        Func<RecoveryFailed, T> failed,
        Func<RecoveryCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(failed);
        return failed(this);
    }
}

/// <summary>The caller cancelled the recovery action.</summary>
public sealed class RecoveryCancelled : RecoveryOutcome
{
    internal RecoveryCancelled()
    {
    }

    /// <inheritdoc />
    public override T Match<T>(
        Func<RecoveryCompleted, T> completed,
        Func<RecoveryStateChanged, T> stateChanged,
        Func<RecoveryFailed, T> failed,
        Func<RecoveryCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(cancelled);
        return cancelled(this);
    }
}
