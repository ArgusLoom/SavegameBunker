using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// RST-07: the recovery state table of <c>docs/wiki/concepts/recovery-state-table.md</c> as a pure function. The totality test walks the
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

    private static readonly RecoveryChoice[] KeepOnly = [RecoveryChoice.KeepFolders];

    /// <summary>The coverage the table lets count: only with a verified archive and exactly one aside folder.</summary>
    private static AsideCoverage Effective(RecoveryInput i) =>
        i.Safety == SafetyArchiveState.Verified && ExactlyOneAside(i) ? i.Coverage : AsideCoverage.NotChecked;

    private static IEnumerable<RecoveryInput> Rows(string lont, bool? liveExistedBefore = null) =>
        AllInputs().Where(i => i.Journal == JournalCondition.Valid && Lont(i) == lont
            && (liveExistedBefore is null || i.LiveExistedBefore == liveExistedBefore));

    private static void AssertSilent(RecoveryInput input, RecoveryRow row, SilentAction action)
    {
        RecoveryDecision d = RestoreRecoveryTable.Decide(input);
        Assert.True(d.Row == row && d.Silent == action && d.Choices.Count == 0 && d.PutOldBackFrom is null, $"{input} -> {d}");
    }

    private static void AssertPrompt(
        RecoveryInput input, RecoveryRow row, RecoveryChoice[] choices, PutOldBackSource? source = null)
    {
        RecoveryDecision d = RestoreRecoveryTable.Decide(input);
        Assert.True(
            d.Row == row && d.Silent is null && d.Choices.SequenceEqual(choices) && d.PutOldBackFrom == source,
            $"{input} -> {d}");
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-044")]
    public void R2_staging_beside_the_live_folder_is_cleaned_silently_for_every_safety_state_and_coverage()
    {
        foreach (RecoveryInput input in Rows("PAPA"))
        {
            AssertSilent(input, RecoveryRow.StagingBesideLive, SilentAction.CleanStaging);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-044")]
    public void R8_and_R9_with_no_live_folder_to_protect_clean_silently()
    {
        foreach (RecoveryInput input in Rows("AAPA", liveExistedBefore: false))
        {
            AssertSilent(input, RecoveryRow.StagingAlone, SilentAction.CleanStaging);
        }

        foreach (RecoveryInput input in Rows("AAAA", liveExistedBefore: false))
        {
            AssertSilent(input, RecoveryRow.NothingFound, SilentAction.DiscardJournal);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-044")]
    public void R5_and_R6_clean_silently_only_when_the_archive_is_verified_and_covers_the_aside_folder()
    {
        foreach ((string lont, RecoveryRow row) in new[] { ("PPAA", RecoveryRow.OldLeftAfterSwap), ("PAAP", RecoveryRow.TrashLeftAfterSwap) })
        {
            foreach (RecoveryInput input in Rows(lont))
            {
                if (input.Safety == SafetyArchiveState.Verified && input.Coverage == AsideCoverage.Covered)
                {
                    AssertSilent(input, row, SilentAction.CleanLeftover);
                }
                else
                {
                    AssertPrompt(input, row, KeepOnly);
                }
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R3_offers_FinishRestore_and_PutOldBack_from_the_old_folder_and_drops_Finish_only_for_a_known_uncovered_folder()
    {
        foreach (RecoveryInput input in Rows("APPA"))
        {
            bool notCovered = Effective(input) == AsideCoverage.NotCovered;
            RecoveryChoice[] expected = notCovered
                ? [RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders]
                : [RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders];
            AssertPrompt(input, RecoveryRow.MidSwap, expected, PutOldBackSource.OldFolder);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R3_with_a_verified_archive_and_unchecked_coverage_still_offers_FinishRestore()
    {
        RecoveryInput input = Input("APPA", safety: SafetyArchiveState.Verified, coverage: AsideCoverage.NotChecked);

        AssertPrompt(
            input,
            RecoveryRow.MidSwap,
            [RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders],
            PutOldBackSource.OldFolder);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R4_offers_PutOldBack_from_the_old_folder_for_all_seven_safety_states_and_all_coverages()
    {
        foreach (RecoveryInput input in Rows("APAA"))
        {
            AssertPrompt(
                input,
                RecoveryRow.OldOnly,
                [RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders],
                PutOldBackSource.OldFolder);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R8_and_R9_with_a_live_folder_to_protect_offer_the_safety_archive_only_when_it_is_verified()
    {
        foreach ((string lont, RecoveryRow row) in new[] { ("AAPA", RecoveryRow.StagingAlone), ("AAAA", RecoveryRow.NothingFound) })
        {
            foreach (RecoveryInput input in Rows(lont, liveExistedBefore: true))
            {
                if (input.Safety == SafetyArchiveState.Verified)
                {
                    AssertPrompt(
                        input,
                        row,
                        [RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders],
                        PutOldBackSource.SafetyArchive);
                }
                else
                {
                    AssertPrompt(input, row, KeepOnly);
                }
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R10_offers_the_safety_archive_only_with_a_live_folder_to_protect_a_verified_archive_and_a_covered_trash()
    {
        foreach (string lont in new[] { "AAAP", "AAPP" })
        {
            foreach (RecoveryInput input in Rows(lont))
            {
                if (input.LiveExistedBefore && input.Safety == SafetyArchiveState.Verified && input.Coverage == AsideCoverage.Covered)
                {
                    AssertPrompt(
                        input,
                        RecoveryRow.TrashAlone,
                        [RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders],
                        PutOldBackSource.SafetyArchive);
                }
                else
                {
                    AssertPrompt(input, RecoveryRow.TrashAlone, KeepOnly);
                }
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-045")]
    public void R7_R11_and_R12_only_offer_KeepFolders()
    {
        foreach ((string lont, RecoveryRow row) in new[]
        {
            ("PPPA", RecoveryRow.LiveRecreatedMidSwap),
            ("PPAP", RecoveryRow.OldAndTrash),
            ("PPPP", RecoveryRow.OldAndTrash),
            ("APAP", RecoveryRow.OldAndTrash),
            ("APPP", RecoveryRow.OldAndTrash),
            ("PAPP", RecoveryRow.Unexpected),
        })
        {
            foreach (RecoveryInput input in Rows(lont))
            {
                AssertPrompt(input, row, KeepOnly);
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-046")]
    public void PreviousSavesAreSafe_holds_exactly_for_a_valid_journal_a_verified_archive_and_no_uncovered_aside_folder()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            bool asideSettled = (input.Old == FolderPresence.Absent && input.Trash == FolderPresence.Absent)
                || (ExactlyOneAside(input) && input.Coverage == AsideCoverage.Covered);
            bool expected = input.Journal == JournalCondition.Valid && !AnyUnknown(input)
                && input.Safety == SafetyArchiveState.Verified && asideSettled;

            Assert.True(expected == RestoreRecoveryTable.Decide(input).PreviousSavesAreSafe, $"Safe flag: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-046")]
    public void Varying_the_safety_state_and_coverage_changes_only_the_safe_flag_and_the_choices_the_table_names()
    {
        foreach (IGrouping<(JournalCondition, bool, string), RecoveryInput> group in
                 AllInputs().GroupBy(i => (i.Journal, i.LiveExistedBefore, Lont(i))))
        {
            RecoveryDecision first = RestoreRecoveryTable.Decide(group.First());
            string expected = Projection(first);
            foreach (RecoveryInput input in group)
            {
                RecoveryDecision d = RestoreRecoveryTable.Decide(input);
                Assert.True(expected == Projection(d), $"Safety or coverage changed more than it may: {input}");

                // Phase 7 needs KeepFolders in every prompt; only a silent R5/R6 cleanup drops the list.
                Assert.True(d.IsSilent || d.Choices.Contains(RecoveryChoice.KeepFolders), $"{input}");
            }
        }

        // What S and C may not change: the row, the silent action outside R5 and R6, and every choice other than
        // FinishRestore (R3) and the put-back from the safety archive (R8, R9, R10).
        static string Projection(RecoveryDecision d)
        {
            if (d.Row is RecoveryRow.OldLeftAfterSwap or RecoveryRow.TrashLeftAfterSwap)
            {
                return d.Row.ToString();
            }

            IEnumerable<RecoveryChoice> kept = d.Choices.Where(c =>
                c != RecoveryChoice.FinishRestore
                && !(c == RecoveryChoice.PutOldBack && d.PutOldBackFrom == PutOldBackSource.SafetyArchive));
            return $"{d.Row}|{d.Silent}|{string.Join(",", kept)}|{(d.PutOldBackFrom == PutOldBackSource.OldFolder ? "old" : "-")}";
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-046")]
    public void NeedsSafetyVerdict_is_false_for_a_bad_journal_an_unknown_folder_no_archive_and_the_silent_rows_that_never_read_it()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryRow row = RestoreRecoveryTable.Decide(input).Row;
            bool silentWithoutSafety = row is RecoveryRow.JournalLeft or RecoveryRow.StagingBesideLive
                || (row is RecoveryRow.StagingAlone or RecoveryRow.NothingFound && !input.LiveExistedBefore);
            bool expected = input.Journal == JournalCondition.Valid && !AnyUnknown(input)
                && input.Safety != SafetyArchiveState.NoSafetyArchive && !silentWithoutSafety;

            Assert.True(expected == RestoreRecoveryTable.NeedsSafetyVerdict(input), $"NeedsSafetyVerdict: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-046")]
    public void NeedsCoverage_is_true_only_for_a_valid_journal_a_verified_archive_and_exactly_one_aside_folder()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            bool expected = input.Journal == JournalCondition.Valid && !AnyUnknown(input)
                && input.Safety == SafetyArchiveState.Verified && ExactlyOneAside(input);

            Assert.True(expected == RestoreRecoveryTable.NeedsCoverage(input), $"NeedsCoverage: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-047")]
    public void Put_old_back_comes_from_the_old_folder_or_the_verified_archive_and_never_from_the_trash_folder()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryDecision d = RestoreRecoveryTable.Decide(input);
            if (d.PutOldBackFrom == PutOldBackSource.OldFolder)
            {
                Assert.True(
                    input.Live == FolderPresence.Absent && input.Old == FolderPresence.Present && input.Trash == FolderPresence.Absent,
                    $"Put back from old: {input}");
            }

            if (d.PutOldBackFrom == PutOldBackSource.SafetyArchive)
            {
                bool allowedRow = d.Row is RecoveryRow.StagingAlone or RecoveryRow.NothingFound
                    || (d.Row == RecoveryRow.TrashAlone && Effective(input) == AsideCoverage.Covered);
                Assert.True(
                    input.Live == FolderPresence.Absent && input.Old == FolderPresence.Absent
                    && input.LiveExistedBefore && input.Safety == SafetyArchiveState.Verified && allowedRow,
                    $"Put back from archive: {input}");
            }

            if (d.Choices.Contains(RecoveryChoice.PutOldBack) && input.Trash == FolderPresence.Present)
            {
                Assert.True(
                    d.Row == RecoveryRow.TrashAlone && d.PutOldBackFrom == PutOldBackSource.SafetyArchive,
                    $"Trash offered as a source: {input}");
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-047")]
    public void FinishRestore_is_offered_only_in_R3_with_the_old_folder_present_and_the_live_folder_absent()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryDecision d = RestoreRecoveryTable.Decide(input);
            if (!d.Choices.Contains(RecoveryChoice.FinishRestore))
            {
                continue;
            }

            Assert.True(
                Lont(input) == "APPA" && Effective(input) != AsideCoverage.NotCovered && d.Row == RecoveryRow.MidSwap,
                $"FinishRestore: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-049")]
    public void A_silent_cleanup_of_an_aside_folder_needs_R5_or_R6_a_verified_archive_and_covered_coverage()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryDecision d = RestoreRecoveryTable.Decide(input);
            if (d.Silent != SilentAction.CleanLeftover)
            {
                continue;
            }

            Assert.True(
                d.Row is RecoveryRow.OldLeftAfterSwap or RecoveryRow.TrashLeftAfterSwap
                && input.Safety == SafetyArchiveState.Verified && Effective(input) == AsideCoverage.Covered,
                $"CleanLeftover: {input}");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-049")]
    public void No_choice_deletes_an_aside_folder_that_is_not_covered_and_every_prompt_can_be_ended()
    {
        foreach (RecoveryInput input in AllInputs())
        {
            RecoveryDecision d = RestoreRecoveryTable.Decide(input);

            // A choice that could end in a deletion of O or T: FinishRestore and the put-back from the archive at R10.
            // Both are offered only with proof (R10) or keep the folder when proof is missing (R3, plan 05-09).
            if (d.Row == RecoveryRow.TrashAlone && d.Choices.Contains(RecoveryChoice.PutOldBack))
            {
                Assert.True(Effective(input) == AsideCoverage.Covered, $"{input}");
            }

            if (!d.IsSilent)
            {
                Assert.Contains(RecoveryChoice.KeepFolders, d.Choices);
            }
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
