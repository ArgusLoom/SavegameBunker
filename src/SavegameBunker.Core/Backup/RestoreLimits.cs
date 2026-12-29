using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The limits above which a restore refuses an archive (SPEC, Restore). A backup over one of them is still written, verified
/// and kept; its result carries them, so the app can say that only unzipping by hand brings these saves back (owner, 2026-12-29).
/// </summary>
/// <param name="Files">The most files.</param>
/// <param name="EmptyFolders">The most folder entries, which in an archive of this app are the empty folders.</param>
/// <param name="Bytes">The most uncompressed bytes of all files together.</param>
public sealed record RestoreLimits(int Files, int EmptyFolders, long Bytes)
{
    /// <summary>The limits the restore applies; the numbers are those of <see cref="RestoreArchiveInspector"/>.</summary>
    internal static RestoreLimits Applied { get; } =
        new(RestoreArchiveInspector.MaxEntries, RestoreArchiveInspector.MaxFolderEntries, RestoreArchiveInspector.MaxTotalBytes);

    /// <summary>
    /// Whether the archive <paramref name="manifest"/> describes is over one of these limits, counted as
    /// <see cref="RestoreArchiveInspector"/> counts it: the list names no file of <c>.savegamebunker/</c>, and the writer adds
    /// a folder entry for each empty folder and for no other.
    /// </summary>
    internal bool AreExceededBy(Manifest manifest) =>
        manifest.Files.Count > Files || manifest.EmptyDirectories.Count > EmptyFolders || manifest.Files.Sum(file => file.Length) > Bytes;
}
