using System.Globalization;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>One game of a restore: the game, its name and the archive that goes back.</summary>
/// <param name="Id">The game.</param>
/// <param name="Name">The name the player gave it.</param>
/// <param name="Archive">The archive to restore, as the listing returned it.</param>
/// <param name="Place">The place of this game in a restore of several games, counted from 1; 1 for a restore of one game.</param>
/// <param name="Total">How many games the restore covers; 1 for a restore of one game.</param>
internal sealed record RestoreTarget(GameId Id, string Name, StoredArchive Archive, int Place = 1, int Total = 1);

/// <summary>
/// What a restore of several games covers and what it leaves out, decided once before it starts so the order cannot change under it.
/// </summary>
/// <param name="Targets">The games to restore, in list order, each with its newest restorable backup.</param>
/// <param name="NoBackup">The names of the selected games that have no backup a restore can take.</param>
/// <param name="Locked">The names of the selected games whose interrupted restore is still open.</param>
/// <param name="Unavailable">The names of the selected games whose Restore is off, or whose backups could not be read.</param>
internal sealed record BulkRestorePlan(
    IReadOnlyList<RestoreTarget> Targets,
    IReadOnlyList<string> NoBackup,
    IReadOnlyList<string> Locked,
    IReadOnlyList<string> Unavailable);

/// <summary>
/// Starts a restore as a queued operation. The question goes through the queue's own awaiting-confirmation phase, so the
/// window has one source of state; the engine asks before it writes anything (OD13). Like <see cref="BackupActions"/> it writes
/// no row: the outcome goes to the queue and the bridge shows it (APP-04).
/// </summary>
internal sealed class RestoreActions
{
    private readonly IShellEngine _engine;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;
    private readonly StatusSweep _sweep;
    private readonly TimeProvider _clock;
    private readonly IProgress<OperationProgress>? _progress;
    private readonly Action<RestoreTarget> _onBegin;
    private readonly Action<RestoreTarget, RestoreOutcome> _onResult;
    private readonly Action<RestoreTarget, RestoreOutcome>? _onBulkResult;

    /// <summary>
    /// Creates the actions. <paramref name="onBegin"/> and <paramref name="onResult"/> are called on the UI thread, the first when a game
    /// starts (so the bridge knows which archive the next outcome belongs to) and the second with that game's outcome.
    /// </summary>
    public RestoreActions(
        IShellEngine engine,
        IShellDialogs dialogs,
        IUiDispatcher ui,
        StatusSweep sweep,
        TimeProvider clock,
        IProgress<OperationProgress>? progress,
        Action<RestoreTarget> onBegin,
        Action<RestoreTarget, RestoreOutcome> onResult,
        Action<RestoreTarget, RestoreOutcome>? onBulkResult = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(onBegin);
        ArgumentNullException.ThrowIfNull(onResult);
        _engine = engine;
        _dialogs = dialogs;
        _ui = ui;
        _sweep = sweep;
        _clock = clock;
        _progress = progress;
        _onBegin = onBegin;
        _onResult = onResult;
        _onBulkResult = onBulkResult;
    }

    /// <summary>
    /// The newest archive a restore without a picker takes: neither partial nor a v1 <c>-pre-restore</c> copy (BHV-UI-011). A v2 safety
    /// copy is an ordinary backup and counts (OD15). <paramref name="newestFirst"/> is a listing, newest first.
    /// </summary>
    public static StoredArchive? NewestRestorable(IReadOnlyList<StoredArchive> newestFirst)
    {
        ArgumentNullException.ThrowIfNull(newestFirst);
        return newestFirst.FirstOrDefault(archive => archive.Kind != ArchiveKind.Partial && !archive.IsLegacySafetyCopy);
    }

