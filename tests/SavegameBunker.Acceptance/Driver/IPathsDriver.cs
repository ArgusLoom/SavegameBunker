namespace SavegameBunker.Acceptance.Driver;

/// <summary>
/// Why a path template failed to resolve, in the engine-neutral vocabulary of the acceptance
/// suite. The test project owns this type so no v1 or v2 type can leak into a contract.
/// </summary>
public enum PathFailureKind
{
    Empty,
    UnresolvedVariable,
    NotAbsolute,
    Unusable,
}

/// <summary>
/// Outcome of resolving one path template. <paramref name="Subject"/> carries the offending
/// token (an unresolved variable name, or the template) when <paramref name="Ok"/> is false.
/// </summary>
public sealed record PathResolution(bool Ok, string? Path, PathFailureKind? Failure, string? Subject);

/// <summary>
/// The path and identifier behaviours of the engine, as user-visible outcomes. The test project
/// owns this interface so contracts can never name a v1 or v2 type; each engine adapts it.
/// </summary>
public interface IPathsDriver
{
    /// <summary>Expands a catalog path template; a relative template resolves against <paramref name="baseDir"/>.</summary>
    PathResolution Resolve(string? pathTemplate, string? baseDir);

    /// <summary>Turns an absolute path back into the portable template form.</summary>
    string ToTemplate(string absolutePath);

    /// <summary>True when <paramref name="id"/> is a safe game identifier.</summary>
    bool IsSafeId(string id);

    /// <summary>Derives a game identifier from a display name.</summary>
    string DeriveId(string displayName);

    /// <summary>True when <paramref name="candidate"/> equals or lies inside <paramref name="parent"/>.</summary>
    bool IsSameOrInside(string candidate, string parent);
}
