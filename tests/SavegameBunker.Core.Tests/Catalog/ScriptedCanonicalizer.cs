using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// A path canonicalizer a test scripts call by call: it counts the calls and lets the test block one,
/// return null or return a fixed answer. It stands in for a dead network share (CAT-04) without a
/// network.
/// </summary>
internal sealed class ScriptedCanonicalizer : IPathCanonicalizer
{
    private readonly Func<string, int, string?> _resolve;
    private int _calls;

    /// <param name="resolve">Called with the path and its 1-based call number; its result is the canonical form.</param>
    public ScriptedCanonicalizer(Func<string, int, string?> resolve) => _resolve = resolve;

    /// <summary>The number of times the canonicalizer was entered.</summary>
    public int Calls => Volatile.Read(ref _calls);

    public string? Canonicalize(string path) => _resolve(path, Interlocked.Increment(ref _calls));
}
