namespace SavegameBunker.Core.Restore;

/// <summary>
/// The row of the recovery state table that an input falls into (RST-07). The table lives in
/// <c>docs/wiki/concepts/recovery-state-table.md</c> and is the specification; each member names its row id there.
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
/// may happen next by calling it, so they cannot disagree. The table in <c>recovery-state-table.md</c> is the source; a needed
/// change goes through the table first (D-12).
/// </summary>
/// <remarks>
/// <para>
/// Rows, with the presence of L (live), O (old), N (staging) and T (trash); every row except R1 and R2 keeps the
/// <see cref="RecoveryChoice.KeepFolders"/> escape. B is <see cref="RecoveryInput.LiveExistedBefore"/>.
/// </para>
/// <list type="bullet">
/// <item>R1 PAAA: silent <see cref="SilentAction.DiscardJournal"/>.</item>
/// <item>R2 PAPA: silent <see cref="SilentAction.CleanStaging"/>.</item>
/// <item>R3 APPA: {FinishRestore unless the aside folder is NotCovered, PutOldBack from the old folder, KeepFolders}.</item>
/// <item>R4 APAA: {PutOldBack from the old folder, KeepFolders}.</item>
/// <item>R5 PPAA and R6 PAAP: silent <see cref="SilentAction.CleanLeftover"/> when verified and covered, else {KeepFolders}.</item>
/// <item>R7 PPPA, R11 (old and trash together), R12 PAPP: {KeepFolders}.</item>
/// <item>R8 AAPA and R9 AAAA: B false is silent (CleanStaging, DiscardJournal); B true with a verified archive offers
/// PutOldBack from the archive, otherwise {KeepFolders}.</item>
/// <item>R10 AA?P: with B, a verified archive and a covered trash {PutOldBack from the archive, KeepFolders}, else {KeepFolders}.</item>
/// <item>RU (a presence is Unknown), RJ (invalid journal), RC (conflicting journals): {KeepFolders}.</item>
/// <item>RT (journal tmp the reader refuses): silent <see cref="SilentAction.DeleteUnpublishedJournal"/>.</item>
/// </list>
/// <para>
/// The safety state and the coverage change only <see cref="RecoveryDecision.PreviousSavesAreSafe"/>, silent versus
/// prompted in R5 and R6, whether FinishRestore is offered at R3, and whether the put-back from the archive is offered
/// at R8, R9 and R10. A coverage counts only for a verified archive with exactly one aside folder.
/// </para>
/// </remarks>
public static class RestoreRecoveryTable
{
    private static readonly IReadOnlyList<RecoveryChoice> KeepOnly = [RecoveryChoice.KeepFolders];

    private static readonly IReadOnlyList<RecoveryChoice> PutBackOrKeep =
        [RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders];

    private static readonly IReadOnlyList<RecoveryChoice> FinishPutBackOrKeep =
        [RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders];

    /// <summary>Decides what recovery does for the observed state of one interrupted restore.</summary>
    /// <param name="input">The journal condition, the folder presences, the safety state and the aside coverage.</param>
    public static RecoveryDecision Decide(RecoveryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        RecoveryRow row = Classify(input);
        bool verified = input.Safety == SafetyArchiveState.Verified;
        AsideCoverage coverage = CountedCoverage(input);
        bool covered = verified && coverage == AsideCoverage.Covered;
        bool safe = input.Journal == JournalCondition.Valid && !AnyUnknown(input) && verified
            && ((input.Old == FolderPresence.Absent && input.Trash == FolderPresence.Absent) || coverage == AsideCoverage.Covered);

        // The row decides first; S and C are consulted only in the arms the table names.
        return row switch
        {
            RecoveryRow.JournalLeft => Silent(row, SilentAction.DiscardJournal, safe),
            RecoveryRow.StagingBesideLive => Silent(row, SilentAction.CleanStaging, safe),
            RecoveryRow.JournalNotPublished => Silent(row, SilentAction.DeleteUnpublishedJournal, safe),
            RecoveryRow.MidSwap => new RecoveryDecision(
                row,
                null,
                coverage == AsideCoverage.NotCovered ? PutBackOrKeep : FinishPutBackOrKeep,
                PutOldBackSource.OldFolder,
                safe),
            RecoveryRow.OldOnly => new RecoveryDecision(row, null, PutBackOrKeep, PutOldBackSource.OldFolder, safe),
            RecoveryRow.OldLeftAfterSwap or RecoveryRow.TrashLeftAfterSwap =>
                covered ? Silent(row, SilentAction.CleanLeftover, safe) : Prompt(row, safe),
            RecoveryRow.StagingAlone => input.LiveExistedBefore
                ? FromArchiveWhenVerified(row, verified, safe)
                : Silent(row, SilentAction.CleanStaging, safe),
            RecoveryRow.NothingFound => input.LiveExistedBefore
                ? FromArchiveWhenVerified(row, verified, safe)
                : Silent(row, SilentAction.DiscardJournal, safe),
            RecoveryRow.TrashAlone => FromArchiveWhenVerified(row, input.LiveExistedBefore && covered, safe),
            _ => Prompt(row, safe),
        };
    }

