using System.Globalization;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The look after an interrupted restore at the start (RST-07, RST-08, APP-03, UI-SPEC sections 9 and 12.5). The whole of it is one
/// operation of kind <see cref="OperationKind.Recovery"/>, from the first journal to the last answer, so the queue is never idle between
/// two questions, every start command stays disabled and the band shows it. A silent action runs without a dialog. For every other
/// journal the player is asked, and only a choice the player pressed is ever run, and only with the assessment that was just shown.
/// </summary>
/// <remarks>
/// Not now, a closed question and the band's Cancel all end a question the same way: nothing is run for it and no later question
/// is asked. Each game that a journal names is reported once at the end, so the shell can keep its Restore disabled while a journal of it
/// is open (R-01). The body never enters the final phase of the queue: that phase is final for an operation, and a later question
/// would not show as awaiting an answer.
/// </remarks>
internal sealed class RecoveryFlow
{
    // After this many changes of the disk in a row the entry is left for the next start: a folder that never settles is not guessed at.
    private const int MostChanges = 3;

    private readonly IShellEngine _engine;
    private readonly IShellDialogs _dialogs;
    private readonly TimeProvider _clock;
    private readonly IProgress<OperationProgress>? _progress;
    private readonly Action<string> _openFolder;

    /// <summary>Creates the flow; <paramref name="openFolder"/> is what the dialog's Open folder button does.</summary>
    public RecoveryFlow(IShellEngine engine, IShellDialogs dialogs, TimeProvider clock, IProgress<OperationProgress>? progress, Action<string> openFolder)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(openFolder);
        _engine = engine;
        _dialogs = dialogs;
        _clock = clock;
        _progress = progress;
        _openFolder = openFolder;
    }

    /// <summary>
    /// Looks for interrupted restores and deals with each. Returns when the operation has ended, with true when a dialog was shown.
    /// A start that finds the queue busy waits for it to drain and tries again, so recovery is never skipped.
    /// </summary>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            RecoveryScan scan = await Task.Run(() => _engine.ScanRecoveryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
            if (scan.Readable && scan.Entries.Count == 0)
            {
                return false;
            }

            Run run = new();
            StartResult started = _engine.Queue.TryStart(new OperationRequest(
                OperationKind.Recovery,
                async (context, token) =>
                {
                    try
                    {
                        await BodyAsync(context, scan, run, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        run.Done.TrySetResult();
                    }
                }));
            if (started.IsStarted)
            {
                await run.Done.Task.ConfigureAwait(false);
                await _engine.Queue.Drained.ConfigureAwait(false);
                return run.Shown;
            }

            await _engine.Queue.Drained.ConfigureAwait(false);
        }
    }

    private async Task BodyAsync(OperationContext context, RecoveryScan scan, Run run, CancellationToken cancellationToken)
    {
        // Per game: how many journals name it, how many were completed, and the first outcome that kept one open.
        Dictionary<GameId, (int Total, int Completed, RecoveryOutcome? Blocking)> games = [];
        foreach (JournalEntry entry in scan.Entries)
        {
            if (entry.Plan is { } plan)
            {
                games[plan.Game] = games.TryGetValue(plan.Game, out var known) ? (known.Total + 1, 0, null) : (1, 0, null);
            }
        }

        try
        {
            if (!scan.Readable)
            {
                await ShowAsync(context, null, ListFailedRequest(), run, cancellationToken).ConfigureAwait(false);
                return;
            }

            foreach (JournalEntry entry in Ordered(scan.Entries))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                RecoveryOutcome outcome = await ResolveAsync(context, entry, run, cancellationToken).ConfigureAwait(false);
                if (entry.Plan is { } plan)
                {
                    (int total, int completed, RecoveryOutcome? blocking) = games[plan.Game];
                    games[plan.Game] = outcome is RecoveryCompleted ? (total, completed + 1, blocking) : (total, completed, blocking ?? outcome);
                }
            }
        }
        finally
        {
            // Every end of the run, a cancelled or a faulted one too, tells the window which games still have an open journal.
            foreach ((GameId game, (int total, int completed, RecoveryOutcome? blocking)) in games)
            {
                context.ReportGameCompleted(game, blocking ?? (completed == total ? RecoveryOutcome.Completed(null) : RecoveryOutcome.Cancelled()));
            }
        }
    }

    // The older restore first; a journal that names no game has no age and comes last.
    private static IEnumerable<JournalEntry> Ordered(IReadOnlyList<JournalEntry> entries) =>
        entries
            .OrderBy(entry => entry.Plan is null)
            .ThenBy(entry => entry.Plan?.CreatedUtc ?? DateTime.MinValue)
            .ThenBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase);

    // One journal from the first look to its end. A disk that changed under the question is looked at again, in the same operation.
    private async Task<RecoveryOutcome> ResolveAsync(OperationContext context, JournalEntry entry, Run run, CancellationToken cancellationToken)
    {
        BytesProgress bytes = new(context.Id, _progress);
        GameId? game = entry.Plan?.Game;
        int changes = 0;
        while (true)
        {
            RecoveryAssessment assessment = await _engine.AssessRecoveryAsync(entry, bytes, cancellationToken).ConfigureAwait(false);
            RecoveryOutcome outcome;
            if (assessment.Decision.Silent is not null)
            {
                outcome = await _engine.ExecuteRecoveryAsync(assessment, null, bytes, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                string answer = await ShowAsync(context, game, Question(assessment, changes > 0), run, cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested || RecoveryDialogViewModel.ChoiceOf(answer) is not { } choice)
                {
                    return RecoveryOutcome.Cancelled();
                }

                outcome = await _engine.ExecuteRecoveryAsync(assessment, choice, bytes, cancellationToken).ConfigureAwait(false);
            }

            switch (outcome)
            {
                case RecoveryStateChanged when ++changes < MostChanges:
                    continue;
                case RecoveryStateChanged:
                    await ShowAsync(context, game, Unsettled(assessment), run, cancellationToken).ConfigureAwait(false);
                    return outcome;
                case RecoveryFailed failed:
                    await ShowAsync(context, game, Failure(assessment, failed.Error), run, cancellationToken).ConfigureAwait(false);
                    return outcome;
                default:
                    return outcome;
            }
        }
    }

    // A dialog of the run is asked through the queue, so the phase is "awaiting an answer" while it is open and the close of the window
    // can cancel it; a cancelled question answers with its dismissing button.
    private async Task<string> ShowAsync(OperationContext context, GameId? game, DialogRequest request, Run run, CancellationToken cancellationToken)
    {
        run.Shown = true;
        return await context
            .AwaitConfirmationAsync(game, token => new ValueTask<string>(_dialogs.ShowAsync(request, token)), cancellationToken)
            .ConfigureAwait(false);
    }

    private DialogRequest Question(RecoveryAssessment assessment, bool changed)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<string> body = [];
        if (changed)
        {
            body.Add(Strings.Recovery_Changed);
        }

        if (assessment.Entry.Plan is { } plan)
        {
            DateTime began = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(plan.CreatedUtc, DateTimeKind.Utc), _clock.LocalTimeZone);
            body.Add(Format(Strings.Recovery_What, culture, plan.DisplayName, RelativeTimeFormat.Date(plan.ArchiveTakenAt, culture), RelativeTimeFormat.Absolute(began, culture)));
        }
        else
        {
            body.Add(Strings.Recovery_Unreadable_Body);
        }

        string folder = assessment.OpenFolderPath;
        return new DialogRequest(
            Strings.Recovery_Title,
            DialogSeverity.Warning,
            body,
            [
                new DialogButton(RecoveryDialogViewModel.OpenId, Strings.Recovery_OpenFolder, Closes: false, Run: () => _openFolder(folder)),
                new DialogButton(RecoveryDialogViewModel.NotNowId, Strings.Recovery_NotNow, IsDefault: true, IsDismiss: true),
            ],
            Content: RecoveryDialogViewModel.For(assessment, culture));
    }

    private DialogRequest ListFailedRequest() =>
        Notice(Strings.Recovery_ListFailed_Title, DialogSeverity.Warning, [Format(Strings.Recovery_ListFailed_Body, CultureInfo.CurrentCulture, _engine.JournalsFolder)]);

    private static DialogRequest Failure(RecoveryAssessment assessment, OperationError error) =>
        Notice(
            assessment.Entry.Plan is { } plan
                ? Format(Strings.Recovery_Failed_Title, CultureInfo.CurrentCulture, plan.DisplayName)
                : Strings.Recovery_Failed_TitleNoGame,
            DialogSeverity.Error,
            [Messages.Describe(error), Strings.Recovery_Failed_Next]);

    private static DialogRequest Unsettled(RecoveryAssessment assessment) =>
        Notice(
            Strings.Recovery_Unsettled_Title,
            DialogSeverity.Info,
            [Format(Strings.Recovery_Unsettled_Body, CultureInfo.CurrentCulture, assessment.Entry.Plan?.DisplayName ?? string.Empty)]);

    private static DialogRequest Notice(string title, DialogSeverity severity, IReadOnlyList<string> body) =>
        new(title, severity, body, [new DialogButton("close", Strings.Dialog_Close, IsDefault: true, IsDismiss: true)]);

    private static string Format(string template, CultureInfo culture, params object[] arguments) =>
        string.Format(culture, System.Text.CompositeFormat.Parse(template), arguments);

    // What one run knows: whether a dialog was shown, and the signal that its operation has ended.
    private sealed class Run
    {
        public bool Shown { get; set; }

        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // Bytes read while a safety archive is proven or extracted, as the band's progress. A plain class and not Progress<T>: the test host has
    // no synchronization context and Progress<T> would deliver late and out of order.
    private sealed class BytesProgress(OperationId id, IProgress<OperationProgress>? progress) : IProgress<long>
    {
        public void Report(long value) => progress?.Report(new OperationProgress(id, OperationPhase.Hashing, value, 0, false));
    }
}
