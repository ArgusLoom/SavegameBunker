using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Find games on this PC (UI-SPEC sections 9 to 11, APP-13): the scan of the known games runs as a queue operation behind its own dialog,
/// the results offer every hit ticked, and Add writes the ticked ones through <see cref="CatalogChanges"/> in one write.
/// </summary>
internal sealed class FindGamesFlow
{
    private const string AddId = "add";
    private const string CancelId = "cancel";
    private const string ManualId = "manual";
    private const string CloseId = "close";

    private readonly ShellContext _context;
    private readonly AddGameFlow _addGame;

    /// <summary>Creates the flow and its command over the shell's services; <paramref name="addGame"/> is offered when nothing is found.</summary>
    public FindGamesFlow(ShellContext context, AddGameFlow addGame)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(addGame);
        _context = context;
        _addGame = addGame;
        Command = context.Gate.MakeStart(Start, () => context.Catalog() is { Fatal: null });
    }

    /// <summary>Starts the scan.</summary>
    public RelayCommand Command { get; }

    /// <summary>Scans, asks which hits to add and writes them. Cancel on either dialog writes nothing.</summary>
    /// <param name="catalog">The games list as it is shown; the scan leaves out what it holds.</param>
    /// <param name="cancellationToken">Closes the dialog that is open and stops what runs.</param>
    public async Task RunAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (await ScanAsync(catalog, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return;
        }

        if (found.Hits.Count == 0)
        {
            await ShowNothingFoundAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var content = new FindGamesViewModel(found, _context.Clock);
        var request = new DialogRequest(
            Strings.Find_ResultsTitle,
            DialogSeverity.Info,
            [],
            [
                new DialogButton(AddId, content.AddState.Text!, IsDefault: true, State: content.AddState),
                new DialogButton(CancelId, Strings.Shell_Cancel, IsDismiss: true),
            ],
            Content: content);

        // Enter on an add button that is off must not write.
        if (await _context.Dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false) == AddId && content.AddState.IsEnabled)
        {
            await AddAsync([.. content.Hits.Where(row => row.IsTicked).Select(row => row.Hit)], cancellationToken).ConfigureAwait(false);
        }
    }

    // No list and so no control for one (UI-SPEC section 9): what was checked, why nothing is offered, and the way to add a game by hand.
    private async Task ShowNothingFoundAsync(CancellationToken cancellationToken)
    {
        int table = KnownGamesCatalog.All.Count;
        string checkedText = table == 1
            ? Strings.Find_NothingBody_One
            : ShellViewModel.Format(Strings.Find_NothingBody, SizeFormat.Count(table, CultureInfo.CurrentCulture));
        var request = new DialogRequest(
            Strings.Find_NothingTitle,
            DialogSeverity.Info,
            [checkedText, Strings.Find_NothingReason],
            [
                new DialogButton(ManualId, Strings.FirstRun_Add),
                new DialogButton(CloseId, Strings.Dialog_Close, IsDefault: true, IsDismiss: true),
            ]);
        if (await _context.Dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false) == ManualId)
        {
            // Through the command, so the gate has its say and the add flow is the flow in flight.
            _context.Ui.Post(() =>
            {
                if (_addGame.Command.CanExecute(null))
                {
                    _addGame.Command.Execute(null);
                }
            });
        }
    }

    // The scan as one queued operation, with its dialog up until the operation has ended. Null means there are no results to show: the
    // queue was busy, the player cancelled, or the scan failed, which the queue reports as it does any operation that throws.
    private async Task<ScanResult?> ScanAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        var progress = new ScanProgressViewModel(_context.Ui, KnownGamesCatalog.All.Count);
        var done = new TaskCompletionSource<ScanResult?>(TaskCreationOptions.RunContinuationsAsynchronously);

        // A scan that still waits for the background check to stop is not the running operation yet, so CancelCurrent cannot reach it.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken stopped = stop.Token;
        StartResult start = _context.Engine.Queue.TryStart(new OperationRequest(
            OperationKind.Scan,
            async (_, token) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, stopped);
                try
                {
                    done.TrySetResult(await _context.Engine.ScanKnownGamesAsync(catalog, progress, linked.Token).ConfigureAwait(false));
                }
                catch (OperationCanceledException) when (linked.IsCancellationRequested)
                {
                    // Cancelled: there are no results.
                }
                finally
                {
                    progress.Close();
                    done.TrySetResult(null);
                }
            }));
        if (!start.IsStarted)
        {
            Say(Strings.Find_Busy);
            return null;
        }

        bool pressed = false;
        var request = new DialogRequest(
            Strings.Find_ScanningTitle,
            DialogSeverity.Info,
            [],
            [new DialogButton(CancelId, Strings.Shell_Cancel, IsDismiss: true, Run: () => pressed = true)],
            Content: progress);
        using var closing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<string> dialog = _context.Dialogs.ShowAsync(request, closing.Token);
        await Task.WhenAny(dialog, done.Task).ConfigureAwait(false);

        // A dialog that ended before the flow closed it was ended by the player, by the button or by Esc.
        bool endedByPlayer = dialog.IsCompleted;
        await closing.CancelAsync().ConfigureAwait(false);
        _ = await dialog.ConfigureAwait(false);

        // The button also counts when it was pressed as the scan ended.
        bool cancelled = endedByPlayer || pressed || cancellationToken.IsCancellationRequested;
        if (cancelled && !done.Task.IsCompleted)
        {
            // Only the scan itself: by now the queue may run the background check again.
            if (_context.Engine.Queue.Current.Id == start.Id)
            {
                _context.Engine.Queue.CancelCurrent();
            }

            await stop.CancelAsync().ConfigureAwait(false);
        }

        ScanResult? found = await done.Task.ConfigureAwait(false);
        if ((endedByPlayer || pressed) && !cancellationToken.IsCancellationRequested)
        {
            Say(Strings.Find_Cancelled);
        }

        // The result is set inside the operation, so the write that may follow would still find the queue busy with it.
        await _context.Engine.Queue.UserWorkEnded.ConfigureAwait(false);
        return cancelled ? null : found;
    }

    // One write for all the picks. What the list holds by then is read inside the write: a game whose id or folder is in it is left out,
    // and the player is told which (BHV-UI-046). A pick that overlaps the backup folder is left out before: the writer would refuse them all.
    private async Task AddAsync(IReadOnlyList<ScanHit> ticked, CancellationToken cancellationToken)
    {
        List<string> overlapping = [];
        List<ScanHit> picks = [];
        foreach (ScanHit hit in ticked)
        {
            if (await OverlapsAsync(hit, cancellationToken).ConfigureAwait(false))
            {
                overlapping.Add(hit.DisplayName);
            }
            else
            {
                picks.Add(hit);
            }
        }

        if (picks.Count == 0)
        {
            await _context.Dialogs.ShowAsync(LeftOutDialog(0, overlapping, []), cancellationToken).ConfigureAwait(false);
            return;
        }

        List<ScanHit> added = [];
        List<string> taken = [];
        CatalogChangeResult result = await _context.Changes
            .ApplyAsync(
                data =>
                {
                    HashSet<string> ids = new(data.Games.Select(game => game.Id), StringComparer.OrdinalIgnoreCase);
                    HashSet<string> folders = new(
                        data.Games.Select(game => _context.Engine.ResolveSaveFolder(game.SaveDirTemplate)).OfType<string>().Select(Path.TrimEndingDirectorySeparator),
                        WindowsPathComparer.Instance);
                    foreach (ScanHit hit in picks)
                    {
                        if (ids.Add(hit.GameId) && folders.Add(Path.TrimEndingDirectorySeparator(hit.ResolvedPath)))
                        {
                            added.Add(hit);
                        }
                        else
                        {
                            taken.Add(hit.DisplayName);
                        }
                    }

                    return added.Count == 0 ? null : data with
                    {
                        Games = [.. data.Games, .. added.Select(hit => new CatalogGame(hit.GameId, hit.DisplayName, _context.Engine.ToSaveTemplate(hit.ResolvedPath)))],
                    };
                },
                new CatalogEdit(CatalogEditKind.AddGames, null, picks.Count),
                cancellationToken)
            .ConfigureAwait(false);
        if (result.Outcome == CatalogChangeOutcome.Busy)
        {
            Say(Strings.Find_Busy);
        }
        else if (result.Outcome is CatalogChangeOutcome.Saved or CatalogChangeOutcome.Unchanged)
        {
            if (added.Count > 0)
            {
                // Posted after the new list, which the writer path posted before it returned. With games left out, the dialog
                // below is the one report of this act.
                _context.Ui.Post(() => ShowAdded(added, announce: taken.Count + overlapping.Count == 0));
            }

            if (taken.Count + overlapping.Count > 0)
            {
                await _context.Dialogs.ShowAsync(LeftOutDialog(added.Count, overlapping, taken), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<bool> OverlapsAsync(ScanHit hit, CancellationToken cancellationToken)
    {
        try
        {
            return GameId.Create(hit.GameId) is { } id
                && (await _context.Engine.ProbeSaveFolderAsync(_context.Engine.CurrentCatalog, id, hit.ResolvedPath, cancellationToken).ConfigureAwait(false)).Overlap is not null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // A folder that cannot be checked here stays a pick: the writer makes the same check and refuses in words.
        catch (Exception)
#pragma warning restore CA1031
        {
            return false;
        }
    }

    private static DialogRequest LeftOutDialog(int added, List<string> overlapping, List<string> taken) => new(
        added switch
        {
            0 => Strings.Find_TakenTitle_Nothing,
            1 => Strings.Find_TakenTitle_One,
            _ => ShellViewModel.Format(Strings.Find_TakenTitle, SizeFormat.Count(added, CultureInfo.CurrentCulture)),
        },
        DialogSeverity.Info,
        [overlapping.Count == 0 ? Strings.Find_TakenBody : Strings.Find_LeftOutBody],
        [new DialogButton(CloseId, Strings.Dialog_Close, IsDefault: true, IsDismiss: true)],
        Entries: overlapping.Count == 0
            ? taken
            :
            [
                .. overlapping.Select(name => ShellViewModel.Format(Strings.Find_LeftOutOverlap, name)),
                .. taken.Select(name => ShellViewModel.Format(Strings.Find_LeftOutTaken, name)),
            ]);

    // A search that would hide one of the new games is cleared, so what was just added is seen.
    private void ShowAdded(List<ScanHit> added, bool announce)
    {
        if (added.Any(hit => !hit.DisplayName.Contains(_context.Rows.SearchText, StringComparison.CurrentCultureIgnoreCase)))
        {
            _context.Rows.SearchText = string.Empty;
        }

        if (!announce)
        {
            return;
        }

        _context.Snackbar.Show(added.Count == 1
            ? ShellViewModel.Format(Strings.AddGame_Saved, added[0].DisplayName)
            : ShellViewModel.Format(Strings.Find_Added, SizeFormat.Count(added.Count, CultureInfo.CurrentCulture)));
    }

    private void Say(string text) => _context.Ui.Post(() => _context.Snackbar.Show(text));

    private void Start()
    {
        if (_context.Catalog() is not { } catalog)
        {
            return;
        }

        _context.Track(_context.Observe(() => RunAsync(catalog, CancellationToken.None)));
    }
}
