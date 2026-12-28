using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Changing the backup folder of a games list that already has one (UI-SPEC section 9, APP-08): the player chooses a folder, the window
/// compares it with the old one inside a queued operation, offers to copy what the new one lacks, and switches only when the player or
/// a clean copy says so. Nothing in the old folder is ever written or deleted (T-07-40 to T-07-42).
/// </summary>
internal sealed class RootChangeFlow
{
    private const string CopyId = "copy";
    private const string EmptyId = "empty";
    private const string CancelId = "cancel";
    private const string UseId = "use";
    private const string KeepId = "keep";

    private readonly IShellEngine _engine;
    private readonly BackupFolderChooser _chooser;
    private readonly CatalogChanges _changes;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;
    private readonly Action<string> _say;
    private readonly CopyDialogYield _yield;
    private readonly TimeProvider _clock;
    private volatile CopyFolders? _active;

    /// <summary>Creates the flow. <paramref name="say"/> shows a line in the snackbar and may be called from any thread.</summary>
    public RootChangeFlow(IShellEngine engine, BackupFolderChooser chooser, CatalogChanges changes, IShellDialogs dialogs, IUiDispatcher ui, Action<string> say, CopyDialogYield copyYield, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(chooser);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(say);
        ArgumentNullException.ThrowIfNull(copyYield);
        ArgumentNullException.ThrowIfNull(clock);
        _engine = engine;
        _chooser = chooser;
        _changes = changes;
        _dialogs = dialogs;
        _ui = ui;
        _say = say;
        _yield = copyYield;
        _clock = clock;
    }

