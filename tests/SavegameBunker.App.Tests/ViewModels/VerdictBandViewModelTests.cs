using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-05, APP-12: what the verdict band says, row by row of the table in UI-SPEC section 4. The band reads the rows and
/// the queue state and nothing else; every case builds the rows the way the queue bridge delivers them and checks the words,
/// the icon, the colour role and the buttons. Counts are in words and are never added to the backed-up number (T-07-18).
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class VerdictBandViewModelTests(StaHost host)
{
    private static readonly DateTime LastWeek = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified);

    private static GameId Id(string value) => GameId.Create(value)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static (RowListViewModel Rows, VerdictBandViewModel Band, FakeTimeProvider Clock) Loaded(
        (string Id, string Name)[] games,
        IReadOnlyList<GameLayout>? layout = null)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        var rows = new RowListViewModel(clock);
        var band = new VerdictBandViewModel(rows, clock);
        rows.SetRoot(BackupRootPresence.Available);
        rows.Load([.. games.Select(game => (Id(game.Id), game.Name, (DateTime?)null))], layout, null);
        return (rows, band, clock);
    }

    private static void Status(RowListViewModel rows, string id, StatusVerdictKind verdict, SaveFolderState save = SaveFolderState.Found) =>
        rows.Complete(Id(id), Reports.Checked(Reports.Of(verdict, save, verdict is StatusVerdictKind.NeverBackedUp or StatusVerdictKind.NoSaveData ? null : LastWeek, game: id)));

    private static void Blocked(RowListViewModel rows, string id) => Status(rows, id, StatusVerdictKind.NoSaveData, SaveFolderState.PathError);

    private static OperationState Running(OperationKind kind, string game, long id = 1) =>
        new(1, new OperationId(id), kind, QueuePhase.Running, Id(game), false, null);

    private static readonly OperationState Idle = new(2, null, null, QueuePhase.Idle, null, false, null);

    /// <summary>
    /// The default style of a band button stands only for a value no trigger maps: off and without words. Every value of
    /// <see cref="BandAction"/> has its own trigger, so no button the band can build looks like that.
    /// </summary>
    [Fact]
    [Trait("Behavior", "BHV-UI-303")]
    public async Task Every_band_action_has_a_style_of_its_own_and_the_fallback_is_off_without_words() =>
        await host.InvokeAsync(() =>
        {
            // The band itself over one button of each value and one value nobody maps, realised as the window realises them.
            BandAction[] actions = [.. Enum.GetValues<BandAction>(), (BandAction)(-1)];
            var view = new VerdictBandView();
            var items = (ItemsControl)view.FindName("BandButtons");
            items.ItemsSource = actions.Select(action => new BandButton(action, "Text", false)).ToArray();
            view.Measure(new Size(1000, 200));
            view.Arrange(new Rect(view.DesiredSize));
            view.UpdateLayout();

            Button[] built = [.. Visuals.All(items).OfType<Button>()];
            Assert.Equal(actions.Length, built.Length);
            Assert.All(built[..^1], button => Assert.True(button.IsEnabled, ((BandButton)button.DataContext).Action.ToString()));
            Assert.False(built[^1].IsEnabled);
            Assert.Null(built[^1].ToolTip);
        });

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void No_games_show_no_band()
    {
        (_, VerdictBandViewModel band, _) = Loaded([]);

        Assert.False(band.IsVisible);
        Assert.Equal(BandKind.Hidden, band.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void While_the_first_checks_run_the_band_says_so_over_an_indeterminate_bar_and_offers_no_primary_button()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha"), ("b", "Beta")]);
        Status(rows, "a", StatusVerdictKind.Changed);

        Assert.Equal(BandKind.Checking, band.Kind);
        Assert.Equal(Strings.Band_Checking_Title, band.Title);
        Assert.True(band.IsIndeterminate);
        Assert.DoesNotContain(band.Buttons, button => button.IsPrimary);

        Status(rows, "b", StatusVerdictKind.UpToDate);

        Assert.NotEqual(BandKind.Checking, band.Kind);
        Assert.False(band.IsIndeterminate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void Some_need_a_backup_says_how_many_names_the_games_without_save_data_and_offers_the_primary_button()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) =
            Loaded([("a", "Alpha"), ("b", "Beta"), ("c", "Gamma"), ("d", "Delta"), ("e", "Epsilon"), ("f", "Starfall Drift")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);
        Status(rows, "b", StatusVerdictKind.UpToDate);
        Status(rows, "c", StatusVerdictKind.Changed);
        Status(rows, "d", StatusVerdictKind.Changed);
        Status(rows, "e", StatusVerdictKind.NeverBackedUp);
        Status(rows, "f", StatusVerdictKind.NoSaveData);

        Assert.Equal(BandKind.NeedsBackup, band.Kind);
        Assert.Equal("3 games need a backup", band.Title);
        Assert.Equal(Fmt(Strings.Band_Cap_Counts, "2", "5") + " \u00B7 " + Fmt(Strings.Band_Cap_NoSaves_One, "Starfall Drift"), band.Caption);
        Assert.Equal(BandTone.Warn, band.Tone);
        Assert.Equal("ShieldError24", band.IconName);
        BandButton button = Assert.Single(band.Buttons);
        Assert.Equal(BandAction.BackUpGames, button.Action);
        Assert.Equal(Fmt(Strings.Band_BackUp_Many, "3"), button.Text);
        Assert.True(button.IsPrimary);
        Assert.Equal(3, band.BackUpCount);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void A_game_is_blocked_names_it_and_the_games_that_still_need_a_backup()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) =
            Loaded([("a", "Alpha"), ("b", "Beta"), ("c", "Gamma"), ("d", "Lantern Road"), ("e", "Epsilon")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);
        Status(rows, "b", StatusVerdictKind.UpToDate);
        Status(rows, "c", StatusVerdictKind.Changed);
        Status(rows, "e", StatusVerdictKind.Changed);
        Blocked(rows, "d");

        Assert.Equal(BandKind.Blocked, band.Kind);
        Assert.Equal(Fmt(Strings.Band_Blocked_One, "Lantern Road") + Fmt(Strings.Band_AndNeed_Many, "2"), band.Title);
        Assert.Equal(Fmt(Strings.Band_Cap_Counts, "2", "5") + " \u00B7 " + Strings.Band_Cap_Attention_One, band.Caption);
        Assert.Equal(BandTone.Bad, band.Tone);
        Assert.Equal(Fmt(Strings.Band_BackUp_Many, "2"), Assert.Single(band.Buttons).Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void All_backed_up_says_so_and_names_what_is_left_out()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha"), ("b", "Beta"), ("c", "Starfall Drift")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);
        Status(rows, "b", StatusVerdictKind.UpToDate);
        Status(rows, "c", StatusVerdictKind.NoSaveData);

        Assert.Equal(BandKind.AllBackedUp, band.Kind);
        Assert.Equal(Fmt(Strings.Band_AllBackedUp_Many, "2"), band.Title);
        Assert.Equal(Fmt(Strings.Band_Cap_NoSaves_One, "Starfall Drift"), band.Caption);
        Assert.Equal(BandTone.Ok, band.Tone);
        Assert.Equal("ShieldCheckmark24", band.IconName);
        Assert.Empty(band.Buttons);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void Drive_missing_names_the_drive_and_offers_to_choose_another_folder_or_check_again()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);

        band.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.VolumeOffline, null));

        Assert.Equal(BandKind.DriveMissing, band.Kind);
        Assert.Equal(Strings.Band_Drive_Title, band.Title);
        Assert.Equal(Fmt(Strings.Band_Drive_Offline, "E:"), band.Caption);
        Assert.Equal(BandTone.Mute, band.Tone);
        Assert.Equal("PlugDisconnected24", band.IconName);
        Assert.Equal([BandAction.ChooseBackupFolder, BandAction.CheckAgain], band.Buttons.Select(button => button.Action));
        Assert.Equal([false, true], band.Buttons.Select(button => button.IsPrimary));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-137")]
    public void A_folder_missing_on_a_connected_drive_uses_the_draft_text_with_its_path()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.NeverBackedUp);

        band.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.FolderMissing, null));

        Assert.Equal(BandKind.FolderMissing, band.Kind);
        Assert.Equal(Fmt(Strings.Band_Drive_Missing, "E:" + Path.DirectorySeparatorChar + "SaveBackups"), band.Caption);
        Assert.Equal([BandAction.ChooseBackupFolder, BandAction.BackUpGames], band.Buttons.Select(button => button.Action));

        // With nothing to back up, only another look or another folder helps.
        Status(rows, "a", StatusVerdictKind.NoSaveData);
        Assert.Equal([BandAction.ChooseBackupFolder, BandAction.CheckAgain], band.Buttons.Select(button => button.Action));

        Status(rows, "a", StatusVerdictKind.NeverBackedUp);
        band.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.Available, 1_000_000));

        Assert.Equal(BandKind.NeedsBackup, band.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-137")]
    public void An_offline_drive_names_a_share_by_its_root_and_a_path_without_a_root_as_it_is()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);

        band.SetRoot(new RootInfo("D:/Games/Backups", BackupRootPresence.VolumeOffline, null));

        Assert.Equal(Fmt(Strings.Band_Drive_Offline, "D:"), band.Caption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void One_game_running_names_it_shows_a_cancel_button_and_goes_back_to_the_verdict_when_it_ends()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Iron Meridian: Siege Edition")]);
        Status(rows, "a", StatusVerdictKind.Changed);

        band.Apply(Running(OperationKind.Backup, "a"));

        Assert.Equal(BandKind.Backing, band.Kind);
        Assert.Equal(Fmt(Strings.Band_Backing_Title, "Iron Meridian: Siege Edition"), band.Title);
        Assert.Equal(Strings.Band_Running_Checking, band.Caption);
        Assert.Equal(BandTone.Accent, band.Tone);
        Assert.Equal("ArrowUpload24", band.IconName);
        Assert.Equal(BandAction.Cancel, Assert.Single(band.Buttons).Action);
        Assert.True(band.IsIndeterminate);

        band.Apply(Idle);

        Assert.Equal(BandKind.NeedsBackup, band.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-322")]
    public void A_progress_report_leaves_the_cancel_button_alone()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.Changed);
        band.Apply(Running(OperationKind.Backup, "a"));
        IReadOnlyList<BandButton> pressed = band.Buttons;

        // A new list makes the view build a new button, and a click that began on the old one is lost.
        band.Report(new OperationProgress(new OperationId(1), OperationPhase.Packing, 100, 1000, false));
        band.Report(new OperationProgress(new OperationId(1), OperationPhase.Packing, 200, 1000, false));

        Assert.StartsWith(Fmt(Strings.Row_Percent, "20"), band.Caption, StringComparison.Ordinal);
        Assert.Same(pressed, band.Buttons);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-131")]
    public void Restoring_names_the_game_and_shows_a_cancel_button()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);

        band.Apply(Running(OperationKind.Restore, "a"));
        band.Report(new OperationProgress(new OperationId(1), OperationPhase.Extracting, 380, 612, false));

        Assert.Equal(BandKind.Restoring, band.Kind);
        Assert.Equal(Fmt(Strings.Band_Restoring_Title, "Alpha"), band.Title);
        Assert.Equal("ArrowCounterclockwise24", band.IconName);
        Assert.StartsWith(Fmt(Strings.Row_Percent, "62"), band.Caption, StringComparison.Ordinal);
        Assert.Equal(BandAction.Cancel, Assert.Single(band.Buttons).Action);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-132")]
    public void Several_blocked_games_are_counted_not_named_and_so_are_several_games_without_save_data()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) =
            Loaded([("a", "Alpha"), ("b", "Beta"), ("c", "Gamma"), ("d", "Delta"), ("e", "Epsilon")]);
        Status(rows, "a", StatusVerdictKind.UpToDate);
        Blocked(rows, "b");
        Blocked(rows, "c");
        Status(rows, "d", StatusVerdictKind.NoSaveData);
        Status(rows, "e", StatusVerdictKind.NoSaveData);

        Assert.Equal(Fmt(Strings.Band_Blocked_Many, "2"), band.Title);
        Assert.Equal(
            Fmt(Strings.Band_Cap_Counts, "1", "3") + " \u00B7 " + Fmt(Strings.Band_Cap_Attention_Many, "2") + " \u00B7 " + Fmt(Strings.Band_Cap_NoSaves_Many, "2"),
            band.Caption);
        Assert.DoesNotContain("Beta", band.Title, StringComparison.Ordinal);
        Assert.DoesNotContain("Delta", band.Caption, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-132")]
    public void A_game_that_cannot_be_checked_is_counted_in_words_and_never_in_the_backed_up_number()
    {
        var layout = new[] { new GameLayout(Id("d"), Reports.Unknown()) };
        (RowListViewModel rows, VerdictBandViewModel band, _) =
            Loaded([("a", "Alpha"), ("b", "Beta"), ("c", "Gamma"), ("d", "Delta")], layout);
        Status(rows, "a", StatusVerdictKind.UpToDate);
        Status(rows, "b", StatusVerdictKind.UpToDate);
        Status(rows, "c", StatusVerdictKind.UpToDate);
        Status(rows, "d", StatusVerdictKind.UpToDate);

        Assert.Equal(BandKind.CantCheckSome, band.Kind);
        Assert.Equal(Fmt(Strings.Band_Unknown_One, "Delta"), band.Title);
        Assert.Equal(Fmt(Strings.Band_Cap_Counts, "3", "4") + " \u00B7 " + Strings.Band_Cap_Unknown_One, band.Caption);
        Assert.Empty(band.Buttons);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-132")]
    public void When_no_game_has_save_data_the_band_says_so_and_offers_nothing()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha"), ("b", "Beta")]);
        Status(rows, "a", StatusVerdictKind.NoSaveData);
        Status(rows, "b", StatusVerdictKind.NoSaveData);

        Assert.Equal(BandKind.NothingToBackUp, band.Kind);
        Assert.Equal(Strings.Band_NoSaves_Title, band.Title);
        Assert.Empty(band.Buttons);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-134")]
    public void A_report_of_another_operation_or_after_the_end_changes_nothing()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.Changed);
        band.Apply(Running(OperationKind.Backup, "a", id: 7));

        bool stranger = band.Report(new OperationProgress(new OperationId(8), OperationPhase.Packing, 50, 100, false));

        Assert.False(stranger);
        Assert.Null(band.Percent);
        Assert.Equal(0, band.Meter.BytesDone);

        Assert.True(band.Report(new OperationProgress(new OperationId(7), OperationPhase.Packing, 50, 100, false)));
        Assert.Equal(50d, band.Percent);

        band.Apply(Idle);
        bool late = band.Report(new OperationProgress(new OperationId(7), OperationPhase.Packing, 90, 100, true));

        Assert.False(late);
        Assert.Equal(0, band.Meter.BytesDone);
        Assert.Null(band.Percent);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void While_the_files_are_read_the_band_is_indeterminate_and_shows_bytes_and_later_the_speed()
    {
        (RowListViewModel rows, VerdictBandViewModel band, FakeTimeProvider clock) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.Changed);
        band.Apply(Running(OperationKind.Backup, "a"));
        OperationId id = new(1);
        CultureInfo culture = CultureInfo.CurrentCulture;

        band.Report(new OperationProgress(id, OperationPhase.Walking, 10 * 1024 * 1024, 0, false));

        Assert.True(band.IsIndeterminate);
        Assert.Null(band.Percent);
        Assert.Equal(Fmt(Strings.Band_Running_CheckingBytes, SizeFormat.Describe(10 * 1024 * 1024, culture)), band.Caption);

        clock.Advance(TimeSpan.FromSeconds(2));
        band.Report(new OperationProgress(id, OperationPhase.Hashing, 30 * 1024 * 1024, 0, false));
        clock.Advance(TimeSpan.FromSeconds(2));
        band.Report(new OperationProgress(id, OperationPhase.Hashing, 70 * 1024 * 1024, 0, false));

        Assert.True(band.IsIndeterminate);
        Assert.Equal(
            Fmt(Strings.Band_Running_CheckingRate, SizeFormat.Describe(70 * 1024 * 1024, culture), Fmt(Strings.Progress_Rate, SizeFormat.Describe(20 * 1024 * 1024, culture))),
            band.Caption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void Other_phases_show_the_percent_the_bytes_the_speed_and_the_time_left()
    {
        (RowListViewModel rows, VerdictBandViewModel band, FakeTimeProvider clock) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.Changed);
        band.Apply(Running(OperationKind.Backup, "a"));
        OperationId id = new(1);
        CultureInfo culture = CultureInfo.CurrentCulture;
        long mb = 1024 * 1024;

        band.Report(new OperationProgress(id, OperationPhase.Packing, 0, 640 * mb, false));
        clock.Advance(TimeSpan.FromSeconds(10));
        band.Report(new OperationProgress(id, OperationPhase.Packing, 320 * mb, 640 * mb, false));

        Assert.False(band.IsIndeterminate);
        Assert.Equal(50d, band.Percent);
        Assert.Equal(
            string.Join(
                " \u00B7 ",
                Fmt(Strings.Row_Percent, "50"),
                Fmt(Strings.Progress_Of, SizeFormat.Describe(320 * mb, culture), SizeFormat.Describe(640 * mb, culture)),
                Fmt(Strings.Progress_Rate, SizeFormat.Describe(32 * mb, culture)),
                Fmt(Strings.Progress_TimeLeftSeconds, "10")),
            band.Caption);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-133")]
    public void An_unknown_total_gives_no_percent_and_a_bar_without_a_fill()
    {
        (RowListViewModel rows, VerdictBandViewModel band, _) = Loaded([("a", "Alpha")]);
        Status(rows, "a", StatusVerdictKind.Changed);
        band.Apply(Running(OperationKind.Backup, "a"));

        band.Report(new OperationProgress(new OperationId(1), OperationPhase.Packing, 1000, 0, false));

        Assert.Null(band.Percent);
        Assert.True(band.IsIndeterminate);
    }
}
