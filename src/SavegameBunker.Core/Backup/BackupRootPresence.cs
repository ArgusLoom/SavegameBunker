namespace SavegameBunker.Core.Backup;

/// <summary>
/// What <see cref="ArchiveStore.ProbeRoot"/> can tell about a backup root without creating anything (R2-IN-04, PA-14).
/// </summary>
/// <remarks>
/// The status verdict does not use the difference: a status row says <see cref="StatusVerdictKind.BackupFolderNotAvailable"/>
/// for all three unusable answers. Only the App's wording ("connect the drive" against "the folder isn't there yet") and
/// its Back up button read it.
/// </remarks>
public enum BackupRootPresence
{
    /// <summary>No backup root is configured: the path is null, empty or blank.</summary>
    NotConfigured,

    /// <summary>The folder exists.</summary>
    Available,

    /// <summary>The folder does not exist but the volume it would be on does, so a backup can create it.</summary>
    FolderMissing,

    /// <summary>
    /// The volume is not there: an unmounted drive letter, a share that does not answer, or a path that has no root.
    /// </summary>
    VolumeOffline,
}
