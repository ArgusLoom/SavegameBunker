using System.IO;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Remove from list (UI-SPEC section 9, APP-13): the player is asked, with Cancel as the default, and the game leaves the games list
/// through <see cref="CatalogChanges"/>. Nothing else is written, so the saves and the backups of the game stay as they are. The
/// selection is moved by the list itself when the new list is shown (UI-SPEC section 12.1), from what it holds at that moment.
/// </summary>
internal sealed class RemoveGameFlow
{
    private readonly ShellContext _context;

    /// <summary>Creates the flow and its command over the shell's services.</summary>
    public RemoveGameFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        Command = context.Gate.MakeStart<RowViewModel>(Start, row => context.Catalog() is { Fatal: null } && row is not null);
    }

    /// <summary>Asks and removes. The parameter is the row of the game.</summary>
    public RelayCommand<object> Command { get; }

    /// <summary>Asks, and removes the game from the games list. Cancel writes nothing.</summary>
    /// <param name="catalog">The games list as it is shown.</param>
    /// <param name="game">The game to remove.</param>
    /// <param name="name">Its name, for the words.</param>
    /// <param name="cancellationToken">Closes the dialog and stops the write.</param>
    public async Task RunAsync(CatalogLoad catalog, GameId game, string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);

        if (catalog.Data.Games.FirstOrDefault(entry => IsGame(entry, game))?.SaveDirTemplate is not { } template)
        {
            return;
        }

        (string saves, string? backups) = await Task.Run(() => Folders(catalog, game, template), cancellationToken).ConfigureAwait(false);
        var request = new DialogRequest(
            ShellViewModel.Format(Strings.Remove_Title, name),
            DialogSeverity.Info,
            [backups is null ? ShellViewModel.Format(Strings.Remove_BodyNoBackups, saves) : ShellViewModel.Format(Strings.Remove_Body, saves, backups)],
            [
                new DialogButton("remove", Strings.Remove_Confirm),
                new DialogButton("cancel", Strings.Shell_Cancel, IsDefault: true, IsDismiss: true),
            ]);
        if (await _context.Dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false) != "remove")
        {
            return;
        }

        CatalogChangeResult result = await _context.Changes
            .ApplyAsync(
                data => data with { Games = [.. data.Games.Where(entry => !IsGame(entry, game))] },
                new CatalogEdit(CatalogEditKind.RemoveGame, name, 1),
                cancellationToken)
            .ConfigureAwait(false);
        if (result.Outcome == CatalogChangeOutcome.Saved)
        {
            _context.Ui.Post(() => _context.Snackbar.Show(ShellViewModel.Format(Strings.Remove_Saved, name)));
        }
    }

    private static bool IsGame(CatalogGame entry, GameId game) => string.Equals(entry.Id, game.Value, StringComparison.OrdinalIgnoreCase);

    // Where the saves and the backups of the game are. A folder that cannot be worked out shows as the games list has it; without a
    // backup folder there is none to name.
    private (string Saves, string? Backups) Folders(CatalogLoad catalog, GameId game, string template)
    {
        Result<string> root = _context.Engine.ResolveBackupRoot(catalog);
        return (_context.Engine.ResolveSaveFolder(template) ?? template, root.IsSuccess ? Path.Combine(root.Value!, game.Value) : null);
    }

    private void Start(RowViewModel? row)
    {
        if (row is null || _context.Catalog() is not { } catalog)
        {
            return;
        }

        GameId game = row.Id;
        string name = row.Name;
        _context.Track(_context.Observe(() => RunAsync(catalog, game, name, CancellationToken.None)));
    }
}
