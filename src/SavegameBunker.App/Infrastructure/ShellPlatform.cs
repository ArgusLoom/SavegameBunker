using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using SavegameBunker.App.Platform;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.KnownGames;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The one place that starts a process or opens a picker. Every path arrives from the engine or the catalog service; it goes to
/// Explorer or the shell as one file or folder argument, never as part of a command line built from text (T-07-20). The only web
/// addresses it starts are those of PCGamingWiki (T-08-06) and of the project's user guide (T-08-26).
/// </summary>
internal sealed class ShellPlatform : IShellPlatform
{
    /// <summary>What a path is, for the decision what may be opened.</summary>
    internal enum PathKind
    {
        /// <summary>It does not exist, or cannot be inspected.</summary>
        Missing,

        /// <summary>A folder.</summary>
        Folder,

        /// <summary>A <c>.json</c> file: the only file the shell may open.</summary>
        JsonFile,

        /// <summary>Any other file: shown in Explorer, never started.</summary>
        OtherFile,
    }

    private static readonly Uri GuideSite = new(HelpPath.OnlineGuideBase);

    private readonly Func<ProcessStartInfo, OpenResult> _start;

    /// <summary>Creates the platform that starts real processes.</summary>
    public ShellPlatform()
        : this(Start)
    {
    }

    /// <summary>A test passes its own <paramref name="start"/>, so that no browser and no help page opens.</summary>
    internal ShellPlatform(Func<ProcessStartInfo, OpenResult> start) => _start = start;

    /// <inheritdoc />
    public GuideOpen OpenGuide() => OpenGuide(AppContext.BaseDirectory, CultureInfo.CurrentUICulture.Name);

