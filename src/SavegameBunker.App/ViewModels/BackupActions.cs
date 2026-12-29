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

namespace SavegameBunker.App.ViewModels;

/// <summary>What the window says about the end of a backup (UI-SPEC section 9): a snackbar, a dialog, or nothing.</summary>
internal abstract record BackupPresentation;

/// <summary>A snackbar with at most one follow-up.</summary>
/// <param name="Text">The message.</param>
/// <param name="ActionText">The label of the follow-up, or null.</param>
/// <param name="Action">What the follow-up does.</param>
internal sealed record SnackbarPresentation(string Text, string? ActionText = null, Action? Action = null) : BackupPresentation;

/// <summary>A dialog that names the cause and, where there is one, the fix.</summary>
/// <param name="Request">The dialog.</param>
internal sealed record DialogPresentation(DialogRequest Request) : BackupPresentation;

/// <summary>The two wordings of "too large to restore", each used by a backup and by a restore: for the one backup just said, and for the backups of named games.</summary>
internal static class TooLargeWarning
{
    public static string One(RestoreLimits limits, CultureInfo culture) =>
        string.Format(culture, System.Text.CompositeFormat.Parse(Strings.Result_TooLarge), Numbers(limits, culture));

    public static string Many(IReadOnlyList<string> names, RestoreLimits limits, CultureInfo culture) =>
        string.Format(culture, System.Text.CompositeFormat.Parse(Strings.Bulk_TooLarge), [string.Join(", ", names), .. Numbers(limits, culture)]);

    private static object[] Numbers(RestoreLimits limits, CultureInfo culture) =>
        [SizeFormat.Count(limits.Files, culture), SizeFormat.Count(limits.EmptyFolders, culture), SizeFormat.Describe(limits.Bytes, culture)];
}

/// <summary>A cancel says nothing: the row keeps its state and no archive was written.</summary>
internal sealed record NoPresentation : BackupPresentation
{
    /// <summary>The one value.</summary>
    public static NoPresentation Instance { get; } = new();
}

/// <summary>What a result's follow-up buttons do; the shell supplies them.</summary>
/// <param name="ShowInFolder">Opens the folder of an archive, given the archive's path.</param>
/// <param name="BackUpAnyway">Writes a new archive of a game although nothing changed.</param>
/// <param name="ChooseBackupFolder">Asks for another backup folder.</param>
/// <param name="CheckAgain">Reads the games list and checks every game again.</param>
internal sealed record BackupFollowUps(Action<string> ShowInFolder, Action<GameId> BackUpAnyway, Action ChooseBackupFolder, Action CheckAgain);

/// <summary>
/// Starts a backup as a queued operation. It writes no row and no status: the result goes to the queue
/// through <c>ReportGameCompleted</c>, and the bridge shows it (APP-01, APP-03). The words for a result are chosen
/// by <see cref="Present"/>, one function over the six cases of <see cref="EnsureBackupResult"/>.
/// </summary>
internal sealed class BackupActions
{
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly StatusSweep _sweep;
    private readonly IProgress<OperationProgress>? _progress;
    private readonly Action<GameId, EnsureBackupResult> _onResult;
    private readonly Action<GameId, EnsureBackupResult>? _onBulkResult;

    /// <summary>
    /// Creates the actions over <paramref name="engine"/>; <paramref name="sweep"/> makes the check each backup owes its game,
    /// <paramref name="progress"/> receives the engine's progress reports and <paramref name="onResult"/> is called on the UI thread
    /// (through <paramref name="ui"/>) with each game's result, so the shell can word it. <paramref name="onBulkResult"/> hears each game of a
    /// bulk run the same way, but the run says nothing per game: its one result line belongs to the band.
    /// </summary>
    public BackupActions(
        IShellEngine engine,
        IUiDispatcher ui,
        StatusSweep sweep,
        IProgress<OperationProgress>? progress,
        Action<GameId, EnsureBackupResult> onResult,
        Action<GameId, EnsureBackupResult>? onBulkResult = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(onResult);
        _engine = engine;
        _ui = ui;
        _sweep = sweep;
        _progress = progress;
        _onResult = onResult;
        _onBulkResult = onBulkResult;
    }

