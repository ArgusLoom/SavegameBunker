namespace SavegameBunker.Core.Restore;

/// <summary>
/// The row of the recovery state table that an input falls into (RST-07). The table lives in
/// <c>.planning/phases/05-restore/05-01-PLAN.md</c> and is the specification; each member names its row id there.
/// </summary>
public enum RecoveryRow
{
    /// <summary>R1: the save folder is there and nothing else is; only the journal is left.</summary>
    JournalLeft,

    /// <summary>R2: staging sits beside the live folder.</summary>
    StagingBesideLive,

    /// <summary>R3: the live folder was moved aside and the staging folder not yet moved in.</summary>
    MidSwap,

    /// <summary>R4: only the old folder is left.</summary>
    OldOnly,

    /// <summary>R5: live and old; the swap finished and the old folder was not removed.</summary>
    OldLeftAfterSwap,

    /// <summary>R6: live and trash; the old folder was renamed to trash and the delete did not finish.</summary>
    TrashLeftAfterSwap,

    /// <summary>R7: live, old and staging; the game recreated the folder between the aside and the move-in.</summary>
    LiveRecreatedMidSwap,

    /// <summary>R8: only the staging folder is left.</summary>
    StagingAlone,

    /// <summary>R9: none of the four folders exists.</summary>
    NothingFound,

    /// <summary>R10: only the trash folder, with or without staging.</summary>
    TrashAlone,

    /// <summary>R11: old and trash together, which the swap sequence never produces.</summary>
    OldAndTrash,

    /// <summary>R12: live, staging and trash, which the swap sequence never produces.</summary>
    Unexpected,

    /// <summary>RU: a valid journal and a folder whose presence could not be read.</summary>
    CannotObserve,

    /// <summary>RJ: the journal file is unreadable or fails its own checks.</summary>
    JournalUnreadable,

    /// <summary>RT: a lone journal tmp file that the strict reader refuses; the restore never started.</summary>
    JournalNotPublished,

    /// <summary>RC: two valid journals name the same target.</summary>
    JournalConflict,
}

/// <summary>What the user may choose at a prompted row (RST-08 wording is Phase 7).</summary>
public enum RecoveryChoice
{
    /// <summary>Move the staging folder in. The old folder is deleted only when the safety archive provably holds it.</summary>
    FinishRestore,

    /// <summary>Bring the previous saves back; <see cref="RecoveryDecision.PutOldBackFrom"/> says from where.</summary>
    PutOldBack,

    /// <summary>
    /// Delete only the journal file and leave every folder under its marker name for the startup leftover report
    /// (review finding 5). Offered at every prompt, so no recovery state blocks a game for good.
    /// </summary>
    KeepFolders,
}

/// <summary>An action recovery runs without asking.</summary>
public enum SilentAction
{
    /// <summary>Delete the journal; nothing else is left.</summary>
    DiscardJournal,

    /// <summary>Delete a lone journal tmp file the reader refuses.</summary>
    DeleteUnpublishedJournal,

    /// <summary>Delete the staging folder, then the journal.</summary>
    CleanStaging,

    /// <summary>Delete the aside folder, which the verified safety archive provably holds, then the journal.</summary>
    CleanLeftover,
}

/// <summary>Where <see cref="RecoveryChoice.PutOldBack"/> takes the previous saves from; the trash folder is never one.</summary>
public enum PutOldBackSource
{
    /// <summary>The <c>-old-</c> folder on the save volume (rows R3 and R4).</summary>
    OldFolder,

    /// <summary>The verified safety archive (rows R8, R9 and R10).</summary>
    SafetyArchive,
}

