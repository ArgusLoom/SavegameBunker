using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>How a change of the games list ended.</summary>
internal enum CatalogChangeOutcome
{
    /// <summary>The change was written and the window shows the new list.</summary>
    Saved,

    /// <summary>The writer refused; a dialog said why and nothing was written.</summary>
    Refused,

    /// <summary>Another operation runs, so the change did not start.</summary>
    Busy,

    /// <summary>The operation was cancelled before it wrote anything.</summary>
    Cancelled,

    /// <summary>The operation threw; the status text says so and nothing is known to be written.</summary>
    Faulted,

    /// <summary>The change found nothing to do: nothing was written and the window shows the list the session holds.</summary>
    Unchanged,
}

/// <summary>The result of <see cref="CatalogChanges.ApplyAsync(Func{CatalogData, CatalogData?}, CatalogEdit, CancellationToken)"/>.</summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="Error">Why the writer refused, or null.</param>
internal sealed record CatalogChangeResult(CatalogChangeOutcome Outcome, OperationError? Error = null);

/// <summary>
/// The one way the window changes the games list: a queued operation of kind CatalogWrite that runs the change through the catalog
/// session's writer, shows the list the session holds afterwards, and turns every refusal into a dialog (CAT-05, T-07-24). Nothing
/// else in the window writes the file, so the writer's refusals (changed outside, damaged entries, read-only, overlap) are all
/// worded in this one place, and a refusal leaves the bytes of the file as they were.
/// </summary>
internal sealed class CatalogChanges
{
    private readonly IShellEngine _engine;
    private readonly IShellDialogs _dialogs;
    private string _catalogPath;
    private readonly Func<CatalogLoad, Task> _showCatalog;
    private readonly Action _openGamesList;

