using System.Collections.Concurrent;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Layout;

/// <summary>
/// Runs the canonicalizer off the calling thread behind a time limit, because a dead network share can
/// block one resolve for over 20 s (spike 02) and a load must never freeze startup (CAT-04, T-03-03).
/// </summary>
/// <remarks>
/// Each resolve gets a thread of its own, so the limit measures the disk and not the wait for a pool
/// thread: a busy pool alone made a healthy folder Unknown and its whole volume slow.
/// A resolve that misses the limit is abandoned, not cancelled: the call keeps running on its thread, and
/// its volume (the path root, compared ignoring case) is marked slow until that call returns. While the
/// mark stands, every resolve on that volume answers null at once without calling the canonicalizer, so
/// a dead share costs at most one time limit per volume per check. Null always means Unknown and fails
/// closed.
/// </remarks>
internal sealed class BoundedCanonicalizer
{
    private readonly IPathCanonicalizer _inner;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _limit;
    private readonly ConcurrentDictionary<string, byte> _slowVolumes = new(StringComparer.OrdinalIgnoreCase);

    internal BoundedCanonicalizer(IPathCanonicalizer inner, TimeProvider clock, TimeSpan limit)
    {
        _inner = inner;
        _clock = clock;
        _limit = limit;
    }

    /// <summary>The canonical form of <paramref name="path"/>, or null when it did not resolve in time or at all.</summary>
    internal async Task<string?> CanonicalizeAsync(string path, CancellationToken cancellationToken) =>
        (await ResolveAsync(path, cancellationToken).ConfigureAwait(false)).Path;

    /// <summary>
    /// Like <see cref="CanonicalizeAsync"/>, and also says whether the null came from the time limit, so
    /// the catalog load can report an unreachable folder rather than an unreadable file (CAT-02).
    /// </summary>
    internal async Task<(string? Path, bool TimedOut)> ResolveAsync(string path, CancellationToken cancellationToken)
    {
        var volume = VolumeOf(path);
        if (_slowVolumes.ContainsKey(volume))
        {
            return (null, true);
        }

        var inner = _inner;
        var call = Task.Factory.StartNew(
            () => inner.Canonicalize(path), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            return (await call.WaitAsync(_limit, _clock, cancellationToken).ConfigureAwait(false), false);
        }
        catch (TimeoutException)
        {
            if (_slowVolumes.TryAdd(volume, 0))
            {
                _ = call.ContinueWith(
                    _ => _slowVolumes.TryRemove(volume, out byte _),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            return (null, true);
        }
    }

    private static string VolumeOf(string path)
    {
        try
        {
            return Path.GetPathRoot(path) ?? string.Empty;
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }
}
