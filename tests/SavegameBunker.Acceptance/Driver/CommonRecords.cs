namespace SavegameBunker.Acceptance.Driver;

/// <summary>
/// What an operation did, in terms a user can tell apart. One shared vocabulary keeps a declined
/// restore, a skipped backup and a failure from ever being read as the same result by a contract.
/// </summary>
public enum OutcomeKind
{
    /// <summary>A new archive or catalog write was produced.</summary>
    Created,

    /// <summary>An archive was produced but some files were left out (a "partial" backup).</summary>
    Partial,

    /// <summary>There was nothing to protect, so nothing was written and nothing was lost.</summary>
    NothingToProtect,

    /// <summary>An unchanged save set was already backed up, so no new archive was written.</summary>
    Reused,

    /// <summary>The operation failed; the failure code says why.</summary>
    Failed,

    /// <summary>The caller cancelled the operation while it ran.</summary>
    Cancelled,

    /// <summary>The user answered "no" to a confirmation, so nothing was changed.</summary>
    Declined,

    /// <summary>A restore completed and the save folder now holds the archive's files.</summary>
    Restored,

    /// <summary>An archive was removed.</summary>
    Deleted,
}

/// <summary>How an archive's file name classifies it, as the user sees it in the restore list.</summary>
public enum ArchiveNameKind
{
    /// <summary>An ordinary complete backup.</summary>
    Plain,

    /// <summary>A backup that left some files out.</summary>
    Partial,

    /// <summary>The safety backup a restore takes of the current saves before replacing them.</summary>
    PreRestore,
}

/// <summary>
/// The well-known folder locations path templates expand from. The engine reads them from the
/// machine (v1) or from a synthetic set (v2), so a contract compares against these values instead
/// of querying the machine itself.
/// </summary>
/// <param name="Documents">The Documents folder, which OneDrive may have relocated.</param>
/// <param name="SavedGames">The Saved Games folder, or null when it cannot be resolved.</param>
/// <param name="AppData">The roaming application data folder.</param>
/// <param name="LocalAppData">The local application data folder.</param>
/// <param name="UserProfile">The user's profile folder.</param>
public sealed record KnownFolderValues(
    string? Documents,
    string? SavedGames,
    string AppData,
    string LocalAppData,
    string UserProfile);
