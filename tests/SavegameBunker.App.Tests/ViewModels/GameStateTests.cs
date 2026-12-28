using System.Globalization;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// The one function that turns a status report, a layout verdict and the backup root's presence into the state
/// of a game (UI-SPEC section 3 as amended, G6 to G8, G16, PA-16), and the words each state has. The list, the
/// detail pane, the band and the counts read this one value, so these tests are what keeps them from telling
/// different stories (T-07-15).
/// </summary>
public sealed class GameStateTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTime TwoDaysAgo = Now.AddDays(-2);
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly GameId Game = GameId.Create("alpha")!;

    public static TheoryData<StatusVerdictKind> Verdicts => [.. Enum.GetValues<StatusVerdictKind>()];

    public static TheoryData<BackupRootPresence> Roots => [.. Enum.GetValues<BackupRootPresence>()];

    public static TheoryData<StatusVerdictKind, BackupRootPresence, SaveFolderState> EveryCombination
    {
        get
        {
            TheoryData<StatusVerdictKind, BackupRootPresence, SaveFolderState> data = [];
            foreach (StatusVerdictKind verdict in Enum.GetValues<StatusVerdictKind>())
            {
                foreach (BackupRootPresence root in Enum.GetValues<BackupRootPresence>())
                {
                    foreach (SaveFolderState save in Enum.GetValues<SaveFolderState>())
                        data.Add(verdict, root, save);
                }
            }

            return data;
        }
    }

    private static SaveSummary Save(
        SaveFolderState state = SaveFolderState.Found,
        bool oversized = false,
        params string[] unreadable) =>
        new(
            state,
            FileCount: state == SaveFolderState.Found ? 3 : 0,
            TotalBytes: 1024,
            LastModifiedLocal: Now,
            oversized,
            [.. unreadable.Select(path => new UnreadablePath(path, UnreadableReason.AccessDenied))],
            []);

    private static StatusReport Report(
        StatusVerdictKind verdict,
        SaveFolderState save = SaveFolderState.Found,
        DateTime? newest = null,
        int? skipped = null,
        StoredArchive? matched = null) =>
        new(Save(save), new StatusVerdict(verdict, newest, null, matched, skipped), null);

    private static StoredArchive Archive(DateTime takenAt) =>
        new(Game, "a.zip", "C:/b/alpha/a.zip", null, takenAt, new DateTimeOffset(takenAt, TimeSpan.Zero), ArchiveKind.Complete, false, 10);

    private static LayoutOverlap Overlap() =>
        new LayoutOverlap(OverlapRelation.SaveFolderContainsBackup, "C:/saves/alpha", "C:/saves/alpha/backups");

    private static LayoutUnknown Unknown() => new LayoutUnknown("Z:/saves/alpha");

    private static GameState State(StatusReport report, LayoutVerdict? layout = null, BackupRootPresence root = BackupRootPresence.Available, DateTime? lastKnown = null) =>
        GameState.From(report, layout, root, lastKnown);

    // What the table of section 3 says, written out apart from the function under test.
    private static GameStateKind Expected(StatusVerdictKind verdict, BackupRootPresence root, SaveFolderState save)
    {
        if (save == SaveFolderState.PathError)
            return GameStateKind.Attention;
        if (root is BackupRootPresence.VolumeOffline or BackupRootPresence.FolderMissing)
            return GameStateKind.Unknown;
        if (root == BackupRootPresence.NotConfigured)
            return save == SaveFolderState.Found ? GameStateKind.Never : GameStateKind.NoSaves;

        return verdict switch
        {
            StatusVerdictKind.UpToDate => GameStateKind.Current,
            StatusVerdictKind.Changed => GameStateKind.Changed,
            StatusVerdictKind.NotFullyChecked => GameStateKind.NotFullyChecked,
            StatusVerdictKind.LastBackupPartial => GameStateKind.Partial,
            StatusVerdictKind.NeverBackedUp => GameStateKind.Never,
            StatusVerdictKind.NoSaveData => GameStateKind.NoSaves,
            StatusVerdictKind.BackupFolderNotAvailable => GameStateKind.Unknown,
            _ => throw new ArgumentOutOfRangeException(nameof(verdict)),
        };
    }

    [Theory]
    [MemberData(nameof(EveryCombination))]
    [Trait("Behavior", "BHV-UI-115")]
    public void Every_verdict_with_every_root_presence_and_save_state_has_exactly_one_state(
        StatusVerdictKind verdict,
        BackupRootPresence root,
        SaveFolderState save)
    {
        GameState state = State(Report(verdict, save, TwoDaysAgo), layout: new LayoutDisjoint(), root);

        Assert.Equal(Expected(verdict, root, save), state.Kind);
    }

    [Theory]
    [MemberData(nameof(Verdicts))]
    [Trait("Behavior", "BHV-UI-116")]
    public void A_path_error_is_Attention_with_every_verdict_every_layout_and_every_root(StatusVerdictKind verdict)
    {
        foreach (LayoutVerdict? layout in new LayoutVerdict?[] { null, new LayoutDisjoint(), Overlap(), Unknown() })
        {
            foreach (BackupRootPresence root in Enum.GetValues<BackupRootPresence>())
            {
                GameState state = State(Report(verdict, SaveFolderState.PathError), layout, root);

                Assert.Equal(GameStateKind.Attention, state.Kind);
                Assert.Equal(GameStateReason.PathError, state.Reason);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Roots))]
    [Trait("Behavior", "BHV-UI-116")]
    public void An_overlap_is_Attention_naming_the_relation_and_both_paths_and_wins_over_the_root_and_the_verdict(BackupRootPresence root)
    {
        GameState state = State(Report(StatusVerdictKind.UpToDate, newest: TwoDaysAgo), Overlap(), root);

        Assert.Equal(GameStateKind.Attention, state.Kind);
        Assert.Equal(GameStateReason.Overlap, state.Reason);
        Assert.Equal(OverlapRelation.SaveFolderContainsBackup, state.Relation);
        Assert.Equal("C:/saves/alpha", state.SaveFolder);
        Assert.Equal("C:/saves/alpha/backups", state.BackupFolder);
    }

    [Theory]
    [MemberData(nameof(Roots))]
    [Trait("Behavior", "BHV-UI-116")]
    public void An_unchecked_layout_without_a_path_error_is_Unknown_for_the_layout_before_any_verdict_and_any_root_but_an_offline_one(BackupRootPresence root)
    {
        if (root == BackupRootPresence.VolumeOffline)
            return;

        GameState state = State(Report(StatusVerdictKind.Changed, newest: TwoDaysAgo), Unknown(), root);

        Assert.Equal(GameStateKind.Unknown, state.Kind);
        Assert.Equal(GameStateReason.Layout, state.Reason);
        Assert.Equal("Z:/saves/alpha", state.LayoutPath);
    }

    // A path on a drive that is gone cannot be resolved, so both facts arrive together on a real PC.
    [Fact]
    [Trait("Behavior", "BHV-UI-116")]
    public void An_offline_backup_drive_wins_over_the_layout_that_could_not_be_checked_because_of_it()
    {
        GameState state = State(Report(StatusVerdictKind.BackupFolderNotAvailable), Unknown(), BackupRootPresence.VolumeOffline, TwoDaysAgo);

        Assert.Equal(GameStateReason.RootOffline, state.Reason);
        Assert.Equal(TwoDaysAgo, state.LastBackupAt);
    }

    [Theory]
    [InlineData(BackupRootPresence.VolumeOffline, "RootOffline")]
    [InlineData(BackupRootPresence.FolderMissing, "RootMissing")]
    [Trait("Behavior", "BHV-UI-116")]
    public void An_offline_or_missing_root_is_Unknown_and_keeps_the_last_backup_time_seen_in_this_session(BackupRootPresence root, string reason)
    {
        StatusReport report = Report(StatusVerdictKind.BackupFolderNotAvailable);

        GameState seen = State(report, root: root, lastKnown: TwoDaysAgo);
        GameState unseen = State(report, root: root);

        Assert.Equal(GameStateKind.Unknown, seen.Kind);
        Assert.Equal(reason, seen.Reason.ToString());
        Assert.Equal(TwoDaysAgo, seen.LastBackupAt);
        Assert.Null(unseen.LastBackupAt);
    }

    [Theory]
    [InlineData(SaveFolderState.Found, "Never")]
    [InlineData(SaveFolderState.NoSaves, "NoSaves")]
    [Trait("Behavior", "BHV-UI-118")]
    public void Before_a_backup_folder_is_chosen_a_game_with_save_data_reads_Never_backed_up(SaveFolderState save, string expected)
    {
        GameState state = State(Report(StatusVerdictKind.BackupFolderNotAvailable, save), root: BackupRootPresence.NotConfigured);

        Assert.Equal(expected, state.Kind.ToString());
        Assert.Equal(GameStateReason.None, state.Reason);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-118")]
    public void A_save_folder_that_cannot_be_read_is_never_worded_as_no_saves_and_Back_up_stays_possible()
    {
        StatusReport report = Report(StatusVerdictKind.BackupFolderNotAvailable, SaveFolderState.NoSaves);
        report = report with { Save = report.Save with { Unreadable = [new UnreadablePath(".", default)] } };

        Assert.Equal(GameStateKind.Never, State(report, root: BackupRootPresence.NotConfigured).Kind);

        var row = new RowViewModel(Game, "Alpha");
        row.Apply(State(report, root: BackupRootPresence.FolderMissing), report, TwoDaysAgo, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(row.CanBackUp);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-115")]
    public void A_game_that_could_not_be_fully_read_is_in_Needs_you_and_is_not_counted_as_backed_up()
    {
        GameState state = State(Report(StatusVerdictKind.NotFullyChecked, newest: TwoDaysAgo));

        Assert.Equal(GameStateKind.NotFullyChecked, state.Kind);
        Assert.Equal(GameGroup.NeedsYou, state.Group);
        Assert.False(state.CountsAsBackedUp);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-115")]
    public void Only_Current_counts_as_backed_up_and_each_state_has_its_group_and_urgency()
    {
        (GameState State, GameGroup? Group, int Urgency, bool Counts)[] rows =
        [
            (State(Report(StatusVerdictKind.UpToDate, newest: TwoDaysAgo)), GameGroup.BackedUp, 5, true),
            (State(Report(StatusVerdictKind.Changed, newest: TwoDaysAgo)), GameGroup.NeedsYou, 3, false),
            (State(Report(StatusVerdictKind.NotFullyChecked, newest: TwoDaysAgo)), GameGroup.NeedsYou, 3, false),
            (State(Report(StatusVerdictKind.LastBackupPartial, newest: TwoDaysAgo)), GameGroup.NeedsYou, 2, false),
            (State(Report(StatusVerdictKind.NeverBackedUp)), GameGroup.NeedsYou, 4, false),
            (State(Report(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves)), GameGroup.NoSaveData, 5, false),
            (State(Report(StatusVerdictKind.BackupFolderNotAvailable), root: BackupRootPresence.VolumeOffline), GameGroup.CantCheck, 1, false),
            (State(Report(StatusVerdictKind.UpToDate, SaveFolderState.PathError)), GameGroup.NeedsYou, 0, false),
            (GameState.Checking, null, 6, false),
        ];

        foreach ((GameState state, GameGroup? group, int urgency, bool counts) in rows)
        {
            Assert.Equal(group, state.Group);
            Assert.Equal(urgency, state.Urgency);
            Assert.Equal(counts, state.CountsAsBackedUp);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-117")]
    public void A_partial_backup_names_the_number_of_files_it_missed_only_when_the_archive_says_it()
    {
        GameState many = State(Report(StatusVerdictKind.LastBackupPartial, newest: TwoDaysAgo, skipped: 3));
        GameState one = State(Report(StatusVerdictKind.LastBackupPartial, newest: TwoDaysAgo, skipped: 1));
        GameState none = State(Report(StatusVerdictKind.LastBackupPartial, newest: TwoDaysAgo));

        Assert.Equal("Last backup was incomplete · 3 files couldn't be read", GameStateText.Detail(many, Now, EnUs));
        Assert.Equal("Last backup was incomplete · 1 file couldn't be read", GameStateText.Detail(one, Now, EnUs));
        Assert.Equal("Last backup was incomplete", GameStateText.Detail(none, Now, EnUs));
        Assert.Equal("Last backup incomplete", GameStateText.List(many, Now, EnUs));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-115")]
    public void Every_state_has_its_list_text_detail_text_and_icon_of_section_3_and_12_7()
    {
        DateTime restored = new(2026, 11, 25, 21, 14, 0, DateTimeKind.Unspecified);
        (GameState State, string List, string Detail, string Icon)[] rows =
        [
            (State(Report(StatusVerdictKind.UpToDate, newest: TwoDaysAgo)), "2 days ago", "Backed up · 2 days ago", ""),
            (State(Report(StatusVerdictKind.UpToDate, newest: Now.AddHours(-1), matched: Archive(restored))), "1 hour ago", "Backed up · restored the Nov 25, 2026 backup", ""),
            (State(Report(StatusVerdictKind.Changed, newest: TwoDaysAgo)), "Changed", "Changed since last backup · last backup 2 days ago", "RecordStop24"),
            (State(Report(StatusVerdictKind.NotFullyChecked, newest: TwoDaysAgo)), "Not fully checked", "Not fully checked · last backup 2 days ago", ""),
            (State(Report(StatusVerdictKind.NotFullyChecked)), "Not fully checked", "Not fully checked", ""),
            (State(Report(StatusVerdictKind.NeverBackedUp)), "Never backed up", "Never backed up", "Warning24"),
            (State(Report(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves)), "No saves yet", "No save data yet · the save folder doesn't exist yet", "SubtractCircle24"),
            (State(Report(StatusVerdictKind.BackupFolderNotAvailable), root: BackupRootPresence.VolumeOffline, lastKnown: TwoDaysAgo), "Last 2 days ago", "Can't check right now · last backup 2 days ago", "QuestionCircle24"),
            (State(Report(StatusVerdictKind.BackupFolderNotAvailable), root: BackupRootPresence.VolumeOffline), "Can't check", "Can't check right now", "QuestionCircle24"),
            (State(Report(StatusVerdictKind.UpToDate, SaveFolderState.PathError)), "Blocked", "Needs attention", "Prohibited24"),
            (GameState.Checking, "Checking…", "Checking…", "Clock24"),
        ];

        foreach ((GameState state, string list, string detail, string icon) in rows)
        {
            Assert.Equal(list, GameStateText.List(state, Now, EnUs));
            Assert.Equal(detail, GameStateText.Detail(state, Now, EnUs));
            Assert.Equal(icon, GameStateText.IconName(state));
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-115")]
    public void The_tone_of_each_state_follows_the_colour_of_the_list_column()
    {
        Assert.Equal(GameStateTone.Secondary, State(Report(StatusVerdictKind.UpToDate, newest: TwoDaysAgo)).Tone);
        Assert.Equal(GameStateTone.Warn, State(Report(StatusVerdictKind.Changed, newest: TwoDaysAgo)).Tone);
        Assert.Equal(GameStateTone.Warn, State(Report(StatusVerdictKind.NotFullyChecked)).Tone);
        Assert.Equal(GameStateTone.Warn, State(Report(StatusVerdictKind.NeverBackedUp)).Tone);
        Assert.Equal(GameStateTone.Mute, State(Report(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves)).Tone);
        Assert.Equal(GameStateTone.Mute, State(Report(StatusVerdictKind.BackupFolderNotAvailable), root: BackupRootPresence.VolumeOffline).Tone);
        Assert.Equal(GameStateTone.Bad, State(Report(StatusVerdictKind.UpToDate, SaveFolderState.PathError)).Tone);
        Assert.Equal(GameStateTone.Accent, GameState.Checking.Tone);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-119")]
    public void The_note_about_unreadable_paths_wins_over_unusually_large_and_names_five_then_counts_the_rest()
    {
        SaveSummary many = Save(SaveFolderState.Found, oversized: true, "a", "b", "c", "d", "e", "f", "g");
        SaveSummary two = Save(SaveFolderState.Found, oversized: true, "x", "y");
        SaveSummary one = Save(SaveFolderState.NoSaves, oversized: false, "Spielstände/ü.sav");
        SaveSummary large = Save(SaveFolderState.Found, oversized: true);
        SaveSummary plain = Save();

        Assert.Equal("7 paths could not be read and are not counted here or backed up: a, b, c, d, e, and 2 more", GameStateText.Note(many, EnUs));
        Assert.Equal("2 paths could not be read and are not counted here or backed up: x, y", GameStateText.Note(two, EnUs));
        Assert.Equal("1 path could not be read and is not counted here or backed up: Spielstände/ü.sav", GameStateText.Note(one, EnUs));
        Assert.Equal("This folder is unusually large — make sure it's the right one", GameStateText.Note(large, EnUs));
        Assert.Null(GameStateText.Note(plain, EnUs));
    }
}
