using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-01, APP-03, APP-04, APP-05, APP-06: a bulk backup from the verdict band and from the several-games view. One operation loops the
/// games in list order; the band says which game of how many runs and ends with the counts; the rows wait their turn; and while it runs
/// no command that starts something is available. The flows run over <see cref="FakeEngine"/>; one full run, with a failed and a blocked
/// game among them, runs the real engine over a temp folder.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class BulkBackupTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly (string Id, string Name)[] Four = [("one", "Alpha"), ("two", "Bravo"), ("three", "Charlie"), ("four", "Delta")];

    private static readonly (string Id, string Name)[] Five = [.. Four, ("five", "Echo")];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string id) => GameId.Create(id)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static string Line(int backedUp, int upToDate, int blocked, int failed, int cancelled) =>
        Fmt(Strings.Bulk_Summary, backedUp, upToDate, blocked, failed, cancelled);

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs, FakePlatform Platform) Create(IShellEngine engine, string catalogPath = "C:/fake/games.json")
    {
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, catalogPath, platform, gate, dialogs);
        return (shell, ui, dialogs, platform);
    }

    private static async Task SettleAsync(ShellViewModel shell, ManualDispatcher ui, IShellEngine engine)
    {
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static async Task EndAsync(ManualDispatcher ui, IShellEngine engine)
    {
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    // The games of the scripted engine that need a backup: what a check says before and after the engine backed the game up.
    private static FakeEngine Scripted(Func<GameId, EnsureBackupResult?> outcome, Func<string, StatusVerdictKind>? before = null, params (string Id, string Name)[] games)
    {
        var done = new ConcurrentDictionary<GameId, bool>();
        FakeEngine? engine = null;
        engine = new FakeEngine(games)
        {
            BackUpResult = request =>
            {
                EnsureBackupResult result = outcome(request.Game) ?? engine!.Created(request.Game);
                if (result.Match(created: _ => true, reused: _ => true, partialBackup: _ => true, nothingToProtect: _ => false, failed: _ => false, cancelled: _ => false))
                {
                    done[request.Game] = true;
                }

                return result;
            },
            StatusResult = game => done.ContainsKey(game)
                ? Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value)
                : Reports.Of(before?.Invoke(game.Value) ?? StatusVerdictKind.NeverBackedUp, game: game.Value),
        };
        return engine;
    }

    private static BackupArchiveRef Archive(GameId game) =>
        new(game, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 1, 21, 14, 0, TimeSpan.Zero), ArchiveKind.Complete), "C:/fake/backups/" + game.Value + "/a.zip");

    private static EnsureBackupResult Failed(ErrorCode code) => EnsureBackupResult.Failed(OperationError.Of(code, "E:/backups"));

    [Fact]
    [Trait("Behavior", "BHV-UI-162")]
    public async Task Back_up_games_takes_the_games_that_need_it_in_list_order_and_hidden_games_too()
    {
        FakeEngine engine = Scripted(
            _ => null,
            id => id switch
            {
                "one" => StatusVerdictKind.UpToDate,
                "two" => StatusVerdictKind.Changed,
                "four" => StatusVerdictKind.NoSaveData,
                _ => StatusVerdictKind.NeverBackedUp,
            },
            Five);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        // Echo is the one game the search lets through; the run still takes every game that needs a backup.
        shell.Rows.SearchText = "Echo";
        Assert.Equal(Fmt(Strings.Band_BackUp_Many, "3"), Assert.Single(shell.Band.Buttons).Text);
        Assert.True(shell.BackUpGamesCommand.CanExecute(null));
        shell.BackUpGamesCommand.Execute(null);
        await EndAsync(ui, engine);

        // The list shows "Needs you" first, a changed game before a never-backed-up one, then by name.
        Assert.Equal(["two", "three", "five"], engine.BackUpOrder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-162")]
    public async Task Back_up_selected_takes_the_ticked_games_whatever_their_state_and_hidden_ones_included()
    {
        FakeEngine engine = Scripted(
            _ => null,
            id => id switch
            {
                "one" => StatusVerdictKind.UpToDate,
                "four" => StatusVerdictKind.NoSaveData,
                _ => StatusVerdictKind.NeverBackedUp,
            },
            Five);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        shell.Rows.SetSelection([Id("four"), Id("one")], Id("one"));
        shell.Rows.SearchText = "Echo";
        Assert.True(shell.Rows.IsMultiSelect);
        Assert.True(shell.BackUpSelectedCommand.CanExecute(null));
        shell.BackUpSelectedCommand.Execute(null);
        await EndAsync(ui, engine);

        // "Backed up" comes before "No save data" in the list.
        Assert.Equal(["one", "four"], engine.BackUpOrder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-162")]
    public async Task The_band_says_game_n_of_m_and_the_overall_bytes_while_later_rows_wait_and_the_running_row_shows_its_percent()
    {
        FakeEngine engine = Scripted(_ => null, null, Four);
        engine.DuringBackUp = (request, progress) =>
        {
            if (request.Game.Value == "two")
            {
                progress!.Report(new OperationProgress(request.Operation, OperationPhase.Packing, 512, 1024, false));
            }
        };
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.HoldBackUp("two");

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(BandKind.Backing, shell.Band.Kind);
        Assert.Equal(Fmt(Strings.Band_Bulk_Title, "2", "4", "Bravo"), shell.Band.Title);
        Assert.Equal(Strings.Shell_Cancel, Assert.Single(shell.Band.Buttons).Text);

        // Four games of 1,024 bytes: one is done and the second has packed half.
        Assert.Equal(37.5, shell.Band.Percent!.Value, 3);
        Assert.Equal(Fmt(Strings.Row_Percent, 50), shell.Rows.Find(Id("two"))!.ListText);
        Assert.Equal(Strings.Row_Waiting, shell.Rows.Find(Id("three"))!.ListText);
        Assert.Equal(Strings.Row_Waiting, shell.Rows.Find(Id("four"))!.ListText);
        Assert.NotEqual(Strings.Row_Waiting, shell.Rows.Find(Id("one"))!.ListText);

        hold.Release();
        await EndAsync(ui, engine);
        Assert.All(shell.Rows.AllRows, row => Assert.NotEqual(Strings.Row_Waiting, row.ListText));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-162")]
    public async Task A_run_of_one_game_uses_the_singular_texts()
    {
        FakeEngine engine = Scripted(_ => null, null, ("one", "Alpha"));
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.HoldBackUp("one");
        Assert.Equal(Strings.Band_BackUp_One, Assert.Single(shell.Band.Buttons).Text);

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.Equal(Fmt(Strings.Band_Backing_Title, "Alpha"), shell.Band.Title);

        hold.Release();
        await EndAsync(ui, engine);
        Assert.Equal(Strings.Band_AllBackedUp_One, shell.Band.Title);
        Assert.Equal(Line(1, 0, 0, 0, 0), shell.Band.Caption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-158")]
    public async Task Unchanged_games_show_No_changes_on_their_row_and_count_as_already_up_to_date()
    {
        FakeEngine engine = Scripted(game => game.Value == "one" ? EnsureBackupResult.Reused(Archive(game)) : null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.HoldBackUp("two");

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.Equal(Strings.Row_NoChanges, shell.Rows.Find(Id("one"))!.ListText);

        hold.Release();
        await EndAsync(ui, engine);
        Assert.Equal(Line(3, 1, 0, 0, 0), shell.Band.Caption);
        Assert.NotEqual(Strings.Row_NoChanges, shell.Rows.Find(Id("one"))!.ListText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-159")]
    public async Task Mid_run_every_command_that_starts_something_is_disabled_and_was_told_so_while_search_and_selection_keep_working()
    {
        FakeEngine engine = Scripted(_ => null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.HoldBackUp("two");

        // Every command the gate made to start something, however many a later plan adds.
        IReadOnlyList<IRelayCommand> commands = shell.Gate.StartCommands;
        Assert.Contains(shell.BackUpGamesCommand, commands);
        Assert.Contains(shell.BackUpSelectedCommand, commands);
        Assert.Contains(shell.RefreshCommand, commands);
        int[] told = new int[commands.Count];
        for (int index = 0; index < commands.Count; index++)
        {
            int slot = index;
            commands[index].CanExecuteChanged += (_, _) => told[slot]++;
        }

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        RowViewModel row = shell.Rows.Rows[0];
        Assert.All(commands, command =>
        {
            Assert.False(command.CanExecute(null));
            Assert.False(command.CanExecute(row));
        });
        Assert.All(told, count => Assert.True(count > 0));
        Assert.True(shell.CancelCommand.CanExecute(null));

        shell.Rows.SearchText = "Bravo";
        Assert.Single(shell.Rows.Rows);
        shell.Rows.SearchText = string.Empty;
        shell.Rows.SetSelection([Id("one"), Id("three")], Id("one"));
        Assert.True(shell.Rows.IsMultiSelect);

        hold.Release();
        await EndAsync(ui, engine);
        Assert.True(shell.BackUpSelectedCommand.CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-159")]
    public async Task A_game_that_turns_out_blocked_in_the_middle_of_a_run_is_counted_blocked_and_the_run_goes_on_without_a_dialog()
    {
        FakeEngine engine = Scripted(game => game.Value == "three" ? Failed(ErrorCode.LayoutSaveFolderInsideBackup) : null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        shell.BackUpGamesCommand.Execute(null);
        await EndAsync(ui, engine);

        Assert.Equal(["one", "two", "three", "four"], engine.BackUpOrder);
        Assert.Equal(Line(3, 0, 1, 0, 0), shell.Band.Caption);
        Assert.Empty(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-160")]
    public async Task The_second_game_fails_and_the_fourth_is_blocked_the_other_three_are_backed_up_and_the_failed_one_is_named_with_its_reason_until_its_next_backup()
    {
        var failing = new HashSet<string> { "two" };
        FakeEngine engine = Scripted(
            game => failing.Contains(game.Value) ? Failed(ErrorCode.WriteFailed)
                : game.Value == "four" ? Failed(ErrorCode.LayoutSaveFolderInsideBackup)
                : null,
            null,
            Five);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);

        shell.BackUpGamesCommand.Execute(null);
        await EndAsync(ui, engine);

        Assert.Equal(["one", "two", "three", "four", "five"], engine.BackUpOrder);
        Assert.Equal(Line(3, 0, 1, 1, 0) + Fmt(Strings.Bulk_Summary_Failed, "Bravo"), shell.Band.Caption);
        Assert.Empty(dialogs.Requests);
        Assert.Equal([BandAction.ShowInFolder, BandAction.DismissResult], shell.Band.Buttons.Select(button => button.Action));

        // The failed game keeps its state and its detail pane says why until its next backup.
        Assert.Equal(GameStateKind.Never, shell.Rows.Find(Id("two"))!.State.Kind);
        shell.Rows.SelectOnly(Id("two"));
        ui.RunPending();
        DetailNotice notice = Assert.Single(shell.Detail.Notices);
        Assert.Equal(NoticeSeverity.Error, notice.Severity);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.WriteFailed, "E:/backups")), notice.Message);

        failing.Clear();
        shell.BackUpCommand.Execute(null);
        await EndAsync(ui, engine);
        Assert.Empty(shell.Detail.Notices);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-160")]
    public async Task A_full_run_on_the_real_engine_backs_up_three_games_fails_one_and_blocks_one()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha"), ("bravo", "Bravo"), ("charlie", "Charlie"), ("delta", "Delta"), ("echo", "Echo"));
        Directory.CreateDirectory(world.BackupRoot);

        // Bravo cannot be read: another program holds its only save file. Delta keeps its saves inside the backup folder.
        await using var held = new FileStream(Path.Combine(world.SaveFolder("bravo"), "slot1.sav"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        string inside = Path.Combine(world.BackupRoot, "delta-saves");
        Directory.CreateDirectory(inside);
        await File.WriteAllTextAsync(Path.Combine(inside, "slot1.sav"), "save data", Ct);
        string catalog = await File.ReadAllTextAsync(world.CatalogPath, Ct);
        await File.WriteAllTextAsync(
            world.CatalogPath,
            catalog.Replace(world.SaveFolder("delta").Replace('\\', '/'), inside.Replace('\\', '/'), StringComparison.Ordinal),
            Ct);

        var engine = new ShellEngine(world.Engine);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine, world.CatalogPath);
        await SettleAsync(shell, ui, engine);

        // The blocked game is in "Needs you" with an attention state, which "Back up games" skips; ticked, it takes part.
        shell.Rows.SetSelection([Id("alpha"), Id("bravo"), Id("charlie"), Id("delta"), Id("echo")], Id("alpha"));
        shell.BackUpSelectedCommand.Execute(null);
        await EndAsync(ui, engine);

        Assert.Equal(Line(3, 0, 1, 1, 0) + Fmt(Strings.Bulk_Summary_Failed, "Bravo"), shell.Band.Caption);
        Assert.Empty(dialogs.Requests);
        foreach (string game in new[] { "alpha", "charlie", "echo" })
        {
            Assert.Single(Directory.GetFiles(Path.Combine(world.BackupRoot, game), "*.zip"));
        }

        Assert.False(Directory.Exists(Path.Combine(world.BackupRoot, "delta")));
        Assert.Empty(Directory.Exists(Path.Combine(world.BackupRoot, "bravo")) ? Directory.GetFiles(Path.Combine(world.BackupRoot, "bravo"), "*.zip") : []);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-161")]
    public async Task A_cancel_during_game_two_of_four_keeps_game_one_with_its_archive_and_state_and_counts_the_other_three_as_cancelled()
    {
        FakeEngine engine = Scripted(_ => null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        string before = shell.Rows.Find(Id("three"))!.ListText;
        FakeEngine.Gate hold = engine.HoldBackUp("two");

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.CancelCommand.Execute(null);
        ui.RunPending();
        Assert.False(shell.CancelCommand.CanExecute(null));
        await EndAsync(ui, engine);

        Assert.Equal(["one", "two"], engine.BackUpOrder);
        Assert.Equal(Line(1, 0, 0, 0, 3), shell.Band.Caption);
        Assert.Equal(GameStateKind.Current, shell.Rows.Find(Id("one"))!.State.Kind);
        foreach (string game in new[] { "two", "three", "four" })
        {
            RowViewModel row = shell.Rows.Find(Id(game))!;
            Assert.Equal(GameStateKind.Never, row.State.Kind);
            Assert.Equal(before, row.ListText);
        }

        Assert.Empty(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
        Assert.Null(shell.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-161")]
    public async Task A_cancel_inside_the_first_game_counts_every_game_as_cancelled_and_every_row_keeps_its_state()
    {
        FakeEngine engine = Scripted(_ => null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        FakeEngine.Gate hold = engine.HoldBackUp("one");

        shell.BackUpGamesCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.CancelCommand.Execute(null);
        await EndAsync(ui, engine);

        Assert.Equal(["one"], engine.BackUpOrder);
        Assert.Equal(Line(0, 0, 0, 0, 4), shell.Band.Caption);
        Assert.All(shell.Rows.AllRows, row => Assert.Equal(GameStateKind.Never, row.State.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-163")]
    public async Task The_run_result_stays_until_it_is_dismissed_and_the_next_action_clears_it_and_Show_in_folder_opens_the_backup_folder()
    {
        FakeEngine engine = Scripted(_ => null, null, Four);
        (ShellViewModel shell, ManualDispatcher ui, _, FakePlatform platform) = Create(engine);
        await SettleAsync(shell, ui, engine);

        shell.BackUpGamesCommand.Execute(null);
        await EndAsync(ui, engine);
        Assert.Equal(Line(4, 0, 0, 0, 0), shell.Band.Caption);

        // A search, and a later check of the games, do not clear it.
        shell.Rows.SearchText = "Alp";
        shell.Rows.SearchText = string.Empty;
        ui.RunPending();
        Assert.Equal(Line(4, 0, 0, 0, 0), shell.Band.Caption);

        Assert.True(shell.ShowBackupFolderCommand.CanExecute(null));
        shell.ShowBackupFolderCommand.Execute(null);
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal(["C:/fake/backups"], platform.OpenedFolders);

        shell.DismissRunResultCommand.Execute(null);
        Assert.DoesNotContain(shell.Band.Buttons, button => button.Action == BandAction.ShowInFolder);
        Assert.DoesNotContain("This run", shell.Band.Caption ?? string.Empty, StringComparison.Ordinal);

        // A second run, then the next action: a backup of one game ends the result of the run before it.
        FakeEngine second = Scripted(_ => null, id => id == "one" ? StatusVerdictKind.Changed : StatusVerdictKind.UpToDate, Four);
        (ShellViewModel next, ManualDispatcher nextUi, _, _) = Create(second);
        await SettleAsync(next, nextUi, second);
        next.BackUpGamesCommand.Execute(null);
        await EndAsync(nextUi, second);
        Assert.Equal(Line(1, 0, 0, 0, 0), next.Band.Caption);
        next.Rows.SelectOnly(Id("two"));
        next.BackUpCommand.Execute(null);
        await EndAsync(nextUi, second);
        Assert.DoesNotContain(next.Band.Buttons, button => button.Action == BandAction.ShowInFolder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-163")]
    public async Task The_window_shows_the_run_in_the_band_and_ends_it_with_the_counts_a_Show_in_folder_button_and_a_close_button()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Scripted(_ => null, null, Four[..3]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            FakeEngine.Gate hold = engine.HoldBackUp("two");

            rig.Shell.BackUpGamesCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(Timeout, Ct);
            await rig.UntilAsync(() => rig.Shell.Band.Kind == BandKind.Backing);
            Assert.Equal(Fmt(Strings.Band_Bulk_Title, "2", "3", "Bravo"), Visuals.Get<TextBlock>(rig.Window, "BandTitle").Text);

            hold.Release();
            await rig.UntilAsync(() => rig.Engine.Queue.Current.Kind is null && rig.Shell.Band.Buttons.Any(button => button.Action == BandAction.DismissResult));
            Assert.Equal(Line(3, 0, 0, 0, 0), Visuals.Get<TextBlock>(rig.Window, "BandCaption").Text);
            Button show = Buttons(rig).First(button => button.Content as string == Strings.Result_ShowInFolder);
            Button close = Buttons(rig).First(button => button.Content as string == Strings.Band_Dismiss);
            Assert.True(show.IsEnabled);
            Assert.True(close.IsEnabled);

            Invoke(close);
            await rig.SettleAsync();
            Assert.DoesNotContain(rig.Shell.Band.Buttons, button => button.Action == BandAction.DismissResult);
        });
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-332")]
    public async Task A_run_names_the_backups_too_large_to_restore_and_the_smallest_window_shows_the_warning_whole(ApplicationTheme theme)
    {
        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
            ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            try
            {
                var limits = new RestoreLimits(100_000, 100_000, 32L << 30);
                FakeEngine engine = Scripted(
                    game => game.Value switch
                    {
                        "two" => EnsureBackupResult.Created(Archive(game), [], limits),
                        "three" => EnsureBackupResult.Partial(Archive(game), [new UnreadablePath("a.sav", UnreadableReason.SharingViolation)], [], limits),
                        _ => null,
                    },
                    null,
                    Four[..3]);
                using WindowRig rig = await WindowRig.OpenAsync(engine);
                rig.Window.Width = 1000;
                rig.Window.Height = 500;

                rig.Shell.BackUpGamesCommand.Execute(null);
                await rig.UntilAsync(() => rig.Engine.Queue.Current.Kind is null && rig.Shell.Band.Note is not null);
                await rig.SettleAsync();

                string count = 100_000.ToString("N0", CultureInfo.CurrentCulture);
                Assert.Equal(
                    Fmt(Strings.Bulk_TooLarge, "Bravo, Charlie", count, count, SizeFormat.Describe(32L << 30, CultureInfo.CurrentCulture)),
                    Visuals.Get<TextBlock>(rig.Window, "BandNote").Text);
                Assert.Equal(Line(3, 0, 0, 0, 0) + Fmt(Strings.Bulk_Summary_Incomplete, "1"), Visuals.Get<TextBlock>(rig.Window, "BandCaption").Text);
                AssertWhole(rig, "BandNote");

                // One game: the snackbar says it too, and its whole text stays inside the window.
                Invoke(Buttons(rig).First(button => button.Content as string == Strings.Band_Dismiss));
                await rig.SettleAsync();
                Assert.Null(rig.Shell.Band.Note);
                Assert.Equal(Visibility.Collapsed, Visuals.Get<TextBlock>(rig.Window, "BandNote").Visibility);
                rig.Shell.Rows.SelectOnly(Id("two"));
                rig.Shell.BackUpCommand.Execute(null);
                await rig.UntilAsync(() => rig.Engine.Queue.Current.Kind is null && rig.Shell.Snackbar.IsVisible);
                await rig.SettleAsync();

                Assert.Contains("\n", Visuals.Get<TextBlock>(rig.Window, "SnackbarText").Text, StringComparison.Ordinal);
                AssertWhole(rig, "SnackbarText");
                AssertWhole(rig, "SnackbarAction");
            }
            finally
            {
                ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            }
        });

        // Inside the window, and not cut by a height limit of its own.
        static void AssertWhole(WindowRig rig, string name)
        {
            var part = Visuals.Get<FrameworkElement>(rig.Window, name);
            var content = (FrameworkElement)rig.Window.Content;
            Rect place = part.TransformToAncestor(content).TransformBounds(new Rect(part.RenderSize));
            Assert.True(
                part.IsVisible && place.Width > 0 && place.Left >= 0 && place.Top >= 0 && place.Right <= content.ActualWidth && place.Bottom <= content.ActualHeight,
                $"{name} is outside the window: {place} of {content.ActualWidth} x {content.ActualHeight}.");
            Assert.True(part.ActualHeight < part.MaxHeight, $"{name} is cut at {part.MaxHeight}.");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-162")]
    public async Task The_several_games_view_offers_Back_up_selected_and_its_size_caption_counts_the_games_the_button_takes()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Scripted(_ => null, null, Four);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SetSelection([Id("one"), Id("two")], Id("one"));
            await rig.SettleAsync();

            Button backUp = Buttons(rig).First(button => button.Content as string == Strings.Detail_Multi_BackUp);
            Assert.True(backUp.IsEnabled);
            Assert.Equal(
                Fmt(Strings.Detail_Multi_CaptionMany, SizeFormat.Describe(2048, CultureInfo.CurrentCulture), "2"),
                rig.Shell.Detail.MultiCaption);

            Invoke(backUp);
            await rig.UntilAsync(() => rig.Engine.Queue.Current.Kind is null && rig.Engine.BackUpCalls == 2);
            Assert.Equal(["one", "two"], rig.Engine.BackUpOrder);
        });
    }

    private static IEnumerable<Button> Buttons(WindowRig rig) => Visuals.All(rig.Window).OfType<Button>();

    private static void Invoke(Button button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!).Invoke();

    [Fact]
    [Trait("Behavior", "BHV-UI-326")]
    public async Task Back_up_selected_is_on_again_after_a_run_that_found_nothing_changed()
    {
        FakeEngine engine = Scripted(game => EnsureBackupResult.Reused(Archive(game)), _ => StatusVerdictKind.UpToDate, Four);
        (ShellViewModel shell, ManualDispatcher ui, _, _) = Create(engine);
        await SettleAsync(shell, ui, engine);
        shell.Rows.SetSelection([Id("one"), Id("two")], Id("one"));
        bool enabled = false;
        shell.BackUpSelectedCommand.CanExecuteChanged += (_, _) => enabled = shell.BackUpSelectedCommand.CanExecute(null);

        shell.BackUpSelectedCommand.Execute(null);
        await EndAsync(ui, engine);

        // What a button shows is the answer at the last change it was told of.
        Assert.True(enabled);
        string caption = shell.Detail.MultiCaption;
        shell.Rows.SelectOnly(Id("one"));
        shell.Rows.SetSelection([Id("one"), Id("two")], Id("one"));
        Assert.Equal(shell.Detail.MultiCaption, caption);
    }
}
