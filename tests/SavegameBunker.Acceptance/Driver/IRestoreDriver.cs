namespace SavegameBunker.Acceptance.Driver;

/// <summary>What the user is asked before the current saves are replaced.</summary>
/// <param name="SaveFolder">The folder that will be replaced.</param>
/// <param name="SafetyArchivePath">The safety backup taken first, or null when there was nothing to protect.</param>
/// <param name="ArchivesPresent">The archives that exist for the game when the question is asked.</param>
public sealed record PromptInfo(string SaveFolder, string? SafetyArchivePath, IReadOnlyList<string> ArchivesPresent);

/// <summary>
/// One question the restore asked and the answer it received. Recorded so a declined restore and a
/// successful no-op can never look alike (KNOW-03): a contract asserts on the question itself.
/// </summary>
public sealed record PromptRecord(PromptInfo Info, bool Answer);

/// <summary>Why a restore stopped before or during the swap.</summary>
public enum RestoreFailureCode
{
    /// <summary>The save folder template could not be resolved to a path.</summary>
    PathUnresolvable,

    /// <summary>The backup folder and the save folder overlap, so replacing the save folder would delete archives.</summary>
    LayoutOverlap,

    /// <summary>The safety backup of the current saves could not be written.</summary>
    SafetyBackupFailed,

    /// <summary>
    /// The current saves could not be fully protected because a file in them could not be read, so
    /// replacing them would delete files that are in no backup. Both the safety backup that skipped
    /// a file (v1) and the readability probe that runs before any write (OD20) end here.
    /// </summary>
    SafetyBackupIncomplete,

    /// <summary>The archive could not be read or extracted: truncated, not a zip, empty or missing.</summary>
    ArchiveUnreadable,

    /// <summary>The archive declares more files or more uncompressed bytes than restore accepts.</summary>
    ArchiveTooLarge,

    /// <summary>The extracted files did not match the archive, so nothing was swapped in.</summary>
    VerificationFailed,

    /// <summary>The old folder could not be moved aside or the restored folder could not be put in place.</summary>
    SwapFailed,

    /// <summary>The archive is not in the game's own folder under the backup folder, so restore refuses to read it.</summary>
    ArchiveNotInBackupFolder,
}

/// <summary>What a restore warns about even though it finished.</summary>
public enum RestoreWarningKind
{
    /// <summary>A temporary folder could not be removed and was left behind.</summary>
    LeftoverFolder,

    /// <summary>A path could not be read while taking the safety backup.</summary>
    SkippedPath,
}

/// <summary>One warning attached to a restore, with the path it concerns.</summary>
public sealed record RestoreWarning(RestoreWarningKind Kind, string? Path);

/// <summary>
/// The result of a restore, with every question it asked. <paramref name="Failure"/> is set only
/// when the kind is Failed.
/// </summary>
/// <param name="Kind">Restored, Declined, Cancelled or Failed; a restore that changed nothing is never Declined unless the user said no.</param>
/// <param name="SafetyArchivePath">The archive that served as the safety copy and still exists, or null when there was nothing to protect or it is gone.</param>
/// <param name="SafetyNameKind">How that archive's name classifies it, or null when there is none.</param>
/// <param name="Failure">Why the restore failed; null unless the kind is Failed.</param>
/// <param name="Prompts">Every question the restore asked, in order, with the answer it got.</param>
/// <param name="Warnings">What the restore warns about; for a failed restore the paths it could not read.</param>
/// <param name="Subject">
/// What a failure tells the user it is about, so a contract can hold "the message names the game" without
/// reading prose: the game's display name for most failures, the archive for a verification failure. Null on
/// success and when a failure names nothing.
/// </param>
/// <param name="Detail">
/// The specific cause a failure reports (the file a verification named, the error an extraction ended with),
/// or null. A contract compares it between two attempts or looks for a file name in it; it never asserts
/// the wording around it.
/// </param>
public sealed record RestoreOutcome(
    OutcomeKind Kind,
    string? SafetyArchivePath,
    ArchiveNameKind? SafetyNameKind,
    RestoreFailureCode? Failure,
    IReadOnlyList<PromptRecord> Prompts,
    IReadOnlyList<RestoreWarning> Warnings,
    string? Subject = null,
    string? Detail = null);

/// <summary>The restore behaviours of the engine as user-visible outcomes.</summary>
public interface IRestoreDriver
{
    /// <summary>
    /// Restores <paramref name="archivePath"/> over the game's save folder. <paramref name="confirm"/>
    /// answers the question the engine asks before replacing anything; returning false must leave the
    /// saves untouched.
    /// </summary>
    Task<RestoreOutcome> RestoreAsync(
        string catalogPath,
        string gameId,
        string archivePath,
        Func<PromptInfo, bool> confirm,
        IProgress<int>? progress = null,
        CancellationToken ct = default);
}
