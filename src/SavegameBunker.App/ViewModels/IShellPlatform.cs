namespace SavegameBunker.App.ViewModels;

/// <summary>What opening a folder or a file in the shell came to.</summary>
internal enum OpenOutcome
{
    /// <summary>The folder or file was handed to the shell and opened.</summary>
    Opened,

    /// <summary>No editor is set up for the file type, so Explorer shows the file selected instead.</summary>
    OpenedInExplorer,

    /// <summary>The path does not exist.</summary>
    NotFound,

    /// <summary>The shell could not open it; <see cref="OpenResult.Detail"/> carries the reason.</summary>
    Failed,
}

/// <summary>The answer of <see cref="IShellPlatform"/> to an open request.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Detail">The system's reason for a failure, or null.</param>
internal sealed record OpenResult(OpenOutcome Outcome, string? Detail = null);

/// <summary>The answer of <see cref="IShellPlatform.OpenGuide"/>: what happened and which copy of the user guide it was.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Online">True when no offline copy was found and the guide on the web was the target.</param>
/// <param name="Detail">The reason for a failure, or null.</param>
internal sealed record GuideOpen(OpenOutcome Outcome, bool Online, string? Detail = null);

/// <summary>The kind of drive a folder is on, for a status line only; nothing decides on it.</summary>
internal enum DriveKind
{
    /// <summary>Not known, or not a kind that has a word.</summary>
    Unknown,

    /// <summary>A fixed disk.</summary>
    Fixed,

    /// <summary>A removable drive such as a USB drive.</summary>
    Removable,

    /// <summary>A network drive or share.</summary>
    Network,
}

/// <summary>The drive a folder is on, as the status line of the first-backup dialog shows it.</summary>
/// <param name="Root">The root without a trailing separator, such as <c>E:</c> or a share.</param>
/// <param name="Kind">The kind of drive.</param>
internal sealed record DriveFacts(string Root, DriveKind Kind);

/// <summary>
/// The platform calls the window needs: open a folder, open the games list, ask for a folder. View models call this interface
/// and never start a process or a window themselves, so a test records the calls instead (APP-02).
/// </summary>
/// <remarks>
/// A caller passes a path the engine or the catalog service computed. The implementation hands it to Explorer or the shell as one
/// file or folder argument and never builds a command line from text (T-07-20).
/// </remarks>
internal interface IShellPlatform
{
    /// <summary>Opens <paramref name="path"/>, a folder, in Explorer. A path that is not a folder is not opened.</summary>
    OpenResult OpenFolder(string path);

    /// <summary>
    /// Opens the games list <paramref name="path"/> in the editor that is set up for <c>.json</c>. A file of another type, and a
    /// <c>.json</c> file that has no editor, is shown selected in Explorer; nothing else is ever started.
    /// </summary>
    OpenResult OpenInEditor(string path);

    /// <summary>
    /// Opens <paramref name="url"/> in the default browser. Only an address under https://www.pcgamingwiki.com/ is opened; any other
    /// answers <see cref="OpenOutcome.NotFound"/> and starts nothing (BHV-UI-043).
    /// </summary>
    OpenResult OpenHttps(string url);

    /// <summary>
    /// Opens the user guide: the offline copy beside the app in the language Windows runs in, else the same guide on the project's
    /// web page. Nothing but that help index file or an address under the guide's site is ever started (BHV-UI-052). Reads the disk,
    /// so a caller asks it off the UI thread.
    /// </summary>
    GuideOpen OpenGuide();

    /// <summary>Puts <paramref name="text"/> on the clipboard; false when another program holds it. Called on the UI thread.</summary>
    bool CopyText(string text);

    /// <summary>True when <paramref name="path"/> is a file that exists now. Reads the disk, so a caller asks it off the UI thread.</summary>
    bool FileExists(string path);

    /// <summary>Where the picker for the backup folder starts when no folder is typed, or null. Reads the drives, so a caller asks it off the UI thread.</summary>
    string? SuggestBackupStartFolder();

    /// <summary>Asks for a folder, starting at <paramref name="startFolder"/>, or where Windows was last when it is null; null when the user cancels.</summary>
    Task<string?> PickFolderAsync(string title, string? startFolder);

    /// <summary>The drive <paramref name="folder"/> is on, for display; null when it cannot be told. Never read for a decision.</summary>
    DriveFacts? InspectDrive(string folder);
}