    /// <summary>
    /// Creates the service. <paramref name="showCatalog"/> shows a load in the window (the rows come from what the session holds
    /// after a change); <paramref name="openGamesList"/> opens the file in the editor.
    /// </summary>
    public CatalogChanges(IShellEngine engine, IShellDialogs dialogs, string catalogPath, Func<CatalogLoad, Task> showCatalog, Action openGamesList)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(catalogPath);
        ArgumentNullException.ThrowIfNull(showCatalog);
        ArgumentNullException.ThrowIfNull(openGamesList);
        _engine = engine;
        _dialogs = dialogs;
        _catalogPath = catalogPath;
        _showCatalog = showCatalog;
        _openGamesList = openGamesList;
    }

    /// <summary>Names the games list that is open now, after a Reopen, so the dialogs name its file.</summary>
    public void SetCatalogPath(string catalogPath)
    {
        ArgumentNullException.ThrowIfNull(catalogPath);
        _catalogPath = catalogPath;
    }

    /// <summary>
    /// The sentence that asks to repeat the refused act, from a table over <see cref="CatalogEditKind"/>. Every kind has its own
    /// words, and a kind added later fails here instead of being worded as another one.
    /// </summary>
    public static string Again(CatalogEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        return edit.Kind switch
        {
            CatalogEditKind.AddGame => Format(Strings.Edit_Again_AddGame, edit.GameName ?? string.Empty),
            CatalogEditKind.AddGames => edit.Count == 1
                ? Strings.Edit_Again_AddGames_One
                : Format(Strings.Edit_Again_AddGames, edit.Count.ToString(CultureInfo.CurrentCulture)),
            CatalogEditKind.ChangeSaveFolder => Format(Strings.Edit_Again_ChangeSaveFolder, edit.GameName ?? string.Empty),
            CatalogEditKind.RemoveGame => Format(Strings.Edit_Again_RemoveGame, edit.GameName ?? string.Empty),
            CatalogEditKind.ChangeBackupFolder => Strings.Edit_Again_ChangeBackupFolder,
            _ => throw new ArgumentOutOfRangeException(nameof(edit), edit.Kind, "This kind of change has no sentence to repeat it."),
        };
    }

    /// <summary>
    /// Applies <paramref name="change"/> to the catalog the session holds and writes the result, in a queued operation of kind
    /// CatalogWrite. A busy queue does not start it and nothing changes. A refusal is a dialog that is closed when this returns. A change
    /// that returns null found nothing to do, and nothing is written.
    /// </summary>
    public Task<CatalogChangeResult> ApplyAsync(Func<CatalogData, CatalogData?> change, CatalogEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        return ApplyAsync((data, _) => Task.FromResult(change(data)), edit, cancellationToken);
    }

    /// <summary>The same for a change that has to look at the disk first: it does so inside the operation, so nothing else starts meanwhile.</summary>
    public async Task<CatalogChangeResult> ApplyAsync(Func<CatalogData, CancellationToken, Task<CatalogData?>> change, CatalogEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(edit);
        var done = new TaskCompletionSource<Written>(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult start = _engine.Queue.TryStart(new OperationRequest(OperationKind.CatalogWrite, (_, token) => RunAsync(change, edit, done, token)));
        if (!start.IsStarted)
        {
            return new CatalogChangeResult(CatalogChangeOutcome.Busy);
        }

        Written written;
        try
        {
            written = await done.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new CatalogChangeResult(CatalogChangeOutcome.Cancelled);
        }
#pragma warning disable CA1031 // The queue reports the fault to the status text; here it only has to end this wait.
        catch (Exception)
#pragma warning restore CA1031
        {
            return new CatalogChangeResult(CatalogChangeOutcome.Faulted);
        }

        if (written is { Result: null, ListReplaced: false })
        {
            await _showCatalog(_engine.CurrentCatalog).ConfigureAwait(false);
            return new CatalogChangeResult(CatalogChangeOutcome.Unchanged);
        }

        if (written.Result is { IsSaved: true })
        {
            await _showCatalog(_engine.CurrentCatalog).ConfigureAwait(false);
            return new CatalogChangeResult(CatalogChangeOutcome.Saved);
        }

        OperationError error = written.Result?.Error ?? OperationError.Of(ErrorCode.CatalogChangedExternally, _catalogPath);
        if (error.Code == ErrorCode.CatalogChangedExternally)
        {
            // The session reloaded the file before it refused: the window shows what is on disk now.
            await _showCatalog(_engine.CurrentCatalog).ConfigureAwait(false);
        }

        await _dialogs.ShowAsync(RefusalDialog(error, written.Result?.DamagedLines ?? [], edit), cancellationToken).ConfigureAwait(false);
        return new CatalogChangeResult(CatalogChangeOutcome.Refused, error);
    }

    // The body of the operation. The result, or the failure that stopped it, reaches the caller through the task; a failure is
    // thrown again so the queue reports it to the status text as it does for any operation.
    private async Task RunAsync(Func<CatalogData, CancellationToken, Task<CatalogData?>> change, CatalogEdit edit, TaskCompletionSource<Written> done, CancellationToken token)
    {
        try
        {
            CatalogData held = _engine.CurrentCatalog.Data;
            CatalogData? changed = await change(held, token).ConfigureAwait(false);

            // A Refresh or a Reopen that was still reading may have put another list into the session while the change looked at the disk.
            // Written now, the games of the list before would replace the ones of the list that is open.
            done.TrySetResult(
                !ReferenceEquals(held, _engine.CurrentCatalog.Data) ? new Written(null, ListReplaced: true)
                : changed is null ? new Written(null, ListReplaced: false)
                : new Written(await _engine.SaveCatalogAsync(changed, edit, token).ConfigureAwait(false), ListReplaced: false));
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
    }

    // How the write ended: the writer's answer, or null when nothing was handed to it, because the change found nothing to do or because the
    // session held another list by then.
    private sealed record Written(CatalogSaveResult? Result, bool ListReplaced);

    private DialogRequest RefusalDialog(OperationError error, IReadOnlyList<int> damagedLines, CatalogEdit edit)
    {
        string file = Path.GetFileName(_catalogPath);
        switch (error.Code)
        {
            case ErrorCode.CatalogChangedExternally:
                return new DialogRequest(
                    Strings.Dialog_ChangedOutside_Title,
                    DialogSeverity.Warning,
                    [Messages.Describe(OperationError.Of(error.Code, file)) + " " + Again(edit)],
                    [OpenGamesListButton(isDefault: false), CloseButton(isDefault: true)]);

            case ErrorCode.CatalogHasDamagedEntries:
                string lines = damagedLines.Count > 0
                    ? string.Join(", ", damagedLines.Select(line => Format(Strings.CatalogDamagedLine, line.ToString(CultureInfo.CurrentCulture))))
                    : Strings.CatalogDamagedLine_Unknown;
                return new DialogRequest(
                    Strings.Dialog_DamagedEntries_Title,
                    DialogSeverity.Warning,
                    [Messages.Describe(OperationError.Of(error.Code, file, lines))],
                    [OpenGamesListButton(isDefault: true), CloseButton(isDefault: false)]);

            case ErrorCode.LayoutSaveFolderContainsBackup or ErrorCode.LayoutSaveFolderInsideBackup when edit.Kind == CatalogEditKind.ChangeBackupFolder:
                // The texts of these codes speak to a save folder field; a backup folder gets its own words.
                return new DialogRequest(
                    Strings.Dialog_CatalogNotSaved_Title,
                    DialogSeverity.Error,
                    [Format(Strings.Dialog_BackupFolderOverlap, error.Arguments.Count > 0 ? error.Arguments[0] : string.Empty)],
                    [CloseButton(isDefault: true)]);

            default:
                return new DialogRequest(
                    Strings.Dialog_CatalogNotSaved_Title,
                    DialogSeverity.Error,
                    // Find games adds several games in one write, so it says that they all have to be added again.
                    [edit.Kind == CatalogEditKind.AddGames ? Messages.Describe(error) + " " + Again(edit) : Messages.Describe(error)],
                    [CloseButton(isDefault: true)]);
        }
    }

    private DialogButton OpenGamesListButton(bool isDefault) =>
        new("open", Strings.Dialog_OpenGamesList, IsDefault: isDefault, Closes: false, Run: _openGamesList);

    private static DialogButton CloseButton(bool isDefault) => new("close", Strings.Dialog_Close, IsDefault: isDefault, IsDismiss: true);

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
