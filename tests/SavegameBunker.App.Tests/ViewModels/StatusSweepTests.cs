using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-03, APP-12: the background check of every game runs as one queued operation, fills the rows one by one while the
/// window stays usable, and goes on with the unchecked games only after a backup pre-empted it (PA-12, PA-13). Every case
/// but the last runs over <see cref="FakeEngine"/>, whose real queue gives the real pre-emption and ordering.
/// </summary>
public sealed class StatusSweepTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine Five() =>
        new(("g1", "Game One"), ("g2", "Game Two"), ("g3", "Game Three"), ("g4", "Game Four"), ("g5", "Game Five"));

    private static async Task<(ShellViewModel Shell, ManualDispatcher Ui)> LoadAsync(FakeEngine engine)
    {
        var ui = new ManualDispatcher();
        var shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json");
        await shell.LoadAsync(Ct);
        ui.RunPending();
        return (shell, ui);
    }

    private static RowViewModel Row(ShellViewModel shell, string id) => shell.Rows.Rows.Single(row => row.Id.Value == id);

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task A_sweep_over_five_games_fills_the_rows_one_by_one_while_the_others_show_Checking()
    {
        FakeEngine engine = Five();
        FakeEngine.Gate held = engine.HoldCheck("g3");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);

        await held.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(GameStateKind.Never, Row(shell, "g1").State.Kind);
        Assert.Equal(GameStateKind.Never, Row(shell, "g2").State.Kind);
        Assert.Equal(Strings.Row_NeverBackedUp, Row(shell, "g1").ListText);
        foreach (string id in new[] { "g3", "g4", "g5" })
        {
            Assert.Equal(GameStateKind.Checking, Row(shell, id).State.Kind);
            Assert.Equal(Strings.State_Checking, Row(shell, id).ListText);
        }

        Assert.Equal(QueuePhase.Running, engine.Queue.Current.Phase);
        Assert.Equal(OperationKind.StatusSweep, engine.Queue.Current.Kind);

        held.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Never, row.State.Kind));
        Assert.Equal(2, engine.ProbeCalls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-127")]
    public async Task Back_up_is_enabled_for_a_checked_game_while_the_sweep_still_runs_and_disabled_for_one_not_yet_checked()
    {
        FakeEngine engine = Five();
        FakeEngine.Gate held = engine.HoldCheck("g3");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        shell.Rows.SelectedRow = Row(shell, "g1");
        Assert.True(shell.BackUpCommand.CanExecute(null));

        shell.Rows.SelectedRow = Row(shell, "g4");
        Assert.False(shell.BackUpCommand.CanExecute(null));
        Assert.Equal(Strings.Reason_Checking, Row(shell, "g4").BackUpDisabledReason);
        Assert.Equal(Strings.Reason_Checking, Row(shell, "g4").RestoreDisabledReason);

        held.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.True(shell.BackUpCommand.CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task A_backup_started_during_the_sweep_pre_empts_it_and_the_sweep_goes_on_with_the_unchecked_games_only()
    {
        FakeEngine engine = Five();
        FakeEngine.Gate held = engine.HoldCheck("g3");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.Rows.SelectedRow = Row(shell, "g1");

        // The sweep waits inside the check of g3; the backup pre-empts it, the check is cancelled, the backup runs.
        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(2, engine.CheckCalls("g1"));
        foreach (string id in new[] { "g2", "g3", "g4", "g5" })
        {
            Assert.Equal(1, engine.CheckCalls(id));
        }

        Assert.Equal(1, engine.BackUpCalls);
        Assert.Equal(GameStateKind.Current, Row(shell, "g1").State.Kind);
        Assert.Equal(Strings.RelativeTime_JustNow, Row(shell, "g1").ListText);
        Assert.All(shell.Rows.Rows.Where(row => row.Id.Value != "g1"), row => Assert.Equal(GameStateKind.Never, row.State.Kind));

        // One probe per run of the sweep body, and one after the backup.
        Assert.Equal(4, engine.ProbeCalls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task A_sweep_skips_the_games_it_has_a_result_for_until_the_results_are_invalidated()
    {
        FakeEngine engine = Five();
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        var sweep = new StatusSweep(engine, ui, _ => { });
        GameId[] games = [.. shell.Rows.Rows.Select(row => row.Id)];

        // This sweep object has no results of its own yet, so its first run checks every game.
        Assert.True(sweep.Start(engine.Catalog, games).IsStarted);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        Assert.Equal(2, engine.CheckCalls("g1"));

        Assert.True(sweep.Start(engine.Catalog, games).IsStarted);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        Assert.Equal(2, engine.CheckCalls("g1"));

        sweep.Invalidate();
        Assert.True(sweep.Start(engine.Catalog, games).IsStarted);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        Assert.Equal(3, engine.CheckCalls("g1"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task An_offline_backup_root_is_probed_once_and_every_checked_game_reads_Unknown()
    {
        FakeEngine engine = Five();
        engine.Presence = BackupRootPresence.VolumeOffline;
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);

        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(2, engine.ProbeCalls);
        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Unknown, row.State.Kind));
        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameGroup.CantCheck, row.Group));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task A_failed_backup_keeps_its_words_when_the_check_after_it_arrives()
    {
        FakeEngine engine = Five();
        OperationError failure = OperationError.Of(ErrorCode.BackupRootUnavailable, "E:/Backups");
        engine.BackUpResult = _ => EnsureBackupResult.Failed(failure);
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.Rows.SelectedRow = Row(shell, "g1");

        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(2, engine.CheckCalls("g1"));
        Assert.Equal(Messages.Describe(failure), shell.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task On_the_real_engine_the_sweep_gives_each_game_its_state_from_the_files_and_a_backup_gives_its_row_the_new_one()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        Directory.CreateDirectory(world.BackupRoot);
        var ui = new ManualDispatcher();
        using var shell = ShellRig.Create(new ShellEngine(world.Engine), ui, TimeProvider.System, world.CatalogPath);

        await shell.LoadAsync(Ct);
        ui.RunPending();
        await world.Engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Never, row.State.Kind));
        Assert.Equal(["alpha", "beta"], shell.Rows.Rows.Select(row => row.Id.Value));

        shell.Rows.SelectedRow = Row(shell, "alpha");
        Assert.True(shell.BackUpCommand.CanExecute(null));
        shell.BackUpCommand.Execute(null);
        await world.Engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(GameStateKind.Current, Row(shell, "alpha").State.Kind);
        Assert.Equal(GameGroup.BackedUp, Row(shell, "alpha").Group);
        Assert.Equal(GameStateKind.Never, Row(shell, "beta").State.Kind);
        Assert.Equal(["beta", "alpha"], shell.Rows.Rows.Select(row => row.Id.Value));
        Assert.Null(shell.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-138")]
    public async Task Refresh_during_the_sweep_checks_every_game_of_the_new_list_again()
    {
        FakeEngine engine = Five();
        FakeEngine.Gate held = engine.HoldCheck("g3");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();

        engine.SetGames(("g1", "Game One"), ("g3", "Game Three"), ("g6", "Game Six"));
        shell.RefreshCommand.Execute(null);
        await shell.RefreshTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        held.Release();
        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(["g1", "g3", "g6"], shell.Rows.Rows.Select(row => row.Id.Value).Order());
        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Never, row.State.Kind));
        Assert.Equal(2, engine.CheckCalls("g1"));
        Assert.Equal(1, engine.CheckCalls("g6"));
        Assert.Equal(0, engine.CheckCalls("g5"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-138")]
    public async Task A_check_that_was_running_at_the_refresh_does_not_report_its_old_result()
    {
        FakeEngine engine = Five();
        int calls = 0;
        engine.StatusResult = game => game.Value == "g3" && Interlocked.Increment(ref calls) == 1
            ? Reports.Of(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves, game: game.Value)
            : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value);
        FakeEngine.Gate held = engine.HoldCheck("g3");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        List<GameStateKind> seen = [];
        shell.Rows.StateApplied += (_, id) =>
        {
            if (id.Value == "g3")
            {
                seen.Add(Row(shell, "g3").State.Kind);
            }
        };

        shell.RefreshCommand.Execute(null);
        await shell.RefreshTask.WaitAsync(Timeout, Ct);
        held.Release();
        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal([GameStateKind.Never], seen);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-139")]
    public async Task The_first_backup_creates_the_backup_folder_and_every_other_game_is_checked_again()
    {
        FakeEngine engine = Five();
        engine.Presence = BackupRootPresence.FolderMissing;
        engine.StatusResult = game => engine.Presence == BackupRootPresence.FolderMissing
            ? Reports.Of(StatusVerdictKind.BackupFolderNotAvailable, game: game.Value)
            : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value);
        engine.DuringBackUp = (_, _) => engine.Presence = BackupRootPresence.Available;
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.True(Row(shell, "g2").CanBackUp);
        Assert.Equal([BandAction.ChooseBackupFolder, BandAction.BackUpGames], shell.Band.Buttons.Select(button => button.Action));
        Assert.Equal(5, shell.Band.BackUpCount);
        Assert.True(shell.BackUpGamesCommand.CanExecute(null));

        shell.Rows.SelectedRow = Row(shell, "g1");
        shell.BackUpCommand.Execute(null);
        for (int i = 0; i < 500 && engine.CheckCalls("g5") < 2; i++)
        {
            await Task.Delay(10, Ct);
        }

        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Never, row.State.Kind));
        Assert.All(shell.Rows.Rows, row => Assert.True(row.CanBackUp));
        Assert.Equal(2, engine.CheckCalls("g1"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-137")]
    public async Task While_the_backup_folder_is_missing_the_band_backs_up_every_game_with_saves_in_one_run()
    {
        FakeEngine engine = Five();
        engine.Presence = BackupRootPresence.FolderMissing;
        engine.StatusResult = game => engine.Presence == BackupRootPresence.FolderMissing
            ? Reports.Of(StatusVerdictKind.BackupFolderNotAvailable, game: game.Value)
            : Reports.Of(StatusVerdictKind.UpToDate, newest: new DateTime(2026, 12, 1), game: game.Value);
        engine.DuringBackUp = (_, _) => engine.Presence = BackupRootPresence.Available;
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();

        shell.BackUpGamesCommand.Execute(null);
        for (int i = 0; i < 500 && shell.Rows.Rows.Any(row => row.State.Kind != GameStateKind.Current); i++)
        {
            await Task.Delay(10, Ct);
            ui.RunPending();
        }

        Assert.All(shell.Rows.Rows, row => Assert.Equal(GameStateKind.Current, row.State.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task A_check_that_throws_marks_its_game_and_the_sweep_goes_on_with_the_others()
    {
        FakeEngine engine = Five();
        engine.StatusResult = game => game.Value == "g2"
            ? throw new InvalidOperationException("broken")
            : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value);
        (ShellViewModel shell, ManualDispatcher ui) = await LoadAsync(engine);
        await shell.SweepSettled.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(GameStateKind.Unknown, Row(shell, "g2").State.Kind);
        Assert.All(shell.Rows.Rows.Where(row => row.Id.Value != "g2"), row => Assert.Equal(GameStateKind.Never, row.State.Kind));
        Assert.Equal(Strings.Shell_OperationFaulted, shell.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-126")]
    public async Task While_the_backup_drive_is_offline_the_load_does_not_list_the_archives_of_any_game()
    {
        FakeEngine engine = Five();
        engine.Presence = BackupRootPresence.VolumeOffline;
        int listed = 0;
        engine.Listing = _ =>
        {
            Interlocked.Increment(ref listed);
            return new ArchiveListing(true, []);
        };
        using ShellViewModel shell = ShellRig.Create(engine, new ManualDispatcher(), TimeProvider.System, "C:/fake/games.json");

        // Nothing runs on the dispatcher, so the detail pane lists nothing either.
        await shell.LoadAsync(Ct);

        Assert.Equal(0, listed);
    }
}
