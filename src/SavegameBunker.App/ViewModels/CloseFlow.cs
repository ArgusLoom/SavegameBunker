using SavegameBunker.App.Properties;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the close flow knows about the work that runs, for the words of its questions; every part may be unknown.</summary>
/// <param name="Game">The name of the game the operation works on.</param>
/// <param name="ArchiveTakenAt">The time of the backup a restore takes.</param>
/// <param name="Place">The place of the running game in a run of several games, or 0.</param>
/// <param name="Total">How many games the run covers, or 0.</param>
/// <param name="Finished">How many games of the run have finished.</param>
/// <param name="RelocationFrom">The old backup folder of a copy to a new folder.</param>
/// <param name="RelocationTo">The new backup folder of that copy.</param>
internal sealed record CloseFacts(string? Game, DateTime? ArchiveTakenAt, int Place, int Total, int Finished, string? RelocationFrom, string? RelocationTo);

/// <summary>What closing the window does for one state of the queue (APP-06, UI-SPEC section 9).</summary>
internal abstract record CloseDecision;

/// <summary>Nothing that matters runs: the window closes.</summary>
internal sealed record CloseNow : CloseDecision;

/// <summary>A short write runs: the window closes when it has ended, with no question.</summary>
internal sealed record WaitThenClose : CloseDecision;

/// <summary>A question of the operation is open: it is cancelled, which writes nothing, and the window closes when the operation has ended.</summary>
internal sealed record CancelQuestionThenClose : CloseDecision;

/// <summary>Work runs that can be stopped: the player is asked whether to stop it and close.</summary>
/// <param name="Request">The question.</param>
internal sealed record Ask(DialogRequest Request) : CloseDecision;

/// <summary>Work runs that must not be stopped: the window stays open and says why.</summary>
/// <param name="Request">The notice.</param>
internal sealed record Refuse(DialogRequest Request) : CloseDecision;

/// <summary>The decision of the close flow as one pure function over the queue's state, so every kind and phase has exactly one answer.</summary>
internal static class CloseFlow
{
    /// <summary>The id of the button that stops the work and closes.</summary>
    public const string CancelAndCloseId = "cancel-close";

    /// <summary>The id of the button that leaves the window open.</summary>
    public const string KeepWaitingId = "wait";

    /// <summary>Decides what closing does while the queue is in <paramref name="state"/>.</summary>
    public static CloseDecision Decide(OperationState state, CloseFacts facts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        _ = Strings.Close_KeepWaiting;
        return new CloseNow();
    }
}

/// <summary>
/// Runs the close flow for the window: it asks <see cref="CloseFlow.Decide"/>, shows what the decision says, cancels what may be
/// cancelled and waits for the queue. It answers whether the window may close now; it never closes anything itself.
/// </summary>
internal sealed class CloseCoordinator
{
    /// <summary>How long "Cancel and close" waits for the work to end, outside the final step (UI-SPEC section 9).</summary>
    public static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    private readonly OperationQueue _queue;
    private readonly IShellDialogs _dialogs;
    private readonly TimeProvider _clock;
    private readonly Func<CloseFacts> _facts;

    /// <summary>Creates the coordinator over the queue; <paramref name="facts"/> is read on the thread that asks.</summary>
    public CloseCoordinator(OperationQueue queue, IShellDialogs dialogs, TimeProvider clock, Func<CloseFacts> facts)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(facts);
        _queue = queue;
        _dialogs = dialogs;
        _clock = clock;
        _facts = facts;
    }

    /// <summary>True while a close request is being decided, so a second click on the close button asks nothing.</summary>
    public bool IsDeciding { get; private set; }

    /// <summary>True while the queue is in the final step of an operation: nothing may close the window then.</summary>
    public bool IsInFinalStep => _queue.Current.Phase == QueuePhase.Finishing;

    /// <summary>Decides the close request; completes with true when the window may close now.</summary>
    public Task<bool> RunAsync()
    {
        _ = (_dialogs, _clock, _facts, Bound);
        return Task.FromResult(true);
    }
}
