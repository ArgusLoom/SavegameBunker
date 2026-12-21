using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one guided fix of a blocked game: Change save folder (UI-SPEC section 9, APP-07). The player picks a folder and sees at once
/// whether it can be used; Use this folder stores it through <see cref="CatalogChanges"/> and the game is checked again. The game's id
/// and name never change, so its archives stay with it. The folder is looked at on resolved paths against the backup folder, and the
/// writer checks it again before it writes (T-07-39).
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

    /// <summary>
    /// Looks at <paramref name="folderText"/> as the new save folder of <paramref name="game"/> and words what it found. Only a folder that
    /// is there, can be read and overlaps no backup folder is usable. Runs off the UI thread.
    /// </summary>
    public async Task<FolderCheck> CheckAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken) =>
        (await LookAsync(catalog, game, folderText, cancellationToken).ConfigureAwait(false)).Check;

    /// <summary>
    /// Asks for the new folder of <paramref name="game"/> and stores it. Returns null when the player cancelled or pressed a Use button
    /// that was off, and the writer's result otherwise.
    /// </summary>
    /// <param name="catalog">The games list as it is shown.</param>
    /// <param name="game">The game whose save folder changes.</param>
    /// <param name="name">Its display name.</param>
    /// <param name="currentFolder">Its present save folder, for the dialog.</param>
    /// <param name="problem">What is wrong with it in words, or null.</param>
    /// <param name="cancellationToken">Closes the dialog and stops the write.</param>
    public async Task<CatalogChangeResult?> RunAsync(CatalogLoad catalog, GameId game, string name, string currentFolder, string? problem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(currentFolder);

        // What each usable check resolved, kept with the text it was for, so the folder that is stored is the one that was checked.
        ConcurrentDictionary<string, string> usable = new(StringComparer.Ordinal);
        async Task<FolderCheck> Check(string text, CancellationToken token)
        {
            Looked looked = await LookAsync(catalog, game, text, token).ConfigureAwait(false);
            if (looked.Check.Kind == FolderCheckKind.Usable && looked.Resolved is { } resolved)
            {
                usable[text.Trim()] = resolved;
            }

            return looked.Check;
        }

        var choice = new FolderChoiceViewModel(Check, current => PickAsync(name, current ?? currentFolder), _ui);
        var content = new ChangeSaveFolderViewModel(name, currentFolder, problem, choice);
        var request = new DialogRequest(
            Format(Strings.ChangeSave_Title, name),
            DialogSeverity.Info,
            [],
            [
                new DialogButton("use", Strings.FolderChoice_Use, IsDefault: true, State: choice.UseState),
                new DialogButton("cancel", Strings.Shell_Cancel, IsDismiss: true),
            ],
            Content: content);
        string answer = await _dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);

        // Enter on a Use button that is off must not store a folder nobody looked at.
        if (answer != "use" || !choice.UseState.IsEnabled || !usable.TryGetValue(choice.Folder.Trim(), out string? chosen))
        {
            return null;
        }

        string template = _engine.ToSaveTemplate(chosen);
        return await _changes
            .ApplyAsync(
                data => data with { Games = [.. data.Games.Select(entry => entry.Id == game.Value ? entry with { SaveDirTemplate = template } : entry)] },
                new CatalogEdit(CatalogEditKind.ChangeSaveFolder, name, 1),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Looked> LookAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(folderText);
        string text = folderText.Trim();
        if (text.Length == 0)
        {
            return new Looked(new FolderCheck(FolderCheckKind.None, string.Empty), null);
        }

        try
        {
            SaveFolderProbe probe = await _engine.ProbeSaveFolderAsync(catalog, game, text, cancellationToken).ConfigureAwait(false);
            if (probe.Resolved is not { } resolved)
            {
                return new Looked(new FolderCheck(FolderCheckKind.Invalid, Strings.FolderChoice_Invalid), null);
            }

            if (probe.Overlap is { } overlap)
            {
                ErrorCode code = overlap.Relation == OverlapRelation.SaveFolderContainsBackup
                    ? ErrorCode.LayoutSaveFolderContainsBackup
                    : ErrorCode.LayoutSaveFolderInsideBackup;
                return new Looked(new FolderCheck(FolderCheckKind.Overlap, Messages.Describe(OperationError.Of(code, probe.BackupFolder ?? string.Empty))), null);
            }

            if (probe.CannotCheck)
            {
                return new Looked(new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), null);
            }

            return probe.Kind switch
            {
                SaveFolderKind.Missing => new Looked(new FolderCheck(FolderCheckKind.Invalid, Strings.SaveFolder_Missing), null),
                SaveFolderKind.Unreadable => new Looked(new FolderCheck(FolderCheckKind.CannotCheck, Strings.SaveFolder_Unreadable), null),
                _ => new Looked(new FolderCheck(FolderCheckKind.Usable, Describe(probe)), resolved),
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // A failing probe (a share that went away, say) must show as a line in the dialog, not escape into an unobserved task.
        catch (Exception)
#pragma warning restore CA1031
        {
            return new Looked(new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), null);
        }
    }

    private static string Describe(SaveFolderProbe probe)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        string size = SizeFormat.Describe(probe.TotalBytes, culture);
        return probe.FileCount switch
        {
            0 => Strings.SaveFolder_FoundEmpty,
            1 => Format(Strings.SaveFolder_FoundOne, size),
            _ => Format(Strings.SaveFolder_FoundMany, SizeFormat.Count(probe.FileCount, culture), size),
        };
    }

    // The picker starts in the typed folder when it exists. The existence check runs off the UI thread.
    private async Task<string?> PickAsync(string name, string current)
    {
        string? start = await Task.Run(() => Directory.Exists(current) ? current : null);
        return await _platform.PickFolderAsync(Format(Strings.ChangeSave_PickTitle, name), start);
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private sealed record Looked(FolderCheck Check, string? Resolved);
}
