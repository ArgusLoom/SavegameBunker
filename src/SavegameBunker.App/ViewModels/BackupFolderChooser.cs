using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Catalog;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the live check of a folder text found.</summary>
internal enum FolderCheckKind
{
    /// <summary>Nothing typed yet.</summary>
    None,

    /// <summary>The folder can be used.</summary>
    Usable,

    /// <summary>The folder overlaps the save folder of a game.</summary>
    Overlap,

    /// <summary>The text is not a folder path the engine can use.</summary>
    Invalid,

    /// <summary>The check itself failed.</summary>
    CannotCheck,
}

/// <summary>The answer of the live check: what it found and the status line worded for it.</summary>
/// <param name="Kind">What was found.</param>
/// <param name="Text">The status line, or empty for <see cref="FolderCheckKind.None"/>.</param>
internal sealed record FolderCheck(FolderCheckKind Kind, string Text);

/// <summary>
/// Asks the player for the backup folder: the first-backup dialog, the picker, and the live check of the typed folder against every
/// save folder. 07-11 uses it again for a later change of the folder. It picks and describes; it writes nothing, and no volume
/// or drive type decides anything here (SPEC, Backup destination).
/// </summary>
internal sealed class BackupFolderChooser
{
    private readonly IShellEngine _engine;
    private readonly IShellPlatform _platform;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;

    /// <summary>Creates the chooser over the engine, the platform's picker, the dialog host and the dispatcher.</summary>
    public BackupFolderChooser(IShellEngine engine, IShellPlatform platform, IShellDialogs dialogs, IUiDispatcher ui)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        _engine = engine;
        _platform = platform;
        _dialogs = dialogs;
        _ui = ui;
    }

    /// <summary>The text the catalog stores for a chosen folder: the folder with forward slashes (a doubled backslash is JSON's one hazard).</summary>
    public static string ToStoredText(string folder) => folder;

    /// <summary>Looks at <paramref name="folderText"/> against the games of <paramref name="catalog"/> and words what it found.</summary>
    public Task<FolderCheck> CheckAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken)
    {
        _ = _engine;
        return Task.FromResult(new FolderCheck(FolderCheckKind.Invalid, string.Empty));
    }

    /// <summary>Shows the first-backup dialog; returns the text to store, or null when the player cancelled.</summary>
    public Task<string?> ChooseAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        _ = (_platform, _dialogs, _ui);
        return Task.FromResult<string?>(null);
    }
}
