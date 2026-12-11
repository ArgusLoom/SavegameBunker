using SavegameBunker.Core.Backup;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// BAK-09: <see cref="Diff.Compare"/> is a pure function over two snapshots. These tables run on Windows
/// and on the Linux leg, so a path rule that holds only because of the file system cannot hide in them.
/// </summary>
public sealed class DiffTests
{
    private const string Root = "C:/Saves/some-game";

    private static readonly DateTime T0 = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    private static FileEntry File(string path, long length = 10, DateTime? time = null, string? hash = "aa") =>
        new(path, length, time ?? T0, hash);

    private static Snapshot Make(
        FileEntry[]? files = null,
        string[]? emptyDirectories = null,
        UnreadablePath[]? unreadable = null,
        Presence presence = Presence.Present) =>
        Snapshot.Create(Root, presence, files ?? [], emptyDirectories ?? [], unreadable ?? []);

    [Fact]
    public void Equal_files_with_equal_hashes_are_equal_at_content_level()
    {
        DiffResult result = Diff.Compare(Make([File("a.dat"), File("b/c.dat")]), Make([File("a.dat"), File("b/c.dat")]), DiffOptions.ContentExact);

        Assert.True(result.IsEqual);
        Assert.Equal(2, result.Unchanged);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-101")]
    public void Content_level_ignores_the_write_time_and_compares_hashes_case_insensitively()
    {
        Snapshot baseline = Make([File("a.dat", hash: "ABCD")]);
        Snapshot live = Make([File("a.dat", hash: "abcd", time: T0.AddHours(3))]);

        Assert.True(Diff.Compare(baseline, live, DiffOptions.ContentExact).IsEqual);
    }

    [Theory]
    [Trait("Behavior", "BHV-STATUS-102")]
    [InlineData(DiffLevel.Content)]
    [InlineData(DiffLevel.Metadata)]
    public void A_length_difference_is_modified_at_either_level_without_needing_a_hash(DiffLevel level)
    {
        Snapshot baseline = Make([File("a.dat", length: 10, hash: null)]);
        Snapshot live = Make([File("a.dat", length: 11, hash: null)]);

        DiffResult result = Diff.Compare(baseline, live, new DiffOptions(level, TimeSpan.Zero));

        Assert.Equal("a.dat", Assert.Single(result.Modified).RelativePath);
        Assert.False(result.Indeterminate);
        Assert.False(result.IsEqual);
    }

    [Theory]
    [Trait("Behavior", "BHV-STATUS-103")]
    [InlineData(null, "aa")]
    [InlineData("aa", null)]
    [InlineData(null, null)]
    public void A_missing_hash_at_content_level_is_indeterminate_never_equal(string? baselineHash, string? liveHash)
    {
        DiffResult result = Diff.Compare(Make([File("a.dat", hash: baselineHash)]), Make([File("a.dat", hash: liveHash)]), DiffOptions.ContentExact);

        Assert.True(result.Indeterminate);
        Assert.Empty(result.Modified);
        Assert.Equal(0, result.Unchanged);
        Assert.False(result.IsEqual);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-104")]
    public void Metadata_level_treats_a_time_difference_within_the_tolerance_as_equal_and_one_tick_beyond_as_modified()
    {
        TimeSpan tolerance = TimeSpan.FromSeconds(2);
        DiffOptions options = new(DiffLevel.Metadata, tolerance);
        Snapshot baseline = Make([File("a.dat", hash: null)]);

        Assert.True(Diff.Compare(baseline, Make([File("a.dat", time: T0 + tolerance, hash: null)]), options).IsEqual);
        Assert.True(Diff.Compare(baseline, Make([File("a.dat", time: T0 - tolerance, hash: null)]), options).IsEqual);
        Assert.Single(Diff.Compare(baseline, Make([File("a.dat", time: T0 + tolerance + TimeSpan.FromTicks(1), hash: null)]), options).Modified);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-105")]
    public void The_manifest_preset_compares_times_exactly_so_one_tick_is_modified()
    {
        Snapshot baseline = Make([File("a.dat", hash: null)]);

        Assert.True(Diff.Compare(baseline, Make([File("a.dat", hash: null)]), DiffOptions.ManifestMetadata).IsEqual);
        Assert.Single(Diff.Compare(baseline, Make([File("a.dat", time: T0.AddTicks(1), hash: null)]), DiffOptions.ManifestMetadata).Modified);
    }

    [Theory]
    [Trait("Behavior", "BHV-STATUS-106")]
    [InlineData("Save.dat", "save.dat")]
    [InlineData("Dir/CAF\u00c9.dat", "dir/caf\u00e9.dat")]
    public void A_case_only_rename_is_the_same_path_never_added_and_removed(string baselinePath, string livePath)
    {
        DiffResult result = Diff.Compare(Make([File(baselinePath)]), Make([File(livePath)]), DiffOptions.ContentExact);

        Assert.Empty(result.Added);
        Assert.Empty(result.Removed);
        Assert.Equal(1, result.Unchanged);
        Assert.True(result.IsEqual);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public void An_NFC_and_an_NFD_spelling_are_two_paths_because_NTFS_keeps_both_names()
    {
        DiffResult result = Diff.Compare(Make([File("caf\u00e9.dat")]), Make([File("cafe\u0301.dat")]), DiffOptions.ContentExact);

        Assert.Equal(["cafe\u0301.dat"], result.Added);
        Assert.Equal(["caf\u00e9.dat"], result.Removed);
        Assert.False(result.IsEqual);
    }

    [Fact]
    public void A_path_only_live_is_added_with_the_live_spelling_and_a_path_only_in_the_baseline_is_removed_with_its_own()
    {
        DiffResult result = Diff.Compare(Make([File("Old.dat"), File("both.dat")]), Make([File("New.dat"), File("both.dat")]), DiffOptions.ContentExact);

        Assert.Equal(["New.dat"], result.Added);
        Assert.Equal(["Old.dat"], result.Removed);
        Assert.Equal(1, result.Unchanged);
    }

    [Fact]
    public void A_modified_file_carries_the_live_spelling_and_both_entries()
    {
        FileEntry baselineEntry = File("Save.dat", hash: "aa");
        FileEntry liveEntry = File("save.dat", hash: "bb");

        DiffResult result = Diff.Compare(Make([baselineEntry]), Make([liveEntry]), DiffOptions.ContentExact);

        ModifiedFile modified = Assert.Single(result.Modified);
        Assert.Equal("save.dat", modified.RelativePath);
        Assert.Same(baselineEntry, modified.Baseline);
        Assert.Same(liveEntry, modified.Live);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-107")]
    public void An_empty_directory_on_one_side_only_counts_as_added_or_removed()
    {
        DiffResult added = Diff.Compare(Make([File("a.dat")]), Make([File("a.dat")], emptyDirectories: ["slot2"]), DiffOptions.ContentExact);
        DiffResult removed = Diff.Compare(Make([File("a.dat")], emptyDirectories: ["slot2"]), Make([File("a.dat")]), DiffOptions.ContentExact);
        DiffResult same = Diff.Compare(Make(emptyDirectories: ["slot2"]), Make(emptyDirectories: ["SLOT2"]), DiffOptions.ContentExact);

        Assert.Equal(["slot2"], added.Added);
        Assert.Equal(["slot2"], removed.Removed);
        Assert.True(same.IsEqual);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-108")]
    public void Any_unreadable_live_path_makes_the_result_indeterminate_even_when_everything_else_is_equal()
    {
        Snapshot live = Make([File("a.dat")], unreadable: [new UnreadablePath("slot1", UnreadableReason.AccessDenied)]);

        DiffResult result = Diff.Compare(Make([File("a.dat")]), live, DiffOptions.ContentExact);

        Assert.True(result.Indeterminate);
        Assert.False(result.IsEqual);
        Assert.Equal(1, result.Unchanged);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-109")]
    public void Two_snapshots_with_nothing_in_them_are_equal_but_a_live_snapshot_with_only_an_unreadable_path_never_is()
    {
        Assert.True(Diff.Compare(Make(), Make(), DiffOptions.ContentExact).IsEqual);
        Assert.True(Diff.Compare(Make(presence: Presence.Missing), Make(presence: Presence.Missing), DiffOptions.ContentExact).IsEqual);

        Snapshot unreadableOnly = Make(unreadable: [new UnreadablePath(".", UnreadableReason.AccessDenied)]);
        Assert.False(Diff.Compare(Make(), unreadableOnly, DiffOptions.ContentExact).IsEqual);
        Assert.False(Diff.Compare(unreadableOnly, unreadableOnly, DiffOptions.ContentExact).IsEqual);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-110")]
    public void A_missing_live_folder_shows_every_baseline_file_as_removed()
    {
        DiffResult result = Diff.Compare(Make([File("b.dat"), File("a.dat")]), Make(presence: Presence.Missing), DiffOptions.ContentExact);

        Assert.Equal(["a.dat", "b.dat"], result.Removed);
        Assert.Empty(result.Added);
        Assert.Empty(result.Modified);
        Assert.False(result.IsEqual);
    }

    [Fact]
    public void Added_removed_and_modified_come_back_sorted_by_ordinal_path()
    {
        Snapshot baseline = Make([File("z.dat"), File("B.dat"), File("m1.dat", hash: "aa"), File("m0.dat", hash: "aa")]);
        Snapshot live = Make([File("b2.dat"), File("A.dat"), File("m1.dat", hash: "bb"), File("m0.dat", hash: "bb")]);

        DiffResult result = Diff.Compare(baseline, live, DiffOptions.ContentExact);

        Assert.Equal(["A.dat", "b2.dat"], result.Added);
        Assert.Equal(["B.dat", "z.dat"], result.Removed);
        Assert.Equal(["m0.dat", "m1.dat"], result.Modified.Select(m => m.RelativePath));
    }
}
