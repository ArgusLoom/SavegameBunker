namespace SavegameBunker.Core.Progress;

/// <summary>
/// The stage an operation is in, named after the EnsureBackup and restore stages (ARCHITECTURE
/// section 5.2). A change of phase is always worth showing, so the throttle never holds one back.
/// </summary>
public enum OperationPhase
{
    /// <summary>Enumerating the files of the save folder.</summary>
    Walking,

    /// <summary>Hashing file contents to compare against an archive.</summary>
    Hashing,

    /// <summary>Writing the archive.</summary>
    Packing,

    /// <summary>Reading the finished archive back to verify it.</summary>
    Verifying,

    /// <summary>Moving the verified archive to its final name.</summary>
    Publishing,

    /// <summary>Restore: extracting an archive into a temporary folder.</summary>
    Extracting,

    /// <summary>Restore: replacing the live folder with the extracted one.</summary>
    Swapping,
}
