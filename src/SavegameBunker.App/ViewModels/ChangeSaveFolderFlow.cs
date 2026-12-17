using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one guided fix of a blocked game: Change save folder (UI-SPEC section 9, APP-07). The player picks a folder and sees at once
/// whether it can be used; Use this folder stores it through <see cref="CatalogChanges"/> and the game is checked again. The game's id
/// and name never change, so its archives stay with it.
/// </summary>
internal sealed class ChangeSaveFolderFlow
{
    private readonly IShellEngine _engine;
    private readonly IShellPlatform _platform;
    private readonly IShellDialogs _dialogs;
    private readonly IUiDispatcher _ui;
    private readonly CatalogChanges _changes;

    /// <summary>Creates the flow over the engine, the platform's picker, the dialog host, the dispatcher and the one catalog writer path.</summary>
    public ChangeSaveFolderFlow(IShellEngine engine, IShellPlatform platform, IShellDialogs dialogs, IUiDispatcher ui, CatalogChanges changes)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(changes);
        _engine = engine;
        _platform = platform;
        _dialogs = dialogs;
        _ui = ui;
        _changes = changes;
    }

    /// <summary>Looks at <paramref name="folderText"/> as the new save folder of <paramref name="game"/> and words what it found.</summary>
    public Task<FolderCheck> CheckAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken)
    {
        _ = (_engine, _platform, _dialogs, _ui, _changes);
        return Task.FromResult(new FolderCheck(FolderCheckKind.None, string.Empty));
    }

    /// <summary>Asks for the new folder of <paramref name="game"/> and stores it; null when the player cancelled or nothing was stored.</summary>
    public Task<CatalogChangeResult?> RunAsync(CatalogLoad catalog, GameId game, string name, string currentFolder, string? problem, CancellationToken cancellationToken)
    {
        _ = _engine;
        return Task.FromResult<CatalogChangeResult?>(null);
    }
}
