using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// RST-07: the recovery state table of <c>05-01-PLAN.md</c> as a pure function. The totality test walks the
/// whole input space (4 journal conditions x 2 LiveExistedBefore x 3^4 folder presences x 7 safety states x 3 aside
/// coverages = 13608 inputs) and holds the table's properties over every one of them.
/// </summary>
public sealed class RestoreRecoveryTableTests
{
    private static readonly FolderPresence[] Presences = Enum.GetValues<FolderPresence>();

    /// <summary>Every input of the state space, in a fixed order.</summary>
    private static IEnumerable<RecoveryInput> AllInputs()
    {
        foreach (JournalCondition j in Enum.GetValues<JournalCondition>())
            foreach (bool b in new[] { false, true })
                foreach (FolderPresence l in Presences)
                    foreach (FolderPresence o in Presences)
                        foreach (FolderPresence n in Presences)
                            foreach (FolderPresence t in Presences)
                                foreach (SafetyArchiveState s in Enum.GetValues<SafetyArchiveState>())
                                    foreach (AsideCoverage c in Enum.GetValues<AsideCoverage>())
                                    {
                                        yield return new RecoveryInput(j, b, l, o, n, t, s, c);
                                    }
    }

    private static RecoveryInput Input(
        string lont,
        JournalCondition journal = JournalCondition.Valid,
        bool liveExistedBefore = true,
        SafetyArchiveState safety = SafetyArchiveState.NotChecked,
        AsideCoverage coverage = AsideCoverage.NotChecked)
    {
        FolderPresence Of(char c) => c switch
        {
            'P' => FolderPresence.Present,
            'A' => FolderPresence.Absent,
            'U' => FolderPresence.Unknown,
            _ => throw new ArgumentException($"Unknown presence letter '{c}'.", nameof(lont)),
        };

        return new RecoveryInput(journal, liveExistedBefore, Of(lont[0]), Of(lont[1]), Of(lont[2]), Of(lont[3]), safety, coverage);
    }

    /// <summary>The row each of the 16 present/absent combinations of L, O, N, T belongs to, as the table lists them.</summary>
    private static readonly Dictionary<string, RecoveryRow> RowByLont = new()
    {
        ["PAAA"] = RecoveryRow.JournalLeft,
        ["PAPA"] = RecoveryRow.StagingBesideLive,
        ["APPA"] = RecoveryRow.MidSwap,
        ["APAA"] = RecoveryRow.OldOnly,
        ["PPAA"] = RecoveryRow.OldLeftAfterSwap,
        ["PAAP"] = RecoveryRow.TrashLeftAfterSwap,
        ["PPPA"] = RecoveryRow.LiveRecreatedMidSwap,
        ["AAPA"] = RecoveryRow.StagingAlone,
        ["AAAA"] = RecoveryRow.NothingFound,
        ["AAAP"] = RecoveryRow.TrashAlone,
        ["AAPP"] = RecoveryRow.TrashAlone,
        ["PPAP"] = RecoveryRow.OldAndTrash,
        ["PPPP"] = RecoveryRow.OldAndTrash,
        ["APAP"] = RecoveryRow.OldAndTrash,
        ["APPP"] = RecoveryRow.OldAndTrash,
        ["PAPP"] = RecoveryRow.Unexpected,
    };

    private static char Letter(FolderPresence p) => p switch
    {
        FolderPresence.Present => 'P',
        FolderPresence.Absent => 'A',
        _ => 'U',
    };

    private static string Lont(RecoveryInput i) =>
        string.Concat(Letter(i.Live), Letter(i.Old), Letter(i.New), Letter(i.Trash));

    private static bool AnyUnknown(RecoveryInput i) =>
        i.Live == FolderPresence.Unknown || i.Old == FolderPresence.Unknown
        || i.New == FolderPresence.Unknown || i.Trash == FolderPresence.Unknown;

    /// <summary>True when exactly one of O and T is a present folder and the other is absent (input C counts only then).</summary>
    private static bool ExactlyOneAside(RecoveryInput i) =>
        (i.Old == FolderPresence.Present && i.Trash == FolderPresence.Absent)
        || (i.Old == FolderPresence.Absent && i.Trash == FolderPresence.Present);

