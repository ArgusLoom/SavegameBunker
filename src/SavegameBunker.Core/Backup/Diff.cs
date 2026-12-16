using SavegameBunker.Core.Paths;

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

    /// <summary>
    /// Compare length and time exactly, for a v2 manifest whose times were recorded from the same file system
    /// (assumption A1, owner to confirm). A tolerance could call a same-length edit "up to date"; an exact
    /// comparison can only raise a false alarm, which one Backup press settles, so a false alarm is preferred
    /// to a false "up to date".
    /// </summary>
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
/// The pure comparison of two snapshots (BAK-09). It reads no file and no clock, so a status check cannot
/// race a backup over shared state; the operations that mutate disk are serialized elsewhere (OD14).
/// </summary>
public static class Diff
{
    /// <summary>
    /// Compares <paramref name="baseline"/> (an archive's manifest or a legacy archive's entry list)
    /// with <paramref name="live"/> (the save folder).
    /// </summary>
    /// <remarks>
    /// Path keys are compared with <see cref="WindowsPathComparer"/>, so a case-only rename is the
    /// same path and an NFC/NFD pair is two paths (NTFS keeps both names, WR-07); Added and Modified report the live spelling, Removed the
    /// baseline spelling. Any <c>Unreadable</c> entry on the live side makes the result Indeterminate, so
    /// equality is never claimed over data that was not read. Skip decisions use
    /// <see cref="DiffLevel.Content"/> only; Metadata is a hint for status. At Content level a file
    /// of equal length whose hash is missing on either side is Indeterminate rather than equal or modified,
    /// and a time difference is ignored. At Metadata level a length difference or a time difference beyond
    /// the tolerance is Modified. Empty directories are compared as well: one present on one side only
    /// counts as Added or Removed, because a restore of the archive would not reproduce it (assumption A11);
    /// they do not count towards <see cref="DiffResult.Unchanged"/>, which counts files. The three lists are
    /// sorted by ordinal path so the output is deterministic.
    /// </remarks>
    public static DiffResult Compare(Snapshot baseline, Snapshot live, DiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(options);

        Dictionary<string, FileEntry> baselineFiles = baseline.Files.ToDictionary(f => f.RelativePath, WindowsPathComparer.Instance);
        HashSet<string> livePaths = new(WindowsPathComparer.Instance);
        List<string> added = [];
        List<string> removed = [];
        List<ModifiedFile> modified = [];
        int unchanged = 0;
        bool indeterminate = live.Unreadable.Count > 0;

        foreach (FileEntry liveFile in live.Files)
        {
            livePaths.Add(liveFile.RelativePath);
            if (!baselineFiles.TryGetValue(liveFile.RelativePath, out FileEntry? baselineFile))
            {
                added.Add(liveFile.RelativePath);
                continue;
            }

            switch (CompareFile(baselineFile, liveFile, options))
            {
                case FileVerdict.Same:
                    unchanged++;
                    break;
                case FileVerdict.Different:
                    modified.Add(new ModifiedFile(liveFile.RelativePath, baselineFile, liveFile));
                    break;
                default:
                    indeterminate = true;
                    break;
            }
        }

        removed.AddRange(baseline.Files.Where(f => !livePaths.Contains(f.RelativePath)).Select(f => f.RelativePath));

        HashSet<string> baselineDirectories = new(baseline.EmptyDirectories, WindowsPathComparer.Instance);
        HashSet<string> liveDirectories = new(live.EmptyDirectories, WindowsPathComparer.Instance);
        added.AddRange(live.EmptyDirectories.Where(d => !baselineDirectories.Contains(d)));
        removed.AddRange(baseline.EmptyDirectories.Where(d => !liveDirectories.Contains(d)));

        added.Sort(StringComparer.Ordinal);
        removed.Sort(StringComparer.Ordinal);
        modified.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return new DiffResult(added, removed, modified, unchanged, indeterminate);
    }

    private static FileVerdict CompareFile(FileEntry baseline, FileEntry live, DiffOptions options)
    {
        if (baseline.Length != live.Length)
        {
            return FileVerdict.Different;
        }

        if (options.Level == DiffLevel.Content)
        {
            if (baseline.Sha256Hex is null || live.Sha256Hex is null)
            {
                return FileVerdict.Unknown;
            }

            return string.Equals(baseline.Sha256Hex, live.Sha256Hex, StringComparison.OrdinalIgnoreCase) ? FileVerdict.Same : FileVerdict.Different;
        }

        TimeSpan difference = live.LastWriteUtc - baseline.LastWriteUtc;
        if (difference < TimeSpan.Zero)
        {
            difference = -difference;
        }

        return difference > options.TimeTolerance ? FileVerdict.Different : FileVerdict.Same;
    }

    private enum FileVerdict
    {
        Same,
        Different,
        Unknown,
    }
}
