using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>Records what the window asked the platform to open and answers with a chosen result; it starts no process and opens no window.</summary>
internal sealed class FakePlatform : IShellPlatform
{
    private readonly List<string> _folders = [];
    private readonly List<string> _lists = [];
    private readonly List<string> _urls = [];
    private int _guides;

    /// <summary>What <see cref="OpenFolder"/> answers.</summary>
    public OpenResult FolderResult { get; set; } = new(OpenOutcome.Opened);

    /// <summary>What <see cref="OpenInEditor"/> answers.</summary>
    public OpenResult EditorResult { get; set; } = new(OpenOutcome.Opened);

    /// <summary>What <see cref="OpenHttps"/> answers.</summary>
    public OpenResult UrlResult { get; set; } = new(OpenOutcome.Opened);

    /// <summary>What <see cref="OpenGuide"/> answers.</summary>
    public GuideOpen GuideResult { get; set; } = new(OpenOutcome.Opened, Online: false);

    /// <summary>How often the user guide was asked for; no guide is opened.</summary>
    public int OpenedGuides => Volatile.Read(ref _guides);

    /// <summary>What <see cref="PickFolderAsync"/> answers; null is a cancelled picker.</summary>
    public string? PickedFolder { get; set; }

    /// <summary>The files <see cref="FileExists"/> says are gone; every other file exists.</summary>
    public HashSet<string> MissingFiles { get; } = [];

    /// <summary>What <see cref="InspectDrive"/> answers; null by default, which the dialog shows as no drive information.</summary>
    public DriveFacts? Drive { get; set; }

    /// <summary>The folders opened, in order.</summary>
    public IReadOnlyList<string> OpenedFolders => _folders;

    /// <summary>The games lists opened, in order.</summary>
    public IReadOnlyList<string> OpenedLists => _lists;

    /// <summary>The web addresses handed over, in order; none of them is opened.</summary>
    public IReadOnlyList<string> OpenedUrls => _urls;

    /// <inheritdoc />
    public OpenResult OpenHttps(string url)
    {
        lock (_urls)
        {
            _urls.Add(url);
        }

        return UrlResult;
    }

    /// <summary>What <see cref="CopyText"/> answers.</summary>
    public bool CopyResult { get; set; } = true;

    /// <summary>The texts that were to be copied; the real clipboard is never touched.</summary>
    public List<string> Copied { get; } = [];

    /// <inheritdoc />
    public bool CopyText(string text)
    {
        Copied.Add(text);
        return CopyResult;
    }

    /// <inheritdoc />
    public GuideOpen OpenGuide()
    {
        Interlocked.Increment(ref _guides);
        return GuideResult;
    }

    /// <inheritdoc />
    public OpenResult OpenFolder(string path)
    {
        lock (_folders)
        {
            _folders.Add(path);
        }

        return FolderResult;
    }

    /// <inheritdoc />
    public OpenResult OpenInEditor(string path)
    {
        lock (_lists)
        {
            _lists.Add(path);
        }

        return EditorResult;
    }

    /// <inheritdoc />
    public bool FileExists(string path) => !MissingFiles.Contains(path);

    /// <inheritdoc />
    public Task<string?> PickFolderAsync(string title, string? startFolder)
    {
        PickerStarts.Add(startFolder);
        return Task.FromResult(PickedFolder);
    }

    /// <summary>Where each folder picker was to start, in order; null leaves it to Windows.</summary>
    public List<string?> PickerStarts { get; } = [];

    /// <summary>What <see cref="SuggestBackupStartFolder"/> answers.</summary>
    public string? SuggestedStart { get; set; }

    /// <inheritdoc />
    public string? SuggestBackupStartFolder() => SuggestedStart;

    /// <inheritdoc />
    public DriveFacts? InspectDrive(string folder) => Drive;
}