    private static bool Same(RecoveryDecision a, RecoveryDecision b) =>
        a.Row == b.Row && a.Silent == b.Silent && a.PutOldBackFrom == b.PutOldBackFrom
        && a.PreviousSavesAreSafe == b.PreviousSavesAreSafe && a.Choices.SequenceEqual(b.Choices);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-042")]
    public void Decide_is_total_over_all_13608_inputs_and_every_decision_has_no_dead_end()
    {
        int count = 0;
        foreach (RecoveryInput input in AllInputs())
        {
            count++;
            RecoveryDecision decision = RestoreRecoveryTable.Decide(input);

            Assert.NotNull(decision);
            Assert.NotNull(decision.Choices);
            bool noDeadEnd = decision.Silent is not null
                ? decision.Choices.Count == 0
                : decision.Choices.Contains(RecoveryChoice.KeepFolders);
            Assert.True(noDeadEnd, $"Dead end: {input} -> {decision}");
            Assert.Equal(decision.IsSilent, decision.Choices.Count == 0);
            Assert.Equal(decision.Choices.Contains(RecoveryChoice.PutOldBack), decision.PutOldBackFrom is not null);
        }

        Assert.Equal(13608, count);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-042")]
    public void Decide_is_deterministic_and_refuses_a_missing_input()
    {
        RecoveryInput input = Input("APPA", safety: SafetyArchiveState.Verified, coverage: AsideCoverage.Covered);

        Assert.True(Same(RestoreRecoveryTable.Decide(input), RestoreRecoveryTable.Decide(input)));
        Assert.Throws<ArgumentNullException>(() => RestoreRecoveryTable.Decide(null!));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-042")]
    public void An_unobservable_folder_an_invalid_journal_and_a_conflicting_journal_only_offer_KeepFolders()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            bool unobservable = input.Journal == JournalCondition.Valid && AnyUnknown(input);
            if (!unobservable && input.Journal is not (JournalCondition.Invalid or JournalCondition.Conflicting))
            {
                continue;
            }

            RecoveryDecision decision = RestoreRecoveryTable.Decide(input);
            Assert.True(decision.Silent is null, $"Silent action: {input}");
            Assert.True(decision.Choices.SequenceEqual([RecoveryChoice.KeepFolders]), $"Choices: {input}");
            Assert.Null(decision.PutOldBackFrom);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-042")]
    public void A_journal_tmp_the_reader_refuses_is_deleted_silently_whatever_the_folders_show()
    {
        foreach (RecoveryInput input in AllInputs().Where(i => i.Journal == JournalCondition.StagingOnly))
        {
            RecoveryDecision decision = RestoreRecoveryTable.Decide(input);
            Assert.Equal(RecoveryRow.JournalNotPublished, decision.Row);
            Assert.Equal(SilentAction.DeleteUnpublishedJournal, decision.Silent);
            Assert.Empty(decision.Choices);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-043")]
    public void Every_input_maps_to_the_row_the_table_names()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryRow expected = input.Journal switch
            {
                JournalCondition.StagingOnly => RecoveryRow.JournalNotPublished,
                JournalCondition.Invalid => RecoveryRow.JournalUnreadable,
                JournalCondition.Conflicting => RecoveryRow.JournalConflict,
                _ when AnyUnknown(input) => RecoveryRow.CannotObserve,
                _ => RowByLont[Lont(input)],
            };

            Assert.True(expected == RestoreRecoveryTable.Decide(input).Row, $"Row: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-043")]
    public void The_row_list_covers_all_16_combinations_and_every_row_is_reachable()
    {
        Assert.Equal(16, RowByLont.Count);
        Assert.Equal(16, Enum.GetValues<RecoveryRow>().Length);

        HashSet<RecoveryRow> reached = [.. AllInputs().Select(i => RestoreRecoveryTable.Decide(i).Row)];
        Assert.Equal(Enum.GetValues<RecoveryRow>().Length, reached.Count);
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-043")]
    [InlineData(false)]
    [InlineData(true)]
    public void R1_a_journal_beside_an_intact_save_folder_is_discarded_silently(bool liveExistedBefore)
    {
        foreach (SafetyArchiveState safety in Enum.GetValues<SafetyArchiveState>())
            foreach (AsideCoverage coverage in Enum.GetValues<AsideCoverage>())
            {
                RecoveryDecision decision = RestoreRecoveryTable.Decide(Input("PAAA", liveExistedBefore: liveExistedBefore, safety: safety, coverage: coverage));

                Assert.Equal(RecoveryRow.JournalLeft, decision.Row);
                Assert.Equal(SilentAction.DiscardJournal, decision.Silent);
                Assert.Empty(decision.Choices);
                Assert.Null(decision.PutOldBackFrom);
            }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-042")]
    public void A_coverage_that_cannot_count_equals_the_same_input_with_coverage_not_checked()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            if (input.Safety == SafetyArchiveState.Verified && ExactlyOneAside(input))
            {
                continue;
            }

            RecoveryDecision actual = RestoreRecoveryTable.Decide(input);
            RecoveryDecision normalized = RestoreRecoveryTable.Decide(input with { Coverage = AsideCoverage.NotChecked });
            Assert.True(Same(actual, normalized), $"Coverage counted where it must not: {input}");
        }
    }
}
