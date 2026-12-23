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
/// address it starts is one of PCGamingWiki (T-08-06).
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

    internal GuideOpen OpenGuide(string baseDirectory, string uiLanguage) => new(_start is null ? OpenOutcome.Failed : OpenOutcome.NotFound, Online: false);

    internal OpenResult OpenGuideAddress(string url) => new(_start is null ? OpenOutcome.Failed : OpenOutcome.NotFound);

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

        return Start(new ProcessStartInfo(path) { UseShellExecute = true });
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
                return Start(new ProcessStartInfo(path) { UseShellExecute = true });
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
    public OpenResult OpenHttps(string url) =>
        WikiUrl.IsAllowed(url) ? Start(new ProcessStartInfo(url) { UseShellExecute = true }) : new OpenResult(OpenOutcome.NotFound);

    /// <inheritdoc />
    public Task<string?> PickFolderAsync(string title, string? startFolder)
    {
        ArgumentNullException.ThrowIfNull(title);
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = title,
            InitialDirectory = startFolder ?? DriveHints.SuggestBackupStartFolder() ?? string.Empty,
        };

        // The picker needs the UI thread; the caller is on it (a flow awaits this from a command).
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FolderName : null);
    }

    /// <inheritdoc />
    public DriveFacts? InspectDrive(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return DriveHints.Inspect(folder);
    }

    // The path is one argument: Explorer gets "/select," and the path, not a string assembled from them and run by a shell.
    private static OpenResult ShowInExplorer(string path)
    {
        var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        info.ArgumentList.Add("/select,");
        info.ArgumentList.Add(path);
        OpenResult result = Start(info);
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
