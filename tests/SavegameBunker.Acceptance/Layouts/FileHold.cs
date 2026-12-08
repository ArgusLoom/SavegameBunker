namespace SavegameBunker.Acceptance.Layouts;

/// <summary>
/// Owns an open <see cref="FileStream"/> that makes a file locked, or writer-open, for as long as
/// the hold lives. <see cref="Release"/> and <see cref="Dispose"/> are idempotent and safe from any
/// thread, so a hold in a <c>using</c> is released even when the test body throws.
/// </summary>
public sealed class FileHold : IDisposable
{
    private FileStream? _stream;
    private readonly Action? _onRelease;

    private FileHold(FileStream stream, Action? onRelease)
    {
        _stream = stream;
        _onRelease = onRelease;
    }

    /// <summary>
    /// Opens <paramref name="path"/> with <paramref name="share"/> and keeps it open. With
    /// <see cref="FileShare.None"/> the file is locked against every other open.
    /// </summary>
    public static FileHold Open(string path, FileShare share, FileAccess access = FileAccess.Read) =>
        new(new FileStream(path, FileMode.Open, access, share), onRelease: null);

    /// <summary>Like the public <c>Open</c>, but <paramref name="onRelease"/> runs once when the hold is let go.</summary>
    internal static FileHold Open(string path, FileShare share, Action onRelease) =>
        new(new FileStream(path, FileMode.Open, FileAccess.Read, share), onRelease);

    /// <summary>Closes the handle; calling it again does nothing.</summary>
    public void Release()
    {
        var stream = Interlocked.Exchange(ref _stream, null);
        if (stream is null)
            return;

        stream.Dispose();
        _onRelease?.Invoke();
    }

    public void Dispose() => Release();
}
