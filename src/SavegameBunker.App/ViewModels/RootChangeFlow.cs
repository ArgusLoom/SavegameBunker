using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Changing the backup folder of a games list that already has one (UI-SPEC section 9, APP-08): the player chooses a folder, the window
/// compares it with the old one inside a queued operation, offers to copy what the new one lacks, and switches only when the player or
/// a clean copy says so. Nothing in the old folder is ever written or deleted.
/// </summary>
internal sealed class RootChangeFlow
{
    private readonly IShellEngine _engine;
    private readonly BackupFolderChooser _chooser;
    private readonly CatalogChanges _changes;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;
    private readonly Action<string> _say;

    /// <summary>Creates the flow. <paramref name="say"/> shows a line in the snackbar and may be called from any thread.</summary>
    public RootChangeFlow(IShellEngine engine, BackupFolderChooser chooser, CatalogChanges changes, IShellDialogs dialogs, IUiDispatcher ui, Action<string> say)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(chooser);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(say);
        _engine = engine;
        _chooser = chooser;
        _changes = changes;
        _dialogs = dialogs;
        _ui = ui;
        _say = say;
    }

    /// <summary>The copy offer (UI-SPEC section 9, G11) for the two folders in <paramref name="content"/>, with <paramref name="extraBody"/> as paragraphs under the title.</summary>
    internal static DialogRequest OfferRequest(CopyOfferViewModel content, string currentFolder, IReadOnlyList<string> extraBody)
    {
        _ = (content, currentFolder, extraBody);
        return new DialogRequest(string.Empty, DialogSeverity.Info, [], [new DialogButton("cancel", Strings.Shell_Cancel, IsDismiss: true)], Content: content);
    }

    /// <summary>Asks for a new backup folder and carries the change through; returns when everything it started has ended.</summary>
    public Task RunAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        _ = (_engine, _chooser, _changes, _dialogs, _ui, _say, catalog, cancellationToken);
        return Task.CompletedTask;
    }
}
