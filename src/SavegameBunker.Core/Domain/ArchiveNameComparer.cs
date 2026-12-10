namespace SavegameBunker.Core.Domain;

/// <summary>
/// Orders archive names by when they were taken (CONT-02): <see cref="ArchiveName.TakenAt"/>, then
/// <see cref="ArchiveName.Sequence"/> as a number, then the legacy safety marker (absent first),
/// then <see cref="ArchiveKind"/> (Complete first), then the file name without regard to case.
/// Null sorts first. No Core code sorts archive names as strings: <c>-10</c> must come after
/// <c>-9</c>, and a bare name before its <c>-1</c>.
/// </summary>
/// <remarks>
/// Numeric sequence order and <see cref="ArchiveName.TakenAt"/> read from the name for every
/// suffixed form are deliberate v2 rules that differ from v1, which sorted the file path as a string
/// ("-9" ranked newer than "-10") and took the modified time of any suffixed file. In a folder that
/// mixes v1 and v2 archives, "newest" in phases 4 and 5 can therefore pick a different file than v1 did.
/// </remarks>
public sealed class ArchiveNameComparer : IComparer<ArchiveName>
{
    private ArchiveNameComparer()
    {
    }

    /// <summary>The shared instance.</summary>
    public static ArchiveNameComparer Instance { get; } = new();

    /// <inheritdoc />
    public int Compare(ArchiveName? x, ArchiveName? y)
    {
        if (x is null || y is null)
        {
            return x is null ? (y is null ? 0 : -1) : 1;
        }

        int byTime = x.TakenAt.CompareTo(y.TakenAt);
        if (byTime != 0)
        {
            return byTime;
        }

        int bySequence = x.Sequence.CompareTo(y.Sequence);
        if (bySequence != 0)
        {
            return bySequence;
        }

        int bySafetyMarker = x.IsLegacySafetyCopy.CompareTo(y.IsLegacySafetyCopy);
        if (bySafetyMarker != 0)
        {
            return bySafetyMarker;
        }

        int byKind = x.Kind.CompareTo(y.Kind);
        return byKind != 0
            ? byKind
            : string.Compare(x.FileName, y.FileName, StringComparison.OrdinalIgnoreCase);
    }
}
