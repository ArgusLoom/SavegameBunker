namespace SavegameBunker.Core.Restore;

/// <summary>Which of the three restore markers a leftover folder carries.</summary>
public enum LeftoverKind
{
    /// <summary>A <c>-tmp-</c> staging folder: the archive was being extracted into it.</summary>
    Staging,

    /// <summary>An <c>-old-</c> folder: the previous saves, moved aside by a restore. It may hold saves the safety archive lacks.</summary>
    Old,

    /// <summary>A <c>-trash-</c> folder: the previous saves, renamed to be deleted. Its safety archive may be gone by now.</summary>
    Trash,
}

/// <summary>
/// A folder beside a save folder that carries one of the restore markers and still exists. It is reported and never
/// deleted by the code that finds it (RST-10).
/// </summary>
/// <remarks>
/// A folder named <c>-old-</c> with no journal may come from v1, which used the same marker, and is reported neutrally
/// (research Pitfall 5): the report says that a folder is there, not that it is safe to delete.
/// </remarks>
/// <param name="Path">The full path of the folder.</param>
/// <param name="Kind">Which marker its name carries.</param>
public sealed record LeftoverFolder(string Path, LeftoverKind Kind);
