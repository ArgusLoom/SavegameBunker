using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Operations;

/// <summary>
/// What an operation does, so the UI can word its progress and the queue can tell the background
/// sweep from a user's operation (ARCHITECTURE 7.1).
/// </summary>
public enum OperationKind
{
    /// <summary>The background status check of every game; the one kind a user operation pre-empts.</summary>
    StatusSweep,

    /// <summary>A scan for installed games.</summary>
    Scan,

    /// <summary>A backup of one game.</summary>
    Backup,

    /// <summary>A restore of one game.</summary>
    Restore,

    /// <summary>A backup of several games, run as one operation.</summary>
    BulkBackup,

    /// <summary>A restore of several games, run as one operation.</summary>
    BulkRestore,

    /// <summary>Completing or rolling back a restore a previous run left unfinished.</summary>
    Recovery,

    /// <summary>A change to the catalog file.</summary>
    CatalogWrite,
}

/// <summary>Where the running operation stands, as far as the UI has to tell.</summary>
public enum QueuePhase
{
    /// <summary>Nothing runs; every command may start.</summary>
    Idle,

    /// <summary>An operation runs.</summary>
    Running,

    /// <summary>The operation waits for the user's answer to a confirmation (OD13).</summary>
    AwaitingConfirmation,

    /// <summary>
    /// The operation is past the point where it can be cancelled and finishes safely; a cancel request
    /// is recorded but does not stop it.
    /// </summary>
    Finishing,
}

/// <summary>
/// An immutable snapshot of the queue: the one source of UI state during an operation (E1).
/// </summary>
/// <param name="Version">
/// Starts at 0 for the initial idle state and grows by one with every state change, so a consumer that
/// receives states out of order can still tell the newest.
/// </param>
/// <param name="Id">The running operation, or null while idle.</param>
/// <param name="Kind">The running operation's kind, or null while idle.</param>
/// <param name="Phase">The phase.</param>
/// <param name="CurrentGame">The game a bulk operation works on right now, or null.</param>
/// <param name="CancelRequested">True once the user asked to cancel the running operation.</param>
/// <param name="StartedAtUtc">When the running operation started, from the queue's <see cref="TimeProvider"/>; null while idle.</param>
public sealed record OperationState(
    long Version,
    OperationId? Id,
    OperationKind? Kind,
    QueuePhase Phase,
    GameId? CurrentGame,
    bool CancelRequested,
    DateTimeOffset? StartedAtUtc);

/// <summary>An operation to run: its kind and its body.</summary>
/// <param name="Kind">What the operation is.</param>
/// <param name="Body">
/// The work. It reports through the <see cref="OperationContext"/>, honours the token and never has to
/// catch its own exceptions: one that escapes reaches <see cref="IOperationObserver.OperationFaulted"/>.
/// </param>
public sealed record OperationRequest(OperationKind Kind, Func<OperationContext, CancellationToken, Task> Body);

/// <summary>The answer to <see cref="OperationQueue.TryStart"/>: started, or refused because the queue is busy.</summary>
public sealed class StartResult
{
    private StartResult(OperationId? id) => Id = id;

    /// <summary>The id of the operation that was started, or null when the queue was busy.</summary>
    public OperationId? Id { get; }

    /// <summary>True when the operation was accepted.</summary>
    public bool IsStarted => Id is not null;

    /// <summary>The operation was accepted under <paramref name="id"/>.</summary>
    public static StartResult Started(OperationId id) => new(id);

    /// <summary>The operation was refused: another operation holds the single slot.</summary>
    public static StartResult Busy() => new(null);
}

/// <summary>
/// Receives what the queue does. Calls come from any thread, one at a time, in strictly increasing
/// <see cref="OperationState.Version"/> order, and never while the queue holds its lock, so an
/// observer may read <see cref="OperationQueue.Current"/> or call back into the queue.
/// </summary>
/// <remarks>
/// A call back into the queue from inside the observer is not delivered immediately: the state change
/// it causes reaches the observer after the running callback returns. A UI marshaller that keeps posting
/// order therefore never shows an older state over a newer one (T-02-35). An exception an observer
/// throws is swallowed by the queue, because no caller could handle it; an observer should not throw.
/// </remarks>
public interface IOperationObserver
{
    /// <summary>The queue's state changed.</summary>
    void StateChanged(OperationState state);

    /// <summary>
    /// A game of operation <paramref name="id"/> finished with <paramref name="outcome"/>. Arrives in the
    /// order the body reported it, interleaved with the state changes in the order they happened.
    /// </summary>
    void GameCompleted(OperationId id, GameId game, GameOutcome outcome);

    /// <summary>
    /// The body of operation <paramref name="id"/> threw <paramref name="exception"/>. The state change
    /// back to idle follows.
    /// </summary>
    void OperationFaulted(OperationId id, Exception exception);
}

/// <summary>
/// What an operation body uses to tell the queue how it is doing: the current game, a pending
/// confirmation, the point of no return and each finished game.
/// </summary>
/// <remarks>The queue creates one per started operation; its members are no-ops once that operation has ended.</remarks>
public sealed class OperationContext
{
    internal OperationContext(OperationId id) => Id = id;

    /// <summary>The id of the operation this context belongs to.</summary>
    public OperationId Id { get; }
}
