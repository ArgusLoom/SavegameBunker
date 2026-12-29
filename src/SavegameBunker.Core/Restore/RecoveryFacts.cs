namespace SavegameBunker.Core.Restore;

/// <summary>
/// What recovery found about one of the four folders around a save folder: the target itself, its
/// <c>-old-</c> sibling, its <c>-tmp-</c> staging sibling and its <c>-trash-</c> sibling (RST-07, inputs L, O, N, T
/// of the recovery state table, <c>docs/wiki/concepts/recovery-state-table.md</c>). Named <c>FolderPresence</c> because
/// <c>SavegameBunker.Core.Backup.Presence</c> already exists and the engine imports both namespaces.
/// </summary>
public enum FolderPresence
{
    /// <summary>A directory is there.</summary>
    Present,

    /// <summary>The path was not found and its parent exists.</summary>
    Absent,

    /// <summary>
    /// Recovery cannot tell: access was denied, an I/O error occurred, the parent is missing, or a file sits where a
    /// folder belongs. Never read as <see cref="Absent"/>: a guess here could delete the only copy of the saves.
    /// </summary>
    Unknown,
}

/// <summary>
/// What recovery knows about the safety archive that the journal names (RST-07, input S). Only
/// <see cref="Verified"/> lets a decision rely on the archive; every other state keeps the prompts that need no
/// archive (put the old folder back, keep the folders) and removes the ones that do.
/// </summary>
public enum SafetyArchiveState
{
    /// <summary>The journal records no safety archive: the restore owed none.</summary>
    NoSafetyArchive,

    /// <summary>The archive has not been looked at yet; the caller asks <see cref="RestoreRecoveryTable.NeedsSafetyVerdict"/> first.</summary>
    NotChecked,

    /// <summary>A full verification passed and the manifest's game id equals the journal's.</summary>
    Verified,

    /// <summary>The backup root is unreachable (an unplugged drive, say).</summary>
    VolumeNotFound,

    /// <summary>The backup root is reachable and the archive file is gone.</summary>
    Missing,

    /// <summary>The archive is locked, offline in a cloud folder, or access was denied.</summary>
    Unavailable,

    /// <summary>Verification or the manifest failed, or the manifest names another game.</summary>
    Corrupt,
}

/// <summary>What the journal file (or its absence of a readable one) says (RST-07, input J).</summary>
public enum JournalCondition
{
    /// <summary>
    /// A <c>.json</c>, or a lone <c>&lt;id&gt;.json.tmp</c>, that parses and whose every name equals
    /// <c>target + marker + restoreId</c> beside the recorded target. A <c>.json.tmp</c> that parses counts: its
    /// content was flushed before the publish rename, and a power loss can lose only the rename.
    /// </summary>
    Valid,

    /// <summary>A <c>.json</c> that does not parse or fails the name check.</summary>
    Invalid,

    /// <summary>A lone <c>&lt;id&gt;.json.tmp</c> that the strict reader refuses: the process stopped before the publish.</summary>
    StagingOnly,

    /// <summary>Two valid journals name the same target.</summary>
    Conflicting,
}

/// <summary>
/// Whether the verified safety archive holds everything in the aside folder (RST-07, input C; review findings 1
/// and 6). The aside folder is the <c>-old-</c> folder when only it exists, and the <c>-trash-</c> folder when only
/// that exists. <see cref="RestoreRecoveryTable.Decide"/> reads a value other than <see cref="NotChecked"/> only
/// when the safety state is <see cref="SafetyArchiveState.Verified"/> and exactly one of the two exists.
/// </summary>
public enum AsideCoverage
{
    /// <summary>Nobody compared the folder with the archive, or the comparison could not read a file.</summary>
    NotChecked,

    /// <summary>
    /// Every file in the aside folder has the same path (under the Windows path comparer), the same length and the
    /// same SHA-256 in the safety manifest, and every file was read. Empty folders hold no data and do not count; a
    /// file the manifest has and the folder lacks is fine, because deleting the folder cannot lose it.
    /// </summary>
    Covered,

    /// <summary>
    /// A file in the folder is missing from the manifest or differs from it. This wins over an unread file elsewhere in
    /// the folder, because the uncovered file is known.
    /// </summary>
    NotCovered,
}

/// <summary>
/// Everything <see cref="RestoreRecoveryTable.Decide"/> reads, taken from the journal and the disk and never from
/// the catalog (RST-07).
/// </summary>
/// <param name="Journal">Input J.</param>
/// <param name="LiveExistedBefore">Input B: the save folder existed when the restore began.</param>
/// <param name="Live">Input L: the save folder itself.</param>
/// <param name="Old">Input O: <c>target.savegamebunker-restore-old-&lt;id&gt;</c>.</param>
/// <param name="New">Input N: <c>target.savegamebunker-restore-tmp-&lt;id&gt;</c>.</param>
/// <param name="Trash">Input T: <c>target.savegamebunker-restore-trash-&lt;id&gt;</c>.</param>
/// <param name="Safety">Input S.</param>
/// <param name="Coverage">Input C.</param>
public sealed record RecoveryInput(
    JournalCondition Journal,
    bool LiveExistedBefore,
    FolderPresence Live,
    FolderPresence Old,
    FolderPresence New,
    FolderPresence Trash,
    SafetyArchiveState Safety,
    AsideCoverage Coverage);
