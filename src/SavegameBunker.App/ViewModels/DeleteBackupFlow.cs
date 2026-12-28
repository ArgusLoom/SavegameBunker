using System.IO;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Delete one backup from the Backups card (UI-SPEC section 9, APP-13): the player is asked, with Cancel as the default, and the delete
/// runs as its own queue operation (D-05). No backup of a game is deleted while a restore of it is, or may be, unfinished, because its
/// safety copy is one of those backups (D-02). The journals are read before the question, so the player learns why nothing can be
/// deleted, and again inside the operation, which is the check that protects the data. Both refuse when they cannot tell.
/// </summary>
internal sealed class DeleteBackupFlow
{
    private const string DeleteId = "delete";

    private readonly ShellContext _context;

    /// <summary>Creates the flow and its command over the shell's services.</summary>
    public DeleteBackupFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        Command = context.Gate.MakeStart<BackupEntry>(Start, entry => context.Catalog() is { Fatal: null } && entry is not null && context.Rows.BackupFolderReachable);
    }

    // Whether a restore of the game is open: no, yes, or nobody can say.
    private enum Restore
    {
        None,
        Unfinished,
        Unknown,
    }

    /// <summary>Asks and deletes. The parameter is the <see cref="BackupEntry"/> of the pane.</summary>
    public RelayCommand<object> Command { get; }

    /// <summary>Refuses, or asks and deletes the backup. Call it on the UI thread: it reads the window's restore lock and backup list before the first await.</summary>
    /// <param name="catalog">The games list as it was shown when the button was pressed.</param>
    /// <param name="game">The game of the backup.</param>
    /// <param name="name">Its name, for the words.</param>
    /// <param name="entry">The backup as the pane listed it.</param>
    /// <param name="cancellationToken">Closes the dialog; a delete that has started is cancelled through the queue.</param>
    public async Task RunAsync(CatalogLoad catalog, GameId game, string name, BackupEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(entry);

        bool isOnly = !_context.Detail.Backups.Any(other => other.Archive.Game == game && other.Archive.FullPath != entry.Archive.FullPath);
        bool hasNoSaves = _context.Rows.Find(game)?.State.Kind == GameStateKind.NoSaves;
        Restore restore = _context.Rows.IsRestoreLocked(game)
            ? Restore.Unfinished
            : await ReadJournalsAsync(game, cancellationToken).ConfigureAwait(false);
        if (restore != Restore.None)
        {
            await RefuseAsync(restore, name, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (await _context.Dialogs.ShowAsync(Question(name, entry, isOnly, hasNoSaves), cancellationToken).ConfigureAwait(false) != DeleteId)
        {
            return;
        }

        var run = new Run();
        StartResult started = _context.Engine.Queue.TryStart(new OperationRequest(
            OperationKind.Delete,
            async (context, token) =>
            {
                try
                {
                    await DeleteAsync(context, catalog, game, entry.Archive.FullPath, run, token).ConfigureAwait(false);
                }
                finally
                {
                    run.Done.TrySetResult();
                }
            }));
        if (!started.IsStarted)
        {
            _context.Ui.Post(() => _context.Snackbar.Show(Strings.Delete_Busy));
            return;
        }

        await run.Done.Task.ConfigureAwait(false);
        await _context.Engine.Queue.UserWorkEnded.ConfigureAwait(false);
        if (run.Refused != Restore.None)
        {
            await RefuseAsync(run.Refused, name, cancellationToken).ConfigureAwait(false);
            return;
        }

        // No result: cancelled before the delete, or the operation faulted and the queue has reported it.
        if (run.Result is not { IsCancelled: false } result)
        {
            return;
        }

        _context.Ui.Post(() => _context.Detail.Relist(game));
        if (result.IsSuccess)
        {
            _context.Ui.Post(() => _context.Snackbar.Show(ShellViewModel.Format(Strings.Delete_Done, entry.DateText)));
            return;
        }

        await _context.Dialogs
            .ShowAsync(Notice(ShellViewModel.Format(Strings.Delete_Failed_Title, name), DialogSeverity.Error, result.Error!.Code == ErrorCode.ArchiveUnreadable ? Strings.Delete_NoAccess : Messages.Describe(result.Error)), cancellationToken)
            .ConfigureAwait(false);
    }

    // The calm second sentence is for a player who has something left; for the last backup it is a line of its own that says so.
    private static DialogRequest Question(string name, BackupEntry entry, bool isOnly, bool hasNoSaves) =>
        new(
            ShellViewModel.Format(Strings.Delete_Title, entry.DateText),
            DialogSeverity.Danger,
            [ShellViewModel.Format(Strings.Delete_Body, entry.SizeText, name, Path.GetDirectoryName(entry.Archive.FullPath) ?? entry.Archive.FullPath),
                .. isOnly ? [ShellViewModel.Format(hasNoSaves ? Strings.Delete_OnlyBackupNoSaves : Strings.Delete_OnlyBackup, name)] : Array.Empty<string>()],
            [
                new DialogButton(DeleteId, Strings.Delete_Confirm, DialogButtonRole.Danger),
                new DialogButton("cancel", Strings.Shell_Cancel, IsDefault: true, IsDismiss: true),
            ],
            Note: isOnly ? null : hasNoSaves ? Strings.Delete_BodyOthersNoSaves : Strings.Delete_BodyOthers,
            NoteBelowBody: true);

    private static DialogRequest Notice(string title, DialogSeverity severity, string body) =>
        new(title, severity, [body], [new DialogButton("close", Strings.Dialog_Close, IsDefault: true, IsDismiss: true)]);

    private Task<string> RefuseAsync(Restore restore, string name, CancellationToken cancellationToken) =>
        _context.Dialogs.ShowAsync(
            restore == Restore.Unfinished
                ? Notice(ShellViewModel.Format(Strings.Delete_LockedTitle, name), DialogSeverity.Warning, Strings.Delete_LockedBody)
                : Notice(ShellViewModel.Format(Strings.Delete_CannotCheckTitle, name), DialogSeverity.Warning, Strings.Delete_CannotCheckBody),
            cancellationToken);

    // Inside the operation: the journals once more, then the delete, then the check of the game. No read of the window here.
    private async Task DeleteAsync(OperationContext context, CatalogLoad catalog, GameId game, string archivePath, Run run, CancellationToken cancellationToken)
    {
        context.SetCurrentGame(game);
        Restore restore = await ReadJournalsAsync(game, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (restore != Restore.None)
        {
            run.Refused = restore;
            return;
        }

        run.Result = await _context.Engine.DeleteArchiveAsync(catalog, game, archivePath, cancellationToken).ConfigureAwait(false);

        // A cancel from here on stops the check only; what was deleted stays said. The row still shows the state from before the
        // delete then, which may name the backup that is gone, so the background check looks at the game again.
        bool isChecked = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _context.Sweep.CheckAfterWorkAsync(context, catalog, game, cancellationToken).ConfigureAwait(false);
            isChecked = true;
        }
        finally
        {
            if (!isChecked)
            {
                _context.Sweep.CheckAgain(game);
            }
        }
    }

    // Fail closed (D-02): a journal that cannot be read, or that the reader refuses, names no game, so it may be a restore of this
    // one. A journal that was never published is older than the first change a restore makes and protects nothing.
#pragma warning disable CA1031 // Whatever a read of the journals throws means the same: nobody can say, so nothing is deleted.
    private async Task<Restore> ReadJournalsAsync(GameId game, CancellationToken cancellationToken)
    {
        try
        {
            RecoveryScan scan = await Task.Run(() => _context.Engine.ScanRecoveryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
            if (scan.Entries.Any(entry => entry.Plan?.Game == game))
            {
                return Restore.Unfinished;
            }

            return !scan.Readable || scan.Entries.Any(entry => entry.Unreadable || entry.Condition == JournalCondition.Invalid)
                ? Restore.Unknown
                : Restore.None;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Restore.Unknown;
        }
    }
#pragma warning restore CA1031

    private void Start(BackupEntry? entry)
    {
        if (entry is null || _context.Rows.SelectedRow is not { } row || _context.Catalog() is not { } catalog)
        {
            return;
        }

        GameId game = row.Id;
        string name = row.Name;
        _context.Track(_context.Observe(() => RunAsync(catalog, game, name, entry, CancellationToken.None)));
    }

    // What the operation hands back to the flow; written inside it, read after Done.
    private sealed class Run
    {
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Restore Refused { get; set; }

        public Result<string>? Result { get; set; }
    }
}
