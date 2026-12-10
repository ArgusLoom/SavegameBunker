namespace SavegameBunker.Core.IO;

/// <summary>
/// Decides whether a reparse-flagged file or folder is a real link (skip it) or ordinary content
/// (keep it). Copied from v1's <c>ReparseFile</c> (ARCH-07) with one deliberate omission.
/// </summary>
/// <remarks>
/// A OneDrive Files On-Demand placeholder also sets <see cref="FileAttributes.ReparsePoint"/> but is
/// real save content, not a link to somewhere else. The link target is the one thing the OS resolves
/// only for an actual symbolic link or junction (<c>IO_REPARSE_TAG_SYMLINK</c>,
/// <c>IO_REPARSE_TAG_MOUNT_POINT</c>); a cloud placeholder never sets those tags, hydrated locally or
/// not, so a missing target tells the two apart. Links are never entered or archived, so a link back
/// up the tree cannot make a walk run forever. Skipping a cloud folder instead would leave it out of
/// every backup and safety backup while restore's delete still removed it.
///
/// The attribute check comes first, as in v1, so a path without the flag never costs a link lookup.
/// Reading the target uses only the read-only APIs listed in <c>build/ReadOnlyApis.txt</c>. A path
/// that cannot be read throws the BCL's IO exception; the caller reports it as unreadable. It must
/// not guess "content" or "link", because an unreadable entry is never evidence of an empty folder
/// (BAK-08).
///
/// v1's <c>HasAnyFile</c> is not copied. It counted a subfolder that threw while being listed as
/// holding no files, so an access-denied save folder could read as empty, which BAK-08 forbids.
/// Phase 4's Snapshot replaces it with <c>Snapshot.IsProvablyEmpty</c>, which answers "not provably
/// empty" for anything it could not read.
/// </remarks>
public static class ReparseRules
{
    /// <summary>
    /// True when the file at <paramref name="path"/> is an actual symbolic link that must not be
    /// followed, counted or archived. <paramref name="attributes"/> is the file's attribute set as
    /// the caller already read it.
    /// </summary>
    public static bool IsFileLink(string path, FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.ReparsePoint)
        && File.ResolveLinkTarget(path, returnFinalTarget: false) is not null;

    /// <summary>
    /// True when the reparse-flagged folder at <paramref name="path"/> is a junction or directory
    /// symbolic link, the only kinds that have a link target. A OneDrive Files On-Demand cloud folder
    /// is reparse-flagged too but holds real save data, so it is not a link here.
    /// </summary>
    public static bool IsDirectoryLink(string path, FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.ReparsePoint)
        && Directory.ResolveLinkTarget(path, returnFinalTarget: false) is not null;
}
