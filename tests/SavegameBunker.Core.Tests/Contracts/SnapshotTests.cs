using SavegameBunker.Core.Backup;

namespace SavegameBunker.Core.Tests.Contracts;

/// <summary>
/// CONT-10: <see cref="Snapshot.IsProvablyEmpty"/> is the one predicate behind "nothing to protect";
/// it is never true when anything was unreadable, because "access denied" is not "empty"
/// (ARCHITECTURE 5.1 item 4, BAK-08).
/// </summary>
public sealed class SnapshotTests
{
    private const string Root = @"C:\Saves\some-game";

    private static readonly UnreadablePath Denied = new("slot1", UnreadableReason.AccessDenied);

    private static readonly FileEntry File = new("slot1/save.dat", 12, new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc), null);

    private static Snapshot Make(
        Presence presence,
        FileEntry[]? files = null,
        string[]? emptyDirectories = null,
        UnreadablePath[]? unreadable = null) =>
        Snapshot.Create(Root, presence, files ?? [], emptyDirectories ?? [], unreadable ?? []);

    [Fact]
    public void A_missing_folder_is_provably_empty()
    {
        Assert.True(Make(Presence.Missing).IsProvablyEmpty);
    }

    [Fact]
    public void A_fully_read_folder_with_only_empty_directories_is_provably_empty()
    {
        Assert.True(Make(Presence.Present, emptyDirectories: ["a", "b/c"]).IsProvablyEmpty);
    }

    [Fact]
    public void A_folder_with_nothing_but_an_unreadable_path_is_not_provably_empty()
    {
        Assert.False(Make(Presence.Present, unreadable: [Denied]).IsProvablyEmpty);
    }

    [Fact]
    public void A_folder_with_a_file_is_not_provably_empty()
    {
        Assert.False(Make(Presence.Present, files: [File]).IsProvablyEmpty);
    }

    [Fact]
    public void A_folder_with_a_file_and_an_unreadable_path_is_not_provably_empty()
    {
        Assert.False(Make(Presence.Present, files: [File], unreadable: [Denied]).IsProvablyEmpty);
    }

    [Fact]
    public void A_missing_folder_cannot_have_an_unreadable_entry()
    {
        Assert.Throws<ArgumentException>(() => Make(Presence.Missing, unreadable: [Denied]));
    }

    [Fact]
    public void A_missing_folder_cannot_have_files_or_directories()
    {
        Assert.Throws<ArgumentException>(() => Make(Presence.Missing, files: [File]));
        Assert.Throws<ArgumentException>(() => Make(Presence.Missing, emptyDirectories: ["a"]));
    }

    [Fact]
    public void Two_files_whose_paths_differ_only_by_case_or_normalisation_are_refused()
    {
        FileEntry upper = File with { RelativePath = "SLOT1/SAVE.DAT" };
        FileEntry composed = File with { RelativePath = "caf\u00e9.dat" };
        FileEntry decomposed = File with { RelativePath = "cafe\u0301.dat" };

        Assert.Throws<ArgumentException>(() => Make(Presence.Present, files: [File, upper]));
        Assert.Throws<ArgumentException>(() => Make(Presence.Present, files: [composed, decomposed]));
    }

    [Fact]
    public void The_properties_carry_what_was_given()
    {
        Snapshot snapshot = Make(Presence.Present, files: [File], emptyDirectories: ["a"], unreadable: [Denied]);

        Assert.Equal(Root, snapshot.Root);
        Assert.Equal(Presence.Present, snapshot.Presence);
        Assert.Equal([File], snapshot.Files);
        Assert.Equal(["a"], snapshot.EmptyDirectories);
        Assert.Equal([Denied], snapshot.Unreadable);
    }

    [Fact]
    public void Later_changes_to_the_given_lists_do_not_change_the_snapshot()
    {
        List<FileEntry> files = [File];
        Snapshot snapshot = Snapshot.Create(Root, Presence.Present, files, [], []);

        files.Clear();

        Assert.Single(snapshot.Files);
    }

    [Fact]
    public void Create_rejects_missing_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => Snapshot.Create(null!, Presence.Present, [], [], []));
        Assert.Throws<ArgumentNullException>(() => Snapshot.Create(Root, Presence.Present, null!, [], []));
        Assert.Throws<ArgumentNullException>(() => Snapshot.Create(Root, Presence.Present, [], null!, []));
        Assert.Throws<ArgumentNullException>(() => Snapshot.Create(Root, Presence.Present, [], [], null!));
    }

    [Fact]
    public void DiffResult_is_equal_only_without_differences_and_without_indeterminacy()
    {
        FileEntry entry = File;
        ModifiedFile modified = new(entry.RelativePath, entry, entry);

        Assert.True(new DiffResult([], [], [], 3, false).IsEqual);
        Assert.False(new DiffResult(["a"], [], [], 0, false).IsEqual);
        Assert.False(new DiffResult([], ["a"], [], 0, false).IsEqual);
        Assert.False(new DiffResult([], [], [modified], 0, false).IsEqual);
        Assert.False(new DiffResult([], [], [], 3, true).IsEqual);
    }

    [Fact]
    public void The_diff_presets_fix_the_level_and_the_legacy_time_tolerance()
    {
        Assert.Equal(DiffLevel.Content, DiffOptions.ContentExact.Level);
        Assert.Equal(TimeSpan.Zero, DiffOptions.ContentExact.TimeTolerance);
        Assert.Equal(DiffLevel.Metadata, DiffOptions.LegacyMetadata.Level);
        Assert.Equal(TimeSpan.FromSeconds(2), DiffOptions.LegacyMetadata.TimeTolerance);
    }

    [Fact]
    public void Diff_Compare_is_a_contract_whose_logic_waits_for_BAK_09()
    {
        Snapshot empty = Make(Presence.Missing);

        NotImplementedException thrown = Assert.Throws<NotImplementedException>(() => Diff.Compare(empty, empty, DiffOptions.ContentExact));

        Assert.Contains("BAK-09", thrown.Message, StringComparison.Ordinal);
    }
}
