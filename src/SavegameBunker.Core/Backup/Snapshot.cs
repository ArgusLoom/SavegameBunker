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
/// What a walk saw in a folder (ARCHITECTURE 5.1). Skeleton: the validation and the emptiness rule
/// follow in the next commit.
/// </summary>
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

    /// <summary>The location actually walked.</summary>
    public string Root { get; }

    /// <summary>Whether the folder exists.</summary>
    public Presence Presence { get; }

    /// <summary>The files that were read.</summary>
    public IReadOnlyList<FileEntry> Files { get; }

    /// <summary>The empty directories that were read.</summary>
    public IReadOnlyList<string> EmptyDirectories { get; }

    /// <summary>The paths that could not be read.</summary>
    public IReadOnlyList<UnreadablePath> Unreadable { get; }

    /// <summary>Not yet decided.</summary>
    public bool IsProvablyEmpty => Files.Count < 0;

    /// <summary>Builds a snapshot.</summary>
    public static Snapshot Create(
        string root,
        Presence presence,
        IReadOnlyList<FileEntry> files,
        IReadOnlyList<string> emptyDirectories,
        IReadOnlyList<UnreadablePath> unreadable) => new(root, presence, files, emptyDirectories, unreadable);
}
