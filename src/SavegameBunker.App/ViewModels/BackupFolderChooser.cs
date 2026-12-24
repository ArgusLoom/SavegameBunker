using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the live check of a folder text found.</summary>
internal enum FolderCheckKind
{
    /// <summary>Nothing typed yet.</summary>
    None,

    /// <summary>The folder can be used.</summary>
    Usable,

    /// <summary>The folder can be used, and the line says what the player should know first.</summary>
    UsableWithWarning,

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
    public static string ToStoredText(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return folder.Trim().Replace('\\', '/');
    }

    /// <summary>
    /// Looks at <paramref name="folderText"/> against the games of <paramref name="catalog"/> and words what it found. Only an overlap
    /// with a save folder refuses a folder; the drive line is information, and a folder on the drive of the saves reads like any other.
    /// </summary>
    public async Task<FolderCheck> CheckAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(folderText);
        string text = folderText.Trim();
        if (text.Length == 0)
        {
            return new FolderCheck(FolderCheckKind.None, string.Empty);
        }

        try
        {
            FolderProbe probe = await _engine.ProbeFolderAsync(catalog, text, cancellationToken).ConfigureAwait(false);
            if (probe.Resolved is not { } resolved)
            {
                return new FolderCheck(FolderCheckKind.Invalid, SaveFolderCheck.NoFolder(probe.UnknownVariable));
            }

            if (probe.Overlap is { } overlap)
            {
                string template = overlap.Relation == OverlapRelation.SaveFolderContainsBackup
                    ? Strings.FolderChoice_OverlapInside
                    : Strings.FolderChoice_OverlapContains;
                return new FolderCheck(FolderCheckKind.Overlap, Format(template, text, overlap.GameName));
            }

            return new FolderCheck(FolderCheckKind.Usable, DescribeDrive(resolved));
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

    /// <summary>Shows the first-backup dialog; returns the text to store, or null when the player cancelled.</summary>
    public async Task<string?> ChooseAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var content = new FolderChoiceViewModel((text, token) => CheckAsync(catalog, text, token), PickAsync, _ui);
        var request = new DialogRequest(
            Strings.FolderChoice_Title,
            DialogSeverity.Info,
            [Strings.FolderChoice_Body],
            [
                new DialogButton("use", Strings.FolderChoice_Use, IsDefault: true, State: content.UseState),
                new DialogButton("cancel", Strings.Shell_Cancel, IsDismiss: true),
            ],
            Content: content);
        string answer = await _dialogs.ShowAsync(request, cancellationToken).ConfigureAwait(false);
        content.StopCheck();

        // Enter on a Use button that is off must not store a folder nobody checked.
        return answer == "use" && content.UseState.IsEnabled ? ToStoredText(content.Folder) : null;
    }

    // The picker starts in the typed folder when it exists, else where DriveHints suggests. The existence check runs off the UI thread.
    private async Task<string?> PickAsync(string? current)
    {
        string? start = null;
        if (!string.IsNullOrWhiteSpace(current))
        {
            start = await Task.Run(() => Directory.Exists(current) ? current : null);
        }

        return await _platform.PickFolderAsync(Strings.FolderChoice_PickTitle, start);
    }

    // "E: · USB drive · 1.1 TB free", each part left out when it is not known. Display only; nothing decides on it.
    private string DescribeDrive(string resolvedFolder)
    {
        List<string> parts = [];
        if (_platform.InspectDrive(resolvedFolder) is { } drive)
        {
            parts.Add(drive.Root);
            string? kind = drive.Kind switch
            {
                DriveKind.Fixed => Strings.Drive_Fixed,
                DriveKind.Removable => Strings.Drive_Removable,
                DriveKind.Network => Strings.Drive_Network,
                _ => null,
            };
            if (kind is not null)
            {
                parts.Add(kind);
            }
        }

        if (_engine.FreeSpaceOf(resolvedFolder) is { } free)
        {
            parts.Add(Format(Strings.FolderChoice_Free, SizeFormat.Describe(free, CultureInfo.CurrentCulture)));
        }

        return string.Join(" · ", parts);
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
