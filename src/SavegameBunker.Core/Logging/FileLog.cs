using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Logging;

/// <summary>
/// The hand-written file log of APP-10: one line per entry in <c>savegamebunker.log</c>, a level that decides what is
/// written, rotation at 1 MB and the newest five files kept. No logging library is involved.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Write"/> may be called from any thread and never waits: it formats the line at once, so the timestamp is
/// the moment of the call, and chains the append onto one task, so the order of the calls is the order in the file and
/// one line is never mixed with another. <see cref="FlushAsync"/> waits for what has been written so far; the App awaits
/// it, bounded, when it closes.
/// </para>
/// <para>
/// A log must never stop the work it describes, so a folder that cannot be created, a file that cannot be opened and a
/// full disk lose the entry and nothing else: nothing is thrown, and the next entry starts from the state of the disk
/// again. A message holds paths, game ids, counts and error codes and no save-file content, catalog content or user name
/// (T-07-13); that is the caller's rule, since the log cannot tell a path from a name. Line breaks and control
/// characters become spaces, so a game name cannot forge a second entry (T-07-12).
/// </para>
/// <para>
/// A rotation renames the active file to <c>savegamebunker-yyyyMMddTHHmmssfff.log</c> (a counter is added when the name
/// is taken) and deletes the oldest of those files beyond four, so five files remain with the active one. Only files of
/// that name pattern are ever deleted: a file the user put into the folder stays. Writes go through the unwrapped
/// <see cref="IFileOperations"/> the App passes in, so a fault wrapper in a crash test never counts a log append.
/// </para>
/// </remarks>
public sealed partial class FileLog
{
    private const string ActiveName = "savegamebunker.log";
    private const long MaxBytes = 1_048_576;

    // The active file is the fifth.
    private const int KeepRotated = 4;

    // The line break PhysicalFileOperations.AppendLineAsync adds.
    private const int LineBreakBytes = 2;

    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly object _sync = new();
    private volatile LogLevel _level;
    private Task _tail = Task.CompletedTask;

    // The three fields below belong to the append chain: only one entry runs at a time, so nothing else touches them.
    private bool _folderReady;
    private long _size = -1;

    /// <summary>Creates a log that writes into the <c>logs</c> folder of the local data root.</summary>
    /// <param name="files">The unwrapped file seam.</param>
    /// <param name="locations">Where the local data root is.</param>
    /// <param name="clock">The time of each entry and each rotation; the wall clock is banned in Core.</param>
    /// <param name="level">The level that decides what is written.</param>
    public FileLog(IFileOperations files, AppLocations locations, TimeProvider clock, LogLevel level)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(locations);
        ArgumentNullException.ThrowIfNull(clock);
        _files = files;
        _clock = clock;
        _level = level;
        Folder = Path.Combine(locations.LocalDataRoot, "logs");
    }

    /// <summary>The level that decides what is written; a change applies from the next entry.</summary>
    public LogLevel Level
    {
        get => _level;
        set => _level = value;
    }

    /// <summary>The log folder, which About opens.</summary>
    public string Folder { get; }

    private string ActivePath => Path.Combine(Folder, ActiveName);

    [GeneratedRegex(@"^savegamebunker-(\d{8}T\d{9})(?:-(\d+))?\.log$")]
    private static partial Regex RotatedName();

    /// <summary>
    /// Writes one entry when <paramref name="level"/> is at or above <see cref="Level"/>; returns at once and never throws
    /// for a disk problem.
    /// </summary>
    /// <param name="level">How important the entry is.</param>
    /// <param name="message">What happened: paths, game ids, counts and error codes only.</param>
    public void Write(LogLevel level, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (level > Level)
        {
            return;
        }

        var line = Format(level, message);
        lock (_sync)
        {
            var previous = _tail;
            _tail = Task.Run(() => AppendAfterAsync(previous, line));
        }
    }

    /// <summary>
    /// Creates the log folder when it is not there, so About can open it before the first entry. Never throws; a folder that cannot be
    /// created is tried again by the next entry.
    /// </summary>
    public Task EnsureFolderAsync()
    {
        lock (_sync)
        {
            Task previous = _tail;
            _tail = Task.Run(() => EnsureAfterAsync(previous));
            return _tail;
        }
    }

    /// <summary>Completes when every entry written so far has reached the disk or been given up; never faults.</summary>
    public async Task FlushAsync()
    {
        Task tail;
        lock (_sync)
        {
            tail = _tail;
        }

        await tail.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private string Format(LogLevel level, string message)
    {
        var text = new StringBuilder(message.Length + 40);
        text.Append(_clock.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(LogLevelNames.Of(level))
            .Append(' ');
        foreach (var c in message)
        {
            text.Append(char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c);
        }

        return text.ToString();
    }

    private async Task AppendAfterAsync(Task previous, string line)
    {
        // An earlier entry that faulted must not end the log.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            await AppendAsync(line).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A log must never stop the work it describes: this entry is lost, and the next one finds out again
            // whether the folder, the file and its size are as they were.
            _folderReady = false;
            _size = -1;
        }
    }

    private async Task EnsureAfterAsync(Task previous)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            if (!_folderReady)
            {
                await _files.CreateDirectoryAsync(Folder, CancellationToken.None).ConfigureAwait(false);
                _folderReady = true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The folder is tried again by the next entry; opening it then says that it is not there.
        }
    }

    private async Task AppendAsync(string line)
    {
        if (!_folderReady)
        {
            await _files.CreateDirectoryAsync(Folder, CancellationToken.None).ConfigureAwait(false);
            _folderReady = true;
        }

        if (_size < 0)
        {
            _size = File.Exists(ActivePath) ? new FileInfo(ActivePath).Length : 0;
        }

        await _files.AppendLineAsync(ActivePath, line, CancellationToken.None).ConfigureAwait(false);
        _size += Encoding.UTF8.GetByteCount(line) + LineBreakBytes;
        if (_size >= MaxBytes)
        {
            await RotateAsync().ConfigureAwait(false);
        }
    }

    private async Task RotateAsync()
    {
        var stamp = _clock.GetUtcNow().ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture);

        // A counter after the highest one of this stamp, never a reused number, so the order of the names stays the order of
        // the rotations even when an older file of the same stamp has been deleted.
        var sameStamp = RotatedFiles().Where(f => f.Stamp == stamp).ToList();
        var name = sameStamp.Count == 0 ? $"savegamebunker-{stamp}.log" : $"savegamebunker-{stamp}-{sameStamp.Max(f => f.Counter) + 1}.log";
        await _files.PublishNewAsync(ActivePath, Path.Combine(Folder, name), CancellationToken.None).ConfigureAwait(false);
        _size = 0;

        foreach (var (path, _, _) in RotatedFiles().SkipLast(KeepRotated))
        {
            await _files.DeleteFileAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>The rotated files of this log's own name pattern, oldest first; any other file in the folder is not listed.</summary>
    private List<(string Path, string Stamp, int Counter)> RotatedFiles()
    {
        var found = new List<(string Path, string Stamp, int Counter)>();
        foreach (var path in Directory.EnumerateFiles(Folder))
        {
            var match = RotatedName().Match(System.IO.Path.GetFileName(path));
            var counter = 0;
            // A counter too large for an int is not one this log wrote: that file is foreign.
            if (match.Success && (!match.Groups[2].Success || int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out counter)))
            {
                found.Add((path, match.Groups[1].Value, counter));
            }
        }

        return [.. found.OrderBy(f => f.Stamp, StringComparer.Ordinal).ThenBy(f => f.Counter)];
    }
}
