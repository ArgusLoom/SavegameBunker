using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-02, APP-12: the list is grouped, ordered, filtered and selected in the view model, over one collection
/// that is changed in place. Every case runs without a window: statuses arrive as the queue bridge delivers them
/// (<see cref="RowListViewModel.Complete"/>) and the clock is the system's, because no text of a time is asserted.
/// </summary>
public sealed class RowListViewModelTests
{
    private static readonly DateTime LastWeek = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified);

    private static GameId Id(string value) => GameId.Create(value)!;

    private static (GameId Id, string Name, DateTime? NewestBackupAt)[] Games(params (string Id, string Name)[] games) =>
        [.. games.Select(game => (Id(game.Id), game.Name, (DateTime?)null))];

    private static RowListViewModel Loaded(
        (string Id, string Name)[] games,
        IReadOnlyList<GameLayout>? layout = null,
        GameId? saved = null,
        BackupRootPresence root = BackupRootPresence.Available)
    {
        var list = new RowListViewModel(TimeProvider.System);
        list.SetRoot(root);
        list.Load(Games(games), layout, saved);
        return list;
    }

    private static void Status(RowListViewModel list, string id, StatusVerdictKind verdict, SaveFolderState save = SaveFolderState.Found) =>
        list.Complete(Id(id), Reports.Checked(Reports.Of(verdict, save, verdict is StatusVerdictKind.NeverBackedUp or StatusVerdictKind.NoSaveData ? null : LastWeek, game: id)));

    private static void Blocked(RowListViewModel list, string id) =>
        Status(list, id, StatusVerdictKind.NoSaveData, SaveFolderState.PathError);

    // A repeatable permutation per round, so a failure can be run again.
    private static (string Id, string Name)[] Shuffled((string Id, string Name)[] games, int round) =>
        [.. games.Select((game, index) => (game, key: unchecked((uint)((index + 1) * 2654435761u) ^ (uint)(round * 40503u)))).OrderBy(item => item.key).Select(item => item.game)];

    private static string[] Order(RowListViewModel list) => [.. list.Rows.Select(row => row.Id.Value)];

    [Fact]
    [Trait("Behavior", "BHV-UI-141")]
    public void The_rows_of_a_folded_group_say_so_and_stay_in_the_collection()
    {
        RowListViewModel list = Loaded([("a", "Alpha"), ("b", "Beta")]);
        Status(list, "a", StatusVerdictKind.UpToDate);
        Status(list, "b", StatusVerdictKind.NeverBackedUp);

        list.SetCollapsed(GameGroup.BackedUp, collapsed: true);

        Assert.True(list.Find(Id("a"))!.IsCollapsed);
        Assert.False(list.Find(Id("b"))!.IsCollapsed);
        Assert.Equal(2, list.Rows.Count);

        // A row that changes group takes the fold of its new group.
        Status(list, "b", StatusVerdictKind.UpToDate);
        Assert.True(list.Find(Id("b"))!.IsCollapsed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-120")]
    public void Groups_come_in_the_order_of_section_1_with_their_counts_and_a_group_without_games_is_absent()
    {
        (string, string)[] games =
        [
            ("current", "Current Game"),
            ("nosaves", "No Saves Game"),
            ("cant", "Can't Check Game"),
            ("changed", "Changed Game"),
            ("blocked", "Blocked Game"),
        ];
        var layout = new[] { new GameLayout(Id("cant"), Reports.Unknown()) };
        RowListViewModel list = Loaded(games, layout);

        Status(list, "current", StatusVerdictKind.UpToDate);
        Status(list, "nosaves", StatusVerdictKind.NoSaveData);
        Status(list, "cant", StatusVerdictKind.UpToDate);
        Status(list, "changed", StatusVerdictKind.Changed);
        Blocked(list, "blocked");

        Assert.Equal(["blocked", "changed", "cant", "current", "nosaves"], Order(list));
        Assert.Equal(
            [GameGroup.NeedsYou, GameGroup.CantCheck, GameGroup.BackedUp, GameGroup.NoSaveData],
            list.Groups.Select(group => group.Group));
        Assert.Equal([2, 1, 1, 1], list.Groups.Select(group => group.Count));
        Assert.Equal(
            [Strings.Group_NeedsYou, Strings.Group_CantCheck, Strings.Group_BackedUp, Strings.Group_NoSaveData],
            list.Groups.Select(group => group.Name));

        // The last backed-up game goes: its group disappears, the others keep their order.
        Status(list, "current", StatusVerdictKind.Changed);
        Assert.Equal([GameGroup.NeedsYou, GameGroup.CantCheck, GameGroup.NoSaveData], list.Groups.Select(group => group.Group));
        Assert.Equal(3, list.Groups[0].Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-120")]
    public void Inside_Needs_you_the_order_is_blocked_incomplete_changed_never_and_then_A_to_Z()
    {
        (string, string)[] games =
        [
            ("never-a", "Aardvark Never"),
            ("changed-z", "Zebra Changed"),
            ("changed-b", "Bison Changed"),
            ("partial", "Cat Partial"),
            ("blocked", "Dog Blocked"),
            ("notfull", "Eel Not Full"),
        ];
        RowListViewModel list = Loaded(games);

        Status(list, "never-a", StatusVerdictKind.NeverBackedUp);
        Status(list, "changed-z", StatusVerdictKind.Changed);
        Status(list, "changed-b", StatusVerdictKind.Changed);
        Status(list, "partial", StatusVerdictKind.LastBackupPartial);
        Blocked(list, "blocked");
        Status(list, "notfull", StatusVerdictKind.NotFullyChecked);

        // "Not fully checked" sorts with "changed" (section 3 as amended), so Bison, Eel and Zebra are one A to Z block.
        Assert.Equal(["blocked", "partial", "changed-b", "notfull", "changed-z", "never-a"], Order(list));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-125")]
    public void The_order_never_depends_on_the_order_the_sweep_results_arrive_in_and_ties_go_by_id()
    {
        (string, string)[] games =
        [
            ("g-banana", "Banana"),
            ("g-apple", "apple"),
            ("g-cherry", "Cherry"),
            ("g-twin-2", "Twin"),
            ("g-twin-1", "Twin"),
            ("g-date", "date"),
        ];
        string[] expected = ["g-apple", "g-banana", "g-cherry", "g-date", "g-twin-1", "g-twin-2"];

        for (int round = 0; round < 25; round++)
        {
            RowListViewModel list = Loaded(games);
            foreach ((string id, _) in Shuffled(games, round))
            {
                Status(list, id, StatusVerdictKind.NeverBackedUp);
            }

            Assert.Equal(expected, Order(list));
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-121")]
    public void The_search_box_says_game_for_one_game_and_games_for_any_other_count()
    {
        Assert.Equal("Search 0 games", Loaded([]).SearchPlaceholder);
        Assert.Equal("Search 1 game", Loaded([("a", "Alpha")]).SearchPlaceholder);
        Assert.Equal("Search 2 games", Loaded([("a", "Alpha"), ("b", "Beta")]).SearchPlaceholder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-121")]
    public void Search_matches_a_part_of_the_name_without_regard_to_case_across_groups_at_once_and_clearing_restores_everything()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road"), ("four", "Meridian Two")]);
        Status(list, "one", StatusVerdictKind.UpToDate);
        Status(list, "two", StatusVerdictKind.NeverBackedUp);
        Status(list, "three", StatusVerdictKind.UpToDate);
        Status(list, "four", StatusVerdictKind.Changed);
        list.SetCollapsed(GameGroup.BackedUp, collapsed: true);
        string[] before = Order(list);

        list.SearchText = "MERIDIAN";

        Assert.Equal(["four", "one"], Order(list));
        Assert.Equal([GameGroup.NeedsYou, GameGroup.BackedUp], list.Groups.Select(group => group.Group));
        Assert.Equal([1, 1], list.Groups.Select(group => group.Count));
        Assert.False(list.HasNoMatch);

        list.SearchText = string.Empty;

        Assert.Equal(before, Order(list));
        Assert.Equal(4, list.Groups.Sum(group => group.Count));
        Assert.True(list.Groups.Single(group => group.Group == GameGroup.BackedUp).IsCollapsed);
        Assert.False(list.Groups.Single(group => group.Group == GameGroup.NeedsYou).IsCollapsed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-121")]
    public void A_search_without_a_match_gives_no_rows_no_groups_and_the_no_match_state_but_an_empty_catalog_does_not()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian")]);

        list.SearchText = "zzz";

        Assert.Empty(list.Rows);
        Assert.Empty(list.Groups);
        Assert.True(list.HasNoMatch);

        RowListViewModel empty = Loaded([]);
        empty.SearchText = "zzz";

        Assert.Empty(empty.Rows);
        Assert.Empty(empty.Groups);
        Assert.False(empty.HasNoMatch);
        Assert.Null(empty.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-121")]
    public void A_search_that_hides_the_selected_game_leaves_nothing_selected_and_clearing_it_does_not_select_another()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift")]);
        list.SelectedRow = list.Rows.Single(row => row.Id.Value == "one");

        list.SearchText = "starfall";

        Assert.Null(list.SelectedGameId);
        Assert.Null(list.SelectedRow);

        list.SearchText = string.Empty;

        Assert.Null(list.SelectedGameId);
        Assert.Equal(2, list.Rows.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-122")]
    public void The_selection_is_the_game_id_and_survives_a_search_that_still_matches_a_reload_and_a_move_to_another_group()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road")]);
        list.SelectedRow = list.Rows.Single(row => row.Id.Value == "two");
        RowViewModel selected = list.SelectedRow!;

        list.SearchText = "fall";
        Assert.Equal(Id("two"), list.SelectedGameId);
        list.SearchText = string.Empty;
        Assert.Same(selected, list.SelectedRow);

        list.Load(Games(("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road")), null, null);
        Assert.Same(selected, list.SelectedRow);

        Status(list, "two", StatusVerdictKind.UpToDate);
        Assert.Same(selected, list.SelectedRow);
        Assert.Equal(GameGroup.BackedUp, selected.Group);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-122")]
    public void A_selected_game_that_changes_group_stays_selected_and_one_bring_into_view_request_is_raised()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift")]);
        Status(list, "one", StatusVerdictKind.Changed);
        Status(list, "two", StatusVerdictKind.Changed);
        list.SelectedRow = list.Rows.Single(row => row.Id.Value == "two");
        List<GameId> requests = [];
        list.BringIntoViewRequested += (_, game) => requests.Add(game);

        Status(list, "two", StatusVerdictKind.UpToDate);
        Status(list, "two", StatusVerdictKind.UpToDate);
        Status(list, "one", StatusVerdictKind.UpToDate);

        Assert.Equal(Id("two"), list.SelectedGameId);
        Assert.Equal([Id("two")], requests);
    }

    [Theory]
    [Trait("Behavior", "BHV-UI-122")]
    [InlineData("two", "two")]
    [InlineData(null, "one")]
    [InlineData("missing", "one")]
    public void The_first_selection_is_the_saved_game_else_the_first_in_Needs_you(string? saved, string expected)
    {
        var list = new RowListViewModel(TimeProvider.System);
        list.SetRoot(BackupRootPresence.Available);
        list.Load(
            [
                (Id("zeta"), "Zeta Backed", LastWeek),
                (Id("two"), "Starfall Drift", LastWeek),
                (Id("one"), "Aardvark Never", null),
            ],
            null,
            saved is null ? null : Id(saved));

        Assert.Equal(Id(expected == "one" ? "one" : expected), list.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-122")]
    public void With_no_game_in_Needs_you_the_first_selection_is_the_first_game_of_the_list_and_an_empty_catalog_selects_nothing()
    {
        var list = new RowListViewModel(TimeProvider.System);
        list.Load([(Id("zeta"), "Zeta", LastWeek), (Id("alpha"), "Alpha", LastWeek)], null, null);

        Assert.Equal(Id("alpha"), list.SelectedGameId);

        var empty = new RowListViewModel(TimeProvider.System);
        empty.Load([], null, null);
        Assert.Null(empty.SelectedGameId);
    }

    [Theory]
    [Trait("Behavior", "BHV-UI-123")]
    [InlineData("b", "c")]
    [InlineData("c", "b")]
    [InlineData("a", "b")]
    public void A_removed_game_hands_the_selection_to_the_next_game_of_its_group_else_the_previous_one(string removed, string expected)
    {
        RowListViewModel list = Loaded([("a", "A Game"), ("b", "B Game"), ("c", "C Game"), ("z", "Z Game")]);
        foreach (string id in new[] { "a", "b", "c" })
        {
            Status(list, id, StatusVerdictKind.Changed);
        }

        Status(list, "z", StatusVerdictKind.UpToDate);
        list.SelectedRow = list.Rows.Single(row => row.Id.Value == removed);

        list.Load(Games(("a", "A Game"), ("b", "B Game"), ("c", "C Game"), ("z", "Z Game")).Where(game => game.Id.Value != removed).ToArray(), null, null);

        Assert.Equal(Id(expected), list.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-123")]
    public void Removing_the_only_game_of_a_group_selects_nothing_rather_than_a_game_of_another_group()
    {
        RowListViewModel list = Loaded([("a", "A Game"), ("z", "Z Game")]);
        Status(list, "a", StatusVerdictKind.Changed);
        Status(list, "z", StatusVerdictKind.UpToDate);
        list.SelectedRow = list.Rows.Single(row => row.Id.Value == "a");

        list.Load(Games(("z", "Z Game")), null, null);

        Assert.Null(list.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-123")]
    public void A_reload_with_one_game_removed_one_renamed_and_one_added_keeps_the_rows_of_the_unchanged_games()
    {
        RowListViewModel list = Loaded([("keep", "Keep Me"), ("gone", "Gone Soon"), ("rename", "Old Name")]);
        Status(list, "keep", StatusVerdictKind.UpToDate);
        RowViewModel keep = list.Rows.Single(row => row.Id.Value == "keep");
        RowViewModel rename = list.Rows.Single(row => row.Id.Value == "rename");
        list.SelectedRow = keep;

        list.Load(Games(("keep", "Keep Me"), ("rename", "New Name"), ("fresh", "Fresh Game")), null, null);

        Assert.Equal(3, list.Rows.Count);
        Assert.Same(keep, list.Rows.Single(row => row.Id.Value == "keep"));
        Assert.Same(rename, list.Rows.Single(row => row.Id.Value == "rename"));
        Assert.Equal("New Name", rename.Name);
        Assert.Equal("NN", rename.Monogram);
        Assert.Equal(GameStateKind.Current, keep.State.Kind);
        Assert.Equal(GameStateKind.Checking, list.Rows.Single(row => row.Id.Value == "fresh").State.Kind);
        Assert.DoesNotContain(list.Rows, row => row.Id.Value == "gone");
        Assert.Same(keep, list.SelectedRow);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-124")]
    public void Tick_state_is_kept_per_game_id_hidden_ticked_games_stay_ticked_and_count_and_a_plain_click_ends_it()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road")]);

        list.SetSelection([Id("one"), Id("two"), Id("three")], Id("two"));

        Assert.True(list.IsMultiSelect);
        Assert.All(list.Rows, row => Assert.True(row.IsChecked));
        Assert.Equal(3, list.SelectedIds.Count);

        list.SearchText = "iron";

        Assert.Single(list.Rows);
        Assert.Equal(3, list.SelectedIds.Count);
        Assert.True(list.IsMultiSelect);

        list.SearchText = string.Empty;
        Assert.All(list.Rows, row => Assert.True(row.IsChecked));

        list.SelectOnly(Id("three"));

        Assert.False(list.IsMultiSelect);
        Assert.All(list.Rows, row => Assert.False(row.IsChecked));
        Assert.Equal([Id("three")], list.SelectedIds);
        Assert.Equal(Id("three"), list.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-124")]
    public void Ending_the_multi_selection_with_Escape_unticks_every_game_and_keeps_the_focused_one()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Starfall Drift")]);
        list.SetSelection([Id("one"), Id("two")], Id("one"));

        list.EndMultiSelect();

        Assert.False(list.IsMultiSelect);
        Assert.All(list.Rows, row => Assert.False(row.IsChecked));
        Assert.Equal(Id("one"), list.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-125")]
    public void After_the_first_fill_no_search_reload_or_status_change_raises_a_Reset_and_one_status_change_is_one_move_at_most()
    {
        (string, string)[] games = [.. Enumerable.Range(0, 250).Select(index => ($"game-{index:000}", $"Game {index:000}"))];
        RowListViewModel list = Loaded(games);
        foreach ((string id, _) in games)
        {
            Status(list, id, StatusVerdictKind.NeverBackedUp);
        }

        List<NotifyCollectionChangedAction> actions = [];
        list.Rows.CollectionChanged += (_, e) => actions.Add(e.Action);

        Status(list, "game-120", StatusVerdictKind.Changed);
        Assert.Equal([NotifyCollectionChangedAction.Move], actions);
        Assert.Equal("game-120", list.Rows[0].Id.Value);

        actions.Clear();
        Status(list, "game-120", StatusVerdictKind.Changed);
        Assert.Empty(actions);

        list.SearchText = "Game 12";
        list.SearchText = string.Empty;
        list.Load(Games(games), null, null);
        Status(list, "game-001", StatusVerdictKind.UpToDate);

        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, actions);
        Assert.Equal(250, list.Rows.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-125")]
    public void Two_rows_next_to_each_other_that_swap_after_a_status_change_keep_their_own_state_and_the_selection()
    {
        RowListViewModel list = Loaded([("alpha", "Alpha"), ("beta", "Beta")]);
        Status(list, "alpha", StatusVerdictKind.NeverBackedUp);
        Status(list, "beta", StatusVerdictKind.NeverBackedUp);
        RowViewModel alpha = list.Rows[0];
        RowViewModel beta = list.Rows[1];
        list.SelectedRow = alpha;

        Blocked(list, "beta");

        Assert.Equal(["beta", "alpha"], Order(list));
        Assert.Same(alpha, list.Rows[1]);
        Assert.Same(beta, list.Rows[0]);
        Assert.Equal(GameStateKind.Attention, beta.State.Kind);
        Assert.Equal(GameStateKind.Never, alpha.State.Kind);
        Assert.Same(alpha, list.SelectedRow);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-120")]
    public void A_row_that_has_not_been_checked_stays_in_its_last_known_group_and_its_buttons_are_off_with_a_reason()
    {
        var list = new RowListViewModel(TimeProvider.System);
        list.SetRoot(BackupRootPresence.Available);
        list.Load([(Id("known"), "Known Game", LastWeek), (Id("fresh"), "Fresh Game", null)], null, null);
        RowViewModel known = list.Rows.Single(row => row.Id.Value == "known");
        RowViewModel fresh = list.Rows.Single(row => row.Id.Value == "fresh");

        Assert.Equal(GameStateKind.Checking, known.State.Kind);
        Assert.Equal(Strings.State_Checking, known.ListText);
        Assert.Equal(GameGroup.BackedUp, known.Group);
        Assert.Equal(GameGroup.NeedsYou, fresh.Group);
        Assert.False(known.CanBackUp);
        Assert.False(known.CanRestore);
        Assert.Equal(Strings.Reason_Checking, known.BackUpDisabledReason);
        Assert.Equal(Strings.Reason_Checking, known.RestoreDisabledReason);

        Status(list, "known", StatusVerdictKind.Changed);

        Assert.Equal(GameGroup.NeedsYou, known.Group);
        Assert.True(known.CanBackUp);
        Assert.True(known.CanRestore);
        Assert.Null(known.BackUpDisabledReason);
    }

    [Theory]
    [Trait("Behavior", "BHV-UI-127")]
    [InlineData(StatusVerdictKind.UpToDate, true, true)]
    [InlineData(StatusVerdictKind.Changed, true, true)]
    [InlineData(StatusVerdictKind.LastBackupPartial, true, true)]
    [InlineData(StatusVerdictKind.NotFullyChecked, true, true)]
    [InlineData(StatusVerdictKind.NeverBackedUp, true, false)]
    [InlineData(StatusVerdictKind.NoSaveData, false, true)]
    [InlineData(StatusVerdictKind.BackupFolderNotAvailable, false, false)]
    public void Back_up_and_Restore_follow_the_state_of_section_12_2_for_a_checked_game(StatusVerdictKind verdict, bool canBackUp, bool canRestore)
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian")]);
        DateTime? newest = verdict is StatusVerdictKind.NeverBackedUp or StatusVerdictKind.BackupFolderNotAvailable ? null : LastWeek;
        SaveFolderState save = verdict == StatusVerdictKind.NoSaveData ? SaveFolderState.NoSaves : SaveFolderState.Found;
        list.Complete(Id("one"), Reports.Checked(Reports.Of(verdict, save, newest, game: "one")));

        RowViewModel row = list.Rows.Single();
        Assert.Equal(canBackUp, row.CanBackUp);
        Assert.Equal(canRestore, row.CanRestore);
        Assert.Equal(canBackUp, row.BackUpDisabledReason is null);
        Assert.Equal(canRestore, row.RestoreDisabledReason is null);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-127")]
    public void A_blocked_game_and_one_that_cannot_be_checked_have_neither_button_and_a_missing_folder_still_allows_Back_up()
    {
        RowListViewModel list = Loaded([("blocked", "Blocked Game"), ("cant", "Cant Game")], [new GameLayout(Id("cant"), Reports.Unknown())]);
        Blocked(list, "blocked");
        Status(list, "cant", StatusVerdictKind.UpToDate);

        RowViewModel blocked = list.Rows.Single(row => row.Id.Value == "blocked");
        RowViewModel cant = list.Rows.Single(row => row.Id.Value == "cant");
        Assert.False(blocked.CanBackUp);
        Assert.False(blocked.CanRestore);
        Assert.False(cant.CanBackUp);
        Assert.False(cant.CanRestore);
        Assert.Equal(Strings.Reason_Blocked, blocked.BackUpDisabledReason);
        Assert.Equal(Strings.Reason_CantCheck, cant.BackUpDisabledReason);

        // PA-14: the folder is not there on a connected drive, the first backup creates it.
        RowListViewModel missing = Loaded([("one", "Iron Meridian")], root: BackupRootPresence.FolderMissing);
        Status(missing, "one", StatusVerdictKind.BackupFolderNotAvailable);
        Assert.True(missing.Rows.Single().CanBackUp);
        Assert.False(missing.Rows.Single().CanRestore);

        RowListViewModel offline = Loaded([("one", "Iron Meridian")], root: BackupRootPresence.VolumeOffline);
        Status(offline, "one", StatusVerdictKind.BackupFolderNotAvailable);
        Assert.False(offline.Rows.Single().CanBackUp);
        Assert.Equal(Strings.Reason_DriveOffline, offline.Rows.Single().BackUpDisabledReason);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-120")]
    public void A_change_of_the_backup_root_recomputes_every_checked_row()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian")]);
        Status(list, "one", StatusVerdictKind.UpToDate);
        RowViewModel row = list.Rows.Single();
        Assert.Equal(GameStateKind.Current, row.State.Kind);

        list.SetRoot(BackupRootPresence.VolumeOffline);

        Assert.Equal(GameStateKind.Unknown, row.State.Kind);
        Assert.Equal(GameGroup.CantCheck, row.Group);
        Assert.False(row.CanBackUp);

        list.SetRoot(BackupRootPresence.Available);

        Assert.Equal(GameStateKind.Current, row.State.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-125")]
    public void The_monogram_is_two_letters_and_the_hue_is_a_hash_of_the_name_that_is_the_same_on_every_run()
    {
        var one = new RowViewModel(Id("a"), "Iron Meridian: Siege Edition");
        var two = new RowViewModel(Id("b"), "Iron Meridian: Siege Edition");
        var single = new RowViewModel(Id("c"), "tetris");
        var odd = new RowViewModel(Id("d"), "  - ?? ");

        Assert.Equal("IM", one.Monogram);
        Assert.Equal("TE", single.Monogram);
        Assert.Equal("?", odd.Monogram);
        Assert.Equal(one.HueIndex, two.HueIndex);
        Assert.InRange(one.HueIndex, 0, 7);

        // Pinned: FNV-1a over the UTF-16 code units of the name, modulo 8. string.GetHashCode would differ per run.
        Assert.Equal(5, one.HueIndex);
        Assert.Equal(0, single.HueIndex);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-127")]
    public void A_row_shows_waiting_a_percent_restoring_or_no_changes_over_its_state_and_goes_back_when_the_activity_ends()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian")]);
        Status(list, "one", StatusVerdictKind.Changed);
        RowViewModel row = list.Rows.Single();
        string state = row.ListText;

        list.SetActivity(Id("one"), RowActivity.Waiting, null);
        Assert.Equal(Strings.Row_Waiting, row.ListText);

        list.SetActivity(Id("one"), RowActivity.Running, 64);
        Assert.Equal(string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Row_Percent), 64), row.ListText);

        list.SetActivity(Id("one"), RowActivity.Restoring, null);
        Assert.Equal(Strings.Row_Restoring, row.ListText);

        list.SetActivity(Id("one"), RowActivity.NoChanges, null);
        Assert.Equal(Strings.Row_NoChanges, row.ListText);

        list.SetActivity(Id("one"), RowActivity.None, null);
        Assert.Equal(state, row.ListText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-124")]
    public void A_plain_click_unticks_the_games_a_search_hides_and_a_Ctrl_click_adds_to_them()
    {
        RowListViewModel list = Loaded([("one", "Iron Meridian"), ("two", "Iron Drift"), ("three", "Lantern Road")]);
        list.SetSelection([Id("one"), Id("two")], Id("one"));
        list.SearchText = "lantern";

        list.SetSelection([Id("three")], Id("three"), extend: true);
        Assert.Equal(3, list.SelectedIds.Count);

        list.SetSelection([Id("three")], Id("three"));
        Assert.Equal([Id("three")], list.SelectedIds);
        Assert.False(list.IsMultiSelect);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-123")]
    public void The_first_load_with_games_selects_one_also_after_an_empty_load()
    {
        RowListViewModel list = Loaded([]);

        list.Load(Games(("one", "Iron Meridian")), null, null);

        Assert.Equal(Id("one"), list.SelectedGameId);
    }
}