    /// <inheritdoc />
    public bool CopyText(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Another program has the clipboard open; WPF has already tried for about a second.
            return false;
        }
    }

    /// <summary><see cref="OpenGuide()"/> over a given app folder and language.</summary>
    internal GuideOpen OpenGuide(string baseDirectory, string uiLanguage)
    {
        // The one file besides a .json that is ever opened: its path is built from the app folder, never from catalog text (T-08-26).
        if (HelpPath.Resolve(baseDirectory, uiLanguage) is { } index)
        {
            OpenResult offline = _start(new ProcessStartInfo(index) { UseShellExecute = true });
            return new GuideOpen(offline.Outcome, Online: false, offline.Detail);
        }

        OpenResult online = OpenGuideAddress(HelpPath.OnlineGuideUrl(uiLanguage));
        return new GuideOpen(online.Outcome, Online: true, online.Detail);
    }

    /// <summary>
    /// Opens <paramref name="url"/> only when it is an address of the user guide. The parts of the parsed address are compared, not
    /// the start of the text: https, the guide's host and its path. What was checked is what is started.
    /// </summary>
    internal OpenResult OpenGuideAddress(string url)
    {
        bool allowed = Uri.TryCreate(url, UriKind.Absolute, out Uri? address)
            && address.Scheme == Uri.UriSchemeHttps
            && address.Host == GuideSite.Host
            && address.IsDefaultPort
            && address.UserInfo.Length == 0
            && address.AbsolutePath.StartsWith(GuideSite.AbsolutePath, StringComparison.Ordinal);
        return StartAddress(allowed ? address!.AbsoluteUri : url, allowed);
    }

    /// <summary>
    /// Classifies <paramref name="path"/> before anything is started. Only a folder and a <c>.json</c> file are ever handed to
    /// the shell to open; an executable, a script or a shortcut a hand-edited catalog could point at is shown, not run.
    /// </summary>
    internal static PathKind Classify(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return PathKind.Missing;
        }

        try
        {
            if (Directory.Exists(path))
            {
                return PathKind.Folder;
            }

            if (!File.Exists(path))
            {
                return PathKind.Missing;
            }

            return string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase) ? PathKind.JsonFile : PathKind.OtherFile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return PathKind.Missing;
        }
    }

    /// <inheritdoc />
    public bool FileExists(string path) => Classify(path) is PathKind.JsonFile or PathKind.OtherFile;

    /// <inheritdoc />
    public OpenResult OpenFolder(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Classify(path) != PathKind.Folder)
        {
            return new OpenResult(OpenOutcome.NotFound);
        }

        return StartFolder(path);
    }

    /// <inheritdoc />
    public OpenResult OpenInEditor(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        switch (Classify(path))
        {
            case PathKind.Missing:
                return new OpenResult(OpenOutcome.NotFound);
            case PathKind.Folder:
                return StartFolder(path);
            case PathKind.OtherFile:
                return ShowInExplorer(path);
        }

        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return new OpenResult(OpenOutcome.Opened);
        }
        catch (Win32Exception)
        {
            // No application is associated with .json: Explorer shows the file selected.
            return ShowInExplorer(path);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            return new OpenResult(OpenOutcome.Failed, ex.Message);
        }
    }

    /// <inheritdoc />
    public OpenResult OpenHttps(string url) => StartAddress(url, WikiUrl.IsAllowed(url));

    /// <inheritdoc />
    public Task<string?> PickFolderAsync(string title, string? startFolder)
    {
        ArgumentNullException.ThrowIfNull(title);
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = title,
            InitialDirectory = PickerFolder(startFolder) ?? string.Empty,
        };

        // The picker needs the UI thread; the caller is on it (a flow awaits this from a command).
        System.Windows.IInputElement? focused = System.Windows.Input.Keyboard.FocusedElement;
        string? folder = dialog.ShowDialog() == true ? dialog.FolderName : null;

        // Windows activates the window again but gives it no keyboard focus, so Esc and Enter reached nothing (BHV-UI-323).
        System.Windows.Input.Keyboard.ClearFocus();
        System.Windows.Input.Keyboard.Focus(focused);
        return Task.FromResult(folder);
    }

    /// <inheritdoc />
    public string? SuggestBackupStartFolder() => DriveHints.SuggestBackupStartFolder();

    /// <inheritdoc />
    public DriveFacts? InspectDrive(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return DriveHints.Inspect(folder);
    }

    /// <summary>
    /// The start folder in the only form the picker takes: a full path with backslashes. The picker throws on any other spelling, also of
    /// a folder that exists: "C:/Games", "C:\Games\..\Saves". A device path ("\\?\C:\Games") has no such form and gives null.
    /// </summary>
    internal static string? PickerFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        string full = Path.GetFullPath(folder);
        return full.StartsWith(@"\\?\", StringComparison.Ordinal) || full.StartsWith(@"\\.\", StringComparison.Ordinal) ? null : full;
    }

    // The one start of a web address; each caller says whether its own rule allows it.
    private OpenResult StartAddress(string url, bool allowed) =>
        allowed ? _start(new ProcessStartInfo(url) { UseShellExecute = true }) : new OpenResult(OpenOutcome.NotFound);

    // The separator at the end says "folder". Without it Windows also tries the name with a program extension, and a file
    // "witcher3.exe" beside the folder "witcher3" would run instead (BHV-UI-334).
    private OpenResult StartFolder(string path) =>
        _start(new ProcessStartInfo(Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar) { UseShellExecute = true });

    // The path is one argument: Explorer gets "/select," and the path, not a string assembled from them and run by a shell.
    // Explorer by its full path: by name alone, a program of that name in the current folder would come first (BHV-UI-335).
    private OpenResult ShowInExplorer(string path)
    {
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        var info = new ProcessStartInfo(explorer) { UseShellExecute = false };
        info.ArgumentList.Add("/select,");
        info.ArgumentList.Add(path);
        OpenResult result = _start(info);
        return result.Outcome == OpenOutcome.Opened ? new OpenResult(OpenOutcome.OpenedInExplorer) : result;
    }

    private static OpenResult Start(ProcessStartInfo info)
    {
        try
        {
            using Process? started = Process.Start(info);
            return new OpenResult(OpenOutcome.Opened);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return new OpenResult(OpenOutcome.Failed, ex.Message);
        }
    }
}
