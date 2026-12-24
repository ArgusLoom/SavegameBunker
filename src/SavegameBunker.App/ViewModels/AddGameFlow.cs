using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Add a game (UI-SPEC section 9, APP-13): the player names a game and picks its save folder, sees at once whether the folder can be
/// used, and Add game writes it through <see cref="CatalogChanges"/>; the new row is selected. The folder is checked on resolved paths
/// with the new game as one more game beside the list, and the writer checks it again before it writes (CAT-03, CAT-04).
/// </summary>
internal sealed class AddGameFlow
{
    private readonly ShellContext _context;

    /// <summary>Creates the flow and its command over the shell's services.</summary>
    public AddGameFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        Command = context.Gate.MakeStart<string>(Start, _ => context.Catalog() is { Fatal: null });
    }

    /// <summary>Opens the dialog. The parameter is a save folder to start with, or null.</summary>
    public RelayCommand<object> Command { get; }

    /// <summary>Asks for the game and stores it. Cancel, and an Add game that is off, write nothing.</summary>
    /// <param name="catalog">The games list as it is shown.</param>
    /// <param name="folder">A save folder the field starts with, or null.</param>
    /// <param name="cancellationToken">Closes the dialog and stops the write.</param>
    public async Task RunAsync(CatalogLoad catalog, string? folder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        AddGameViewModel? content = null;

        // What each usable check resolved, kept with the text it was for, so the folder that is stored is the one that was checked.
        ConcurrentDictionary<string, string> usable = new(StringComparer.Ordinal);
        GameId unused = UnusedId(catalog);
        async Task<FolderCheck> Check(string text, CancellationToken token)
        {
            string typed = text.Trim();
            try
            {
                SaveFolderProbe probe = await _context.Engine.ProbeSaveFolderAsync(catalog, unused, typed, token).ConfigureAwait(false);
                (FolderCheck check, string? resolved) = SaveFolderCheck.Describe(probe);

                // D-03: the folder of a taken suggestion may not exist yet. Only the very text that was checked counts, and only when
                // nothing else is wrong with it.
                if (probe is { Resolved: { } missing, Kind: SaveFolderKind.Missing, Overlap: null, CannotCheck: false }
                    && WindowsPathComparer.Instance.Equals(typed, content?.SuggestedFolder))
                {
                    (check, resolved) = (SaveFolderCheck.Usable(probe, Strings.AddGame_NotSavedYet), missing);
                }

                if (resolved is not null)
                {
                    usable[typed] = resolved;
                }

                return check;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
#pragma warning disable CA1031 // A failing probe (a share that went away, say) must show as a line in the dialog, not escape into an unobserved task.
            catch (Exception)
#pragma warning restore CA1031
            {
                return new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck);
            }
        }

        var choice = new FolderChoiceViewModel(Check, PickAsync, _context.Ui);

        // One look at the backup folder itself, so a drive that is away costs one wait and not one for every letter typed.
        var backupRoot = new Lazy<string?>(() =>
            _context.Engine.ResolveBackupRoot(catalog) is { IsSuccess: true, Value: { } root } && _context.Engine.ProbeRoot(root) == BackupRootPresence.Available ? root : null);
        content = new AddGameViewModel(catalog.Data.Games.Select(game => game.Id), choice, _context.Platform)
        {
            CountBackups = (id, tell) => _ = Task.Run(() =>
            {
                int count = backupRoot.Value is { } root ? _context.Engine.ListArchives(root, GameId.Create(id)!).Archives.Count : 0;
                _context.Ui.Post(() => tell(count));
            }),
        };
        using var probing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        content.Probing = FindOnThisPcAsync(catalog, content, probing.Token);
        if (folder is not null)
        {
            choice.Folder = folder;
        }

        var request = new DialogRequest(
            Strings.AddGame_Title,
            DialogSeverity.Info,
            [],
            [
                new DialogButton("add", Strings.AddGame_Add, IsDefault: true, State: content.AddState),
                new DialogButton("cancel", Strings.Shell_Cancel, IsDismiss: true),
            ],
            Content: content);
        string answer = await _context.Dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);
        await probing.CancelAsync().ConfigureAwait(false);
        choice.StopCheck();

        // Enter on an Add game that is off must not store a game nobody checked.
        if (answer != "add" || !content.AddState.IsEnabled || !usable.TryGetValue(choice.Folder.Trim(), out string? chosen))
        {
            return;
        }

        string name = content.Name.Trim();
        string id = content.Id;
        string template = _context.Engine.ToSaveTemplate(chosen);
        CatalogChangeResult result = await _context.Changes
            .ApplyAsync(
                data => data.Games.Any(game => string.Equals(game.Id, id, StringComparison.OrdinalIgnoreCase))
                    ? null
                    : data with { Games = [.. data.Games, new CatalogGame(id, name, template)] },
                new CatalogEdit(CatalogEditKind.AddGame, name, 1),
                cancellationToken)
            .ConfigureAwait(false);
        if (result.Outcome == CatalogChangeOutcome.Saved)
        {
            // Posted after the new list, which the writer path posted before it returned.
            _context.Ui.Post(() => ShowAdded(GameId.Create(id)!, name));
        }
        else if (result.Outcome == CatalogChangeOutcome.Unchanged)
        {
            // The list gained this id while the dialog was open.
            await _context.Dialogs
                .ShowAsync(
                    new DialogRequest(
                        Strings.Dialog_CatalogNotSaved_Title,
                        DialogSeverity.Warning,
                        [Strings.AddGame_Similar],
                        [new DialogButton("close", Strings.Dialog_Close, IsDefault: true, IsDismiss: true)]),
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    // Asks once which known games have their save folder on this PC, and where the games of the list keep theirs. Without an answer the
    // suggestions stay ranked without "found" and show no folder.
    private async Task FindOnThisPcAsync(CatalogLoad catalog, AddGameViewModel content, CancellationToken cancellationToken)
    {
        try
        {
            (IReadOnlyList<KnownGamePlace> places, List<string> folders) = await Task.Run(
                    async () => (
                        await _context.Engine.ProbeKnownGamesAsync(cancellationToken).ConfigureAwait(false),
                        catalog.Data.Games.Select(game => _context.Engine.ResolveSaveFolder(game.SaveDirTemplate)).OfType<string>().ToList()),
                    cancellationToken)
                .ConfigureAwait(false);
            _context.Ui.Post(() => content.SetPlaces(places, folders));
        }
        catch (OperationCanceledException)
        {
            // The dialog was closed first.
        }
#pragma warning disable CA1031 // The suggestions are a help: a probe that fails must not end the dialog or escape into an unobserved task.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private void Start(string? folder)
    {
        if (_context.Catalog() is not { } catalog)
        {
            return;
        }

        _context.Track(_context.Observe(() => RunAsync(catalog, folder, CancellationToken.None)));
    }

    // A search that would hide the new game is cleared, so the game that was just added is seen and selected.
    private void ShowAdded(GameId game, string name)
    {
        if (!name.Contains(_context.Rows.SearchText, StringComparison.CurrentCultureIgnoreCase))
        {
            _context.Rows.SearchText = string.Empty;
        }

        _context.Rows.SelectOnly(game);
        _context.Snackbar.Show(ShellViewModel.Format(Strings.AddGame_Saved, name));
    }

    // The check needs an id for the game that does not exist yet. Any id outside the list gives the same verdict: a folder that overlaps
    // an archive folder under the backup folder overlaps the backup folder itself.
    private static GameId UnusedId(CatalogLoad catalog)
    {
        string id = "new-game";
        for (int number = 2; catalog.Data.Games.Any(game => string.Equals(game.Id, id, StringComparison.OrdinalIgnoreCase)); number++)
        {
            id = string.Create(CultureInfo.InvariantCulture, $"new-game-{number}");
        }

        return GameId.Create(id)!;
    }

    // The picker starts in the typed folder when it exists. The existence check runs off the UI thread.
    private async Task<string?> PickAsync(string? current)
    {
        string? start = await Task.Run(() => Directory.Exists(current) ? current : null);
        return await _context.Platform.PickFolderAsync(Strings.AddGame_PickTitle, start);
    }
}