    /// <summary>
    /// Chooses what the window says about <paramref name="result"/> of the game <paramref name="name"/> (UI-SPEC section 9): a snackbar for
    /// a backup that ended well, a dialog with the cause and the fix for a failure, nothing for a cancel. <paramref name="saveBytes"/> is the
    /// size of the game's save data, or null when it is not known.
    /// </summary>
    public static BackupPresentation Present(
        GameId game,
        string name,
        long? saveBytes,
        EnsureBackupResult result,
        DateTime nowLocal,
        CultureInfo culture,
        BackupFollowUps followUps)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(followUps);
        _ = nowLocal;
        return result.Match<BackupPresentation>(
            created: created => WarnIfTooLarge(
                new SnackbarPresentation(
                    saveBytes is { } bytes
                        ? Format(Strings.Result_Created, culture, name, SizeFormat.Describe(bytes, culture), Strings.RelativeTime_JustNow)
                        : Format(Strings.Result_CreatedNoSize, culture, name, Strings.RelativeTime_JustNow),
                    Strings.Result_ShowInFolder,
                    () => followUps.ShowInFolder(created.Archive.FullPath)),
                created.Archive),
            reused: reused => WarnIfTooLarge(
                new SnackbarPresentation(
                    Format(Strings.Result_Reused, culture, name, RelativeTimeFormat.Absolute(reused.Archive.Name.TakenAt, culture)),
                    Strings.Menu_BackUpAnyway,
                    () => followUps.BackUpAnyway(game)),
                reused.Archive),
            partialBackup: partial => WarnIfTooLarge(
                new SnackbarPresentation(
                    partial.Unreadable.Count == 1
                        ? Format(Strings.Result_Partial_One, culture, name)
                        : Format(Strings.Result_Partial_Many, culture, name, partial.Unreadable.Count.ToString("N0", culture))),
                partial.Archive),
            nothingToProtect: nothing => new SnackbarPresentation(
                Format(nothing.Reason == NothingToProtectReason.SaveFolderMissing ? Strings.Result_Nothing_Missing : Strings.Result_Nothing_Empty, culture, name)),
            failed: failed => new DialogPresentation(FailureDialog(name, failed, followUps)),
            cancelled: _ => NoPresentation.Instance);

