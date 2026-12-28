using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// What the sweep learned about the backup root: its path as the catalog resolved it, whether it can be reached, and the
/// free space of its volume (UI-SPEC section 7; PA-14).
/// </summary>
/// <param name="Path">The resolved backup folder, or null when none is chosen.</param>
/// <param name="Presence">What the folder is like, or null while it has not been probed yet.</param>
/// <param name="FreeBytes">The free bytes of the volume, or null when unknown (a share, an offline drive).</param>
internal sealed record RootInfo(string? Path, BackupRootPresence? Presence, long? FreeBytes);

/// <summary>
/// The status bar's words: the backup folder with its free space, or why there is none, and the games list. Every full
/// path is a tooltip and a long path is cut at its front, so the end that tells folders apart stays (UI-SPEC sections 7
/// and 10). It reads nothing itself: the free space comes with the root probe the sweep makes inside the queue (PA-14).
/// </summary>
internal sealed partial class StatusBarViewModel : ObservableObject
{
    // How many characters of a path the bar shows before the front is cut.
    private const int MaxPathCharacters = 48;

    /// <summary>Creates the bar for the games list at <paramref name="catalogPath"/>.</summary>
    public StatusBarViewModel(string catalogPath)
    {
        ArgumentNullException.ThrowIfNull(catalogPath);
        FolderText = Strings.StatusBar_NotChosen;
        FolderTooltip = string.Empty;
        DriveIconName = "HardDrive20";
        GamesListText = Format(Strings.StatusBar_GamesList, CutAtFront(System.IO.Path.GetFileName(catalogPath)));
        GamesListTooltip = DisplayPath(catalogPath);
    }

    /// <summary>"Backups: E:\SaveBackups · 1.1 TB free", "not chosen yet" or "Drive not connected".</summary>
    [ObservableProperty]
    public partial string FolderText { get; private set; }

    /// <summary>The full path of the backup folder, for the tooltip; empty when none is chosen.</summary>
    [ObservableProperty]
    public partial string FolderTooltip { get; private set; }

    /// <summary>True when the backup folder's drive is not connected: the icon and the words turn red.</summary>
    [ObservableProperty]
    public partial bool IsDriveMissing { get; private set; }

    /// <summary>The icon of the backup folder: a drive, or a plug that is out.</summary>
    [ObservableProperty]
    public partial string DriveIconName { get; private set; }

    /// <summary>"Games list: games.json".</summary>
    [ObservableProperty]
    public partial string GamesListText { get; private set; }

    /// <summary>The full path of the games list, for the tooltip.</summary>
    [ObservableProperty]
    public partial string GamesListTooltip { get; private set; }

    /// <summary>"Backups go to E:\SaveBackups", the caption of the Settings menu; empty while no backup folder is chosen (UI-SPEC section 7).</summary>
    [ObservableProperty]
    public partial string BackupsGoTo { get; private set; } = string.Empty;

    /// <summary>Names the games list that is open now, after a Reopen.</summary>
    internal void SetCatalog(string catalogPath)
    {
        ArgumentNullException.ThrowIfNull(catalogPath);
        GamesListText = Format(Strings.StatusBar_GamesList, CutAtFront(System.IO.Path.GetFileName(catalogPath)));
        GamesListTooltip = DisplayPath(catalogPath);
    }

    /// <summary>Takes what the root probe found.</summary>
    internal void SetRoot(RootInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        bool offline = info.Presence == BackupRootPresence.VolumeOffline;
        IsDriveMissing = offline;
        DriveIconName = offline ? "PlugDisconnected24" : "HardDrive20";
        if (info.Path is not { Length: > 0 } path)
        {
            FolderText = Strings.StatusBar_NotChosen;
            FolderTooltip = string.Empty;
            BackupsGoTo = string.Empty;
            return;
        }

        string shown = CutAtFront(DisplayPath(path));
        FolderTooltip = DisplayPath(path);
        BackupsGoTo = Format(Strings.Menu_BackupsGoTo, DisplayPath(path));
        FolderText = offline
            ? Strings.StatusBar_FolderOffline
            : info.FreeBytes is { } free
                ? Format(Strings.StatusBar_FolderFree, shown, SizeFormat.Describe(free, CultureInfo.CurrentCulture))
                : Format(Strings.StatusBar_Folder, shown);
    }

    // Windows spelling for display; the catalog keeps forward slashes (SPEC).
    private static string DisplayPath(string path) => path.Replace('/', System.IO.Path.DirectorySeparatorChar);

    // The front is cut with an ellipsis, because the end of a path is what tells two folders apart.
    internal static string CutAtFront(string path, int characters = MaxPathCharacters) =>
        path.Length <= characters ? path : "\u2026" + path[^(characters - 1)..];

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
