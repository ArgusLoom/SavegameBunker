using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-14: the dialogs at 125 and 150 percent, at the window's minimum size and in both themes. Each dialog keeps its title and its
/// buttons in view; what does not fit between them scrolls.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ScalingTests(StaHost host)
{
    // 85 characters, about as long as a game's name gets.
    private const string LongName = "The Extraordinary Chronicles of the Northern Lighthouse Keeper - Definitive Edition X";

    // The id names the save folder and the backup folder of the fake game: a long path with no place to break it.
    private const string LongId = "theextraordinarychroniclesofthenorthernlighthousekeeperdefinitiveedition";

    public static TheoryData<double, ApplicationTheme> Cases()
    {
        TheoryData<double, ApplicationTheme> data = [];
        foreach (double factor in Scaling.Factors)
        {
            data.Add(factor, ApplicationTheme.Light);
            data.Add(factor, ApplicationTheme.Dark);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task About_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, rig =>
        {
            rig.Shell.AboutCommand.Execute(null);
            return Task.CompletedTask;
        });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task About_with_the_line_of_the_guide_link_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.AboutCommand.Execute(null);
                return Task.CompletedTask;
            },
            async (rig, dialog) =>
            {
                var about = Assert.IsType<AboutViewModel>(((DialogRequest)dialog.DataContext).Content);
                await about.OpenGuideCommand.ExecuteAsync(null);
                await rig.SettleAsync();
                Assert.True(Visuals.Get<TextBlock>(dialog, "AboutGuideStatus").IsVisible);

                // The press scrolls a low dialog to the line (its own test below); the check of the whole dialog starts at the top.
                Visuals.Get<ScrollViewer>(dialog, "DialogScroll").ScrollToTop();
            });

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-297")]
    public async Task At_150_percent_the_line_of_the_guide_link_is_scrolled_into_view_when_it_appears(ApplicationTheme theme)
    {
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, 1.5);
            rig.Shell.AboutCommand.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            await rig.SettleAsync();

            // The player scrolls to the link, no further, and presses it.
            var guide = Visuals.All(dialog).OfType<ButtonBase>().Single(button => AutomationProperties.GetAutomationId(button) == "AboutOpenGuide");
            var scroll = Visuals.Get<ScrollViewer>(dialog, "DialogScroll");
            Rect link = guide.TransformToAncestor(scroll).TransformBounds(new Rect(guide.RenderSize));
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + link.Bottom - scroll.ViewportHeight);
            await rig.SettleAsync();
            var about = Assert.IsType<AboutViewModel>(((DialogRequest)dialog.DataContext).Content);
            await about.OpenGuideCommand.ExecuteAsync(null);
            await rig.SettleAsync();

            var line = Visuals.Get<TextBlock>(dialog, "AboutGuideStatus");
            Rect place = line.TransformToAncestor(scroll).TransformBounds(new Rect(line.RenderSize));
            Assert.True(place.Top > -0.5 && place.Bottom < scroll.ActualHeight + 0.5, $"The line at {place} is not in view of {scroll.ActualHeight}.");
        }));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_unexpected_error_dialog_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, rig =>
        {
            rig.Shell.ReportUnexpected(new InvalidOperationException("The disk is full."), CrashActivity.Background);
            return Task.CompletedTask;
        });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Add_a_game_with_a_long_name_keeps_its_box_and_buttons_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.AddGame.Command.Execute(null);
                return Task.CompletedTask;
            },
            async (rig, dialog) =>
            {
                var content = Assert.IsType<AddGameViewModel>(((DialogRequest)dialog.DataContext).Content);
                Visuals.Get<TextBox>(dialog, "AddGameName").Text = LongName;
                Visuals.Get<TextBox>(dialog, "FolderBox").Text = "D:/Saves/" + LongName;
                await content.Choice.Settled;
                await rig.UntilAsync(() => content.AddState.IsEnabled);
            });

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Remove_from_list_with_a_long_name_and_long_paths_wraps_them_and_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            rig =>
            {
                rig.Shell.RemoveGame.Command.Execute(Assert.Single(rig.Shell.Rows.Rows));
                return Task.CompletedTask;
            },
            (rig, dialog) =>
            {
                Assert.True(dialog.ActualWidth <= 560, $"The dialog is {dialog.ActualWidth} wide.");
                var body = Visuals.Get<ItemsControl>(dialog, "DialogBody");
                TextBlock paragraph = Visuals.All(body).OfType<TextBlock>().Single();
                Assert.Contains(LongId, paragraph.Text, StringComparison.Ordinal);

                // The two paths without one space in them take four lines or five, by the font of the PC, and none of them reaches past the dialog.
                Assert.True(paragraph.ActualHeight >= 70, $"The paths did not wrap: {paragraph.ActualHeight} high.");
                Rect bounds = paragraph.TransformToAncestor(dialog).TransformBounds(new Rect(paragraph.RenderSize));
                Assert.True(bounds.Right <= dialog.ActualWidth + 0.5, $"The text ends at {bounds.Right} of {dialog.ActualWidth}.");
                return Task.CompletedTask;
            },
            new FakeEngine((LongId, LongName)));

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_scanning_dialog_of_Find_games_stays_inside_the_window(double factor, ApplicationTheme theme)
    {
        var hold = new FakeEngine.Gate();
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, progress) =>
            {
                progress!.Report(new ScanProgress(3, 500, 12, LongName));
                return new ScanResult([], [], 0);
            },
            GamesScanHold = hold,
        };
        return AssertDialogFitsAsync(factor, theme, Find, async (rig, dialog) =>
        {
            await rig.UntilAsync(() => Visuals.Get<TextBlock>(dialog, "ScanCurrent").Text.Length > 0);
        }, engine);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task Nothing_found_by_Find_games_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(factor, theme, Find);

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_results_of_Find_games_scroll_in_their_list_and_keep_the_count_and_the_buttons_in_view(double factor, ApplicationTheme theme)
    {
        // Two hundred characters of folder, and twelve games with names of 85.
        string folder = "C:/Users/Player/" + string.Join("/", Enumerable.Repeat("Another folder of saves", 8));
        ScanHit[] hits =
        [
            .. Enumerable.Range(10, 12).Select(number =>
                new ScanHit("new-" + number, number + LongName[2..], folder + "/" + number, 1, 45_000_000, DateTime.UtcNow.AddDays(-number))),
        ];
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            GamesScan = (_, _) => new ScanResult(hits, [.. KnownGamesCatalog.All.Take(6).Select(game => game.Id)], 4),
        };
        return AssertDialogFitsAsync(
            factor,
            theme,
            Find,
            async (rig, dialog) =>
            {
                await AssertResultsAsync(rig, dialog);
                TextBlock detail = Visuals.All(dialog).OfType<TextBlock>().First(text => text.Name == "FindHitDetail");
                Assert.Equal(TextTrimming.CharacterEllipsis, detail.TextTrimming);
                TextBlock name = Visuals.All(dialog).OfType<TextBlock>().First(text => text.Name == "FindHitName");
                Assert.Equal(TextTrimming.CharacterEllipsis, name.TextTrimming);
                Assert.Equal(name.Text, name.ToolTip);

                // Opened, a row tells in the place of the list and nothing leaves the window; one row is open at a time.
                var already = Visuals.Get<ToggleButton>(dialog, "FindAlready");
                var leftOut = Visuals.Get<ToggleButton>(dialog, "FindLeftOut");
                leftOut.IsChecked = true;
                await rig.SettleAsync();
                Scaling.AssertFits(dialog, rig.Window);
                await AssertResultsAsync(rig, dialog);
                var names = Visuals.Get<ScrollViewer>(dialog, "FindLeftOutList");
                Assert.True(names.IsVisible && names.ViewportHeight >= 36, $"The left-out games show {names.ViewportHeight}, less than one.");
                already.IsChecked = true;
                await rig.SettleAsync();
                Assert.False(leftOut.IsChecked);
                Assert.True(Visuals.Get<TextBlock>(dialog, "FindAlreadyNote").IsVisible);
                Scaling.AssertFits(dialog, rig.Window);
                await AssertResultsAsync(rig, dialog);
            },
            engine);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public Task The_delete_question_with_a_long_name_and_long_path_stays_inside_the_window(double factor, ApplicationTheme theme) =>
        AssertDialogFitsAsync(
            factor,
            theme,
            async rig =>
            {
                rig.Shell.Rows.SelectOnly(GameId.Create(LongId)!);
                await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 1);
                rig.Shell.DeleteBackup.Command.Execute(rig.Shell.Detail.Backups[0]);
            },
            engine: OneBackup());

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-291")]
    public async Task A_backup_row_with_a_note_keeps_its_text_and_both_buttons_inside_the_card(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            FakeEngine engine = OneBackup();
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            GameId game = GameId.Create(LongId)!;
            rig.Shell.Rows.SelectOnly(game);
            await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 1);
            StoredArchive archive = rig.Shell.Detail.Backups[0].Archive;
            rig.Shell.Rows.Find(game)!.SetRestored(new RestoreSession(archive.TakenAt, archive.TakenAt, archive.FullPath));
            rig.Shell.Detail.Reword();
            await rig.UntilAsync(() => rig.Shell.Detail.Backups is [{ Note: not null }]);

            var card = Visuals.Get<FrameworkElement>(rig.Window, "BackupsCard");
            card.BringIntoView();
            await rig.SettleAsync();
            Rect Place(FrameworkElement element) => element.TransformToAncestor(card).TransformBounds(new Rect(element.RenderSize));
            Button[] buttons =
            [
                .. Visuals.All(card).OfType<Button>().Where(button => AutomationProperties.GetAutomationId(button) is "BackupRestoreButton" or "BackupDeleteButton"),
            ];
            Assert.Equal(2, buttons.Length);
            Assert.All(buttons, button =>
            {
                Rect place = Place(button);
                Assert.True(place.Width >= 30 && place.Left >= 0 && place.Right <= card.ActualWidth + 0.5, $"A button is at {place} of {card.ActualWidth}.");
            });
            double buttonsStart = buttons.Min(button => Place(button).Left);
            var note = Visuals.Get<TextBlock>(card, "BackupNote");
            TextBlock[] texts = [.. Visuals.All(card).OfType<TextBlock>().Where(text => text.DataContext is BackupEntry && !Visuals.All(card).OfType<Button>().Any(button => Visuals.All(button).Contains(text)))];
            Assert.Contains(note, texts);
            Assert.All(texts.Where(text => text.IsVisible), text =>
            {
                Assert.True(LayoutInformation.GetLayoutClip(text) is null, $"'{text.Text}' is cut off.");
                Assert.True(Place(text).Right <= buttonsStart + 0.5, $"'{text.Text}' at {Place(text)} runs under the buttons at {buttonsStart}.");
            });
            Assert.Empty(host.Binding.Errors);
        }));
    }

    // ---- every other dialog of the app

    private const string LongPath = "D:/Saves/" + LongId + "/" + LongId;

    private static readonly DateTime Taken = new(2026, 11, 9, 8, 15, 0, DateTimeKind.Unspecified);

    // Each dialog the rows above do not show, built by the code that builds it in the app. They share one window for each theme and
    // factor and are shown one after the other, never two at once; every one that does not fit is named in the failure.
    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task Every_other_dialog_of_the_app_stays_inside_the_window(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            FakeEngine engine = OneBackup();
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            var check = new DialogCheck(rig);

            await RestoreDialogsAsync(check);
            await BackupAndCloseDialogsAsync(check);
            await GamesListDialogsAsync(check);
            await BackupFolderDialogsAsync(check);
            await RecoveryDialogsAsync(check);
            await FindGamesAndDeleteDialogsAsync(check);

            Assert.True(check.Failures.Count == 0, string.Join(Environment.NewLine, check.Failures));
            Assert.Empty(host.Binding.Errors);
        }));
    }

    private static async Task RestoreDialogsAsync(DialogCheck check)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        GameId game = GameId.Create(LongId)!;
        StoredArchive archive = Reports.Archive(LongId, Taken, size: 598_000_000);

        // A linked folder, saves newer than the backup and a backup that may miss files: every warning the question can carry.
        var prompt = new RestorePrompt(game, archive, LongPath, "E:/Linked/" + LongId + "/" + LongId, DateTime.UtcNow, false);
        await check.ShowAsync("restore question", RestorePromptText.Single(prompt, LongName, DateTime.Now, culture));
        await check.ShowAsync("restore question of several games", RestorePromptText.Bulk(prompt, LongName, 9, 12, LongName, DateTime.Now, culture));

        var target = new RestoreTarget(game, LongName, archive);
        OperationError error = OperationError.Of(ErrorCode.BackupRootUnavailable, LongPath);
        foreach ((string kind, RestoreOutcome outcome) in new (string, RestoreOutcome)[]
        {
            ("restore stopped", RestoreOutcome.Stopped(EnsureBackupResult.Failed(error))),
            ("restore failed", RestoreOutcome.Failed(error)),
            ("restore cancelled with its journal kept", RestoreOutcome.Cancelled(recoveryPending: true)),
        })
        {
            var presented = Assert.IsType<DialogPresentation>(RestoreActions.Present(target, outcome, culture, _ => { }));
            await check.ShowAsync(kind, presented.Request);
        }
    }

    private static async Task BackupAndCloseDialogsAsync(DialogCheck check)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        GameId game = GameId.Create(LongId)!;
        UnreadablePath[] unreadable = [.. Enumerable.Range(1, 40).Select(number => new UnreadablePath(number + "/" + LongName + ".sav", UnreadableReason.SharingViolation))];
        var failed = Assert.IsType<DialogPresentation>(BackupActions.Present(
            game,
            LongName,
            null,
            EnsureBackupResult.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, LongPath), unreadable),
            DateTime.Now,
            culture,
            new BackupFollowUps(_ => { }, _ => { }, () => { }, () => { })));
        await check.ShowAsync("backup failed", failed.Request);

        var facts = new CloseFacts(LongName, Taken, 9, 12, 8, LongPath, "E:/" + LongId);
        OperationState Running(OperationKind kind, QueuePhase phase = QueuePhase.Running) => new(1, null, kind, phase, game, false, null);
        await check.ShowAsync("close during a restore of several games", Assert.IsType<Ask>(CloseFlow.Decide(Running(OperationKind.BulkRestore), facts)).Request);
        await check.ShowAsync("close while backups are copied", Assert.IsType<Ask>(CloseFlow.Decide(Running(OperationKind.Relocation), facts)).Request);
        await check.ShowAsync("close during a recovery", Assert.IsType<Refuse>(CloseFlow.Decide(Running(OperationKind.Recovery), facts)).Request);
        await check.ShowAsync("close in the final step", Assert.IsType<Refuse>(CloseFlow.Decide(Running(OperationKind.Restore, QueuePhase.Finishing), facts)).Request);

        ReminderGame[] games = [.. Enumerable.Range(1, 12).Select(number => new ReminderGame(number + " " + LongName, 598_000_000))];
        await check.ShowAsync("startup reminder", StartupReminder.For(games, "D:", 12_000_000_000, culture));
    }

    private static async Task GamesListDialogsAsync(DialogCheck check)
    {
        WindowRig rig = check.Rig;
        CatalogProblem[] problems = [.. Enumerable.Range(1, 12).Select(number => new CatalogProblem(CatalogProblemKind.DuplicateId, LongId, number, 10 * number))];
        var damaged = new CatalogLoad("C:/fake/games.json", false, null, rig.Engine.Catalog.Data, problems, []);
        await check.ShowAsync("some games not loaded", CatalogReport.For(damaged, "C:/fake/games.json", () => { })!);
        var unusable = new CatalogLoad("C:/fake/games.json", false, OperationError.Of(ErrorCode.CatalogMalformed, LongPath + "/games.json"), new CatalogData(null, []), [], []);
        await check.ShowAsync("games list not loaded", CatalogReport.For(unusable, "C:/fake/games.json", () => { })!);

        // The refusals of the one writer, the game added while the list was changed elsewhere and the Find games ones with them.
        var changes = new CatalogChanges(rig.Engine, rig.Dialogs, "C:/fake/games.json", _ => Task.CompletedTask, () => { });
        foreach ((string kind, ErrorCode code, string argument, CatalogEdit edit) in new[]
        {
            ("list changed outside, a game being added", ErrorCode.CatalogChangedExternally, "games.json", new CatalogEdit(CatalogEditKind.AddGame, LongName, 1)),
            ("list with damaged entries", ErrorCode.CatalogHasDamagedEntries, "games.json", new CatalogEdit(CatalogEditKind.RemoveGame, LongName, 1)),
            ("backup folder overlaps a save folder", ErrorCode.LayoutSaveFolderContainsBackup, LongPath, new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0)),
            ("games found but not saved", ErrorCode.CatalogWriteFailed, LongPath + "/games.json", new CatalogEdit(CatalogEditKind.AddGames, null, 12)),
        })
        {
            rig.Engine.SaveResult = (_, asked) => CatalogSaveResult.Refused(OperationError.Of(code, argument, argument), asked);
            await check.WhileAsync(kind, () => changes.ApplyAsync(data => data, edit));
            await rig.Engine.Queue.Drained;
        }

        rig.Engine.SaveResult = null;
    }

    private static async Task BackupFolderDialogsAsync(DialogCheck check)
    {
        WindowRig rig = check.Rig;

        // A refusal is the longest line under a folder field: it names the game whose save folder the typed folder overlaps.
        var overlap = new FolderOverlap(LongName, OverlapRelation.SaveFolderContainsBackup);
        rig.Engine.Probe = text => new FolderProbe(text, overlap);
        rig.Engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 4, 3_400_000, overlap, LongPath, false));
        var chooser = new BackupFolderChooser(rig.Engine, new FakePlatform(), rig.Dialogs, rig.Ui);
        await check.WhileAsync("choose the backup folder", () => chooser.ChooseAsync(rig.Engine.Catalog, CancellationToken.None), FillFolderAsync);

        rig.Shell.Rows.SelectOnly(GameId.Create(LongId)!);
        rig.Shell.ChangeSaveFolderCommand.Execute(rig.Shell.Rows.SelectedRow);
        await check.CurrentAsync("change the save folder", FillFolderAsync);
        await rig.Shell.FlowTask;
        rig.Engine.Probe = null;
        rig.Engine.SaveProbe = null;

        var offer = new CopyOfferViewModel(LongPath, "12 games · 598 MB free of 2 TB", "E:/" + LongId + "/" + LongId, "240 backups · 12.4 GB");
        await check.ShowAsync("offer to copy the backups", RootChangeFlow.OfferRequest(offer, LongPath, [LongPath]));
        var copying = new CopyProgressViewModel(TimeProvider.System, Strings.RootChange_Copying_Note);
        await check.ShowAsync("copying the backups", RootChangeFlow.CopyRequest(copying, LongPath));
        string[] lines = [.. Enumerable.Range(1, 40).Select(number => number + " " + LongName + " — " + LongPath)];
        await check.ShowAsync("backups not copied", RootChangeFlow.ProblemsRequest(200, lines, LongPath));

        // The refusal of the comparison comes after the folder was chosen: two dialogs, one after the other.
        rig.Engine.Compare = (_, _, _) => Result.Fail<RootComparison>(OperationError.Of(ErrorCode.BackupRootUnavailable, LongPath));
        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await check.CurrentAsync("change the backup folder", FillFolderAsync, press: "use");
        await check.CurrentAsync("backup folder not changed");
        await rig.Shell.FlowTask;
    }

    // A long folder in the field, and the line under it once the check has answered.
    private static async Task FillFolderAsync(WindowRig rig, ShellDialog dialog)
    {
        Visuals.Get<TextBox>(dialog, "FolderBox").Text = LongPath;
        var request = (DialogRequest)dialog.DataContext;
        await rig.UntilAsync(() => request.Buttons[0].State!.IsEnabled || (Visuals.Get<TextBlock>(dialog, "FolderStatusText").Text is { Length: > 0 } text && text != Strings.State_Checking));
    }

    private static async Task RecoveryDialogsAsync(DialogCheck check)
    {
        WindowRig rig = check.Rig;
        var recovery = new RecoveryFlow(rig.Engine, rig.Dialogs, TimeProvider.System, null, _ => { });
        RestorePlan plan = RestorePlan.Create(
            "interrupted", GameId.Create(LongId)!, LongName, DateTime.UtcNow.AddMinutes(-10), LongPath, LongPath,
            "C:/fake/backups/" + LongId + "/archive.zip", Taken, "C:/fake/backups/" + LongId + "/safety.zip", "C:/fake/backups", liveExistedBefore: true);
        var entry = new JournalEntry("C:/fake/journals/interrupted.json", JournalCondition.Valid, plan, null);

        // Stopped in the middle of the swap with the old saves covered: both cards, "Finish the restore" and "Put the old saves back".
        var input = new RecoveryInput(
            JournalCondition.Valid, true, FolderPresence.Absent, FolderPresence.Present, FolderPresence.Present, FolderPresence.Absent,
            SafetyArchiveState.Verified, AsideCoverage.Covered);
        rig.Engine.Scan = new RecoveryScan(true, [entry]);
        rig.Engine.Assess = (asked, _) => new RecoveryAssessment(
            asked, input, RestoreRecoveryTable.Decide(input), LongPath, plan.SafetyArchivePath, 598_000_000, DateTime.UtcNow);

        await check.WhileAsync("interrupted restore", () => recovery.RunAsync(CancellationToken.None));

        rig.Engine.Execute = (_, _, _) => RecoveryOutcome.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, LongPath));
        Task failing = recovery.RunAsync(CancellationToken.None);
        await check.CurrentAsync("interrupted restore, a card pressed", pressCard: true);
        await check.CurrentAsync("interrupted restore that failed");
        await failing;

        // A disk that changes under every answer is asked about again, and in the end the flow says that it gives up.
        rig.Engine.Execute = (_, _, _) => RecoveryOutcome.StateChanged();
        Task changing = recovery.RunAsync(CancellationToken.None);
        while (await check.TitleAsync() != Strings.Recovery_Unsettled_Title)
        {
            await check.CurrentAsync("interrupted restore, asked again", pressCard: true);
        }

        await check.CurrentAsync("interrupted restore left unsettled");
        await changing;

        rig.Engine.Scan = new RecoveryScan(false, []);
        await check.WhileAsync("interrupted restores not listed", () => recovery.RunAsync(CancellationToken.None));
        rig.Engine.Scan = new RecoveryScan(true, []);

        // The bridge locked Restore for the game whose journal stayed; the dialogs that follow ask about a game without a lock.
        await rig.SettleAsync();
        rig.Shell.Rows.SetRestoreLocked(GameId.Create(LongId)!, false);
    }

    private static async Task FindGamesAndDeleteDialogsAsync(DialogCheck check)
    {
        WindowRig rig = check.Rig;
        var engine = rig.Engine;
        rig.Shell.Rows.SelectOnly(GameId.Create(LongId)!);
        await rig.UntilAsync(() => rig.Shell.Detail.Backups.Count == 1);
        BackupEntry backup = rig.Shell.Detail.Backups[0];

        var plan = RestorePlan.Create(
            "open", GameId.Create(LongId)!, LongName, DateTime.UtcNow, LongPath, LongPath,
            backup.Archive.FullPath, Taken, backup.Archive.FullPath, "C:/fake/backups", liveExistedBefore: true);
        engine.Scan = new RecoveryScan(true, [new JournalEntry("C:/fake/journals/open.json", JournalCondition.Valid, plan, null)]);
        rig.Shell.DeleteBackup.Command.Execute(backup);
        await check.CurrentAsync("delete refused, a restore is unfinished");
        await rig.Shell.FlowTask;

        engine.Scan = new RecoveryScan(false, []);
        rig.Shell.DeleteBackup.Command.Execute(backup);
        await check.CurrentAsync("delete refused, the journals cannot be read");
        await rig.Shell.FlowTask;

        engine.Scan = new RecoveryScan(true, []);
        engine.DeleteResult = (_, _) => Result.Fail<string>(OperationError.Of(ErrorCode.BackupRootUnavailable, LongPath));
        rig.Shell.DeleteBackup.Command.Execute(backup);
        await check.CurrentAsync("delete question", press: "delete");
        await check.CurrentAsync("backup not deleted");
        await rig.Shell.FlowTask;

        // Twelve games are found and ticked, and the list gets them from elsewhere while the question is open.
        ScanHit[] hits = [.. Enumerable.Range(10, 12).Select(number => new ScanHit("new-" + number, number + LongName[2..], LongPath, 1, 45_000_000, DateTime.UtcNow))];
        engine.GamesScan = (_, _) => new ScanResult(hits, [], 0);
        rig.Shell.FindGames.Command.Execute(null);
        await check.CurrentAsync(
            "games found",
            (_, _) =>
            {
                engine.SetGames([(LongId, LongName), .. hits.Select(hit => (hit.GameId, hit.DisplayName))]);
                return Task.CompletedTask;
            },
            press: "add");
        await check.CurrentAsync("games found but added elsewhere");
        await rig.Shell.FlowTask;
    }

    // ---- the popups

    // A menu and the list under the name field are windows of their own: each is opened for real over a window that stands on the
    // screen. A menu is scaled by itself; the list takes the scale of the name field. One window serves the three of them, one popup open at a time.
    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-301")]
    public async Task The_menus_and_the_suggestion_popup_stay_on_the_screen_uncut(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            FakeEngine engine = OneBackup();

            // 200 characters of backup folder, the caption of the Settings menu.
            engine.BackupRootTemplate = "D:/" + string.Join("/", Enumerable.Repeat("Another folder of backups", 8))[..197];
            engine.KnownPlaces = [.. KnownGamesCatalog.All.Select(game => new KnownGamePlace(game, LongPath + "/" + game.Id, true))];
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            rig.Window.Left = SystemParameters.WorkArea.Left;
            rig.Window.Top = SystemParameters.WorkArea.Top;
            await rig.SettleAsync();

            var row = Visuals.All(rig.Window).OfType<ListViewItem>().Single();
            ContextMenu game = row.ContextMenu!;
            game.PlacementTarget = row;
            game.Placement = PlacementMode.Bottom;
            game.IsOpen = true;
            await AssertMenuFitsAsync(rig, game, factor);
            game.IsOpen = false;

            var button = Visuals.Get<Button>(rig.Window, "SettingsButton");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            ContextMenu settings = button.ContextMenu!;
            Assert.True(settings.IsOpen);
            await AssertMenuFitsAsync(rig, settings, factor);
            TextBlock caption = Visuals.All(settings).OfType<TextBlock>().Single(text => text.Name == "BackupsGoToCaption");
            Assert.True(caption.ActualWidth <= 360, $"The caption is {caption.ActualWidth} wide.");
            Assert.Equal(TextTrimming.CharacterEllipsis, caption.TextTrimming);
            string folder = rig.Shell.StatusBar.FolderTooltip;
            Assert.True(folder.Length >= 200, $"The folder has {folder.Length} characters.");
            Assert.Equal(folder, caption.ToolTip);
            settings.IsOpen = false;

            rig.Shell.AddGame.Command.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            var content = Assert.IsType<AddGameViewModel>(((DialogRequest)dialog.DataContext).Content);
            await rig.UntilAsync(() => content.Probing.IsCompleted);
            var name = Visuals.Get<TextBox>(dialog, "AddGameName");
            name.Focus();
            name.Text = "the";
            await rig.SettleAsync();
            var popup = Assert.IsType<Popup>(Visuals.Find<Popup>(dialog, "AddGameSuggestions"));
            Assert.True(popup.IsOpen);
            Assert.Equal(8, content.Suggestions.Count);
            var surface = (FrameworkElement)popup.Child;
            var root = (FrameworkElement)PresentationSource.FromVisual(surface)!.RootVisual;
            Assert.Equal(surface.ActualWidth * factor, surface.TransformToAncestor(root).TransformBounds(new Rect(surface.RenderSize)).Width, 1.0);
            await InPlaceAsync(rig, surface);
            var list = Visuals.Get<ListBox>(surface, "AddGameSuggestionList");
            foreach (object suggestion in list.Items)
            {
                list.ScrollIntoView(suggestion);
                await rig.SettleAsync();
                Assert.NotNull(list.ItemContainerGenerator.ContainerFromItem(suggestion));
                Scaling.AssertPopupFits(surface);
            }

            Assert.Empty(host.Binding.Errors);
        }));
    }

    // Windows gives a popup three quarters of the height of the screen; on a small one, or at a large scale, that is less than the menu needs.
    [Fact]
    [Trait("Behavior", "BHV-UI-302")]
    public async Task A_menu_that_is_higher_than_its_room_scrolls_and_one_that_fits_does_not()
    {
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(OneBackup());
            rig.Window.Left = SystemParameters.WorkArea.Left;
            rig.Window.Top = SystemParameters.WorkArea.Top;
            await rig.SettleAsync();
            var row = Visuals.All(rig.Window).OfType<ListViewItem>().Single();
            ContextMenu game = row.ContextMenu!;
            game.PlacementTarget = row;
            game.Placement = PlacementMode.Bottom;
            var button = Visuals.Get<Button>(rig.Window, "SettingsButton");
            ContextMenu settings = button.ContextMenu!;
            settings.PlacementTarget = button;
            settings.Placement = PlacementMode.Top;

            foreach (ContextMenu menu in new[] { game, settings })
            {
                menu.IsOpen = true;
                await AssertMenuFitsAsync(rig, menu, 1.0);
                if (menu == game)
                {
                    Assert.All(Visuals.All(menu).OfType<ScrollViewer>(), area => Assert.Equal(0, area.ScrollableHeight));
                }

                menu.MaxHeight = 220;
                await rig.SettleAsync();
                Scaling.AssertPopupFits(menu);
                menu.IsOpen = false;
            }

            Assert.Empty(host.Binding.Errors);
        });
    }

    private static async Task AssertMenuFitsAsync(WindowRig rig, ContextMenu menu, double factor)
    {
        await rig.SettleAsync();
        Scaling.ApplyToPopup(menu, factor);
        await rig.SettleAsync();
        await InPlaceAsync(rig, menu);
        Scaling.AssertPopupFits(menu);
    }

    // The library slides a menu in; it is looked at once it stands.
    private static Task InPlaceAsync(WindowRig rig, FrameworkElement popup) =>
        rig.UntilAsync(() => Visuals.All(popup).OfType<UIElement>().All(element =>
            element.RenderTransform is not TranslateTransform slide || (Math.Abs(slide.X) < 0.01 && Math.Abs(slide.Y) < 0.01)));

    private static FakeEngine OneBackup() =>
        new((LongId, LongName))
        {
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, new DateTime(2026, 11, 9, 8, 15, 0, DateTimeKind.Unspecified), size: 598_000_000)]),
        };

    private static Task Find(WindowRig rig)
    {
        rig.Shell.FindGames.Command.Execute(null);
        return Task.CompletedTask;
    }

    // The count, Select all and Select none are seen without any scrolling, the dialog itself does not scroll, and the list does, with
    // at least one whole row in view.
    private static async Task AssertResultsAsync(WindowRig rig, ShellDialog dialog)
    {
        await rig.SettleAsync();
        var middle = Visuals.Get<ScrollViewer>(dialog, "DialogScroll");
        Assert.Equal(0, middle.ScrollableHeight);
        foreach (string name in new[] { "FindHeading", "FindSelectAll", "FindSelectNone", "FindAlready", "FindLeftOut" })
        {
            var element = Visuals.Get<FrameworkElement>(dialog, name);
            Rect bounds = element.TransformToAncestor(middle).TransformBounds(new Rect(element.RenderSize));
            Assert.True(bounds.Top > -0.5 && bounds.Bottom < middle.ActualHeight + 0.5, $"{name} at {bounds} of {middle.ActualHeight}.");
        }

        var list = Visuals.Get<ScrollViewer>(dialog, "FindList");
        Assert.True(list.ScrollableHeight > 0, "The list does not scroll.");
        Assert.True(list.ViewportHeight >= 44, $"The list shows {list.ViewportHeight}, less than one row.");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Behavior", "BHV-UI-270")]
    public async Task The_card_of_a_dragged_folder_with_a_long_path_stays_inside_the_window(double factor, ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        DirectoryInfo root = Directory.CreateTempSubdirectory("sgb-drop-");
        string folder = root.CreateSubdirectory(LongName).FullName;
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor);
            await rig.Window.DropTarget.EnterAsync([folder]);
            await rig.SettleAsync();

            Scaling.AssertFits(Visuals.Get<FrameworkElement>(rig.Window, "DropCard"), rig.Window);
            Scaling.AssertFits(Visuals.Get<FrameworkElement>(rig.Window, "DropBorder"), rig.Window);
            Assert.Empty(host.Binding.Errors);
        }));
        root.Delete(recursive: true);
    }

    private async Task AssertDialogFitsAsync(
        double factor, ApplicationTheme theme, Func<WindowRig, Task> open, Func<WindowRig, ShellDialog, Task>? fill = null, FakeEngine? engine = null)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor, engine);
            await open(rig);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            if (fill is not null)
            {
                await fill(rig, dialog);
            }

            await rig.SettleAsync();

            // A dialog that has to scroll opens at the top of its middle part, not wherever a focus on the way left it.
            Assert.Equal(0, Visuals.Get<ScrollViewer>(dialog, "DialogScroll").VerticalOffset);
            Scaling.AssertFits(dialog, rig.Window);
            Assert.Empty(host.Binding.Errors);
        }));
    }

    private static async Task<WindowRig> OpenSmallAsync(AppWorld world, double factor, FakeEngine? engine = null)
    {
        WindowRig rig = await WindowRig.OpenAsync(engine ?? new FakeEngine(("alpha", "Alpha Quest")), log: world.Log);
        rig.Window.Width = rig.Window.MinWidth;
        rig.Window.Height = rig.Window.MinHeight;
        Scaling.Apply(rig.Window, factor);
        await rig.SettleAsync();
        return rig;
    }

    // ---- that the check can fail

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.5, false)]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task A_probe_of_900_units_beside_the_About_dialog_fits_at_100_percent_and_not_at_150(double factor, bool fits)
    {
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await OpenSmallAsync(world, factor);
            rig.Shell.AboutCommand.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));

            // In the layer of the dialogs, not in the dialog box: the box is 560 wide at most and would cut the probe at any factor.
            var probe = new Border { Width = 900, Height = 1, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRowSpan(probe, 4);
            ((Grid)rig.Window.Content).Children.Add(probe);
            await rig.SettleAsync();

            Exception? cut = Record.Exception(() => Scaling.AssertFits(probe, rig.Window));
            Assert.Equal(fits, cut is null);
        });
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.5, false)]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task An_edge_on_the_window_edge_is_inside_and_half_a_unit_past_it_is_cut_off(double past, bool fits)
    {
        await host.InvokeAsync(async () =>
        {
            var button = new Button { Width = 100, Height = 20 };
            var canvas = new Canvas();
            canvas.Children.Add(button);
            // Without a resize border the content is as large as the window, so its edge is the window's edge.
            var window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, UseLayoutRounding = false, Width = 400, Height = 300, Content = canvas };
            Visuals.ShowOffScreen(window);
            try
            {
                Canvas.SetLeft(button, canvas.ActualWidth - button.Width + past);
                Canvas.SetTop(button, canvas.ActualHeight - button.Height);
                await Visuals.SettleAsync(window);

                Exception? cut = Record.Exception(() => Scaling.AssertFits(canvas, window));
                Assert.Equal(fits, cut is null);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-258")]
    public async Task A_menu_takes_the_scale_although_it_is_a_popup_of_its_own()
    {
        await host.InvokeAsync(async () =>
        {
            var target = new Border { Width = 100, Height = 20 };
            var window = new Window { Width = 400, Height = 300, Content = target };
            Visuals.ShowOffScreen(window);
            var item = new MenuItem { Header = "One entry of a menu" };
            var menu = new ContextMenu { PlacementTarget = target };
            menu.Items.Add(item);
            try
            {
                menu.IsOpen = true;
                await Visuals.SettleAsync(window);
                Assert.Equal(item.ActualWidth, WidthOnScreen(item), 0.5);

                Scaling.ApplyToPopup(menu, 1.5);
                await Visuals.SettleAsync(window);

                Assert.Equal(item.ActualWidth * 1.5, WidthOnScreen(item), 0.5);
            }
            finally
            {
                menu.IsOpen = false;
                window.Close();
            }
        });
    }

    // How wide an element is drawn: its width under every transform up to the root of its own visual tree.
    private static double WidthOnScreen(FrameworkElement element)
    {
        DependencyObject root = element;
        while (VisualTreeHelper.GetParent(root) is { } parent)
        {
            root = parent;
        }

        return element.TransformToAncestor((Visual)root).TransformBounds(new Rect(element.RenderSize)).Width;
    }

    private static async Task InThemeAsync(ApplicationTheme theme, Func<Task> work)
    {
        ThemeTokens.Attach(Application.Current);
        ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
        ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        try
        {
            await work();
        }
        finally
        {
            ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        }
    }

    // Shows one dialog at a time in one window, notes what does not fit under its name and answers it.
    private sealed class DialogCheck(WindowRig rig)
    {
        public WindowRig Rig => rig;

        public List<string> Failures { get; } = [];

        public async Task ShowAsync(string kind, DialogRequest request) => await WhileAsync(kind, () => rig.Dialogs.ShowAsync(request));

        public async Task WhileAsync(string kind, Func<Task> ask, Func<WindowRig, ShellDialog, Task>? fill = null)
        {
            Task asked = ask();
            await CurrentAsync(kind, fill);
            await asked.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        }

        public async Task<string> TitleAsync()
        {
            await rig.UntilAsync(() => Shown() is not null);
            return ((DialogRequest)Shown()!.DataContext).Title;
        }

        // Checks the dialog that is open and ends it with its dismissing button, or with the button or the first card asked for.
        public async Task CurrentAsync(string kind, Func<WindowRig, ShellDialog, Task>? fill = null, string? press = null, bool pressCard = false)
        {
            await rig.UntilAsync(() => Shown() is not null);
            ShellDialog dialog = Shown()!;
            var request = (DialogRequest)dialog.DataContext;
            if (fill is not null)
            {
                await fill(rig, dialog);
            }

            await rig.SettleAsync();
            try
            {
                Assert.Equal(0, Visuals.Get<ScrollViewer>(dialog, "DialogScroll").VerticalOffset);
                Scaling.AssertFits(dialog, rig.Window);
                Scaling.AssertNoTextCut(dialog);

                // What scrolls ends before the room kept for the scroll bar, so no text of it lies under the bar.
                Scaling.AssertNoTextCut((FrameworkElement)Visuals.Get<ScrollViewer>(dialog, "DialogScroll").Content);
            }
            catch (Xunit.Sdk.XunitException failure)
            {
                Failures.Add($"{kind}: {failure.Message}");
            }

            // The accessible press, which runs a click handler and a command alike.
            Button? answer = Visuals.All(dialog).OfType<Button>().FirstOrDefault(button =>
                pressCard
                    ? AutomationProperties.GetAutomationId(button).StartsWith("RecoveryCard:", StringComparison.Ordinal)
                    : AutomationProperties.GetAutomationId(button) == "DialogButton:" + (press ?? request.Buttons.First(candidate => candidate.IsDismiss).Id));
            Assert.True(answer is not null, $"{kind}: the dialog '{request.Title}' has no such button.");
            ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(answer!).GetPattern(PatternInterface.Invoke)!).Invoke();
            await rig.UntilAsync(() => !ReferenceEquals(Shown()?.DataContext, request));
        }

        private ShellDialog? Shown() => Visuals.All(rig.Window).OfType<ShellDialog>().FirstOrDefault(dialog => dialog.IsLoaded);
    }
}
