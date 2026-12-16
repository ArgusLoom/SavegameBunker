namespace SavegameBunker.Core.Backup;

/// <summary>
/// The staging file one call owns until it is published, so the cleanup of a failure or a cancel knows what to
/// delete. Shared by the backup engine and the relocator, which clean up the same way.
/// </summary>
internal sealed class StagingAttempt
{
    /// <summary>The staging file, or null when none exists or it has been published or deleted.</summary>
    public string? StagingPath { get; set; }
}
