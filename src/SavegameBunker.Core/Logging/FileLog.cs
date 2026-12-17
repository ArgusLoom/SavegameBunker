using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Logging;

/// <summary>Skeleton for the red phase.</summary>
public sealed class FileLog
{
    private readonly IFileOperations _files;

    public FileLog(IFileOperations files, AppLocations locations, TimeProvider clock, LogLevel level)
    {
        ArgumentNullException.ThrowIfNull(locations);
        ArgumentNullException.ThrowIfNull(clock);
        _files = files;
        Level = level;
        Folder = Path.Combine(locations.LocalDataRoot, "logs");
    }

    public LogLevel Level { get; set; }

    public string Folder { get; }

    public void Write(LogLevel level, string message) => _ = (_files, level, message);

    public Task FlushAsync() => Task.FromResult(_files is null);
}
