using System.IO.Compression;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Architecture;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ArchiveStore"/>: lists every archive v1 could list with no migration (BAK-11), reads a
/// manifest fail-closed so a broken v2 archive is never taken for a legacy one (C1, T-04-10), and keeps
/// a read of an oversized or corrupt entry from stalling or crashing the reader (T-04-11).
/// </summary>
public sealed class ArchiveStoreTests : IDisposable
{
    private static readonly GameId Game = GameId.Create("slot-game")!;

    // UTC+2 all year, so a conversion through the clock's zone is visible in every row.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("sgb-plus2", TimeSpan.FromHours(2), "plus2", "plus2");

    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly ArchiveStore _store;

    public ArchiveStoreTests()
    {
        _clock.SetLocalTimeZone(Zone);
        _store = new ArchiveStore(new PhysicalFileOperations(_clock), _clock);
    }

    public void Dispose() => _temp.Dispose();

    private string Root => _temp.Combine("backups");

    private string GameFolder => Path.Combine(Root, Game.Value);

    // ------------------------------------------------------------------ what the backup root is (R2-IN-04, PA-14)

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Behavior", "BHV-BACKUP-346")]
    public void A_backup_root_that_is_null_empty_or_blank_is_not_configured(string? root)
    {
        Assert.Equal(BackupRootPresence.NotConfigured, _store.ProbeRoot(root));
        Assert.False(_store.IsRootReachable(root));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-346")]
    public void An_existing_folder_is_available()
    {
        Directory.CreateDirectory(Root);

        Assert.Equal(BackupRootPresence.Available, _store.ProbeRoot(Root));
        Assert.True(_store.IsRootReachable(Root));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-346")]
    public void A_folder_that_does_not_exist_on_a_connected_volume_is_missing_with_or_without_its_parents_and_nothing_is_created()
    {
        string withParent = _temp.Combine("exists");
        Directory.CreateDirectory(withParent);
        string noParent = _temp.Combine("never", "deeper", "backups");
        string[] before = [.. Directory.EnumerateFileSystemEntries(_temp.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        Assert.Equal(BackupRootPresence.FolderMissing, _store.ProbeRoot(Path.Combine(withParent, "backups")));
        Assert.Equal(BackupRootPresence.FolderMissing, _store.ProbeRoot(noParent));

        Assert.False(_store.IsRootReachable(noParent));
        Assert.Equal(before, Directory.EnumerateFileSystemEntries(_temp.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(_temp.Combine("never")));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-346")]
    public void A_path_on_a_drive_letter_that_is_not_mounted_is_volume_offline()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: windows-paths drive letters exist only on Windows");
        }

        char? free = null;
        for (char letter = 'Z'; letter >= 'D'; letter--)
        {
            if (!Directory.Exists(letter + @":\"))
            {
                free = letter;
                break;
            }
        }

        if (free is not { } unused)
        {
            Assert.Skip("platform: windows-paths every drive letter from D to Z is in use");
            return;
        }

        string path = unused + @":\SavegameBunker\backups";

        Assert.Equal(BackupRootPresence.VolumeOffline, _store.ProbeRoot(path));
        Assert.False(_store.IsRootReachable(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-346")]
    public void A_path_without_a_root_and_a_share_that_does_not_answer_are_volume_offline()
    {
        Assert.Equal(BackupRootPresence.VolumeOffline, _store.ProbeRoot(Path.Combine("no-such-relative-root", "backups")));

        if (OperatingSystem.IsWindows())
        {
            // The loopback address answers at once with "no such share", so the row never waits for a network timeout.
            Assert.Equal(BackupRootPresence.VolumeOffline, _store.ProbeRoot(@"\\127.0.0.1\sgb-no-such-share-" + Guid.NewGuid().ToString("N")[..8] + @"\backups"));
        }
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("|||")]
    [InlineData("C:")]
    [InlineData(@"\\")]
    [InlineData(@"\\?\")]
    [InlineData("::")]
    [Trait("Behavior", "BHV-BACKUP-347")]
    public void No_path_text_makes_the_probe_throw_or_create_anything(string text)
    {
        string[] before = [.. Directory.EnumerateFileSystemEntries(_temp.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        BackupRootPresence plain = _store.ProbeRoot(text);
        BackupRootPresence huge = _store.ProbeRoot(new string('x', 5000));
        BackupRootPresence below = _store.ProbeRoot(Path.Combine(_temp.Root, text, "backups"));

        Assert.True(Enum.IsDefined(plain));
        Assert.True(Enum.IsDefined(huge));
        Assert.True(Enum.IsDefined(below));
        Assert.Equal(before, Directory.EnumerateFileSystemEntries(_temp.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-347")]
    public void A_path_with_invalid_characters_below_an_existing_volume_root_is_missing_like_any_other_absent_folder()
    {
        string invalid = Path.Combine(_temp.Root, "bad\0name", "backups");

        Assert.Equal(BackupRootPresence.FolderMissing, _store.ProbeRoot(invalid));
    }

    // ------------------------------------------------------------------ listing

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-240")]
    public void Every_name_form_v1_listed_is_listed_with_its_kind_instant_and_a_renamed_zip_on_its_write_time()
    {
        // The listing sorts by write time first, and a copied fixture keeps the time the checkout gave it.
        DateTime copied = new(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip"), copied);
        File.SetLastWriteTimeUtc(PlaceFixture("v1", "partial.zip", "2026-12-08_100001-partial.zip"), copied.AddSeconds(1));
        File.SetLastWriteTimeUtc(PlaceFixture("v1", "pre-restore.zip", "2026-12-08_100002-pre-restore.zip"), copied.AddSeconds(2));
        string renamed = PlaceFixture("v1", "renamed-by-user.zip", "my-slot.zip");
        DateTime written = new(2026, 1, 2, 3, 4, 6, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(renamed, written);

        ArchiveListing listing = _store.List(Root, Game);

        Assert.True(listing.Readable);
        Assert.Equal(
            ["2026-12-08_100002-pre-restore.zip", "2026-12-08_100001-partial.zip", "2026-12-08_100000.zip", "my-slot.zip"],
            listing.Archives.Select(a => a.FileName));

        StoredArchive safety = listing.Archives[0];
        Assert.True(safety.IsLegacySafetyCopy);
        Assert.Equal(new DateTime(2026, 12, 8, 10, 0, 2), safety.TakenAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 8, 0, 2, TimeSpan.Zero), safety.Instant);
        Assert.Equal(Game, safety.Game);

        Assert.Equal(ArchiveKind.Partial, listing.Archives[1].Kind);
        Assert.False(listing.Archives[2].IsLegacySafetyCopy);

        StoredArchive other = listing.Archives[3];
        Assert.Null(other.Name);
        Assert.Equal(ArchiveKind.Complete, other.Kind);
        Assert.Equal(written.AddHours(2), other.TakenAt);
        Assert.Equal(new DateTimeOffset(written), other.Instant);
        Assert.Equal(new FileInfo(renamed).Length, other.SizeBytes);
        Assert.Equal(renamed, other.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-241")]
    public void Only_regular_zip_files_directly_in_the_folder_are_listed_and_a_missing_folder_is_readable_and_empty()
    {
        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        File.WriteAllText(Path.Combine(GameFolder, "2026-12-08_100001.zip.tmp"), "x");
        File.WriteAllText(Path.Combine(GameFolder, "2026-12-08_100002.zip.bak"), "x");
        File.WriteAllText(Path.Combine(GameFolder, "notes.txt"), "x");
        Directory.CreateDirectory(Path.Combine(GameFolder, "2026-12-08_100003.zip"));
        File.Copy(Path.Combine(GameFolder, "2026-12-08_100000.zip"), Path.Combine(GameFolder, "2026-12-08_100003.zip", "2026-12-08_100004.zip"));
        string before = FolderState();

        ArchiveListing listing = _store.List(Root, Game);

        Assert.True(listing.Readable);
        Assert.Equal(["2026-12-08_100000.zip"], listing.Archives.Select(a => a.FileName));
        Assert.Equal(before, FolderState());

        ArchiveListing missing = _store.List(_temp.Combine("never-created"), Game);
        ArchiveListing none = _store.List(null, Game);
        ArchiveListing blank = _store.List("  ", Game);

        Assert.All([missing, none, blank], listing =>
        {
            Assert.True(listing.Readable);
            Assert.Empty(listing.Archives);
        });
        Assert.False(Directory.Exists(_temp.Combine("never-created")));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-345")]
    public void An_archive_name_at_the_edge_of_the_date_range_does_not_make_the_whole_folder_unreadable()
    {
        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        PlaceFixture("v1", "plain.zip", "0001-01-01_000000.zip");
        PlaceFixture("v1", "plain.zip", "9999-12-31_235959.zip");

        ArchiveListing listing = _store.List(Root, Game);

        Assert.True(listing.Readable);
        Assert.Equal(3, listing.Archives.Count);
        Assert.Contains(listing.Archives, a => a.FileName == "0001-01-01_000000.zip");
        Assert.Contains(listing.Archives, a => a.FileName == "9999-12-31_235959.zip");
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-242")]
    public void A_folder_that_cannot_be_listed_is_reported_unreadable_never_as_no_backups()
    {
        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");

        using (SnapshotWalkerTests.DenyRead(GameFolder))
        {
            ArchiveListing listing = _store.List(Root, Game);

            Assert.False(listing.Readable);
            Assert.Empty(listing.Archives);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-243")]
    public void An_archive_another_program_holds_open_is_still_listed_because_listing_opens_nothing()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock Linux advisory locks do not block a second open");
        }

        string path = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        using FileStream hold = new(path, FileMode.Open, FileAccess.Read, FileShare.None);

        ArchiveListing listing = _store.List(Root, Game);

        StoredArchive archive = Assert.Single(listing.Archives);
        Assert.Equal(new FileInfo(path).Length, archive.SizeBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-244")]
    public void Order_is_newest_first_by_time_then_by_sequence_as_a_number_then_by_path_descending()
    {
        PlaceFixture("v1", "plain.zip", "2026-07-25_143012.zip");
        PlaceFixture("v1", "plain.zip", "2026-07-25_143012-2.zip");
        PlaceFixture("v1", "plain.zip", "2026-07-25_143012-10.zip");
        PlaceFixture("v1", "plain.zip", "2026-07-26_090000.zip");
        string a = PlaceFixture("v1", "plain.zip", "a.zip");
        string b = PlaceFixture("v1", "plain.zip", "b.zip");
        DateTime sameTime = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(a, sameTime);
        File.SetLastWriteTimeUtc(b, sameTime);

        // One write time for every file, so the order below is the tie-break the name stamp and the path give.
        foreach (string path in Directory.GetFiles(GameFolder))
        {
            File.SetLastWriteTimeUtc(path, sameTime);
        }

        ArchiveListing listing = _store.List(Root, Game);

        Assert.Equal(
            [
                "2026-07-26_090000.zip",
                "2026-07-25_143012-10.zip",
                "2026-07-25_143012-2.zip",
                "2026-07-25_143012.zip",
                "b.zip",
                "a.zip",
            ],
            listing.Archives.Select(archive => archive.FileName));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-334")]
    public void The_published_file_time_decides_newest_and_a_name_stamp_that_runs_backwards_does_not()
    {
        // A zone change west or the repeated hour of daylight saving time: the archive taken last carries the earlier stamp.
        string takenFirst = PlaceFixture("v1", "plain.zip", "2026-10-25_020000.zip");
        string takenLast = PlaceFixture("v1", "plain.zip", "2026-10-25_010000.zip");
        File.SetLastWriteTimeUtc(takenFirst, new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(takenLast, new DateTime(2026, 10, 25, 1, 0, 0, DateTimeKind.Utc));

        ArchiveListing listing = _store.List(Root, Game);

        Assert.Equal(["2026-10-25_010000.zip", "2026-10-25_020000.zip"], listing.Archives.Select(a => a.FileName));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-364")]
    public void A_v1_backup_with_a_stale_list_is_ordered_by_its_file_time_and_not_by_the_time_its_list_names()
    {
        // The repeated hour: version 1 wrote a backup, and 20 minutes later, after the clock went back, one of restored saves.
        _clock.SetUtcNow(new DateTimeOffset(2027, 1, 11, 0, 0, 0, TimeSpan.Zero));
        string before = PlaceFixture("v1", "plain.zip", "2027-01-10_025000.zip");
        string stale = PlaceFixture("v1-over-v2", "changed-flat.zip", "2027-01-10_021000.zip");
        File.SetLastWriteTimeUtc(before, new DateTime(2027, 1, 10, 0, 50, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(stale, new DateTime(2027, 1, 10, 1, 10, 0, DateTimeKind.Utc));
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_clock), FaultPlan.None);
        ArchiveStore store = new(files, _clock);

        ArchiveListing listing = store.List(Root, Game);
        int opened = files.OpenedForRead.Count;
        ArchiveListing again = store.List(Root, Game);

        Assert.Equal([stale, before], listing.Archives.Select(a => a.FullPath));
        Assert.Equal([stale, before], again.Archives.Select(a => a.FullPath));
        Assert.Equal(opened, files.OpenedForRead.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-334")]
    public async Task File_times_a_sync_reset_do_not_change_the_order_because_the_manifests_decide()
    {
        // Three archives made a second apart; a sync client then wrote them newest first within minutes.
        string[] made = await BackUpAsync(3);
        DateTime synced = Now.AddDays(1);
        for (int i = 0; i < made.Length; i++)
        {
            File.SetLastWriteTimeUtc(made[i], synced.AddMinutes(-i));
        }

        Assert.Equal(made.Reverse(), _store.List(Root, Game).Archives.Select(a => a.FullPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-334")]
    public async Task An_archive_that_cannot_be_opened_is_listed_and_its_order_falls_back_to_the_file_time()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock Linux advisory locks do not block a second open");
        }

        string[] made = await BackUpAsync(2);
        File.SetLastWriteTimeUtc(made[0], Now.AddMinutes(10));
        File.SetLastWriteTimeUtc(made[1], Now.AddMinutes(5));
        using (new FileStream(made[0], FileMode.Open, FileAccess.Read, FileShare.None))
        using (new FileStream(made[1], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(made, _store.List(Root, Game).Archives.Select(a => a.FullPath));
        }

        // The failed look was not remembered.
        Assert.Equal(made.Reverse(), _store.List(Root, Game).Archives.Select(a => a.FullPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-334")]
    public void Archives_without_a_manifest_count_by_their_name_once_the_file_time_is_more_than_a_day_off()
    {
        _clock.SetUtcNow(new DateTimeOffset(Now));
        string[] made =
        [
            PlaceFixture("v1", "plain.zip", "2026-06-01_100000.zip"),
            PlaceFixture("v1", "plain.zip", "2026-07-01_100000.zip"),
            PlaceFixture("v1", "plain.zip", "2026-08-01_100000.zip"),
        ];
        for (int i = 0; i < made.Length; i++)
        {
            File.SetLastWriteTimeUtc(made[i], Now.AddMinutes(-i));
        }

        Assert.Equal(made.Reverse(), _store.List(Root, Game).Archives.Select(a => a.FullPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-356")]
    public void An_archive_dated_in_the_future_comes_last_and_not_first()
    {
        _clock.SetUtcNow(new DateTimeOffset(Now));
        string future = PlaceFixture("v1", "plain.zip", "2031-01-01_120000.zip");
        File.SetLastWriteTimeUtc(future, new DateTime(2031, 1, 1, 10, 0, 0, DateTimeKind.Utc));
        string older = PlaceFixture("v1", "plain.zip", "2026-12-01_100000.zip");
        File.SetLastWriteTimeUtc(older, new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc));
        string newer = PlaceFixture("v1", "plain.zip", "2026-12-02_100000.zip");
        File.SetLastWriteTimeUtc(newer, new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc));

        Assert.Equal([newer, older, future], _store.List(Root, Game).Archives.Select(a => a.FullPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-334")]
    public async Task No_archive_is_opened_when_the_file_times_were_reset_more_than_a_day_after_the_names()
    {
        // The copy to a new PC: every file time is new, in the wrong order.
        string[] made = await BackUpAsync(3);
        for (int i = 0; i < made.Length; i++)
        {
            File.SetLastWriteTimeUtc(made[i], Now.AddDays(3).AddMinutes(-i));
        }

        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_clock), FaultPlan.None);
        ArchiveListing listing = new ArchiveStore(files, _clock).List(Root, Game);

        Assert.Equal(made.Reverse(), listing.Archives.Select(a => a.FullPath));
        Assert.Empty(files.OpenedForRead);
    }

    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    // Real v2 archives with their manifests, one a second, oldest first; the file times are the clock's.
    private async Task<string[]> BackUpAsync(int count)
    {
        _clock.SetUtcNow(new DateTimeOffset(Now));
        string saves = _temp.Combine("saves");
        Directory.CreateDirectory(saves);
        await File.WriteAllTextAsync(Path.Combine(saves, "slot.sav"), "x", TestContext.Current.CancellationToken);
        Directory.CreateDirectory(GameFolder);
        PhysicalFileOperations files = new(_clock);
        WalkResult walk = SnapshotWalker.Walk(saves, TestContext.Current.CancellationToken);
        string[] made = new string[count];
        for (int i = 0; i < count; i++)
        {
            StagingResult staged = await new ArchiveWriter(files, _clock).WriteStagingAsync(GameFolder, walk, Game.Value, "x", null, TestContext.Current.CancellationToken);
            made[i] = Path.Combine(GameFolder, ArchiveName.ForBackup(_clock.GetLocalNow(), ArchiveKind.Complete).FileName);
            File.Move(Assert.IsType<StagingResult.Written>(staged).StagingPath, made[i]);
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        return made;
    }

    // ------------------------------------------------------------------ manifest

    [Theory]
    [InlineData("v1", "plain.zip")]
    [InlineData("v1", "partial.zip")]
    [InlineData("v1", "pre-restore.zip")]
    [InlineData("v1", "renamed-by-user.zip")]
    [InlineData("v1", "collision-a.zip")]
    [InlineData("v1", "collision-b.zip")]
    [InlineData("crafted", "empty.zip")]
    [InlineData("crafted", "hostile-names.zip")]
    [InlineData("crafted", "case-pair.zip")]
    [InlineData("crafted", "nfc-nfd.zip")]
    [Trait("Behavior", "BHV-BACKUP-251")]
    public async Task A_v1_or_crafted_archive_without_the_reserved_folder_reads_as_legacy_with_no_manifest(string folder, string fixture)
    {
        PlaceFixture(folder, fixture, "2026-12-08_100000.zip");
        StoredArchive archive = Assert.Single(_store.List(Root, Game).Archives);

        Result<Manifest?> result = await _store.ReadManifestAsync(archive, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.Null(result.Value);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-252")]
    public async Task A_v2_archive_returns_its_parsed_manifest()
    {
        Manifest manifest = SampleManifest();
        PlaceZip("2026-12-08_100000.zip", ("slot1.sav", "data"u8.ToArray()), (".savegamebunker/manifest.json", ManifestJson.Serialize(manifest)));
        StoredArchive archive = Assert.Single(_store.List(Root, Game).Archives);

        Result<Manifest?> result = await _store.ReadManifestAsync(archive, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.NotNull(result.Value);
        Assert.Equal(ManifestJson.Serialize(manifest), ManifestJson.Serialize(result.Value));
    }

    public static TheoryData<string> BrokenReservedFolders =>
    [
        "folder-without-manifest",
        "broken-json",
        "wrong-format",
        "oversized-declared-length",
        "two-manifest-spellings",
        "reserved-name-as-a-file",
    ];

    [Theory]
    [MemberData(nameof(BrokenReservedFolders))]
    [Trait("Behavior", "BHV-BACKUP-253")]
    public async Task An_archive_carrying_the_reserved_folder_with_a_missing_oversized_or_broken_manifest_is_refused_never_read_as_legacy(string shape)
    {
        PlaceZip("2026-12-08_100000.zip", EntriesFor(shape));
        StoredArchive archive = Assert.Single(_store.List(Root, Game).Archives);

        Result<Manifest?> result = await _store.ReadManifestAsync(archive, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveManifestInvalid, result.Error?.Code);
        Assert.Equal([archive.FullPath], result.Error!.Arguments);
    }

    [Theory]
    [InlineData("not a zip at all")]
    [InlineData("")]
    [Trait("Behavior", "BHV-BACKUP-254")]
    public async Task A_file_that_is_not_a_zip_is_ArchiveCorrupt_and_does_not_throw(string content)
    {
        Directory.CreateDirectory(GameFolder);
        await File.WriteAllTextAsync(Path.Combine(GameFolder, "2026-12-08_100000.zip"), content, TestContext.Current.CancellationToken);
        StoredArchive archive = Assert.Single(_store.List(Root, Game).Archives);

        Result<Manifest?> result = await _store.ReadManifestAsync(archive, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveCorrupt, result.Error?.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-255")]
    public async Task A_reserved_folder_in_another_spelling_is_still_the_reserved_folder()
    {
        Manifest manifest = SampleManifest();
        PlaceZip("2026-12-08_100000.zip", (".SaveGameBunker/Manifest.json", ManifestJson.Serialize(manifest)));
        PlaceZip("2026-12-08_100001.zip", (".SAVEGAMEBUNKER/other.txt", "x"u8.ToArray()));
        StoredArchive valid = _store.List(Root, Game).Archives.Single(a => a.FileName == "2026-12-08_100000.zip");
        StoredArchive withoutManifest = _store.List(Root, Game).Archives.Single(a => a.FileName == "2026-12-08_100001.zip");

        Result<Manifest?> read = await _store.ReadManifestAsync(valid, TestContext.Current.CancellationToken);
        Result<Manifest?> refused = await _store.ReadManifestAsync(withoutManifest, TestContext.Current.CancellationToken);

        Assert.NotNull(read.Value);
        Assert.Equal(ErrorCode.ArchiveManifestInvalid, refused.Error?.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-256")]
    public async Task A_missing_archive_and_a_cancelled_token_are_outcomes_not_exceptions()
    {
        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        StoredArchive archive = Assert.Single(_store.List(Root, Game).Archives);
        File.Delete(archive.FullPath);

        Result<Manifest?> missing = await _store.ReadManifestAsync(archive, TestContext.Current.CancellationToken);

        Assert.Equal(ErrorCode.ArchiveNotFound, missing.Error?.Code);

        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        Result<Manifest?> result = await _store.ReadManifestAsync(archive, cancelled.Token);

        Assert.True(result.IsCancelled);
    }

    // ------------------------------------------------------------------ delete

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-257")]
    public async Task Deleting_a_missing_blank_or_folder_path_fails_without_throwing_and_touches_nothing()
    {
        PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        string folderNamedLikeAnArchive = Path.Combine(GameFolder, "2026-12-08_100001.zip");
        Directory.CreateDirectory(folderNamedLikeAnArchive);
        string before = FolderState();

        foreach (string? path in new[] { Path.Combine(GameFolder, "gone.zip"), "", "   ", null, folderNamedLikeAnArchive })
        {
            Result<string> result = await _store.DeleteAsync(path, TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCode.ArchiveNotFound, result.Error?.Code);
        }

        Assert.Equal(before, FolderState());
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-339")]
    public async Task The_staging_name_the_writers_make_is_the_name_the_sweep_removes()
    {
        string archive = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        string staging = ArchiveStore.NewStagingPath(GameFolder);
        await File.WriteAllTextAsync(staging, "x", TestContext.Current.CancellationToken);

        await _store.SweepStagingAsync(GameFolder, TestContext.Current.CancellationToken);

        Assert.False(File.Exists(staging));
        Assert.True(File.Exists(archive));
        Assert.Equal(GameFolder, Path.GetDirectoryName(staging));
        Assert.StartsWith(".", Path.GetFileName(staging), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-341")]
    public async Task A_read_only_staging_file_is_swept_like_any_other()
    {
        string staging = ArchiveStore.NewStagingPath(GameFolder);
        Directory.CreateDirectory(GameFolder);
        await File.WriteAllTextAsync(staging, "x", TestContext.Current.CancellationToken);
        File.SetAttributes(staging, FileAttributes.ReadOnly);

        await _store.SweepStagingAsync(GameFolder, TestContext.Current.CancellationToken);

        Assert.False(File.Exists(staging));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-343")]
    public async Task The_sweep_removes_only_the_exact_staging_name_and_leaves_a_foreign_zip_tmp_alone()
    {
        string archive = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        string stale = ArchiveStore.NewStagingPath(GameFolder);
        string upperHex = Path.Combine(GameFolder, ".0123456789ABCDEF0123456789ABCDEF.zip.tmp");
        string[] foreign =
        [
            Path.Combine(GameFolder, "notes.zip.tmp"),
            Path.Combine(GameFolder, ".autosave.zip.tmp"),
            Path.Combine(GameFolder, "0123456789abcdef0123456789abcdef.zip.tmp"),
            Path.Combine(GameFolder, ".0123456789abcdef0123456789abcde.zip.tmp"),
            Path.Combine(GameFolder, ".0123456789abcdef0123456789abcdef0.zip.tmp"),
            Path.Combine(GameFolder, ".0123456789abcdef0123456789abcdeg.zip.tmp"),
            Path.Combine(GameFolder, "2026-12-08_100001.zip.tmp"),
        ];
        string foreignReadOnly = Path.Combine(GameFolder, "tool-work.zip.tmp");
        foreach (string path in new[] { stale, upperHex, foreignReadOnly }.Concat(foreign))
        {
            await File.WriteAllTextAsync(path, "x", TestContext.Current.CancellationToken);
        }

        File.SetAttributes(foreignReadOnly, FileAttributes.ReadOnly);

        await _store.SweepStagingAsync(GameFolder, TestContext.Current.CancellationToken);

        Assert.False(File.Exists(stale));
        Assert.False(File.Exists(upperHex));
        Assert.All(foreign, path => Assert.True(File.Exists(path), path));
        Assert.True(File.Exists(foreignReadOnly));
        Assert.True(File.Exists(archive));
        Assert.True(File.GetAttributes(foreignReadOnly).HasFlag(FileAttributes.ReadOnly));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-338")]
    public async Task Deleting_a_file_that_is_not_a_zip_is_refused_and_an_upper_case_extension_is_still_an_archive()
    {
        string archive = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.ZIP");
        string notes = Path.Combine(GameFolder, "notes.txt");
        string staging = Path.Combine(GameFolder, ".0123456789abcdef.zip.tmp");
        await File.WriteAllTextAsync(notes, "x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(staging, "x", TestContext.Current.CancellationToken);

        foreach (string path in new[] { notes, staging })
        {
            Result<string> refused = await _store.DeleteAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorCode.ArchiveNotFound, refused.Error?.Code);
            Assert.Equal([path], refused.Error!.Arguments);
            Assert.True(File.Exists(path));
        }

        Result<string> deleted = await _store.DeleteAsync(archive, TestContext.Current.CancellationToken);

        Assert.True(deleted.IsSuccess);
        Assert.False(File.Exists(archive));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-258")]
    public async Task Deleting_an_archive_another_program_holds_open_fails_with_ArchiveLocked_and_keeps_the_file()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock Linux advisory locks do not block a delete");
        }

        string path = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        using FileStream hold = new(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Task<Result<string>> task = _store.DeleteAsync(path, TestContext.Current.CancellationToken);
        await CatalogWorld.AdvanceUntilCompletedAsync(_clock, task, TestContext.Current.CancellationToken);
        Result<string> result = await task;

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveLocked, result.Error?.Code);
        Assert.Equal([path], result.Error!.Arguments);
        Assert.True(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-259")]
    public async Task Deleting_an_archive_removes_exactly_that_file()
    {
        string first = PlaceFixture("v1", "plain.zip", "2026-12-08_100000.zip");
        string second = PlaceFixture("v1", "plain.zip", "2026-12-08_100001.zip");
        string other = Path.Combine(GameFolder, "notes.txt");
        await File.WriteAllTextAsync(other, "x", TestContext.Current.CancellationToken);

        Result<string> result = await _store.DeleteAsync(first, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(first, result.Value);
        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(other));
        Assert.Equal(["2026-12-08_100001.zip"], _store.List(Root, Game).Archives.Select(a => a.FileName));
    }

    // ------------------------------------------------------------------ helpers

    private static Manifest SampleManifest() => Manifest.Create(
        "slot-game",
        "%DOCUMENTS%/Slot Game",
        new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc),
        [new ManifestFile("slot1.sav", 4, new DateTime(2026, 12, 8, 7, 0, 0, DateTimeKind.Utc), new string('a', 64))],
        [],
        [],
        []);

    private static (string Name, byte[] Content)[] EntriesFor(string shape) => shape switch
    {
        "folder-without-manifest" => [(".savegamebunker/other.txt", "x"u8.ToArray())],
        "broken-json" => [(".savegamebunker/manifest.json", "{ this is not json"u8.ToArray())],
        "wrong-format" => [(".savegamebunker/manifest.json", """{"format":"something-else","version":1}"""u8.ToArray())],
        "oversized-declared-length" => [(".savegamebunker/manifest.json", new byte[Manifest.MaxBytes + 1])],
        "two-manifest-spellings" =>
        [
            (".savegamebunker/manifest.json", ManifestJson.Serialize(SampleManifest())),
            (".SaveGameBunker/Manifest.JSON", ManifestJson.Serialize(SampleManifest())),
        ],
        "reserved-name-as-a-file" => [(".savegamebunker", "x"u8.ToArray())],
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private string PlaceFixture(string folder, string fixture, string asName)
    {
        string source = Path.Combine(RepoPaths.Tests, "SavegameBunker.Acceptance", "Fixtures", "archives", folder, fixture);
        Directory.CreateDirectory(GameFolder);
        string target = Path.Combine(GameFolder, asName);
        File.Copy(source, target, overwrite: true);
        return target;
    }

    private string PlaceZip(string fileName, params (string Name, byte[] Content)[] entries)
    {
        Directory.CreateDirectory(GameFolder);
        string path = Path.Combine(GameFolder, fileName);
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, ZipArchiveMode.Create);
        foreach ((string name, byte[] content) in entries)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Fastest);
            using Stream target = entry.Open();
            target.Write(content);
        }

        return path;
    }

    // Names and lengths of everything under the backup root, so a listing that created or changed a thing shows.
    private string FolderState() => string.Join(
        "|",
        Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path) + ":" + (File.Exists(path) ? new FileInfo(path).Length : -1))
            .Order(StringComparer.Ordinal));
}