    /// <summary>
    /// What the window says about a restore that ended: a snackbar, a dialog, or nothing (UI-SPEC section 9, table F). The words about a
    /// safety copy are used only when the outcome carries one, so the window never claims a backup that was not made.
    /// </summary>
    public static BackupPresentation Present(RestoreTarget target, RestoreOutcome outcome, CultureInfo culture, Action<string> showInFolder)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(showInFolder);
        return outcome.Match<BackupPresentation>(
            restored: restored => restored.SafetyCopy is { } safety
                ? new SnackbarPresentation(
                    Format(Strings.Restore_Result_Done, culture, target.Name, Date(target, culture))
                        + Incomplete(restored)
                        + (restored.SafetyCopyOverRestoreLimits is { } limits ? "\n" + TooLargeWarning.One(limits, culture) : string.Empty),
                    Strings.Result_ShowInFolder,
                    () => showInFolder(safety.FullPath))
                : new SnackbarPresentation(
                    Format(Strings.Restore_Result_DoneNoCopy, culture, target.Name, Date(target, culture)) + Incomplete(restored)),
            declined: _ => NoPresentation.Instance,
            stopped: stopped => new DialogPresentation(Dialog(
                Format(Strings.Restore_Stopped_Title, culture, target.Name),
                StoppedLines(stopped))),
            failed: failed => new DialogPresentation(Dialog(
                Format(Strings.Restore_Failed_Title, culture, target.Name),
                FailureLines(target.Name, failed))),
            cancelled: cancelled => cancelled.RecoveryPending
                ? new DialogPresentation(Dialog(
                    Format(Strings.Restore_Cancelled_Title, culture, target.Name),
                    [Format(Strings.Restore_Pending, culture, target.Name)]))
                : NoPresentation.Instance);
    }

    // The question may not have said it: an archive that could not be read then is judged after the restore (docs/DECISIONS.md).
    private static string Incomplete(RestoreRestored restored) =>
        restored.ArchiveIsComplete == false ? "\n" + Strings.Restore_Result_Incomplete : string.Empty;

    /// <summary>The paragraphs that say why a restore was stopped before it changed anything: the safety copy could not be made, and why.</summary>
    public static IReadOnlyList<string> StoppedLines(RestoreStopped stopped)
    {
        ArgumentNullException.ThrowIfNull(stopped);
        return [Strings.Restore_Stopped_Body, .. StoppedReason(stopped.SafetyCopyResult)];
    }

    /// <summary>The paragraphs that say why a restore failed: the sentence about the next start first when the journal stayed, then the cause.</summary>
    public static IReadOnlyList<string> FailureLines(string name, RestoreFailed failed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(failed);
        string cause = Messages.Describe(failed.Error);
        return failed.RecoveryPending ? [Format(Strings.Restore_Pending, CultureInfo.CurrentCulture, name), cause] : [cause];
    }

    /// <summary>
    /// Takes the selected games in list order, each with its listing (newest first), and decides which are restored: a game with an open
    /// interrupted restore and a game without a restorable backup are left out and named (BHV-UI-178). A game whose own Restore is off, or
    /// whose backups could not be read, is left out too, and never said to have no backup (BHV-UI-248).
    /// </summary>
    public static BulkRestorePlan Plan(IReadOnlyList<(RowViewModel Row, ArchiveListing Listing)> selectedInListOrder)
    {
        ArgumentNullException.ThrowIfNull(selectedInListOrder);
        List<(RowViewModel Row, StoredArchive Archive)> chosen = [];
        List<string> noBackup = [];
        List<string> locked = [];
        List<string> unavailable = [];
        foreach ((RowViewModel row, ArchiveListing listing) in selectedInListOrder)
        {
            if (row.RestoreLocked)
            {
                locked.Add(row.Name);
            }
            else if (!listing.Readable || (!row.CanRestore && row.RestoreDisabledReason != Strings.Reason_NoBackup))
            {
                unavailable.Add(row.Name);
            }
            else if (NewestRestorable(listing.Archives) is { } archive)
            {
                chosen.Add((row, archive));
            }
            else
            {
                noBackup.Add(row.Name);
            }
        }

        return new BulkRestorePlan(
            [.. chosen.Select((pick, index) => new RestoreTarget(pick.Row.Id, pick.Row.Name, pick.Archive, index + 1, chosen.Count))],
            noBackup,
            locked,
            unavailable);
    }

    /// <summary>
    /// The one line a restore of several games ends with: how many were restored, then the failed games, or else the skipped ones (a
    /// failure wins, as in <see cref="BulkRunRules.RestoreOutcome"/>), then the games that were left out. Empty when there is nothing to say.
    /// </summary>
    public static string ResultText(BulkRestorePlan plan, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(failed);
        ArgumentNullException.ThrowIfNull(declined);
        CultureInfo culture = CultureInfo.CurrentCulture;
        BulkRunOutcome outcome = BulkRunRules.RestoreOutcome([.. plan.Targets.Select(target => target.Name)], restored, failed, declined);
        List<string> parts = [];
        switch (outcome.Kind)
        {
            case BulkRunOutcomeKind.SingleSucceeded:
                parts.Add(Format(Strings.Restore_Bulk_Single, culture, outcome.Names[0]));
                break;
            case BulkRunOutcomeKind.AllSucceeded:
                parts.Add(Format(Strings.Restore_Bulk_All, culture, outcome.Succeeded));
                break;
            case BulkRunOutcomeKind.PartialFailure:
                parts.Add(Format(Strings.Restore_Bulk_Partial, culture, outcome.Succeeded, outcome.Attempted));
                parts.Add(Format(Strings.Restore_Bulk_Failed, culture, string.Join(", ", outcome.Names)));
                break;
            case BulkRunOutcomeKind.PartialSkipped:
                parts.Add(Format(Strings.Restore_Bulk_Partial, culture, outcome.Succeeded, outcome.Attempted));
                if (outcome.Names.Count > 0)
                {
                    parts.Add(Format(Strings.Restore_Bulk_Skipped, culture, string.Join(", ", outcome.Names)));
                }

                break;
            default:
                break;
        }

        // More than one game named for one reason is counted instead (owner, 2026-12-10).
        AddLeftOut(parts, plan.NoBackup, Strings.Restore_Bulk_NoBackup_One, Strings.Restore_Bulk_NoBackup_Many, culture);
        AddLeftOut(parts, plan.Unavailable, Strings.Restore_Bulk_Unavailable_One, Strings.Restore_Bulk_Unavailable_Many, culture);
        AddLeftOut(parts, plan.Locked, Strings.Restore_Bulk_Locked_One, Strings.Restore_Bulk_Locked_Many, culture);
        return string.Join(" ", parts);
    }

    private static void AddLeftOut(List<string> parts, IReadOnlyList<string> names, string one, string many, CultureInfo culture)
    {
        if (names.Count == 1)
        {
            parts.Add(Format(one, culture, names[0]));
        }
        else if (names.Count > 1)
        {
            parts.Add(Format(many, culture, names.Count));
        }
    }

    /// <summary>
    /// Starts one operation that restores the games of <paramref name="plan"/> one after the other, asking before each. A busy queue
    /// answers with a result that is not started. <paramref name="onDone"/> hears the closing line on the UI thread.
    /// </summary>
    public StartResult StartBulk(CatalogLoad catalog, BulkRestorePlan plan, Action<string> onDone)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(onDone);
        return _engine.Queue.TryStart(new OperationRequest(
            OperationKind.BulkRestore,
            async (context, cancellationToken) =>
            {
                int restored = 0;
                List<string> failed = [];
                List<string> skipped = [];
                List<string> tooLarge = [];
                RestoreLimits? limits = null;
                foreach (RestoreTarget target in plan.Targets)
                {
                    // A cancel between two games ends the run; the games it never reached are not restored and not named.
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    context.SetCurrentGame(target.Id);
                    OperationId id = context.Id;
                    _ui.Post(() =>
                    {
                        // A late callback of an earlier run changes nothing: only the operation that is current may move the band.
                        if (_engine.Queue.Current.Id == id)
                        {
                            _onBegin(target);
                        }
                    });
                    string? next = target.Place < plan.Targets.Count ? plan.Targets[target.Place].Name : null;
                    RestoreOutcome outcome = await _engine
                        .RestoreAsync(
                            new RestoreRequest(catalog, target.Id, target.Archive, context.Id),
                            (prompt, token) => ConfirmBulk(context, target, next, skipped, prompt, token),
                            context.EnterFinishing,
                            _progress,
                            cancellationToken)
                        .ConfigureAwait(false);

                    // The final step of this game is over: the next question and extraction can be answered and cancelled again.
                    context.LeaveFinishing();
                    context.ReportGameCompleted(target.Id, outcome);
                    _ui.Post(() => (_onBulkResult ?? _onResult)(target, outcome));
                    if (CountsAsFailed(outcome))
                    {
                        failed.Add(target.Name);
                    }

                    CheckAgainAfterStop(target.Id, outcome);
                    if (outcome is RestoreRestored)
                    {
                        restored++;
                        if (outcome is RestoreRestored { SafetyCopyOverRestoreLimits: { } over })
                        {
                            tooLarge.Add(target.Name);
                            limits = over;
                        }

                        try
                        {
                            await _sweep.CheckAfterWorkAsync(context, catalog, target.Id, target.Archive.TakenAt, cancellationToken).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                    }
                }

                context.SetCurrentGame(null);
                string line = ResultText(plan, restored, failed, skipped);
                if (limits is not null)
                {
                    line += "\n" + TooLargeWarning.Many(tooLarge, limits, CultureInfo.CurrentCulture);
                }

                _ui.Post(() => onDone(line));
            }));
    }

    // A restore that stopped, failed or was cancelled may have written the safety copy already, so the game is checked again when the
    // queue is idle; the token of the operation may be cancelled by now. Only a declined question has changed nothing for certain.
    private void CheckAgainAfterStop(GameId game, RestoreOutcome outcome)
    {
        if (outcome is not (RestoreRestored or RestoreDeclined))
        {
            _sweep.CheckAgain(game);
        }
    }

    // A game that was not restored for a reason other than the player's answer: a stop by the safety copy, a failure, or a cancel that left its journal open.
    private static bool CountsAsFailed(RestoreOutcome outcome) =>
        outcome.Match(restored: _ => false, declined: _ => false, stopped: _ => true, failed: _ => true, cancelled: cancelled => cancelled.RecoveryPending);

    // Restore restores this game, Skip leaves it and goes on, Cancel all (also Esc and the band's Cancel) stops the whole run.
    private async ValueTask<bool> ConfirmBulk(OperationContext context, RestoreTarget target, string? next, List<string> skipped, RestorePrompt prompt, CancellationToken cancellationToken)
    {
        DialogRequest request = RestorePromptText.Bulk(prompt, target.Name, target.Place, target.Total, next, _clock.GetLocalNow().DateTime, CultureInfo.CurrentCulture);
        string answer = await context
            .AwaitConfirmationAsync(target.Id, token => new ValueTask<string>(_dialogs.ShowAsync(request, token)), cancellationToken)
            .ConfigureAwait(false);
        switch (answer)
        {
            case RestorePromptText.RestoreId:
                return true;
            case RestorePromptText.SkipId:
                skipped.Add(target.Name);
                return false;
            default:
                _engine.Queue.CancelCurrent();
                return false;
        }
    }

    /// <summary>Starts the restore of one game. A busy queue answers with a result that is not started and nothing changes.</summary>
    public StartResult Start(CatalogLoad catalog, RestoreTarget target)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(target);
        return _engine.Queue.TryStart(new OperationRequest(
            OperationKind.Restore,
            async (context, cancellationToken) =>
            {
                context.SetCurrentGame(target.Id);
                _ui.Post(() => _onBegin(target));
                RestoreOutcome outcome = await _engine
                    .RestoreAsync(
                        new RestoreRequest(catalog, target.Id, target.Archive, context.Id),
                        (prompt, token) => Confirm(context, target, prompt, token),
                        context.EnterFinishing,
                        _progress,
                        cancellationToken)
                    .ConfigureAwait(false);
                context.ReportGameCompleted(target.Id, outcome);
                _ui.Post(() => _onResult(target, outcome));
                CheckAgainAfterStop(target.Id, outcome);

                // The same operation checks the game against the backup it was restored from, so the row says "backed up" at once. A
                // cancel recorded in the final step never reaches the token, so the check is not skipped for a restore that happened.
                if (outcome is RestoreRestored)
                {
                    await _sweep.CheckAfterWorkAsync(context, catalog, target.Id, target.Archive.TakenAt, cancellationToken).ConfigureAwait(false);
                }
            }));
    }

    // The question goes through the queue so its phase is AwaitingConfirmation while it is open; a cancel during it hides the dialog,
    // which answers with its dismiss button, so the engine hears "no" and writes nothing.
    private ValueTask<bool> Confirm(OperationContext context, RestoreTarget target, RestorePrompt prompt, CancellationToken cancellationToken) =>
        context.AwaitConfirmationAsync(
            target.Id,
            async token => await _dialogs
                .ShowAsync(RestorePromptText.Single(prompt, target.Name, _clock.GetLocalNow().DateTime, CultureInfo.CurrentCulture), token)
                .ConfigureAwait(false) == RestorePromptText.RestoreId,
            cancellationToken);

    private static string Date(RestoreTarget target, CultureInfo culture) => RelativeTimeFormat.Absolute(target.Archive.TakenAt, culture);

    private static DialogRequest Dialog(string title, IReadOnlyList<string> body) =>
        new(title, DialogSeverity.Error, body, [new DialogButton("close", Strings.Dialog_Close, IsDefault: true, IsDismiss: true)]);

    // Why the safety copy did not let the restore go on; a copy that was made cannot stop it.
    private static IEnumerable<string> StoppedReason(EnsureBackupResult result) =>
        result.Match<string?>(
            created: _ => null,
            reused: _ => null,
            partialBackup: _ => Strings.Restore_Stopped_ReasonPartial,
            nothingToProtect: _ => null,
            failed: failed => Messages.Describe(failed.Error),
            cancelled: _ => Strings.Restore_Stopped_ReasonCancelled) is { } reason
            ? [reason]
            : [];

    private static string Format(string template, CultureInfo culture, params object[] arguments) =>
        string.Format(culture, System.Text.CompositeFormat.Parse(template), arguments);
}
