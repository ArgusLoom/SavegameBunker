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
