using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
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
        if (state.Kind is not { } kind || state.Phase == QueuePhase.Idle || kind is OperationKind.StatusSweep or OperationKind.Scan)
        {
            return new CloseNow();
        }

        // A question that waits for the player writes nothing, so it is cancelled and the window closes with no question of its own (PA-23).
        if (state.Phase == QueuePhase.AwaitingConfirmation)
        {
            return new CancelQuestionThenClose();
        }

        if (kind == OperationKind.Recovery)
        {
            return new Refuse(Notice(Strings.Close_Recovery_Body));
        }

        // Past this point a stop could leave a folder half-written: no cancel is offered and the window stays.
        if (state.Phase == QueuePhase.Finishing)
        {
            return new Refuse(Notice(facts.Game is { } game ? Format(Strings.Close_Final_Body, game) : Strings.Close_Final_BodyNoGame));
        }

        // A short atomic write is waited for, and so is work that was asked to stop already: the second click asks nothing.
        return kind is OperationKind.CatalogWrite or OperationKind.Delete || state.CancelRequested ? new WaitThenClose() : new Ask(Question(kind, facts));
    }

    private static DialogRequest Notice(string body) =>
        new(Strings.Close_Final_Title, DialogSeverity.Info, [body], [new DialogButton(KeepWaitingId, Strings.Close_KeepWaiting, IsDefault: true, IsDismiss: true)]);

    private static DialogRequest Question(OperationKind kind, CloseFacts facts)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        string game = facts.Game ?? string.Empty;
        string date = facts.ArchiveTakenAt is { } at ? RelativeTimeFormat.Absolute(at, culture) : string.Empty;
        (string title, string body) = kind switch
        {
            OperationKind.Restore => (Strings.Close_Restore_Title, Format(Strings.Close_Restore_Body, game, date)),
            OperationKind.BulkRestore => (Strings.Close_Restore_Title, Format(Strings.Close_BulkRestore_Body, game, facts.Place, facts.Total, date)),
            OperationKind.BulkBackup => (Strings.Close_Backup_Title, Format(BulkBackupBody(facts.Finished), game, facts.Place, facts.Total)),
            OperationKind.Relocation => (
                Strings.Close_Relocation_Title,
                facts.RelocationFrom is { } from && facts.RelocationTo is { } to
                    ? Format(Strings.Close_Relocation_Body, to, from)
                    : Strings.Close_Relocation_BodyNoFolders),
            _ => (Strings.Close_Backup_Title, Format(Strings.Close_Backup_Body, game)),
        };
        return new DialogRequest(
            title,
            DialogSeverity.Warning,
            [body],
            [
                new DialogButton(CancelAndCloseId, Strings.Close_CancelAndClose),
                new DialogButton(KeepWaitingId, Strings.Close_KeepWaiting, IsDefault: true, IsDismiss: true),
            ]);
    }

    // The games that finished are kept, in the singular or the plural; with none finished the sentence says nothing about them.
    private static string BulkBackupBody(int finished) => finished switch
    {
        <= 0 => Strings.Close_BulkBackup_Body,
        1 => Strings.Close_BulkBackup_Body_One,
        _ => Strings.Close_BulkBackup_Body_Many,
    };

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}

/// <summary>
/// Runs the close flow for the window: it asks <see cref="CloseFlow.Decide"/>, shows what the decision says, cancels what may be
/// cancelled and waits for that work to end. It answers whether the window may close now; it never closes anything itself.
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

    /// <summary>True while the wait for the work to end has begun and its bound is running; for a test that drives a fake clock.</summary>
    public bool IsWaiting { get; private set; }

    /// <summary>True while the queue is in the final step of an operation: nothing may close the window then.</summary>
    public bool IsInFinalStep => _queue.Current.Phase == QueuePhase.Finishing;

    /// <summary>
    /// Decides the close request; completes with true when the window may close now. Called from the UI thread. A call while another
    /// is being decided answers false at once and shows nothing.
    /// </summary>
    public async Task<bool> RunAsync()
    {
        if (IsDeciding)
        {
            return false;
        }

        IsDeciding = true;
        try
        {
            bool answered = false;
            while (true)
            {
                switch (CloseFlow.Decide(_queue.Current, _facts()))
                {
                    case CloseNow:
                        return true;
                    case WaitThenClose:
                        return await WaitAsync().ConfigureAwait(true);
                    case CancelQuestionThenClose:
                        _queue.CancelCurrent();
                        return await WaitAsync().ConfigureAwait(true);
                    case Refuse when answered:
                        // The final step began while the question was open. The player said close: wait for the end of that step, without a
                        // limit, and stop what would come after it in a run of several games.
                        _queue.CancelCurrent();
                        return await WaitAsync().ConfigureAwait(true);
                    case Refuse refuse:
                        _ = await _dialogs.ShowAsync(refuse.Request).ConfigureAwait(true);
                        return false;
                    case Ask ask when answered:
                        _ = ask;
                        _queue.CancelCurrent();
                        return await WaitAsync().ConfigureAwait(true);
                    case Ask ask:
                        if (await _dialogs.ShowAsync(ask.Request).ConfigureAwait(true) != CloseFlow.CancelAndCloseId)
                        {
                            return false;
                        }

                        // The work may have ended, or reached its final step, while the question was open: decide again.
                        answered = true;
                        break;
                    default:
                        return false;
                }
            }
        }
        finally
        {
            IsDeciding = false;
            IsWaiting = false;
        }
    }

    // Waits for the work to end, not for a background check that starts again after it: that one never holds the window. After the bound the phase is read again: in the final step the wait goes on without limit, because
    // ending the process there could leave the folder half-written; anywhere else the work is abandoned to the process exit.
    private async Task<bool> WaitAsync()
    {
        while (true)
        {
            Task waiting = _queue.UserWorkEnded.WaitAsync(Bound, _clock);
            IsWaiting = true;
            try
            {
                await waiting.ConfigureAwait(true);
                return true;
            }
            catch (TimeoutException)
            {
                if (!IsInFinalStep)
                {
                    return true;
                }
            }
        }
    }
}