        // A backup over a limit of the restore says so under its own result, and its one follow-up leads to the file to unzip.
        SnackbarPresentation WarnIfTooLarge(SnackbarPresentation said, BackupArchiveRef archive) =>
            result.OverRestoreLimits is { } limits
                ? new SnackbarPresentation(
                    said.Text + "\n" + TooLargeWarning.One(limits, culture),
                    Strings.Result_ShowInFolder,
                    () => followUps.ShowInFolder(archive.FullPath))
                : said;
    }

    /// <summary>
    /// Starts a backup of <paramref name="game"/>. The Backup button reuses a matching archive and keeps what could be read;
    /// <paramref name="anyway"/> writes a new archive even when nothing changed. A busy queue answers with a result that is not
    /// started and nothing changes.
    /// </summary>
    public StartResult Start(CatalogLoad catalog, GameId game, bool anyway = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        EnsureBackupOptions options = anyway ? EnsureBackupOptions.ForBackupAnyway : EnsureBackupOptions.ForBackupButton;
        return _engine.Queue.TryStart(new OperationRequest(
            OperationKind.Backup,
            async (context, cancellationToken) =>
            {
                context.SetCurrentGame(game);
                EnsureBackupResult result = await _engine
                    .BackUpAsync(new EnsureBackupRequest(catalog, game, options, context.Id), _progress, cancellationToken)
                    .ConfigureAwait(false);
                context.ReportGameCompleted(game, result);
                _ui.Post(() => _onResult(game, result));

                // The same operation reports the game's status as a second completion, so the row says "just now"
                // without a sweep. A cancelled operation stops here: the game keeps its state.
                cancellationToken.ThrowIfCancellationRequested();
                await _sweep.CheckAfterWorkAsync(context, catalog, game, cancellationToken).ConfigureAwait(false);
            }));
    }

    /// <summary>
    /// The games a "Back up n games" run takes: every game whose state needs a backup and that is not busy, in the order the list shows
    /// them, hidden ones included (BHV-UI-162). <paramref name="inListOrder"/> is every row in list order.
    /// </summary>
    public static IReadOnlyList<RowViewModel> ChangedTargets(IReadOnlyList<RowViewModel> inListOrder)
    {
        ArgumentNullException.ThrowIfNull(inListOrder);
        return Pick(inListOrder, BulkRunRules.ChangedTargets);
    }

    /// <summary>The games a "Back up selected" run takes: the ticked games that are not busy, whatever their state, in the order given.</summary>
    public static IReadOnlyList<RowViewModel> SelectedTargets(IReadOnlyList<RowViewModel> selectedInListOrder)
    {
        ArgumentNullException.ThrowIfNull(selectedInListOrder);
        return Pick(selectedInListOrder, BulkRunRules.SelectedTargets);
    }

    // The rules of Core work on records; the rows come back by reference, so two games with one name stay two games.
    private static IReadOnlyList<RowViewModel> Pick(IReadOnlyList<RowViewModel> rows, Func<IReadOnlyList<BulkCandidate>, IReadOnlyList<BulkCandidate>> rule)
    {
        var byCandidate = new Dictionary<BulkCandidate, RowViewModel>(ReferenceEqualityComparer.Instance);
        List<BulkCandidate> candidates = [];
        foreach (RowViewModel row in rows)
        {
            var candidate = new BulkCandidate(row.Name, VerdictOf(row), row.Activity != RowActivity.None, IsSelected: true);
            byCandidate[candidate] = row;
            candidates.Add(candidate);
        }

        return [.. rule(candidates).Select(candidate => byCandidate[candidate])];
    }

    // The kinds that need a backup map to their verdict; every other state maps to a verdict that needs none (BackupNeed.Of says no).
    // While the backup folder isn't there yet, no backup exists in it, so a game that can be backed up was never backed up there (PA-14).
    private static StatusVerdictKind VerdictOf(RowViewModel row) => row.State.Kind switch
    {
        GameStateKind.Unknown when row.State.Reason == GameStateReason.RootMissing && row.CanBackUp => StatusVerdictKind.NeverBackedUp,
        GameStateKind.Changed => StatusVerdictKind.Changed,
        GameStateKind.Partial => StatusVerdictKind.LastBackupPartial,
        GameStateKind.NotFullyChecked => StatusVerdictKind.NotFullyChecked,
        GameStateKind.Never => StatusVerdictKind.NeverBackedUp,
        GameStateKind.Current => StatusVerdictKind.UpToDate,
        GameStateKind.NoSaves => StatusVerdictKind.NoSaveData,
        _ => StatusVerdictKind.BackupFolderNotAvailable,
    };

    /// <summary>
    /// Starts one operation that backs up <paramref name="targets"/> one after the other. Each game runs the body of a single backup
    /// without its dialog; the results go to the queue and so to the band. A busy queue answers with a result that is not started.
    /// </summary>
    public StartResult StartBulk(CatalogLoad catalog, IReadOnlyList<BulkTarget> targets)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(targets);
        return _engine.Queue.TryStart(new OperationRequest(
            OperationKind.BulkBackup,
            async (context, cancellationToken) =>
            {
                HashSet<GameId> reported = [];
                try
                {
                    foreach (BulkTarget target in targets)
                    {
                        // A cancel ends the loop at the next game; the engine has stopped the running one itself.
                        if (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }

                        GameId game = target.Id;
                        context.SetCurrentGame(game);
                        EnsureBackupResult result = await _engine
                            .BackUpAsync(new EnsureBackupRequest(catalog, game, EnsureBackupOptions.ForBackupButton, context.Id), _progress, cancellationToken)
                            .ConfigureAwait(false);
                        reported.Add(game);
                        context.ReportGameCompleted(game, result);
                        _ui.Post(() => _onBulkResult?.Invoke(game, result));
                        if (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }

                        await _sweep.CheckAfterWorkAsync(context, catalog, game, cancellationToken).ConfigureAwait(false);
                    }
                }
                finally
                {
                    // Games the loop never reached, or that a cancel cut short, are cancelled: the counts add up to the games of the run.
                    foreach (BulkTarget target in targets.Where(target => !reported.Contains(target.Id)))
                    {
                        context.ReportGameCompleted(target.Id, EnsureBackupResult.Cancelled());
                    }
                }
            }));
    }

    // The failure dialog of UI-SPEC section 9: the cause in plain words, the unreadable files as a list, and the one fix that exists first.
    private static DialogRequest FailureDialog(string name, EnsureBackupFailed failed, BackupFollowUps followUps)
    {
        (string Text, Action Run)? fix = failed.Error.Code switch
        {
            ErrorCode.BackupRootUnavailable => (Strings.Band_ChooseFolder, followUps.ChooseBackupFolder),
            ErrorCode.LayoutUnknown => (Strings.Band_CheckAgain, followUps.CheckAgain),
            _ => null,
        };
        List<DialogButton> buttons = [];
        if (fix is { } found)
        {
            buttons.Add(new DialogButton("fix", found.Text, IsDefault: true, Run: found.Run));
        }

        buttons.Add(new DialogButton("close", Strings.Dialog_Close, IsDefault: fix is null, IsDismiss: true));
        return new DialogRequest(
            Format(Strings.Result_Failed_Title, CultureInfo.CurrentCulture, name),
            DialogSeverity.Error,
            [Messages.Describe(failed.Error)],
            buttons,
            failed.Unreadable.Count > 0 ? [.. failed.Unreadable.Select(path => path.RelativePath)] : null);
    }

    private static string Format(string template, CultureInfo culture, params object[] arguments) =>
        string.Format(culture, System.Text.CompositeFormat.Parse(template), arguments);
}
