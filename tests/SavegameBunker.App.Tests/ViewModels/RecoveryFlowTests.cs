using System.Collections.Concurrent;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// RST-07, RST-08, APP-03: the look after an interrupted restore at the start. Every row of the recovery table of Phase 5 is run by name
/// over a scripted engine, so what the window draws is what the table allows and nothing the player did not press ever runs. The same
/// run is also held open to see the queue: one operation from the first question to the last, with every start command disabled.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class RecoveryFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static RecoveryInput In(
        bool live = false,
        bool old = false,
        bool staging = false,
        bool trash = false,
        SafetyArchiveState safety = SafetyArchiveState.Verified,
        AsideCoverage coverage = AsideCoverage.NotChecked,
        bool liveBefore = true,
        JournalCondition journal = JournalCondition.Valid)
    {
        static FolderPresence P(bool value) => value ? FolderPresence.Present : FolderPresence.Absent;
        return new RecoveryInput(journal, liveBefore, P(live), P(old), P(staging), P(trash), safety, coverage);
    }

    // The input of each row of the table, named as the table names it, with the answer the table gives: a silent action, or the cards and the link.
    private static readonly Dictionary<string, (RecoveryRow Row, RecoveryInput Input, string Expect)> Table = new()
    {
        ["R1 journal left"] = (RecoveryRow.JournalLeft, In(live: true), "silent:DiscardJournal"),
        ["R2 staging beside live"] = (RecoveryRow.StagingBesideLive, In(live: true, staging: true), "silent:CleanStaging"),
        ["R3 mid swap, old covered"] = (RecoveryRow.MidSwap, In(old: true, staging: true, coverage: AsideCoverage.Covered), "finish,putback|keep"),
        ["R3 mid swap, old not covered"] = (RecoveryRow.MidSwap, In(old: true, staging: true, coverage: AsideCoverage.NotCovered), "putback|keep"),
        ["R4 old only"] = (RecoveryRow.OldOnly, In(old: true), "putback|keep"),
        ["R5 old left after swap, covered"] = (RecoveryRow.OldLeftAfterSwap, In(live: true, old: true, coverage: AsideCoverage.Covered), "silent:CleanLeftover"),
        ["R5 old left after swap, not covered"] = (RecoveryRow.OldLeftAfterSwap, In(live: true, old: true, coverage: AsideCoverage.NotCovered), "|keep"),
        ["R6 trash left after swap, covered"] = (RecoveryRow.TrashLeftAfterSwap, In(live: true, trash: true, coverage: AsideCoverage.Covered), "silent:CleanLeftover"),
        ["R6 trash left after swap, not covered"] = (RecoveryRow.TrashLeftAfterSwap, In(live: true, trash: true, coverage: AsideCoverage.NotCovered), "|keep"),
        ["R7 live recreated mid swap"] = (RecoveryRow.LiveRecreatedMidSwap, In(live: true, old: true, staging: true), "|keep"),
        ["R8 staging alone, live existed"] = (RecoveryRow.StagingAlone, In(staging: true), "putback|keep"),
        ["R8 staging alone, live did not exist"] = (RecoveryRow.StagingAlone, In(staging: true, liveBefore: false, safety: SafetyArchiveState.NoSafetyArchive), "silent:CleanStaging"),
        ["R9 nothing found, live existed"] = (RecoveryRow.NothingFound, In(), "putback|keep"),
        ["R9 nothing found, live did not exist"] = (RecoveryRow.NothingFound, In(liveBefore: false, safety: SafetyArchiveState.NoSafetyArchive), "silent:DiscardJournal"),
        ["R10 trash alone, covered"] = (RecoveryRow.TrashAlone, In(trash: true, coverage: AsideCoverage.Covered), "putback|keep"),
        ["R10 trash alone, not covered"] = (RecoveryRow.TrashAlone, In(trash: true, coverage: AsideCoverage.NotCovered), "|keep"),
        ["R11 old and trash"] = (RecoveryRow.OldAndTrash, In(old: true, trash: true), "|keep"),
        ["R12 unexpected"] = (RecoveryRow.Unexpected, In(live: true, staging: true, trash: true), "|keep"),
        ["RJ journal unreadable"] = (RecoveryRow.JournalUnreadable, In(journal: JournalCondition.Invalid, safety: SafetyArchiveState.NoSafetyArchive), "|keep"),
        ["RT journal not published"] = (RecoveryRow.JournalNotPublished, In(journal: JournalCondition.StagingOnly, safety: SafetyArchiveState.NoSafetyArchive), "silent:DeleteUnpublishedJournal"),
        ["RC journals conflict"] = (RecoveryRow.JournalConflict, In(journal: JournalCondition.Conflicting), "|keep"),
        ["RU cannot observe"] = (RecoveryRow.CannotObserve, new RecoveryInput(JournalCondition.Valid, true, FolderPresence.Unknown, FolderPresence.Absent, FolderPresence.Absent, FolderPresence.Absent, SafetyArchiveState.Verified, AsideCoverage.NotChecked), "|keep"),
    };

    public static TheoryData<string> Rows => [.. Table.Keys];

    private static JournalEntry Journal(string game, int minutesAgo = 10, string? name = null)
    {
        string id = name ?? game + "-" + minutesAgo;
        RestorePlan plan = RestorePlan.Create(
            id,
            GameId.Create(game)!,
            "Game " + game,
            DateTime.UtcNow.AddMinutes(-minutesAgo),
            "C:/fake/saves/" + game,
            "C:/fake/saves/" + game,
            "C:/fake/backups/" + game + "/archive.zip",
            new DateTime(2026, 11, 25, 21, 14, 0, DateTimeKind.Local),
            "C:/fake/backups/" + game + "/safety.zip",
            "C:/fake/backups",
            liveExistedBefore: true);
        return new JournalEntry("C:/fake/journals/" + id + ".json", JournalCondition.Valid, plan, null);
    }

    private static JournalEntry Unreadable(string name = "broken") =>
        new("C:/fake/journals/" + name + ".json", JournalCondition.Invalid, null, "unreadable", Unreadable: true);

    private static RecoveryAssessment Assessed(JournalEntry entry, RecoveryInput input) =>
        new(entry, input, RestoreRecoveryTable.Decide(input), entry.Plan?.Target ?? "C:/fake/journals", entry.Plan?.SafetyArchivePath, null, null);

    private static RecoveryAssessment UnreadableAssessed(JournalEntry entry) =>
        Assessed(entry, In(journal: JournalCondition.Invalid, safety: SafetyArchiveState.NoSafetyArchive));

    // Every journal of the test is Mid swap with a covered old folder (Finish restore and Put old saves back) unless a row says otherwise.
    private static readonly RecoveryInput Prompted = In(old: true, staging: true, coverage: AsideCoverage.Covered);

    private static FakeEngine Engine(params string[] games)
    {
        DateTime now = TimeProvider.System.GetLocalNow().DateTime;
        return new FakeEngine([.. games.Select(game => (game, "Game " + game))])
        {
            // Backed up, so the startup reminder has nothing to ask after the recovery steps that show no dialog of their own.
            StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: now, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, now.AddDays(-3))]),
        };
    }

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs, FakePlatform Platform) Create(IShellEngine engine)
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        return (ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs), ui, dialogs, platform);
    }

    private static async Task UntilAsync(ManualDispatcher ui, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in a minute.");
            ui.RunPending();
            await Task.Delay(1, Ct);
        }

        ui.RunPending();
    }

    private static async Task FinishAsync(Task start, ManualDispatcher ui, FakeEngine engine)
    {
        await UntilAsync(ui, () => start.IsCompleted);
        await start;
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static void Answers(FakeDialogs dialogs, params string[] ids)
    {
        var queue = new ConcurrentQueue<string>(ids);
        dialogs.Answer = request => queue.TryDequeue(out string? id) ? id : request.DismissId;
    }

    private static RecoveryDialogViewModel Content(DialogRequest request) => Assert.IsType<RecoveryDialogViewModel>(request.Content);

    private static void Script(FakeEngine engine, Func<JournalEntry, int, RecoveryAssessment> assess, Func<RecoveryAssessment, RecoveryChoice?, int, RecoveryOutcome>? execute = null)
    {
        engine.Assess = assess;
        engine.Execute = execute ?? ((_, _, _) => RecoveryOutcome.Completed(null));
    }

    private static GameId Id(string game) => GameId.Create(game)!;

    [Theory]
    [MemberData(nameof(Rows))]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Each_row_of_the_table_runs_its_silent_action_without_a_dialog_or_draws_exactly_the_choices_of_its_decision(string name)
    {
        (RecoveryRow row, RecoveryInput input, string expect) = Table[name];
        JournalEntry entry = input.Journal is JournalCondition.Invalid ? Unreadable() : Journal("alpha");
        RecoveryAssessment assessment = Assessed(entry, input);
        Assert.Equal(row, assessment.Decision.Row);

        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => assessment);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        if (expect.StartsWith("silent:", StringComparison.Ordinal))
        {
            Assert.Empty(dialogs.Requests);
            (_, RecoveryChoice? choice, RecoveryAssessment shown) = Assert.Single(engine.Executed);
            Assert.Null(choice);
            Assert.Equal(Enum.Parse<SilentAction>(expect["silent:".Length..]), shown.Decision.Silent);
            return;
        }

        string[] parts = expect.Split('|');
        DialogRequest request = Assert.Single(dialogs.Requests);
        RecoveryDialogViewModel content = Content(request);
        Assert.Equal(parts[0].Length == 0 ? [] : parts[0].Split(','), content.Cards.Select(card => card.Id).ToArray());
        Assert.Equal(parts[1] == "keep", content.Keep is not null);
        Assert.Empty(engine.Executed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public void Every_recovery_choice_has_a_card_or_the_link_and_a_value_without_a_place_is_refused()
    {
        RecoveryAssessment all = Assessed(Journal("alpha"), Prompted) with
        {
            Decision = new RecoveryDecision(RecoveryRow.MidSwap, null, [.. Enum.GetValues<RecoveryChoice>()], PutOldBackSource.OldFolder, true),
        };

        RecoveryDialogViewModel content = RecoveryDialogViewModel.For(all, System.Globalization.CultureInfo.InvariantCulture);

        string[] drawn = [.. content.Cards.Select(card => card.Id), .. content.Keep is { } keep ? new[] { keep.Id } : []];
        Assert.Equal(
            [.. Enum.GetValues<RecoveryChoice>().Select(choice => choice switch
            {
                RecoveryChoice.FinishRestore => RecoveryDialogViewModel.FinishId,
                RecoveryChoice.PutOldBack => RecoveryDialogViewModel.PutBackId,
                _ => RecoveryDialogViewModel.KeepId,
            }).Order()],
            drawn.Order());
        Assert.All(drawn, id => Assert.NotNull(RecoveryDialogViewModel.ChoiceOf(id)));
        Assert.Null(RecoveryDialogViewModel.ChoiceOf(RecoveryDialogViewModel.NotNowId));
        RecoveryAssessment unknown = all with { Decision = all.Decision with { Choices = [(RecoveryChoice)99] } };
        Assert.Throws<ArgumentOutOfRangeException>(() => RecoveryDialogViewModel.For(unknown, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Finish_restore_says_the_old_saves_stay_in_a_separate_folder_when_the_old_folder_is_not_proven_covered()
    {
        JournalEntry entry = Journal("alpha");
        string covered = string.Empty;
        // The old folder is not proven covered when the archive was not verified (coverage never checked): Finish restore is still offered.
        foreach (AsideCoverage coverage in new[] { AsideCoverage.Covered, AsideCoverage.NotChecked })
        {
            FakeEngine engine = Engine("alpha");
            engine.Scan = new RecoveryScan(true, [entry]);
            Script(engine, (_, _) => Assessed(entry, In(old: true, staging: true, coverage: coverage)));
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
            await FinishAsync(shell.StartAsync(), ui, engine);

            RecoveryCard card = Content(Assert.Single(dialogs.Requests)).Cards.Single(candidate => candidate.Id == RecoveryDialogViewModel.FinishId);
            Assert.Equal(Strings.Recovery_Finish_Name, card.Name);
            if (coverage == AsideCoverage.Covered)
            {
                covered = card.Description;
                Assert.Contains("as you asked", card.Description, StringComparison.Ordinal);
                // The date in the culture of the machine, as the card writes it: "25 Nov 2026" here, "Nov 25, 2026" on an en-US runner.
                string date = SavegameBunker.App.Formatting.RelativeTimeFormat.Date(entry.Plan!.ArchiveTakenAt, System.Globalization.CultureInfo.CurrentCulture);
                Assert.Contains(date, card.Description, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains("Your old saves stay in a separate folder.", card.Description, StringComparison.Ordinal);
                Assert.NotEqual(covered, card.Description);
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-189")]
    public async Task The_sentence_that_the_old_saves_are_safe_is_shown_only_when_the_decision_says_so_and_nothing_else_differs()
    {
        JournalEntry entry = Journal("alpha");
        string?[] shown = new string?[2];
        for (int run = 0; run < 2; run++)
        {
            bool safe = run == 0;
            RecoveryAssessment assessment = Assessed(entry, Prompted);
            assessment = assessment with { Decision = assessment.Decision with { PreviousSavesAreSafe = safe } };
            FakeEngine engine = Engine("alpha");
            engine.Scan = new RecoveryScan(true, [entry]);
            Script(engine, (_, _) => assessment);
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
            await FinishAsync(shell.StartAsync(), ui, engine);

            DialogRequest request = Assert.Single(dialogs.Requests);
            shown[run] = Content(request).SafeText;
            Assert.Equal(["finish", "putback"], Content(request).Cards.Select(card => card.Id).ToArray());
        }

        Assert.Equal("Your saves from before the restore are safe: they were backed up just before it started.", shown[0]);
        Assert.Null(shown[1]);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-189")]
    public async Task The_real_table_gives_the_safe_sentence_for_a_verified_archive_and_not_for_a_missing_one()
    {
        JournalEntry entry = Journal("alpha");
        string?[] shown = new string?[2];
        RecoveryInput[] inputs =
        [
            In(old: true, staging: true, coverage: AsideCoverage.Covered),
            In(old: true, staging: true, coverage: AsideCoverage.Covered, safety: SafetyArchiveState.Missing),
        ];
        for (int run = 0; run < 2; run++)
        {
            FakeEngine engine = Engine("alpha");
            engine.Scan = new RecoveryScan(true, [entry]);
            RecoveryAssessment assessment = Assessed(entry, inputs[run]);
            Script(engine, (_, _) => assessment);
            (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
            await FinishAsync(shell.StartAsync(), ui, engine);
            shown[run] = Content(Assert.Single(dialogs.Requests)).SafeText;
        }

        Assert.NotNull(shown[0]);
        Assert.Null(shown[1]);
    }

    [Theory]
    [InlineData(RecoveryDialogViewModel.FinishId, RecoveryChoice.FinishRestore)]
    [InlineData(RecoveryDialogViewModel.PutBackId, RecoveryChoice.PutOldBack)]
    [InlineData(RecoveryDialogViewModel.KeepId, RecoveryChoice.KeepFolders)]
    [Trait("Behavior", "BHV-UI-190")]
    public async Task Only_the_pressed_choice_runs_and_it_runs_with_the_assessment_that_was_just_shown(string pressed, RecoveryChoice expected)
    {
        JournalEntry entry = Journal("alpha");
        RecoveryAssessment assessment = Assessed(entry, Prompted);
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => assessment);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, pressed);

        await FinishAsync(shell.StartAsync(), ui, engine);

        (_, RecoveryChoice? choice, RecoveryAssessment shown) = Assert.Single(engine.Executed);
        Assert.Equal(expected, choice);
        Assert.Same(assessment, shown);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-190")]
    public async Task A_folder_that_changed_while_the_question_was_open_is_read_again_and_asked_again_in_the_same_operation()
    {
        JournalEntry entry = Journal("alpha");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(
            engine,
            (_, count) => Assessed(entry, count == 0 ? Prompted : In(old: true)),
            (_, _, count) => count == 0 ? RecoveryOutcome.StateChanged() : RecoveryOutcome.Completed(null));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        var ids = new ConcurrentQueue<OperationId?>();
        dialogs.WhileOpen = (_, _) =>
        {
            ids.Enqueue(engine.Queue.Current.Id);
            return Task.CompletedTask;
        };
        Answers(dialogs, RecoveryDialogViewModel.FinishId, RecoveryDialogViewModel.PutBackId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.Equal(["finish", "putback"], Content(dialogs.Requests[0]).Cards.Select(card => card.Id).ToArray());
        Assert.Equal(["putback"], Content(dialogs.Requests[1]).Cards.Select(card => card.Id).ToArray());
        Assert.Contains(Strings.Recovery_Changed, dialogs.Requests[1].Body);
        Assert.DoesNotContain(Strings.Recovery_Changed, dialogs.Requests[0].Body);
        Assert.Single(ids.Distinct());
        Assert.Equal(RecoveryChoice.PutOldBack, engine.Executed.Last().Choice);
        Assert.False(shell.Rows.IsRestoreLocked(Id("alpha")));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-190")]
    public async Task After_three_changes_in_a_row_it_stops_asking_leaves_the_entry_and_says_so()
    {
        JournalEntry entry = Journal("alpha");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => Assessed(entry, Prompted), (_, _, _) => RecoveryOutcome.StateChanged());
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, "finish", "finish", "finish", "finish");

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(3, engine.Executed.Count);
        Assert.Equal(4, dialogs.Requests.Count);
        Assert.Equal(Strings.Recovery_Unsettled_Title, dialogs.Requests[3].Title);
        Assert.True(shell.Rows.IsRestoreLocked(Id("alpha")));
        Assert.Equal(1, engine.CheckCalls("alpha"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Not_now_changes_nothing_and_the_next_journal_is_still_asked()
    {
        JournalEntry first = Journal("alpha", 30);
        JournalEntry second = Journal("beta", 10);
        FakeEngine engine = Engine("alpha", "beta");
        engine.Scan = new RecoveryScan(true, [second, first]);
        Script(engine, (entry, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, RecoveryDialogViewModel.NotNowId, RecoveryDialogViewModel.NotNowId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.Contains("Game alpha", dialogs.Requests[0].Body[0], StringComparison.Ordinal);
        Assert.Contains("Game beta", dialogs.Requests[1].Body[0], StringComparison.Ordinal);
        Assert.Empty(engine.Executed);
        Assert.True(shell.Rows.IsRestoreLocked(Id("alpha")));
        Assert.True(shell.Rows.IsRestoreLocked(Id("beta")));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Keep_the_folders_runs_only_that_choice_and_the_game_can_be_restored_again()
    {
        JournalEntry entry = Journal("alpha");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => Assessed(entry, Prompted), (_, choice, _) => RecoveryOutcome.Completed(choice == RecoveryChoice.KeepFolders ? "C:/fake/saves/alpha.old" : null));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, RecoveryDialogViewModel.KeepId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(RecoveryChoice.KeepFolders, Assert.Single(engine.Executed).Choice);
        RowViewModel row = shell.Rows.Find(Id("alpha"))!;
        Assert.False(row.RestoreLocked);
        Assert.True(row.CanRestore);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-192")]
    public async Task An_unreadable_journal_says_so_names_no_game_and_opens_the_journals_folder()
    {
        JournalEntry broken = Unreadable();
        RecoveryAssessment assessment = UnreadableAssessed(broken) with { OpenFolderPath = "C:/fake/localdata/journals" };
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [broken]);
        Script(engine, (_, _) => assessment);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform) = Create(engine);
        OperationState? during = null;
        dialogs.WhileOpen = (_, _) =>
        {
            during = engine.Queue.Current;
            return Task.CompletedTask;
        };

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal([Strings.Recovery_Unreadable_Body], request.Body);
        RecoveryDialogViewModel content = Content(request);
        Assert.Empty(content.Cards);
        Assert.NotNull(content.Keep);
        Assert.Null(during!.CurrentGame);
        Assert.Equal(QueuePhase.AwaitingConfirmation, during.Phase);

        DialogButton open = request.Buttons.Single(button => button.Id == RecoveryDialogViewModel.OpenId);
        Assert.False(open.Closes);
        open.Run!();
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal(["C:/fake/localdata/journals"], platform.OpenedFolders);
        Assert.DoesNotContain(shell.Rows.AllRows, row => row.RestoreLocked);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-192")]
    public async Task A_journals_folder_that_cannot_be_listed_gets_one_notice_with_its_path_and_the_start_goes_on()
    {
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(false, []);
        engine.JournalsFolder = "C:/fake/localdata/journals";
        Script(engine, (_, _) => throw new InvalidOperationException("never assessed"));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.Recovery_ListFailed_Title, request.Title);
        Assert.Contains("C:/fake/localdata/journals", request.Body[0], StringComparison.Ordinal);
        Assert.Contains("Nothing was changed.", request.Body[0], StringComparison.Ordinal);
        Assert.Empty(engine.Executed);
        Assert.Equal(1, engine.CheckCalls("alpha"));
        Assert.DoesNotContain("assess", engine.Events);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-196")]
    public async Task All_questions_of_a_start_are_one_operation_the_older_first_and_every_start_command_is_off_meanwhile()
    {
        JournalEntry older = Journal("alpha", 60);
        JournalEntry newer = Journal("beta", 5);
        JournalEntry broken = Unreadable();
        FakeEngine engine = Engine("alpha", "beta");
        engine.Scan = new RecoveryScan(true, [broken, newer, older]);
        Script(engine, (entry, _) => entry.Plan is null ? UnreadableAssessed(entry) : Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        var seen = new ConcurrentQueue<OperationState>();
        var startable = new ConcurrentQueue<bool>();
        dialogs.WhileOpen = (_, _) =>
        {
            seen.Enqueue(engine.Queue.Current);
            startable.Enqueue(CommandGate.CanStartIn(engine.Queue.Current));
            return Task.CompletedTask;
        };
        Answers(dialogs, "finish", "putback", RecoveryDialogViewModel.NotNowId);
        engine.Execute = (_, _, _) =>
        {
            seen.Enqueue(engine.Queue.Current);
            return RecoveryOutcome.Completed(null);
        };

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(3, dialogs.Requests.Count);
        Assert.Contains("Game alpha", dialogs.Requests[0].Body[0], StringComparison.Ordinal);
        Assert.Contains("Game beta", dialogs.Requests[1].Body[0], StringComparison.Ordinal);
        Assert.Equal([Strings.Recovery_Unreadable_Body], dialogs.Requests[2].Body);
        Assert.Single(seen.Select(state => state.Id).Distinct());
        Assert.All(seen, state => Assert.Equal(OperationKind.Recovery, state.Kind));
        Assert.All(seen, state => Assert.True(state.Phase is QueuePhase.Running or QueuePhase.AwaitingConfirmation));
        Assert.All(startable, value => Assert.False(value));
        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
        Assert.Equal(
            ["alpha", "beta", null],
            seen.Where(state => state.Phase == QueuePhase.AwaitingConfirmation).Select(state => state.CurrentGame?.Value).ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-196")]
    public async Task While_a_question_is_open_the_window_cannot_start_anything_and_the_band_says_what_it_waits_for()
    {
        JournalEntry entry = Journal("alpha");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialogs.WhileOpen = (_, token) => release.Task.WaitAsync(token);

        Task start = shell.StartAsync();
        await UntilAsync(ui, () => dialogs.Requests.Count == 1 && shell.Band.Title == Strings.Band_Recovery_Title);

        Assert.False(shell.Gate.CanStart);
        Assert.False(shell.RefreshCommand.CanExecute(null));
        Assert.False(shell.BackUpGamesCommand.CanExecute(null));
        Assert.True(shell.Gate.CanCancel);
        Assert.Equal(Strings.Band_Recovery_Waiting, shell.Band.Caption);
        Assert.Contains(shell.Band.Buttons, button => button.Action == BandAction.Cancel);

        release.SetResult();
        await FinishAsync(start, ui, engine);
        Assert.NotEqual(Strings.Band_Recovery_Title, shell.Band.Title);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Cancel_in_the_band_while_a_question_is_open_is_Not_now_and_nothing_more_is_asked_or_run()
    {
        JournalEntry first = Journal("alpha", 30);
        JournalEntry second = Journal("beta", 10);
        FakeEngine engine = Engine("alpha", "beta");
        engine.Scan = new RecoveryScan(true, [first, second]);
        Script(engine, (entry, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        dialogs.WhileOpen = async (_, token) =>
        {
            engine.Queue.CancelCurrent();
            await Task.Delay(Timeout, token);
        };

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Executed);
        Assert.True(shell.Rows.IsRestoreLocked(Id("alpha")));
        Assert.True(shell.Rows.IsRestoreLocked(Id("beta")));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Closing_the_window_while_a_question_is_open_is_Not_now_and_the_window_may_close()
    {
        JournalEntry first = Journal("alpha", 30);
        JournalEntry second = Journal("beta", 10);
        FakeEngine engine = Engine("alpha", "beta");
        engine.Scan = new RecoveryScan(true, [first, second]);
        Script(engine, (entry, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        dialogs.WhileOpen = (_, token) => Task.Delay(Timeout, token);

        Task start = shell.StartAsync();
        await UntilAsync(ui, () => dialogs.Requests.Count == 1 && engine.Queue.Current.Phase == QueuePhase.AwaitingConfirmation);
        bool mayClose = await shell.Closing.RunAsync().WaitAsync(Timeout, Ct);
        await FinishAsync(start, ui, engine);

        Assert.True(mayClose);
        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Executed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-190")]
    public async Task A_failed_action_gets_its_own_dialog_with_the_cause_then_the_next_journal_then_the_start_goes_on()
    {
        JournalEntry first = Journal("alpha", 30);
        JournalEntry second = Journal("beta", 10);
        FakeEngine engine = Engine("alpha", "beta");
        engine.Scan = new RecoveryScan(true, [first, second]);
        var error = OperationError.Of(ErrorCode.JournalFolderUnavailable, "C:/fake/journals");
        Script(engine, (entry, _) => Assessed(entry, Prompted), (shown, _, _) => shown.Entry.Plan!.Game.Value == "alpha" ? RecoveryOutcome.Failed(error) : RecoveryOutcome.Completed(null));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        var ids = new ConcurrentQueue<OperationId?>();
        dialogs.WhileOpen = (_, _) =>
        {
            ids.Enqueue(engine.Queue.Current.Id);
            return Task.CompletedTask;
        };
        Answers(dialogs, "finish", "close", "finish");

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(3, dialogs.Requests.Count);
        Assert.Equal(Messages.Describe(error), dialogs.Requests[1].Body[0]);
        Assert.Equal(Strings.Recovery_Failed_Next, dialogs.Requests[1].Body[1]);
        Assert.Contains("Game beta", dialogs.Requests[2].Body[0], StringComparison.Ordinal);
        Assert.Single(ids.Distinct());
        Assert.Equal(2, engine.Executed.Count);
        Assert.True(shell.Rows.IsRestoreLocked(Id("alpha")));
        Assert.False(shell.Rows.IsRestoreLocked(Id("beta")));
        Assert.Equal(1, engine.CheckCalls("alpha"));
    }

    [Theory]
    [InlineData("notnow", true)]
    [InlineData("failed", true)]
    [InlineData("changed", true)]
    [InlineData("finished", false)]
    [Trait("Behavior", "BHV-UI-197")]
    public async Task While_an_interrupted_restore_is_open_Restore_is_off_with_the_reason_and_Back_up_stays_on_and_Finish_restore_lifts_it(string how, bool locked)
    {
        JournalEntry entry = Journal("alpha");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        var error = OperationError.Of(ErrorCode.JournalFolderUnavailable, "C:/fake/journals");
        Script(engine, (_, _) => Assessed(entry, Prompted), (_, _, _) => how switch
        {
            "failed" => RecoveryOutcome.Failed(error),
            "changed" => RecoveryOutcome.StateChanged(),
            _ => RecoveryOutcome.Completed(null),
        });
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, how == "notnow" ? "notnow" : "finish", "finish", "finish", "finish", "finish");

        await FinishAsync(shell.StartAsync(), ui, engine);

        RowViewModel row = shell.Rows.Find(Id("alpha"))!;
        shell.Rows.SelectOnly(row.Id);
        ui.RunPending();
        Assert.Equal(!locked, row.CanRestore);
        Assert.Equal(!locked, shell.RestoreCommand.CanExecute(null));
        Assert.Equal(!locked, shell.RestoreRowCommand.CanExecute(row));
        Assert.True(row.CanBackUp);
        Assert.True(shell.BackUpCommand.CanExecute(null));
        if (locked)
        {
            Assert.Equal(Strings.Reason_RestoreOpen, row.RestoreDisabledReason);
            BulkRestorePlan plan = RestoreActions.Plan([(row, new ArchiveListing(true, [Reports.Archive("alpha", TimeProvider.System.GetLocalNow().DateTime.AddDays(-1))]))]);
            Assert.Empty(plan.Targets);
            Assert.Equal(["Game alpha"], plan.Locked);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-197")]
    public async Task Two_journals_of_one_game_the_first_left_with_Not_now_and_the_second_completed_keep_Restore_off()
    {
        JournalEntry first = Journal("alpha", 40, "one");
        JournalEntry second = Journal("alpha", 10, "two");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [second, first]);
        Script(engine, (entry, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        Answers(dialogs, RecoveryDialogViewModel.NotNowId, "finish");

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Single(engine.Executed);
        Assert.True(shell.Rows.IsRestoreLocked(Id("alpha")));
        Assert.False(shell.Rows.Find(Id("alpha"))!.CanRestore);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-197")]
    public async Task A_game_that_is_not_in_the_list_is_named_changes_no_row_and_is_locked_once_a_later_list_holds_it()
    {
        JournalEntry entry = Journal("ghost");
        FakeEngine engine = Engine("alpha");
        engine.Scan = new RecoveryScan(true, [entry]);
        Script(engine, (_, _) => Assessed(entry, Prompted));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Contains("Game ghost", Assert.Single(dialogs.Requests).Body[0], StringComparison.Ordinal);
        Assert.DoesNotContain(shell.Rows.AllRows, row => row.RestoreLocked);
        Assert.True(shell.Rows.IsRestoreLocked(Id("ghost")));

        engine.SetGames(("alpha", "Game alpha"), ("ghost", "Game ghost"));
        shell.RefreshCommand.Execute(null);
        await FinishAsync(shell.RefreshTask, ui, engine);
        Assert.True(shell.Rows.Find(Id("ghost"))!.RestoreLocked);
        Assert.False(shell.Rows.Find(Id("alpha"))!.RestoreLocked);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-197")]
    public async Task A_journal_that_names_no_game_locks_no_row()
    {
        FakeEngine engine = Engine("alpha");
        JournalEntry locked = Unreadable("locked-by-another-program");
        engine.Scan = new RecoveryScan(true, [locked]);
        Script(engine, (_, _) => UnreadableAssessed(locked));
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.DoesNotContain(shell.Rows.AllRows, row => row.RestoreLocked);
        Assert.True(shell.Rows.Find(Id("alpha"))!.CanRestore);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-193")]
    public async Task Leftover_folders_of_three_games_show_as_warnings_in_their_panes_with_no_dialog()
    {
        FakeEngine engine = Engine("alpha", "beta", "gamma", "delta");
        engine.Leftovers.AddRange(
        [
            new GameLeftover(Id("alpha"), "Game alpha", new LeftoverFolder("C:/fake/saves/alpha.old-1", LeftoverKind.Old)),
            new GameLeftover(Id("alpha"), "Game alpha", new LeftoverFolder("C:/fake/saves/alpha.trash-1", LeftoverKind.Trash)),
            new GameLeftover(Id("beta"), "Game beta", new LeftoverFolder("C:/fake/saves/beta.old-1", LeftoverKind.Old)),
            new GameLeftover(Id("gamma"), "Game gamma", new LeftoverFolder("C:/fake/saves/gamma.staging-1", LeftoverKind.Staging)),
        ]);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Empty(dialogs.Requests);
        Assert.Equal(["C:/fake/saves/alpha.old-1", "C:/fake/saves/alpha.trash-1"], shell.Rows.Find(Id("alpha"))!.Leftovers.Select(left => left.Path).ToArray());
        Assert.Single(shell.Rows.Find(Id("beta"))!.Leftovers);
        Assert.Single(shell.Rows.Find(Id("gamma"))!.Leftovers);
        Assert.Empty(shell.Rows.Find(Id("delta"))!.Leftovers);

        shell.Rows.SelectOnly(Id("alpha"));
        ui.RunPending();
        Assert.Equal(2, shell.Detail.Notices.Count(notice => notice.Severity == NoticeSeverity.Warning && notice.ActionPath is not null));
        Assert.Equal(["load", "scan", "leftovers"], engine.Events.Where(name => name is "load" or "scan" or "leftovers").ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-193")]
    public async Task A_recovery_step_that_throws_is_reported_and_the_check_of_the_games_still_runs()
    {
        FakeEngine engine = Engine("alpha");
        engine.ScanThrows = new InvalidOperationException("scan");
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
        Assert.Equal(1, engine.CheckCalls("alpha"));
    }
}
