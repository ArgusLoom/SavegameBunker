namespace SavegameBunker.Core.Backup;

/// <summary>How closely <see cref="Diff.Compare"/> compares a file on the two sides.</summary>
public enum DiffLevel
{
    /// <summary>Length and last write time (within the tolerance); never reads content. Good for a status hint.</summary>
    Metadata,

    /// <summary>Content hashes. The only level a skip decision may rely on.</summary>
    Content,
}

/// <summary>How <see cref="Diff.Compare"/> compares two snapshots.</summary>
/// <param name="Level">Metadata or content.</param>
/// <param name="TimeTolerance">The largest difference between two last write times that still counts as equal (Metadata level).</param>
public sealed record DiffOptions(DiffLevel Level, TimeSpan TimeTolerance)
{
    /// <summary>Compare hashes; the level skip decisions use.</summary>
    public static DiffOptions ContentExact { get; } = new(DiffLevel.Content, TimeSpan.Zero);

    /// <summary>
    /// Compare length and time with the 2-second tolerance a v1 archive needs, because its baseline
    /// comes from ZIP entry times, which have two-second resolution (STACK finding 5).
    /// </summary>
    public static DiffOptions LegacyMetadata { get; } = new(DiffLevel.Metadata, TimeSpan.FromSeconds(2));

    /// <summary>Compare length and time exactly (assumption A1).</summary>
    public static DiffOptions ManifestMetadata { get; } = new(DiffLevel.Metadata, TimeSpan.Zero);
}

/// <summary>A file that exists on both sides with different content or metadata.</summary>
/// <param name="RelativePath">The path, as the live side spells it.</param>
/// <param name="Baseline">The entry on the baseline side.</param>
/// <param name="Live">The entry on the live side.</param>
public sealed record ModifiedFile(string RelativePath, FileEntry Baseline, FileEntry Live);

/// <summary>The outcome of comparing a baseline snapshot with a live one.</summary>
/// <param name="Added">Paths only the live side has.</param>
/// <param name="Removed">Paths only the baseline has.</param>
/// <param name="Modified">Paths both sides have that differ.</param>
/// <param name="Unchanged">How many paths both sides have that do not differ.</param>
/// <param name="Indeterminate">
/// True when equality cannot be claimed: the live side has unreadable paths, or a file could not be
/// compared at Content level because a hash is missing on a side.
/// </param>
public sealed record DiffResult(
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    IReadOnlyList<ModifiedFile> Modified,
    int Unchanged,
    bool Indeterminate)
{
    /// <summary>True only when nothing was added, removed or modified and the comparison was fully determinate.</summary>
    public bool IsEqual => Added.Count == 0 && Removed.Count == 0 && Modified.Count == 0 && !Indeterminate;
}

/// <summary>
/// The pure comparison of two snapshots. The contract is fixed in phase 2; the logic is BAK-09 in
/// phase 4.
/// </summary>
public static class Diff
{
    /// <summary>
    /// Compares <paramref name="baseline"/> (an archive's manifest or a legacy archive's entry list)
    /// with <paramref name="live"/> (the save folder).
    /// </summary>
    /// <remarks>
    /// Contract: path keys are compared with <c>WindowsPathComparer</c>, so a case-only rename or an
    /// NFC/NFD pair is the same path. Any <c>Unreadable</c> entry on the live side makes the result
    /// Indeterminate, so equality is never claimed over data that was not read. Skip decisions use
    /// <see cref="DiffLevel.Content"/> only; Metadata is a hint for status. At Content level a file
    /// whose hash is missing on either side is Indeterminate rather than equal or modified. The
    /// function reads no file and touches no clock.
    /// </remarks>
    /// <exception cref="NotImplementedException">Always, until BAK-09 in phase 4.</exception>
    public static DiffResult Compare(Snapshot baseline, Snapshot live, DiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(options);
        throw new NotImplementedException("Diff.Compare is implemented by BAK-09 in phase 4");
    }
}
