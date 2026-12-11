using System.Text;

namespace SavegameBunker.Core.Paths;

/// <summary>
/// The only path and entry-name equality in Core: two names are one name when they are equal after
/// Unicode normalisation to form C, compared ordinally without regard to case. That is how NTFS
/// treats a pair such as <c>é</c> (U+00E9) and <c>e</c> plus U+0301 in a Windows-authored archive,
/// and the answer must be the same on every host, so no host path comparison is used.
/// </summary>
/// <remarks>
/// Replaces v1's <c>PathCompare</c> (ARCH-07). Path syntax itself is Windows-only (ARCHITECTURE
/// 8.3): <see cref="IsSameOrInside"/> reads drive letters and UNC shares with the host's
/// <see cref="Path"/> rules, so tests with Windows path literals run on Windows only, while the
/// comparer is host-independent. Normalisation needs ICU; Core and its tests keep
/// <c>InvariantGlobalization</c> off and a canary test fails if normalisation silently does
/// nothing.
///
/// A string with an unpaired surrogate cannot be normalised (NTFS allows such names); it is
/// compared as it is instead of throwing.
/// </remarks>
public sealed class WindowsPathComparer : IEqualityComparer<string>, IComparer<string>
{
    private WindowsPathComparer()
    {
    }

    /// <summary>The shared instance.</summary>
    public static WindowsPathComparer Instance { get; } = new();

    /// <summary>Equal when both are null, or both are non-null and equal after NFC and ignoring case.</summary>
    public bool Equals(string? x, string? y)
    {
        if (x is null || y is null)
        {
            return x is null && y is null;
        }

        return string.Equals(Fold(x), Fold(y), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A string that is the same for two names exactly when <see cref="Equals(string?, string?)"/> calls them equal:
    /// the NFC form in upper case, which is what an ordinal comparison that ignores case does. For a key that must
    /// be built once and compared many times, such as the session's proven-equal memory (OD24).
    /// </summary>
    internal static string Canonical(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Fold(value).ToUpperInvariant();
    }

    /// <summary>A hash code that agrees with <see cref="Equals(string?, string?)"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="obj"/> is null, as for <see cref="StringComparer.OrdinalIgnoreCase"/>.</exception>
    public int GetHashCode(string obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return StringComparer.OrdinalIgnoreCase.GetHashCode(Fold(obj));
    }

    /// <summary>Orders null first, then by the NFC form ignoring case.</summary>
    public int Compare(string? x, string? y)
    {
        if (x is null || y is null)
        {
            return x is null ? (y is null ? 0 : -1) : 1;
        }

        return string.Compare(Fold(x), Fold(y), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether <paramref name="candidate"/> is <paramref name="parent"/> itself or sits anywhere
    /// beneath it, comparing complete path segments: <c>E:\xy</c> is not inside <c>E:\x</c>.
    /// </summary>
    /// <remarks>
    /// Both paths are made absolute and a trailing separator is trimmed, except on a drive root
    /// (<c>E:\</c>), which keeps its separator: trimming it would give <c>E:</c>, the current folder
    /// on that drive. A separator is appended to the parent only when it does not already end with
    /// one. v1 got this wrong in three diverging copies, and nothing was ever "inside" a drive root.
    /// Works on a file path as well, since only the string prefix is compared.
    /// </remarks>
    public static bool IsSameOrInside(string candidate, string parent)
    {
        string child = Fold(NormalizePath(candidate));
        string root = Fold(NormalizePath(parent));
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return string.Equals(child, root, StringComparison.OrdinalIgnoreCase)
            || child.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        string full = Path.GetFullPath(path);
        return Path.EndsInDirectorySeparator(full) && full.Length == Path.GetPathRoot(full)?.Length
            ? full
            : Path.TrimEndingDirectorySeparator(full);
    }

    private static string Fold(string value)
    {
        try
        {
            return value.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // An unpaired surrogate is not valid Unicode, so there is nothing to normalise.
            return value;
        }
    }
}