    /// <summary>
    /// The copy offer (UI-SPEC section 9, G11) for the two folders in <paramref name="content"/>, with <paramref name="extraBody"/> as
    /// paragraphs under the title. Copy backups is the default; Start empty switches without a copy; Cancel changes nothing.
    /// </summary>
    internal static DialogRequest OfferRequest(CopyOfferViewModel content, string currentFolder, IReadOnlyList<string> extraBody)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(currentFolder);
        ArgumentNullException.ThrowIfNull(extraBody);
        return new DialogRequest(
            Strings.RootChange_Offer_Title,
            DialogSeverity.Info,
            extraBody,
            [
                new DialogButton(CopyId, Strings.RootChange_Offer_Copy, IsDefault: true),
                new DialogButton(EmptyId, Strings.RootChange_Offer_Empty),
                new DialogButton(CancelId, Strings.Shell_Cancel, IsDismiss: true),
            ],
            Content: content,
            Note: Format(Strings.RootChange_Offer_Note, currentFolder));
    }

    /// <summary>The dialog of a running copy (UI-SPEC section 9, G12): the progress, a Cancel button and nothing else.</summary>
    internal static DialogRequest CopyRequest(CopyProgressViewModel content, string newFolder)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(newFolder);
        return new DialogRequest(
            Format(Strings.RootChange_Copying_Title, newFolder),
            DialogSeverity.Info,
            [],
            [new DialogButton(CancelId, Strings.Shell_Cancel, IsDismiss: true)],
            Content: content);
    }

    /// <summary>
    /// The dialog after a copy that left backups behind: the counts, each backup with its reason, and the two ways on. Keep current
    /// folder is the default and the way out, because switching to a folder that lacks backups is the choice that has to be made on purpose.
    /// </summary>
    internal static DialogRequest ProblemsRequest(int copied, IReadOnlyList<string> lines, string oldFolder)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(oldFolder);
        return new DialogRequest(
            Strings.RootChange_Problems_Title,
            DialogSeverity.Warning,
            [Format(Strings.RootChange_Problems_Counts, SizeFormat.Count(copied, CultureInfo.CurrentCulture), SizeFormat.Count(lines.Count, CultureInfo.CurrentCulture))],
            [
                new DialogButton(UseId, Strings.RootChange_Problems_Use),
                new DialogButton(KeepId, Strings.RootChange_Problems_Keep, IsDefault: true, IsDismiss: true),
            ],
            Entries: lines,
            Note: Format(Strings.RootChange_Problems_Note, oldFolder));
    }

    /// <summary>The old and the new folder of the copy that runs now, or null when none runs; the close question names them.</summary>
    internal (string From, string To)? ActiveCopy => _active is { } copy ? (copy.From, copy.To) : null;

    /// <summary>Asks for a new backup folder and carries the change through; returns when everything it started has ended.</summary>
    public async Task RunAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        string? chosen = await _chooser.ChooseAsync(catalog, cancellationToken).ConfigureAwait(false);
        if (chosen is null)
        {
            return;
        }

        // A damaged list goes straight to the one writer, which refuses it with its own dialog; nothing is compared or copied first.
        bool damaged = catalog.Problems.Any(problem => problem.Kind != CatalogProblemKind.UnresolvableBackupRoot);
        Result<string> current = _engine.ResolveBackupRoot(catalog);
        FolderProbe probe = await Task.Run(() => _engine.ProbeFolderAsync(catalog, chosen, cancellationToken), cancellationToken).ConfigureAwait(false);
        string target = probe.Resolved ?? chosen;
        if (damaged || !current.IsSuccess || probe.Resolved is null)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_Switched, target));
            }

            return;
        }

        string old = current.Value!;
        if (SamePath(old, target))
        {
            _say(Format(Strings.RootChange_Same, old));
            return;
        }

        IReadOnlyList<GameId> games = [.. catalog.Data.Games.Select(game => GameId.Create(game.Id)).OfType<GameId>()];
        Result<RootComparison>? compared = await CompareAsync(old, target, games, cancellationToken).ConfigureAwait(false);
        if (compared is null)
        {
            _say(Strings.RootChange_Busy);
            return;
        }

        if (compared.IsCancelled)
        {
            return;
        }

        if (!compared.IsSuccess)
        {
            await _dialogs.ShowAsync(RefusalRequest(compared.Error!), cancellationToken).ConfigureAwait(false);
            return;
        }

        RootComparison comparison = compared.Value!;
        if (comparison.From == BackupRootPresence.VolumeOffline)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_Offline, target, old));
            }

            return;
        }

        // A game whose old folder could not be listed may have backups there, so the player is asked, and told its name, before the switch.
        if (comparison.MissingArchives == 0 && comparison.Unreadable.Count == 0)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_Switched, target));
            }

            return;
        }

        string answer = await _dialogs.ShowAsync(await OfferAsync(catalog, comparison, old, target).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        if (answer == CopyId)
        {
            await CopyAsync(chosen, old, target, games, cancellationToken).ConfigureAwait(false);
        }
        else if (answer == EmptyId)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_StartedEmpty, target, old));
            }
        }
    }

    // The copy is one queued Relocation operation over every game, with its own dialog for the progress and for Cancel. The dialog stays
    // open until the operation has ended, so the list is switched only after it is gone; nothing in the old folder is touched.
    private async Task CopyAsync(string chosen, string old, string target, IReadOnlyList<GameId> games, CancellationToken cancellationToken)
    {
        var content = new CopyProgressViewModel(_clock, Format(Strings.RootChange_Copying_Note, old));
        var done = new TaskCompletionSource<Result<RelocationReport>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _active = new CopyFolders(old, target);
        try
        {
            StartResult start = _engine.Queue.TryStart(new OperationRequest(
                OperationKind.Relocation,
                async (context, token) =>
                {
                    var sink = new ProgressSink(_ui, progress =>
                    {
                        if (progress.Id == context.Id)
                        {
                            content.Report(progress);
                        }
                    });
                    try
                    {
                        done.TrySetResult(await _engine.RelocateAsync(old, target, games, sink, context.Id, token).ConfigureAwait(false));
                    }
                    catch (OperationCanceledException)
                    {
                        done.TrySetResult(Result.Cancelled<RelocationReport>());
                    }
#pragma warning disable CA1031 // Rethrown below; the waiting caller has to be released first.
                    catch (Exception exception)
#pragma warning restore CA1031
                    {
                        done.TrySetException(exception);
                        throw;
                    }
                }));
            if (!start.IsStarted)
            {
                _say(Strings.RootChange_Busy);
                return;
            }

            await ShowWhileRunningAsync(CopyRequest(content, target), done.Task).ConfigureAwait(false);
            Result<RelocationReport> result = await done.Task.ConfigureAwait(false);

            // The operation is over for the caller when its result is set; the writer starts its own, so it waits for this one to leave the
            // queue. The check of the games that the copy interrupted runs again after it, and the switch does not wait for that.
            await _engine.Queue.UserWorkEnded.ConfigureAwait(false);
            await FinishCopyAsync(result, chosen, old, target, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _active = null;
            _yield.Clear();
        }
    }

    private async Task FinishCopyAsync(Result<RelocationReport> result, string chosen, string old, string target, CancellationToken cancellationToken)
    {
        if (result.IsCancelled)
        {
            _say(Format(Strings.RootChange_CopyCancelled, old, target));
            return;
        }

        if (!result.IsSuccess)
        {
            await _dialogs.ShowAsync(RefusalRequest(result.Error!), cancellationToken).ConfigureAwait(false);
            return;
        }

        IReadOnlyList<GameRelocation> games = result.Value!.Games;
        int copied = games.Sum(game => game.Copied + game.AlreadyPresent);
        OperationError[] problems = [.. games.SelectMany(game => game.Problems)];
        if (problems.Length == 0)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_Copied, BackupsText(copied), target, old));
            }

            return;
        }

        string answer = await _dialogs.ShowAsync(ProblemsRequest(copied, [.. problems.Select(Messages.Describe)], old), cancellationToken).ConfigureAwait(false);
        if (answer == UseId)
        {
            if (await SwitchAsync(chosen, cancellationToken).ConfigureAwait(false))
            {
                _say(Format(Strings.RootChange_Switched, target));
            }

            return;
        }

        _say(Format(Strings.RootChange_Problems_Kept, old));
    }

    // Shows the dialog of the copy until the operation ends. A question of another flow (the close question) makes it step aside, so that
    // question is not queued behind a dialog that waits for the copy; it comes back when the question has been answered. Any other
    // way out of the dialog is the player's Cancel, which stops the operation, and the method returns when it has ended.
    private async Task ShowWhileRunningAsync(DialogRequest request, Task running)
    {
        var gate = new object();
        int yielding = 0;
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenSource? shown = null;
        _yield.Register(
            () =>
            {
                lock (gate)
                {
                    if (yielding++ == 0)
                    {
                        resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    }

                    shown?.Cancel();
                }
            },
            () =>
            {
                lock (gate)
                {
                    if (yielding > 0 && --yielding == 0)
                    {
                        resumed.TrySetResult();
                    }
                }
            });

        while (!running.IsCompleted)
        {
            Task? waiting = null;
            lock (gate)
            {
                if (yielding > 0)
                {
                    waiting = resumed.Task;
                }
            }

            if (waiting is not null)
            {
                _ = await Task.WhenAny(waiting, running).ConfigureAwait(false);
                continue;
            }

            using var source = new CancellationTokenSource();
            lock (gate)
            {
                shown = source;
            }

            try
            {
                Task<string> dialog = _dialogs.ShowAsync(request, source.Token);
                if (await Task.WhenAny(dialog, running).ConfigureAwait(false) == running)
                {
                    await source.CancelAsync().ConfigureAwait(false);
                    _ = await dialog.ConfigureAwait(false);
                    return;
                }

                _ = await dialog.ConfigureAwait(false);
                bool stepped;
                lock (gate)
                {
                    stepped = yielding > 0 || source.IsCancellationRequested;
                }

                if (!stepped)
                {
                    _engine.Queue.CancelCurrent();
                    await running.ConfigureAwait(false);
                    return;
                }
            }
            finally
            {
                lock (gate)
                {
                    shown = null;
                }
            }
        }
    }

    private static string BackupsText(int count) =>
        count == 1 ? Strings.RootChange_Backups_One : Format(Strings.RootChange_Backups_Many, SizeFormat.Count(count, CultureInfo.CurrentCulture));

    private sealed record CopyFolders(string From, string To);

    // The comparison is one queued operation, so every other command is off while it reads the two folders. A busy queue answers null.
    private async Task<Result<RootComparison>?> CompareAsync(string from, string to, IReadOnlyList<GameId> games, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource<Result<RootComparison>>(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult start = _engine.Queue.TryStart(new OperationRequest(
            OperationKind.Relocation,
            async (_, token) =>
            {
                try
                {
                    done.TrySetResult(await _engine.CompareRootsAsync(from, to, games, token).ConfigureAwait(false));
                }
                catch (OperationCanceledException)
                {
                    done.TrySetCanceled(token);
                    throw;
                }
#pragma warning disable CA1031 // Rethrown below; the waiting caller has to be released first.
                catch (Exception exception)
#pragma warning restore CA1031
                {
                    done.TrySetException(exception);
                    throw;
                }
            }));
        if (!start.IsStarted)
        {
            return null;
        }

        try
        {
            Result<RootComparison> result = await done.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            // The result is set inside the operation, so the switch that may follow at once would find the queue busy with it.
            await _engine.Queue.UserWorkEnded.WaitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (OperationCanceledException)
        {
            return Result.Cancelled<RootComparison>();
        }
    }

    private async Task<DialogRequest> OfferAsync(CatalogLoad catalog, RootComparison comparison, string old, string target)
    {
        long? free = await Task.Run(() => _engine.FreeSpaceOf(target)).ConfigureAwait(false);
        CultureInfo culture = CultureInfo.CurrentCulture;
        string backups = comparison.TotalArchives == 1
            ? Strings.RootChange_Backups_One
            : Format(Strings.RootChange_Backups_Many, SizeFormat.Count(comparison.TotalArchives, culture));
        string gameCount = comparison.GamesWithArchives == 1
            ? Strings.RootChange_Games_One
            : Format(Strings.RootChange_Games_Many, SizeFormat.Count(comparison.GamesWithArchives, culture));
        var content = new CopyOfferViewModel(
            target,
            free is { } bytes ? Format(Strings.FolderChoice_Free, SizeFormat.Describe(bytes, culture)) : string.Empty,
            old,
            Format(Strings.RootChange_Offer_Facts, backups, gameCount, SizeFormat.Describe(comparison.TotalBytes, culture)));

        // "Cannot look" is not "nothing there": the games whose old folder could not be listed are named, not counted as empty.
        string[] unreadable =
        [
            .. comparison.Unreadable.Select(id => catalog.Data.Games.FirstOrDefault(game => game.Id == id.Value)?.DisplayName ?? id.Value),
        ];
        return OfferRequest(content, old, unreadable.Length == 0 ? [] : [Format(Strings.RootChange_Offer_Unreadable, string.Join(", ", unreadable))]);
    }

    private static DialogRequest RefusalRequest(OperationError error) =>
        new(
            Strings.RootChange_Refused_Title,
            DialogSeverity.Error,
            [Messages.Describe(error)],
            [new DialogButton("close", Strings.Dialog_Close, IsDefault: true, IsDismiss: true)]);

    // The one write: only the backup folder changes, and the writer says no to a changed-outside, damaged or overlapping list.
    private async Task<bool> SwitchAsync(string folderText, CancellationToken cancellationToken)
    {
        CatalogChangeResult result = await _changes
            .ApplyAsync(data => data with { BackupRootTemplate = folderText }, new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0), cancellationToken)
            .ConfigureAwait(false);
        if (result.Outcome == CatalogChangeOutcome.Busy)
        {
            _say(Strings.RootChange_Busy);
        }

        return result.Outcome == CatalogChangeOutcome.Saved;
    }

    // Two spellings of one folder ("C:/Backups", "c:\backups\") are one folder; nothing is compared or written for it.
    private static bool SamePath(string left, string right) =>
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd('\\', '/');
        }
        catch (ArgumentException)
        {
            return path.Replace('/', '\\').TrimEnd('\\');
        }
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
