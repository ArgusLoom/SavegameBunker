namespace SavegameBunker.Core.Paths;

/// <summary>
/// Turns a path into the location it really names, so two spellings of one folder (through a
/// junction, a symlink, a <c>subst</c> drive, an 8.3 short name or different case) compare equal and
/// an overlap check cannot be fooled by a link (CONT-09).
/// </summary>
/// <remarks>
/// The contract is fail closed. The input must be fully qualified. An existing path returns its
/// resolved, fully qualified form. A path that does not exist yet resolves its nearest existing
/// ancestor and appends the remaining segments unchanged, so a backup root or restore target that
/// has not been created can still be checked for overlap. Any failure (relative or empty input,
/// invalid characters, a link cycle, no resolvable ancestor, access denied while resolving) returns
/// <see langword="null"/>, and every caller treats <see langword="null"/> as "refuse": the
/// canonicalizer never returns the input, or a partly resolved guess, when it cannot resolve.
///
/// Comparing two results is the caller's job (<c>WindowsPathComparer</c>); the canonicalizer never
/// decides equality. The interface is synchronous because resolving a path is a few metadata
/// calls and callers already run off the UI thread.
/// </remarks>
public interface IPathCanonicalizer
{
    /// <summary>
    /// Returns the canonical form of <paramref name="path"/>, or <see langword="null"/> when it
    /// cannot be resolved (the caller must refuse).
    /// </summary>
    /// <param name="path">A fully qualified path; it need not exist.</param>
    string? Canonicalize(string path);
}
