using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// Why a path could not be read while a folder was walked. The reasons are kept apart because the
/// right reaction differs: a lock may clear in a moment, a denied path will not, and an offline
/// cloud placeholder needs the sync client rather than a retry (BAK-12).
/// </summary>
public enum UnreadableReason
{
    /// <summary>The account may not read the path.</summary>
    AccessDenied,

    /// <summary>Another process holds the file open without sharing it.</summary>
    SharingViolation,

    /// <summary>The file is a cloud placeholder whose content is not on this PC (offline sync client).</summary>
    CloudUnavailable,

    /// <summary>Any other read failure.</summary>
    Other,
}

/// <summary>A path a walk could not read, relative to the walked root, with the reason.</summary>
/// <param name="RelativePath">The path below the snapshot root, with forward slashes.</param>
/// <param name="Reason">Why it could not be read.</param>
public sealed record UnreadablePath(string RelativePath, UnreadableReason Reason);

/// <summary>Whether the walked folder exists.</summary>
public enum Presence
{
    /// <summary>The folder exists and was walked.</summary>
    Present,

    /// <summary>The folder does not exist; there is nothing to read.</summary>
    Missing,
}

/// <summary>One file seen by a walk.</summary>
/// <param name="RelativePath">The path below the snapshot root, with forward slashes.</param>
/// <param name="Length">The size in bytes.</param>
/// <param name="LastWriteUtc">The last write time in UTC.</param>
/// <param name="Sha256Hex">The SHA-256 of the content in lowercase hex, or null while the file has not been hashed.</param>
public sealed record FileEntry(string RelativePath, long Length, DateTime LastWriteUtc, string? Sha256Hex);

/// <summary>
/// What a walk saw in a folder (ARCHITECTURE 5.1): the files and empty directories that were read,
/// and the paths that could not be. A validated value, built only through <see cref="Create"/>.
/// </summary>
/// <remarks>
/// <see cref="Root"/> is the location actually walked, which is the link target when the save
/// folder is itself a link (D5). Hashes are not part of a walk: <see cref="FileEntry.Sha256Hex"/> is
/// filled by a separate step so a status sweep never reads file content (ARCHITECTURE 5.1 item 3).
/// <see cref="Unreadable"/> is data and each consumer decides what it means (C2): status reports
/// "not fully checked", backup packs the rest as partial, restore stops before the swap and Diff
/// reports Indeterminate. Emptiness is decided in one place, <see cref="IsProvablyEmpty"/>.
/// </remarks>
public sealed class Snapshot
{
    private Snapshot(
        string root,
        Presence presence,
        IReadOnlyList<FileEntry> files,
        IReadOnlyList<string> emptyDirectories,
        IReadOnlyList<UnreadablePath> unreadable)
    {
        Root = root;
        Presence = presence;
        Files = files;
        EmptyDirectories = emptyDirectories;
        Unreadable = unreadable;
    }

    /// <summary>The location actually walked (the link target when the save folder is a link).</summary>
    public string Root { get; }

    /// <summary>Whether the folder exists.</summary>
    public Presence Presence { get; }

    /// <summary>The files that were read; no two share a path under <see cref="WindowsPathComparer"/>.</summary>
    public IReadOnlyList<FileEntry> Files { get; }

    /// <summary>The relative paths of the directories that were read and hold nothing.</summary>
    public IReadOnlyList<string> EmptyDirectories { get; }

    /// <summary>The paths that could not be read; empty for a missing folder.</summary>
    public IReadOnlyList<UnreadablePath> Unreadable { get; }

    /// <summary>
    /// True only when there is provably nothing to protect: the folder is missing, or it was read
    /// completely and holds no file (empty directories do not count). Never true when anything was
    /// unreadable, because access denied is not empty; a folder whose files all sit in an
    /// unreadable subfolder is therefore not empty.
    /// </summary>
    public bool IsProvablyEmpty => Presence == Presence.Missing || (Files.Count == 0 && Unreadable.Count == 0);

    /// <summary>Builds a snapshot, copying the given lists so later changes to them cannot alter it.</summary>
    /// <exception cref="ArgumentException">
    /// A missing folder was given files, empty directories or unreadable entries (it has nothing to
    /// read), or two files share a path under <see cref="WindowsPathComparer"/>.
    /// </exception>
    public static Snapshot Create(
        string root,
        Presence presence,
        IReadOnlyList<FileEntry> files,
        IReadOnlyList<string> emptyDirectories,
        IReadOnlyList<UnreadablePath> unreadable)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(emptyDirectories);
        ArgumentNullException.ThrowIfNull(unreadable);

        if (presence == Presence.Missing && (files.Count > 0 || emptyDirectories.Count > 0 || unreadable.Count > 0))
        {
            throw new ArgumentException("A missing folder has nothing to read, so it has no files, directories or unreadable entries.", nameof(presence));
        }

        HashSet<string> seen = new(WindowsPathComparer.Instance);
        foreach (FileEntry file in files)
        {
            if (!seen.Add(file.RelativePath))
            {
                throw new ArgumentException($"Two files share the path \"{file.RelativePath}\".", nameof(files));
            }
        }

        return new Snapshot(root, presence, [.. files], [.. emptyDirectories], [.. unreadable]);
    }
}