/// <summary>
/// What recovery does for one input: either exactly one silent action and no choice, or no silent action and a
/// non-empty list of choices that contains <see cref="RecoveryChoice.KeepFolders"/> (no dead end).
/// </summary>
/// <param name="Row">The row of the state table.</param>
/// <param name="Silent">The action to run without asking, if any.</param>
/// <param name="Choices">The choices to offer when <paramref name="Silent"/> is null.</param>
/// <param name="PutOldBackFrom">Set exactly when <paramref name="Choices"/> holds <see cref="RecoveryChoice.PutOldBack"/>.</param>
/// <param name="PreviousSavesAreSafe">
/// True when the journal is valid, no presence is unknown, the safety archive is verified, and either no aside folder
/// exists or the one present is covered by the archive. Phase 7 words its prompt from it.
/// </param>
public sealed record RecoveryDecision(
    RecoveryRow Row,
    SilentAction? Silent,
    IReadOnlyList<RecoveryChoice> Choices,
    PutOldBackSource? PutOldBackFrom,
    bool PreviousSavesAreSafe)
{
    /// <summary>True when recovery acts without asking.</summary>
    public bool IsSilent => Silent is not null;
}

/// <summary>
/// The recovery state table (RST-07) as one pure function: the same input gives the same decision, with no I/O, no
/// clock and no catalog. The restore engine (plans 05-04 to 05-07) and the recovery facade (05-09) both decide what
/// may happen next by calling it, so they cannot disagree. The table in <c>05-01-PLAN.md</c> is the source; a needed
/// change goes through the table first (D-12).
/// </summary>
public static class RestoreRecoveryTable
{
    private static readonly IReadOnlyList<RecoveryChoice> KeepOnly = [RecoveryChoice.KeepFolders];

    /// <summary>Decides what recovery does for the observed state of one interrupted restore.</summary>
    /// <param name="input">The journal condition, the folder presences, the safety state and the aside coverage.</param>
    public static RecoveryDecision Decide(RecoveryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        RecoveryRow row = Classify(input);
        return row switch
        {
            RecoveryRow.JournalLeft => Silent(row, SilentAction.DiscardJournal),
            RecoveryRow.JournalNotPublished => Silent(row, SilentAction.DeleteUnpublishedJournal),
            _ => new RecoveryDecision(row, null, KeepOnly, null, false),
        };
    }

    /// <summary>RED stub.</summary>
    public static bool NeedsSafetyVerdict(RecoveryInput input) => false;

    /// <summary>RED stub.</summary>
    public static bool NeedsCoverage(RecoveryInput input) => false;

    private static RecoveryDecision Silent(RecoveryRow row, SilentAction action) =>
        new(row, action, [], null, false);

    private static RecoveryRow Classify(RecoveryInput input)
    {
        switch (input.Journal)
        {
            case JournalCondition.StagingOnly:
                return RecoveryRow.JournalNotPublished;
            case JournalCondition.Invalid:
                return RecoveryRow.JournalUnreadable;
            case JournalCondition.Conflicting:
                return RecoveryRow.JournalConflict;
        }

        if (input.Live == FolderPresence.Unknown || input.Old == FolderPresence.Unknown
            || input.New == FolderPresence.Unknown || input.Trash == FolderPresence.Unknown)
        {
            return RecoveryRow.CannotObserve;
        }

        bool l = input.Live == FolderPresence.Present;
        bool o = input.Old == FolderPresence.Present;
        bool n = input.New == FolderPresence.Present;
        bool t = input.Trash == FolderPresence.Present;

        return (l, o, n, t) switch
        {
            (true, false, false, false) => RecoveryRow.JournalLeft,
            (true, false, true, false) => RecoveryRow.StagingBesideLive,
            (false, true, true, false) => RecoveryRow.MidSwap,
            (false, true, false, false) => RecoveryRow.OldOnly,
            (true, true, false, false) => RecoveryRow.OldLeftAfterSwap,
            (true, false, false, true) => RecoveryRow.TrashLeftAfterSwap,
            (true, true, true, false) => RecoveryRow.LiveRecreatedMidSwap,
            (false, false, true, false) => RecoveryRow.StagingAlone,
            (false, false, false, false) => RecoveryRow.NothingFound,
            (false, false, _, true) => RecoveryRow.TrashAlone,
            (_, true, _, true) => RecoveryRow.OldAndTrash,
            (true, false, true, true) => RecoveryRow.Unexpected,
        };
    }
}
