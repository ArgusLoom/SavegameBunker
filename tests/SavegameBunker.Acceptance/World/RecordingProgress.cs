namespace SavegameBunker.Acceptance.World;

/// <summary>
/// Records progress reports on the calling thread. The framework's <c>Progress&lt;T&gt;</c> posts to
/// the thread pool in a test host that has no synchronization context, so its callbacks arrive
/// after the assertions that depend on them.
/// </summary>
public sealed class RecordingProgress<T> : IProgress<T>
{
    private readonly object _gate = new();
    private readonly List<T> _values = [];

    /// <summary>A snapshot of every value reported so far, in report order per thread.</summary>
    public IReadOnlyList<T> Values
    {
        get
        {
            lock (_gate)
                return [.. _values];
        }
    }

    public void Report(T value)
    {
        lock (_gate)
            _values.Add(value);
    }
}