    /// <summary>
    /// True when a full verification of the safety archive can change the decision or its wording: the journal is
    /// valid, no folder is Unknown, the journal records an archive, and the row is not one of the silent rows that
    /// never read it (R1, R2, and R8 and R9 with no live folder before). Plan 05-09 calls it so the archive is
    /// verified only when that matters (research D1).
    /// </summary>
    /// <param name="input">The observed state; only the journal, the presences, B and S are read.</param>
    public static bool NeedsSafetyVerdict(RecoveryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.Journal != JournalCondition.Valid || AnyUnknown(input) || input.Safety == SafetyArchiveState.NoSafetyArchive)
        {
            return false;
        }

        RecoveryRow row = Classify(input);
        bool silentWithoutArchive = row is RecoveryRow.JournalLeft or RecoveryRow.StagingBesideLive
            || (row is RecoveryRow.StagingAlone or RecoveryRow.NothingFound && !input.LiveExistedBefore);
        return !silentWithoutArchive;
    }

    /// <summary>
    /// True when the aside folder's coverage can change the decision or its wording: the journal is valid, no folder is
    /// Unknown, the archive is verified, and exactly one of O and T is present. Plan 05-09 calls it after the safety
    /// verdict, so the aside folder is hashed only when that matters (review finding 6).
    /// </summary>
    /// <param name="input">The observed state; only the journal, the presences and S are read.</param>
    public static bool NeedsCoverage(RecoveryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        return input.Journal == JournalCondition.Valid && !AnyUnknown(input)
            && input.Safety == SafetyArchiveState.Verified && ExactlyOneAside(input);
    }

    private static RecoveryDecision Silent(RecoveryRow row, SilentAction action, bool safe) =>
        new(row, action, [], null, safe);

    private static RecoveryDecision Prompt(RecoveryRow row, bool safe) =>
        new(row, null, KeepOnly, null, safe);

    private static RecoveryDecision FromArchiveWhenVerified(RecoveryRow row, bool archiveUsable, bool safe) =>
        archiveUsable
            ? new RecoveryDecision(row, null, PutBackOrKeep, PutOldBackSource.SafetyArchive, safe)
            : Prompt(row, safe);

    private static bool AnyUnknown(RecoveryInput input) =>
        input.Live == FolderPresence.Unknown || input.Old == FolderPresence.Unknown
        || input.New == FolderPresence.Unknown || input.Trash == FolderPresence.Unknown;

    private static bool ExactlyOneAside(RecoveryInput input) =>
        (input.Old == FolderPresence.Present && input.Trash == FolderPresence.Absent)
        || (input.Old == FolderPresence.Absent && input.Trash == FolderPresence.Present);

    /// <summary>The coverage that counts: the given one for a verified archive with exactly one aside folder, else NotChecked.</summary>
    private static AsideCoverage CountedCoverage(RecoveryInput input) =>
        input.Safety == SafetyArchiveState.Verified && ExactlyOneAside(input) ? input.Coverage : AsideCoverage.NotChecked;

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

        if (AnyUnknown(input))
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
