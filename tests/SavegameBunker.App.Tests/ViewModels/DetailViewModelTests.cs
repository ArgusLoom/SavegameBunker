using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-03, APP-12: the detail pane is plain values read from the selected row and its archive list. It lists archives off
/// the UI thread and drops a list that arrives after the selection moved on (T-07-17). The cases use the shell over
/// <see cref="FakeEngine"/> so the sweep, the selection and the pane work together as in the window.
/// </summary>
public sealed class DetailViewModelTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTime Now => TimeProvider.System.GetLocalNow().DateTime;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static async Task<(ShellViewModel Shell, ManualDispatcher Ui)> LoadedAsync(FakeEngine engine, bool settle = true)
    {
        var ui = new ManualDispatcher();
        var shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json");
        await shell.LoadAsync(Ct);
        ui.RunPending();
        if (settle)
        {
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            ui.RunPending();
        }

        return (shell, ui);
    }

    private static async Task SelectAsync(ShellViewModel shell, ManualDispatcher ui, string id)
    {
        shell.Rows.SelectedRow = shell.Rows.Rows.Single(row => row.Id.Value == id);
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task The_detail_of_one_game_shows_its_name_status_folder_facts_and_its_backups_newest_first()
    {
        DateTime changed = Now.AddDays(-14);
        DateTime newer = Now.AddDays(-3);
        DateTime older = Now.AddDays(-20);
        var engine = new FakeEngine(("g1", "Iron Meridian"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: newer, bytes: 5 * 1024 * 1024, files: 1234, game: game.Value) with
            {
                Save = Reports.Of(StatusVerdictKind.Changed, newest: changed, bytes: 5 * 1024 * 1024, files: 1234).Save,
            },
            Listing = game => new ArchiveListing(
                true,
                [Reports.Archive(game.Value, newer, 3 * 1024 * 1024), Reports.Archive(game.Value, older, 2 * 1024 * 1024)]),
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        DetailViewModel detail = shell.Detail;
        CultureInfo culture = CultureInfo.CurrentCulture;
        Assert.Equal(DetailMode.Single, detail.Mode);
        Assert.Equal("Iron Meridian", detail.Title);
        Assert.Equal("IM", detail.Monogram);
        Assert.StartsWith("Changed since last backup", detail.StatusLine, StringComparison.Ordinal);
        Assert.Equal(GameStateTone.Warn, detail.StatusTone);
        Assert.Equal("C:/fake/saves/g1", detail.SaveFolder);
        Assert.False(detail.FactsLoading);
        Assert.Equal(SizeFormat.Describe(5 * 1024 * 1024, culture), detail.SizeText);
        Assert.Equal(Fmt(Strings.Detail_Files_Many, SizeFormat.Count(1234, culture)), detail.FileCountText);
        Assert.Equal(RelativeTimeFormat.Describe(changed, Now, culture), detail.LastChangedText);
        Assert.Null(detail.Note);
        Assert.True(detail.CanBackUp);
        Assert.True(detail.CanRestore);

        Assert.Equal(2, detail.Backups.Count);
        Assert.Equal(RelativeTimeFormat.Describe(newer, Now, culture), detail.Backups[0].AgeText);
        Assert.Equal(RelativeTimeFormat.Absolute(newer, culture), detail.Backups[0].DateText);
        Assert.Equal(SizeFormat.Describe(3 * 1024 * 1024, culture), detail.Backups[0].SizeText);
        Assert.Equal(RelativeTimeFormat.Describe(older, Now, culture), detail.Backups[1].AgeText);
        Assert.Null(detail.NoBackupsText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task While_the_save_data_is_being_read_the_facts_say_Checking_and_not_a_stale_or_zero_value()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"));
        FakeEngine.Gate held = engine.HoldCheck("g1");
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine, settle: false);
        await held.Entered.Task.WaitAsync(Timeout, Ct);

        await SelectAsync(shell, ui, "g1");

        Assert.True(shell.Detail.FactsLoading);
        Assert.Equal(Strings.State_Checking, shell.Detail.SizeText);
        Assert.Equal(Strings.State_Checking, shell.Detail.FileCountText);
        Assert.Equal(Strings.State_Checking, shell.Detail.LastChangedText);
        Assert.Equal(Strings.State_Checking, shell.Detail.StatusLine);

        held.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.False(shell.Detail.FactsLoading);
        Assert.NotEqual(Strings.State_Checking, shell.Detail.SizeText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task A_game_with_save_data_and_no_backup_says_the_first_one_is_made_when_you_back_it_up()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"));
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Empty(shell.Detail.Backups);
        Assert.Equal(Fmt(Strings.Detail_NoBackups_Save, "Iron Meridian"), shell.Detail.NoBackupsText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task A_game_blocked_by_an_overlap_says_the_first_backup_can_run_once_the_folders_no_longer_overlap()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian")) { Layout = [new GameLayout(GameId.Create("g1")!, Reports.Overlap())] };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Equal(GameStateKind.Attention, shell.Rows.Rows.Single().State.Kind);
        Assert.Equal(Strings.Detail_NoBackups_Blocked, shell.Detail.NoBackupsText);
        Assert.False(shell.Detail.CanBackUp);
        Assert.Equal(Strings.Reason_Blocked, shell.Detail.BackUpDisabledReason);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task A_game_without_save_data_says_the_first_backup_can_be_made_once_it_has_some()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves, game: game.Value),
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Equal(Fmt(Strings.Detail_NoBackups_NoSaves, "Iron Meridian"), shell.Detail.NoBackupsText);
        Assert.Equal(Strings.Detail_NoValue, shell.Detail.SizeText);
        Assert.Equal(Strings.Detail_NoValue, shell.Detail.FileCountText);
        Assert.Equal(Strings.Detail_NoValue, shell.Detail.LastChangedText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task While_the_backup_drive_is_disconnected_the_box_says_to_connect_it_to_see_the_backups()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian")) { Presence = BackupRootPresence.VolumeOffline };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Equal(Strings.Detail_NoBackups_Drive, shell.Detail.NoBackupsText);
        Assert.Equal(Strings.Reason_DriveOffline, shell.Detail.BackUpDisabledReason);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task An_unreadable_archive_folder_shows_no_sentence_that_would_claim_there_are_no_backups()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian")) { Listing = _ => new ArchiveListing(false, []) };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Null(shell.Detail.NoBackupsText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task Unreadable_paths_are_named_five_at_most_and_then_counted()
    {
        string[] paths = ["a.sav", "b.sav", "c.sav", "d.sav", "e.sav", "f.sav", "g.sav"];
        var engine = new FakeEngine(("g1", "Iron Meridian"))
        {
            StatusResult = game =>
            {
                StatusReport report = Reports.Of(StatusVerdictKind.NotFullyChecked, newest: Now.AddDays(-2), game: game.Value);
                return report with
                {
                    Save = report.Save with { Unreadable = [.. paths.Select(path => new UnreadablePath(path, UnreadableReason.AccessDenied))] },
                };
            },
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.NotNull(shell.Detail.Note);
        Assert.Contains("a.sav, b.sav, c.sav, d.sav, e.sav, and 2 more", shell.Detail.Note, StringComparison.Ordinal);
        Assert.DoesNotContain("f.sav", shell.Detail.Note, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-129")]
    public async Task Several_games_show_the_multi_view_with_each_games_state_and_size_and_the_total_to_back_up()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Lantern Road"), ("g3", "Starfall Drift"))
        {
            StatusResult = game => game.Value switch
            {
                "g1" => Reports.Of(StatusVerdictKind.Changed, newest: Now.AddDays(-2), bytes: 2 * 1024 * 1024, game: "g1"),
                "g2" => Reports.Of(StatusVerdictKind.NeverBackedUp, bytes: 3 * 1024 * 1024, game: "g2"),
                _ => Reports.Of(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves, game: "g3"),
            },
        };
        (ShellViewModel shell, _) = await LoadedAsync(engine);

        shell.Rows.SetSelection([GameId.Create("g1")!, GameId.Create("g2")!, GameId.Create("g3")!], GameId.Create("g1")!);

        DetailViewModel detail = shell.Detail;
        CultureInfo culture = CultureInfo.CurrentCulture;
        Assert.Equal(DetailMode.Multi, detail.Mode);
        Assert.Equal(Fmt(Strings.Detail_Multi_Title, "3"), detail.MultiTitle);
        Assert.Equal(["Iron Meridian", "Lantern Road", "Starfall Drift"], detail.MultiItems.Select(item => item.Name));
        Assert.Equal(SizeFormat.Describe(2 * 1024 * 1024, culture), detail.MultiItems[0].SizeText);
        Assert.Equal(Strings.State_Changed_List, detail.MultiItems[0].StateText);
        Assert.Equal(Strings.Row_NeverBackedUp, detail.MultiItems[1].StateText);
        Assert.Equal(Strings.Detail_NoValue, detail.MultiItems[2].SizeText);

        // Back up takes the games that can be backed up, whatever their state: 2 MB + 3 MB. Two games have no backup yet.
        Assert.Equal(
            Fmt(Strings.Detail_Multi_CaptionMany, SizeFormat.Describe(5 * 1024 * 1024, culture), "2"),
            detail.MultiCaption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-129")]
    public async Task With_one_game_that_has_no_backup_the_caption_names_it()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Lantern Road"))
        {
            StatusResult = game => game.Value == "g1"
                ? Reports.Of(StatusVerdictKind.Changed, newest: Now.AddDays(-2), bytes: 1024 * 1024, game: "g1")
                : Reports.Of(StatusVerdictKind.NeverBackedUp, bytes: 1024 * 1024, game: "g2"),
        };
        (ShellViewModel shell, _) = await LoadedAsync(engine);

        shell.Rows.SetSelection([GameId.Create("g1")!, GameId.Create("g2")!], GameId.Create("g1")!);

        Assert.Equal(
            Fmt(Strings.Detail_Multi_CaptionOne, SizeFormat.Describe(2 * 1024 * 1024, CultureInfo.CurrentCulture), "Lantern Road"),
            shell.Detail.MultiCaption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-128")]
    public async Task With_no_selection_the_pane_says_to_select_a_game_and_a_search_that_hides_the_selection_does_too()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Lantern Road"));
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);
        shell.Rows.SelectedRow = null;

        Assert.Equal(DetailMode.Empty, shell.Detail.Mode);
        Assert.Equal(Strings.Detail_Empty, shell.Detail.EmptyText);

        await SelectAsync(shell, ui, "g1");
        Assert.Equal(DetailMode.Single, shell.Detail.Mode);

        shell.Rows.SearchText = "lantern";

        Assert.Equal(DetailMode.Empty, shell.Detail.Mode);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-130")]
    public async Task A_list_of_archives_that_arrives_after_the_selection_moved_on_is_dropped()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Lantern Road"))
        {
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Now.AddDays(-1), game.Value == "g1" ? 111 : 222)]),
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);
        await SelectAsync(shell, ui, "g2");
        FakeEngine.Gate held = engine.HoldListing();

        shell.Rows.SelectedRow = shell.Rows.Rows.Single(row => row.Id.Value == "g1");
        Task first = shell.Detail.ListingTask;

        // The selection returned while the list is still being read: it is not read on the calling thread.
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        Assert.False(first.IsCompleted);

        await SelectAsync(shell, ui, "g2");
        Assert.Equal(222, shell.Detail.Backups.Single().Archive.SizeBytes);

        held.Release();
        await first.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal("Lantern Road", shell.Detail.Title);
        Assert.Equal(222, shell.Detail.Backups.Single().Archive.SizeBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-318")]
    public async Task A_backup_dated_in_the_future_says_why_it_is_last()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"))
        {
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Now.AddHours(-1)), Reports.Archive(game.Value, Now.AddYears(5))]),
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);

        await SelectAsync(shell, ui, "g1");

        Assert.Equal([null, Strings.Detail_Backup_AheadNote], shell.Detail.Backups.Select(entry => entry.Note));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-314")]
    public async Task A_long_list_of_backups_is_shown_a_page_at_a_time_and_keeps_its_length_when_it_is_read_again()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Lantern Road"))
        {
            Listing = game => new ArchiveListing(true, [.. Enumerable.Range(0, game.Value == "g1" ? 120 : 50).Select(i => Reports.Archive(game.Value, Now.AddHours(-i)))]),
        };
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);
        await SelectAsync(shell, ui, "g1");
        DetailViewModel detail = shell.Detail;

        Assert.Equal(120, detail.Backups.Count);
        Assert.Equal(detail.Backups.Take(50), detail.ShownBackups);
        Assert.Equal(Fmt(Strings.Detail_Backups_ShowOlder, "70"), detail.ShowOlderText);

        detail.ShowOlderCommand.Execute(null);
        detail.Relist(GameId.Create("g1")!);
        await detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.Equal(detail.Backups.Take(100), detail.ShownBackups);

        detail.ShowOlderCommand.Execute(null);
        Assert.Equal(detail.Backups, detail.ShownBackups);
        Assert.Null(detail.ShowOlderText);

        await SelectAsync(shell, ui, "g2");
        Assert.Equal(50, detail.ShownBackups.Count);
        Assert.Null(detail.ShowOlderText);
        await SelectAsync(shell, ui, "g1");
        Assert.Equal(50, detail.ShownBackups.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-130")]
    public async Task A_backup_brings_its_archive_into_the_pane_without_a_refresh()
    {
        var engine = new FakeEngine(("g1", "Iron Meridian"));
        engine.Listing = game => engine.BackUpCalls == 0
            ? new ArchiveListing(true, [])
            : new ArchiveListing(true, [Reports.Archive(game.Value, Now, 1024)]);
        (ShellViewModel shell, ManualDispatcher ui) = await LoadedAsync(engine);
        await SelectAsync(shell, ui, "g1");

        Assert.Empty(shell.Detail.Backups);

        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Single(shell.Detail.Backups);
        Assert.Null(shell.Detail.NoBackupsText);
        Assert.Equal(GameStateKind.Current, shell.Rows.Rows.Single().State.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-327")]
    public async Task The_result_of_another_game_and_a_new_age_leave_the_buttons_of_the_pane_alone()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        DateTime taken = clock.GetLocalNow().DateTime.AddMinutes(-2);
        var engine = new FakeEngine(("g1", "Iron Meridian"), ("g2", "Beta Run"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: taken, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, taken)]),
        };
        var ui = new ManualDispatcher();
        using ShellViewModel shell = ShellRig.Create(engine, ui, clock, "C:/fake/games.json");
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await SelectAsync(shell, ui, "g1");
        shell.Rows.SetLeftovers(GameId.Create("g1")!, [new LeftoverNotice("C:/fake/saves/g1.old", FromThisRestore: false)]);
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        IReadOnlyList<DetailNotice> notices = shell.Detail.Notices;
        BackupEntry entry = Assert.Single(shell.Detail.ShownBackups);
        string age = entry.AgeText;
        int rebuilt = 0;
        shell.Detail.ShownBackups.CollectionChanged += (_, _) => rebuilt++;

        shell.Rows.Complete(GameId.Create("g2")!, StatusChecked.Of(Reports.Of(StatusVerdictKind.Changed, newest: taken, game: "g2")));
        clock.Advance(TimeSpan.FromMinutes(5));
        ui.RunPending();

        Assert.Same(notices, shell.Detail.Notices);
        Assert.Equal(0, rebuilt);
        Assert.Same(entry, shell.Detail.ShownBackups[0]);
        Assert.NotEqual(age, entry.AgeText);
    }
}
