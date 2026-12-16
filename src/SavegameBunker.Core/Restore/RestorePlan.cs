using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// The journal of one restore: everything recovery needs to put the saves right after a crash, kept in
/// one record so recovery reads the journal and the disk and never the catalog (RST-06, RST-07, D-07).
/// </summary>
/// <remarks>
/// Write-once. The engine writes it after <c>EnsureBackup</c> has settled (so the safety archive path
/// is known) and before the first restore mutation (the staging extraction), and never changes it;
/// recovery deletes it only when the folders are settled or the user chose to keep them (A2). The
/// three folder names are derived from <see cref="Target"/> and <see cref="RestoreId"/> by
/// <see cref="Create"/>, never scanned for: recovery looks at exactly these three paths, so a folder
/// that merely resembles one is not ours and is never touched.
/// </remarks>
/// <param name="RestoreId">The restore's own id: 32 lower-case hex digits (a GUID in "N" form), never the operation id.</param>
/// <param name="Game">The game whose saves were being replaced.</param>
/// <param name="DisplayName">The game's display name when the restore began, so a recovery prompt can name it without the catalog.</param>
/// <param name="CreatedUtc">When the restore began, in UTC, from the engine's <see cref="TimeProvider"/>.</param>
/// <param name="SaveFolder">The cataloged save folder, the expansion the user knows.</param>
/// <param name="Target">The resolved folder the swap acts on; it differs from <paramref name="SaveFolder"/> only for a link.</param>
/// <param name="Staging">The staging sibling the archive is extracted into: <c>Target + StagingMarker + RestoreId</c>.</param>
/// <param name="Old">The sibling the live folder is moved aside to: <c>Target + OldMarker + RestoreId</c>.</param>
/// <param name="Trash">The sibling the old folder is renamed to before it is deleted: <c>Target + TrashMarker + RestoreId</c>.</param>
/// <param name="ArchivePath">The archive being restored.</param>
/// <param name="ArchiveTakenAt">The local wall-clock time of that archive, as the listing shows it.</param>
/// <param name="SafetyArchivePath">The archive that protects the previous saves, or null when the restore owed none.</param>
/// <param name="BackupRoot">The expanded backup root, or null when none was configured.</param>
/// <param name="LiveExistedBefore">Whether the save folder existed when the restore began.</param>
public sealed record RestorePlan(
    string RestoreId,
    GameId Game,
    string DisplayName,
    DateTime CreatedUtc,
    string SaveFolder,
    string Target,
    string Staging,
    string Old,
    string Trash,
    string ArchivePath,
    DateTime ArchiveTakenAt,
    string? SafetyArchivePath,
    string? BackupRoot,
    bool LiveExistedBefore)
{
    /// <summary>The marker of the staging sibling (the same spelling v1 used).</summary>
    public const string StagingMarker = ".savegamebunker-restore-tmp-";

    /// <summary>The marker of the sibling the live folder is moved aside to (the same spelling v1 used).</summary>
    public const string OldMarker = ".savegamebunker-restore-old-";

    /// <summary>The marker of the sibling the old folder is renamed to before it is deleted (D-01).</summary>
    public const string TrashMarker = ".savegamebunker-restore-trash-";

    /// <summary>
    /// Builds a plan whose three folder names are derived from <paramref name="target"/> and
    /// <paramref name="restoreId"/>, so a caller cannot pass names that disagree with the target.
    /// </summary>
    internal static RestorePlan Create(
        string restoreId,
        GameId game,
        string displayName,
        DateTime createdUtc,
        string saveFolder,
        string target,
        string archivePath,
        DateTime archiveTakenAt,
        string? safetyArchivePath,
        string? backupRoot,
        bool liveExistedBefore) =>
        new(
            restoreId,
            game,
            displayName,
            createdUtc,
            saveFolder,
            target,
            target + StagingMarker + restoreId,
            target + OldMarker + restoreId,
            target + TrashMarker + restoreId,
            archivePath,
            archiveTakenAt,
            safetyArchivePath,
            backupRoot,
            liveExistedBefore);
}
