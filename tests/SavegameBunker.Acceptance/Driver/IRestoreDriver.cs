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
    PathUnresolvable,
    LayoutOverlap,
    SafetyBackupFailed,
    SafetyBackupIncomplete,
    ArchiveUnreadable,
    ArchiveTooLarge,
    VerificationFailed,
    SwapFailed,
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
public sealed record RestoreOutcome(
    OutcomeKind Kind,
    string? SafetyArchivePath,
    ArchiveNameKind? SafetyNameKind,
    RestoreFailureCode? Failure,
    IReadOnlyList<PromptRecord> Prompts,
    IReadOnlyList<RestoreWarning> Warnings);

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
