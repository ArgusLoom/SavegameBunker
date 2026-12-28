using System.IO.Compression;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Tests.Architecture;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// The verdict precedence of <see cref="StatusEngine"/> (BAK-09, BAK-10, BAK-14; assumptions A1 and A8): one walk
/// that opens nothing, the right baseline (the newest complete v2 manifest, else v1's mtime rule), the session
/// proof, and "not fully checked" for anything that was not read. Worlds hold real backups made through
/// <see cref="EngineServices.Backup"/>, so every manifest is genuine. A row that needs a platform capability skips
/// with a <c>platform:</c> reason on the other leg.
/// </summary>
public sealed class StatusEngineTests : IDisposable
{
    private static readonly GameId Alpha = GameId.Create(BackupWorld.Game)!;

    private readonly BackupWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private async Task<(EngineServices Engine, CatalogLoad Load)> StartAsync() =>
        (_world.Engine(), await _world.LoadAsync());

    private static Task<StatusReport> StatusAsync(EngineServices engine, CatalogLoad load, DateTime? restoredArchiveTakenAt = null) =>
        engine.Status.CheckAsync(load, Alpha, restoredArchiveTakenAt, Ct);

    private static Task<EnsureBackupResult> ButtonAsync(EngineServices engine, CatalogLoad load) =>
        BackupWorld.BackupAsync(engine, load, options: EnsureBackupOptions.ForBackupButton, ct: Ct);

    /// <summary>A real backup, then a minute on the fake clock so the next archive name differs.</summary>
    private async Task<EnsureBackupCreated> BackedUpAsync(EngineServices engine, CatalogLoad load)
    {
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load));
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        return created;
    }

    private string PlaceFixture(string fixture, string asName)
    {
        string source = Path.Combine(RepoPaths.Tests, "SavegameBunker.Acceptance", "Fixtures", "archives", "v1", fixture);
        Directory.CreateDirectory(_world.ArchiveFolder());
        string target = Path.Combine(_world.ArchiveFolder(), asName);
        DateTime newestBefore = Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
        File.Copy(source, target, overwrite: true);

        // The listing orders by write time (BHV-BACKUP-334), so a placed archive is newer than the ones placed
        // or written before it, which is how these rows were written; the copy would keep the fixture's old time.
        File.SetLastWriteTimeUtc(target, (newestBefore == default ? new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc) : newestBefore).AddMinutes(1));
        return target;
    }

    // A v2 archive with a manifest that lists skipped paths, named as a partial one (BAK-01: the name carries the kind).
    private string PlaceV2Partial(string asName, params string[] skippedPaths)
    {
        Manifest manifest = Manifest.Create(
            BackupWorld.Game,
            _world.SaveFolder(),
            _world.Clock.GetUtcNow().UtcDateTime,
            [],
            [],
            [.. skippedPaths.Select(path => new UnreadablePath(path, UnreadableReason.SharingViolation))],
            []);
        Directory.CreateDirectory(_world.ArchiveFolder());
        string target = Path.Combine(_world.ArchiveFolder(), asName);
        DateTime newestBefore = Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
        using (ZipArchive zip = ZipFile.Open(target, ZipArchiveMode.Create))
        {
            using Stream entry = zip.CreateEntry(".savegamebunker/manifest.json").Open();
            entry.Write(ManifestJson.Serialize(manifest));
        }

        File.SetLastWriteTimeUtc(target, (newestBefore == default ? new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc) : newestBefore).AddMinutes(1));
        return target;
    }

    private static void Stamp(string path, DateTime utc) => File.SetLastWriteTimeUtc(path, utc);

    // ------------------------------------------------------------------ a v2 baseline

    [Fact]
    [Trait("Behavior", "BHV-STATUS-120")]
    public async Task After_a_v2_backup_with_nothing_touched_the_game_is_up_to_date_against_that_archive()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("nested/deep.dat", "deep");
        EnsureBackupCreated created = await BackedUpAsync(engine, load);

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(created.Archive.FullPath, report.Newest!.FullPath);
        Assert.Equal(report.Newest.TakenAt, report.Verdict.NewestTakenAt);
        Assert.False(BackupNeed.Of(report.Verdict.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-121")]
    public async Task A_touched_file_is_changed_because_the_manifest_time_is_exact_and_nothing_is_remembered_that_was_not_proven()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string touched = _world.WriteSave("a.dat");
        _world.WriteSave("b.dat");
        await BackedUpAsync(engine, load);
        File.SetLastWriteTimeUtc(touched, File.GetLastWriteTimeUtc(touched).AddSeconds(1));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
        Assert.Equal(0, engine.ProvenEqual.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-122")]
    public async Task A_touched_set_the_backup_press_proved_equal_is_up_to_date_and_a_further_real_edit_is_changed_again()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string touched = _world.WriteSave("a.dat");
        _world.WriteSave("b.dat");
        await BackedUpAsync(engine, load);
        File.SetLastWriteTimeUtc(touched, File.GetLastWriteTimeUtc(touched).AddHours(3));
        Assert.Equal(StatusVerdictKind.Changed, (await StatusAsync(engine, load)).Verdict.Kind);

        Assert.IsType<EnsureBackupReused>(await ButtonAsync(engine, load));
        StatusReport afterReuse = await StatusAsync(engine, load);
        StatusReport afterRestart = await StatusAsync(_world.Engine(), load);
        await File.WriteAllTextAsync(touched, "edited for real", Ct);
        StatusReport afterEdit = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, afterReuse.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.UpToDate, afterRestart.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.Changed, afterEdit.Verdict.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-123")]
    public async Task A_same_length_edit_with_the_time_put_back_reads_up_to_date_at_metadata_level_and_the_backup_button_still_writes_a_new_archive()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat", "AAAAA");
        await BackedUpAsync(engine, load);
        DateTime time = File.GetLastWriteTimeUtc(file);
        await File.WriteAllTextAsync(file, "BBBBB", Ct);
        File.SetLastWriteTimeUtc(file, time);

        StatusReport report = await StatusAsync(engine, load);
        EnsureBackupResult pressed = await ButtonAsync(engine, load);

        // The documented limit of the Metadata level; only Content proves equality, and the skip decision never uses Metadata.
        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.IsType<EnsureBackupCreated>(pressed);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-124")]
    public async Task A_complete_v2_archive_is_the_baseline_even_when_a_legacy_archive_is_newer_and_the_elapsed_time_is_measured_from_it()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        EnsureBackupCreated v2 = await BackedUpAsync(engine, load);
        PlaceFixture("plain.zip", "2026-12-11_090000.zip");
        DateTime halfAnHourAfterTheBackup = new(2026, 12, 11, 8, 30, 0, DateTimeKind.Utc);
        Stamp(file, halfAnHourAfterTheBackup);

        StatusReport report = await StatusAsync(engine, load);

        // The legacy rule would say up to date here (09:00 stamp, 08:30 save); the v2 manifest says changed.
        Assert.Equal(StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.Equal(TimeSpan.FromMinutes(30), report.Verdict.Elapsed);
        Assert.Equal(new DateTime(2026, 12, 11, 9, 0, 0), report.Verdict.NewestTakenAt);
        Assert.NotEqual(v2.Archive.FullPath, report.Newest!.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-139")]
    public async Task A_backup_taken_after_the_clock_was_set_back_is_still_the_newest_and_the_baseline()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat", "first");
        EnsureBackupCreated first = await BackedUpAsync(engine, load);
        await File.WriteAllTextAsync(file, "second", Ct);

        // The local clock goes back an hour (a zone change west, as at the end of daylight saving time; the fake
        // provider cannot move its UTC time backwards), so the second name stamp (07:01:00) is earlier than the first (08:00:00).
        _world.Clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("sgb-minus1", TimeSpan.FromHours(-1), "minus1", "minus1"));
        EnsureBackupCreated second = Assert.IsType<EnsureBackupCreated>(await ButtonAsync(engine, load));

        // The disk stamped both with the real clock; give them the times they have when the world's clock is the real one.
        DateTime taken = _world.Clock.GetUtcNow().UtcDateTime;
        File.SetLastWriteTimeUtc(first.Archive.FullPath, taken.AddMinutes(-1));
        File.SetLastWriteTimeUtc(second.Archive.FullPath, taken);
        StatusReport report = await StatusAsync(engine, load);

        Assert.True(second.Archive.Name.TakenAt < first.Archive.Name.TakenAt);
        Assert.Equal(second.Archive.FullPath, report.Newest!.FullPath);
        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(
            [second.Archive.FullPath, first.Archive.FullPath],
            engine.Archives.List(_world.BackupFolder, Alpha).Archives.Select(archive => archive.FullPath));
    }

    // ------------------------------------------------------------------ the legacy rule, until the first v2 backup

    [Fact]
    [Trait("Behavior", "BHV-STATUS-125")]
    public async Task With_only_legacy_archives_a_stamp_after_the_newest_save_is_up_to_date_and_one_before_it_is_changed()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        PlaceFixture("plain.zip", "2026-12-08_100000.zip");

        Stamp(file, new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc));
        StatusReport upToDate = await StatusAsync(engine, load);
        Stamp(file, new DateTime(2026, 12, 8, 11, 0, 0, DateTimeKind.Utc));
        StatusReport changed = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, upToDate.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.Changed, changed.Verdict.Kind);
        Assert.Equal(TimeSpan.FromHours(1), changed.Verdict.Elapsed);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-126")]
    public async Task The_restored_archive_hint_decides_the_legacy_verdict_and_is_ignored_once_a_v2_baseline_exists()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        PlaceFixture("plain.zip", "2026-12-08_100000.zip");
        PlaceFixture("plain.zip", "2026-12-08_120000.zip");
        Stamp(file, new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc));
        DateTime older = new(2026, 12, 8, 10, 0, 0);

        StatusReport withHint = await StatusAsync(engine, load, older);
        StatusReport withoutHint = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.Changed, withHint.Verdict.Kind);
        Assert.Equal(TimeSpan.FromHours(2), withHint.Verdict.Elapsed);
        Assert.Equal(StatusVerdictKind.UpToDate, withoutHint.Verdict.Kind);

        await BackedUpAsync(engine, load);
        StatusReport withV2 = await StatusAsync(engine, load, older);
        Assert.Equal(StatusVerdictKind.UpToDate, withV2.Verdict.Kind);
    }

    // ------------------------------------------------------------------ partial

    [Fact]
    [Trait("Behavior", "BHV-STATUS-127")]
    public async Task A_newest_partial_archive_over_a_differing_live_set_is_last_backup_partial_and_needs_a_backup()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);
        PlaceFixture("partial.zip", "2026-12-11_090000-partial.zip");
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(3));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
        Assert.Equal(ArchiveKind.Partial, report.Newest!.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-127")]
    public async Task A_newest_partial_archive_does_not_change_an_up_to_date_game_that_equals_its_complete_baseline()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);
        PlaceFixture("partial.zip", "2026-12-11_090000-partial.zip");

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-128")]
    public async Task With_no_complete_v2_archive_a_partial_one_at_or_after_the_save_is_last_backup_partial_by_the_legacy_rule()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        PlaceFixture("partial.zip", "2026-12-08_100001-partial.zip");
        Stamp(file, new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
    }

    // ------------------------------------------------------------------ how many paths a partial archive missed (G16)

    [Fact]
    [Trait("Behavior", "BHV-STATUS-150")]
    public async Task A_newest_v2_partial_archive_says_how_many_paths_it_missed_beside_a_complete_baseline()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);
        PlaceV2Partial("2026-12-11_090000-partial.zip", "locked-a.dat", "sub/locked-b.dat");
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(3));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
        Assert.Equal(2, report.Verdict.SkippedCount);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-150")]
    public async Task A_first_ever_backup_that_was_partial_says_how_many_paths_it_missed_although_the_legacy_rule_decides()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        PlaceV2Partial("2026-12-08_100001-partial.zip", "locked-a.dat", "locked-b.dat", "locked-c.dat");
        Stamp(file, new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
        Assert.Equal(3, report.Verdict.SkippedCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-STATUS-151")]
    public async Task A_newest_v1_partial_archive_gives_no_number_because_it_has_no_manifest(bool withV2Baseline)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        if (withV2Baseline)
        {
            await BackedUpAsync(engine, load);
            PlaceFixture("partial.zip", "2026-12-11_090000-partial.zip");
            File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(3));
        }
        else
        {
            PlaceFixture("partial.zip", "2026-12-08_100001-partial.zip");
            Stamp(file, new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc));
        }

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
        Assert.Null(report.Verdict.SkippedCount);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-151")]
    public async Task A_newest_partial_archive_whose_manifest_cannot_be_read_gives_no_number_and_the_same_verdict()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);
        string partial = Path.Combine(_world.ArchiveFolder(), "2026-12-11_090000-partial.zip");
        DateTime newestBefore = Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Select(File.GetLastWriteTimeUtc).Max();
        await File.WriteAllBytesAsync(partial, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10], Ct);
        File.SetLastWriteTimeUtc(partial, newestBefore.AddMinutes(1));
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(3));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, report.Verdict.Kind);
        Assert.Null(report.Verdict.SkippedCount);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-151")]
    public async Task Every_verdict_that_is_not_a_partial_one_has_no_number()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.BackupFolder);
        StatusReport never = await StatusAsync(engine, load);
        await BackedUpAsync(engine, load);
        StatusReport upToDate = await StatusAsync(engine, load);
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(3));
        StatusReport changed = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NeverBackedUp, never.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.UpToDate, upToDate.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.Changed, changed.Verdict.Kind);
        Assert.All([never, upToDate, changed], report => Assert.Null(report.Verdict.SkippedCount));
    }

    // ------------------------------------------------------------------ a bad archive never fails the status

    [Theory]
    [InlineData("corrupt")]
    [InlineData("broken manifest")]
    [Trait("Behavior", "BHV-STATUS-129")]
    public async Task A_newest_archive_that_cannot_be_read_is_skipped_as_a_baseline_and_the_next_complete_v2_archive_is_used(string kind)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);
        string newer = Path.Combine(_world.ArchiveFolder(), "2026-12-11_090000.zip");
        if (kind == "corrupt")
        {
            await File.WriteAllBytesAsync(newer, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10], Ct);
        }
        else
        {
            await using ZipArchive zip = await ZipFile.OpenAsync(newer, ZipArchiveMode.Create, Ct);
            await using StreamWriter writer = new(await zip.CreateEntry(".savegamebunker/manifest.json").OpenAsync(Ct));
            await writer.WriteAsync("this is not a manifest");
        }

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(newer, report.Newest!.FullPath);
    }

    [Theory]
    [InlineData("corrupt")]
    [InlineData("broken manifest")]
    [Trait("Behavior", "BHV-STATUS-140")]
    public async Task When_the_only_v2_archive_cannot_be_read_the_legacy_rule_does_not_answer_and_the_game_is_not_fully_checked(string kind)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string file = _world.WriteSave("slot.dat");
        EnsureBackupCreated created = await BackedUpAsync(engine, load);
        if (kind == "corrupt")
        {
            await File.WriteAllBytesAsync(created.Archive.FullPath, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10], Ct);
        }
        else
        {
            File.Delete(created.Archive.FullPath);
            await using ZipArchive zip = await ZipFile.OpenAsync(created.Archive.FullPath, ZipArchiveMode.Create, Ct);
            await using StreamWriter writer = new(await zip.CreateEntry(".savegamebunker/manifest.json").OpenAsync(Ct));
            await writer.WriteAsync("this is not a manifest");
        }

        // The save is older than the archive's name stamp, which is exactly what makes v1's mtime rule say "up to date".
        Stamp(file, new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc));

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NotFullyChecked, report.Verdict.Kind);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
        Assert.Equal(created.Archive.FullPath, report.Newest!.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-141")]
    public async Task A_game_that_is_not_in_the_catalog_is_no_save_data_with_a_path_error_and_does_not_throw()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        GameId gone = GameId.Create("no-longer-here")!;

        StatusReport report = await engine.Status.CheckAsync(load, gone, null, Ct);
        long size = await engine.SaveFolders.ComputeSaveDataSizeAsync(load, gone, Ct);

        Assert.Equal(SaveFolderState.PathError, report.Save.State);
        Assert.Equal(StatusVerdictKind.NoSaveData, report.Verdict.Kind);
        Assert.Null(report.Newest);
        Assert.Equal(0, size);
    }

    // ------------------------------------------------------------------ the save side and the precedence above the baseline

    [Fact]
    [Trait("Behavior", "BHV-STATUS-130")]
    public async Task An_unreachable_backup_folder_is_reported_with_the_save_summary_filled_and_wins_over_an_empty_save_folder()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string newest = _world.WriteSave("a.dat", "12345");
        _world.WriteSave("nested/b.dat", "123");
        Stamp(newest, new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc));

        StatusReport report = await StatusAsync(engine, load);
        Directory.Delete(_world.SaveFolder(), recursive: true);
        StatusReport emptyToo = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.BackupFolderNotAvailable, report.Verdict.Kind);
        Assert.Equal(SaveFolderState.Found, report.Save.State);
        Assert.Equal(2, report.Save.FileCount);
        Assert.Equal(8, report.Save.TotalBytes);
        Assert.False(report.Save.Oversized);
        Assert.Empty(report.Save.Unreadable);
        Assert.False(BackupNeed.Of(report.Verdict.Kind));
        Assert.Equal(StatusVerdictKind.BackupFolderNotAvailable, emptyToo.Verdict.Kind);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [Trait("Behavior", "BHV-STATUS-131")]
    public async Task A_missing_or_empty_save_folder_is_no_save_data_with_no_saves_and_zero_counts(string state)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        Directory.CreateDirectory(_world.BackupFolder);
        if (state == "empty")
        {
            Directory.CreateDirectory(Path.Combine(_world.SaveFolder(), "empty-subfolder"));
        }

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NoSaveData, report.Verdict.Kind);
        Assert.Equal(SaveFolderState.NoSaves, report.Save.State);
        Assert.Equal(0, report.Save.FileCount);
        Assert.Equal(0, report.Save.TotalBytes);
        Assert.Null(report.Save.LastModifiedLocal);
        Assert.False(BackupNeed.Of(report.Verdict.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-132")]
    public async Task A_save_folder_template_that_does_not_expand_is_a_path_error_with_no_save_data()
    {
        CatalogLoad load = await _world.LoadTextAsync(BackupWorld.CatalogText(_world.BackupFolder, "%NOT_A_REAL_VARIABLE%/saves"));
        Directory.CreateDirectory(_world.BackupFolder);

        StatusReport report = await StatusAsync(_world.Engine(), load);

        Assert.Equal(SaveFolderState.PathError, report.Save.State);
        Assert.Equal(StatusVerdictKind.NoSaveData, report.Verdict.Kind);
        Assert.Equal(0, report.Save.FileCount);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-133")]
    public async Task A_game_with_saves_and_no_archive_is_never_backed_up()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.BackupFolder);

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NeverBackedUp, report.Verdict.Kind);
        Assert.Null(report.Newest);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-134")]
    public async Task An_unreadable_subfolder_is_not_fully_checked_when_archives_exist_and_never_backed_up_when_none_do()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("locked/hidden.dat");
        Directory.CreateDirectory(_world.BackupFolder);

        StatusReport without;
        using (SnapshotWalkerTests.DenyRead(Path.Combine(_world.SaveFolder(), "locked")))
        {
            without = await StatusAsync(engine, load);
        }

        await BackedUpAsync(engine, load);
        StatusReport with;
        using (SnapshotWalkerTests.DenyRead(Path.Combine(_world.SaveFolder(), "locked")))
        {
            with = await StatusAsync(engine, load);
        }

        Assert.Equal(StatusVerdictKind.NeverBackedUp, without.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.NotFullyChecked, with.Verdict.Kind);
        Assert.True(BackupNeed.Of(with.Verdict.Kind));
        Assert.Equal(SaveFolderState.Found, with.Save.State);
        Assert.Equal(1, with.Save.FileCount);
        Assert.Equal("locked", Assert.Single(with.Save.Unreadable).RelativePath);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-135")]
    public async Task An_unreadable_save_folder_root_is_no_saves_with_the_root_as_skipped_path_and_never_up_to_date()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);

        StatusReport report;
        using (SnapshotWalkerTests.DenyRead(_world.SaveFolder()))
        {
            report = await StatusAsync(engine, load);
        }

        Assert.Equal(SaveFolderState.NoSaves, report.Save.State);
        Assert.Equal(".", Assert.Single(report.Save.Unreadable).RelativePath);
        Assert.Equal(StatusVerdictKind.NotFullyChecked, report.Verdict.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-136")]
    public async Task The_save_summary_counts_the_files_reports_the_newest_write_in_local_time_and_names_the_left_out_folder()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        Directory.CreateDirectory(_world.BackupFolder);
        Stamp(_world.WriteSave("a.dat", "1234567890"), new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc));
        Stamp(_world.WriteSave("nested/b.dat", "12345"), new DateTime(2026, 5, 2, 11, 30, 0, DateTimeKind.Utc));
        _world.WriteSave(".savegamebunker/manifest.json", "{}");

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(2, report.Save.FileCount);
        Assert.Equal(15, report.Save.TotalBytes);
        Assert.Equal(new DateTime(2026, 5, 2, 11, 30, 0), report.Save.LastModifiedLocal);
        Assert.Equal(new BackupNote(BackupNoteKind.LeftOutFolder, ".savegamebunker"), Assert.Single(report.Save.Notes));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-138")]
    public async Task An_archive_folder_that_cannot_be_listed_is_not_never_backed_up_but_an_empty_save_folder_still_reads_no_save_data()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        await BackedUpAsync(engine, load);

        StatusReport unlisted;
        StatusReport empty;
        using (SnapshotWalkerTests.DenyRead(_world.ArchiveFolder()))
        {
            unlisted = await StatusAsync(engine, load);
            File.Delete(Path.Combine(_world.SaveFolder(), "slot.dat"));
            empty = await StatusAsync(engine, load);
        }

        Assert.Equal(StatusVerdictKind.BackupFolderNotAvailable, unlisted.Verdict.Kind);
        Assert.Null(unlisted.Newest);
        Assert.Equal(StatusVerdictKind.NoSaveData, empty.Verdict.Kind);
    }

    // ------------------------------------------------------------------ status only looks

    [Fact]
    [Trait("Behavior", "BHV-STATUS-137")]
    public async Task Status_opens_no_save_file_and_makes_no_mutating_call()
    {
        (EngineServices backups, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("nested/deep.dat", "deep");
        await BackedUpAsync(backups, load);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);
        EngineServices counted = _world.Engine(files);
        string before = ListEverything(_world.BackupFolder);

        // Up to date (a manifest read), changed (a diff) and never backed up (no archive folder) all stay read-only.
        StatusReport equal = await StatusAsync(counted, load);
        File.SetLastWriteTimeUtc(Path.Combine(_world.SaveFolder(), "slot.dat"), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        StatusReport changed = await StatusAsync(counted, load);

        Assert.Equal(StatusVerdictKind.UpToDate, equal.Verdict.Kind);
        Assert.Equal(StatusVerdictKind.Changed, changed.Verdict.Kind);
        Assert.Equal(0, files.OpenedForRead.Count(path => path.StartsWith(_world.SaveFolder(), StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(0, files.MutatingCalls);
        Assert.Equal(before, ListEverything(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-137")]
    public async Task Status_of_a_game_with_no_archive_folder_creates_no_folder()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.BackupFolder);

        await StatusAsync(engine, load);

        Assert.False(Directory.Exists(_world.ArchiveFolder()));
        Assert.Empty(Directory.GetFileSystemEntries(_world.BackupFolder));
    }

    // ------------------------------------------------------------------ the older-archive match (D-04)

    private static readonly DateTime SavedAt = new(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc);

    private void SaveAs(string content, DateTime lastWriteUtc)
    {
        Stamp(_world.WriteSave("slot.dat", content), lastWriteUtc);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-143")]
    public async Task Saves_equal_to_the_third_newest_archive_are_up_to_date_and_name_that_archive()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        SaveAs("one", SavedAt);
        EnsureBackupCreated first = await BackedUpAsync(engine, load);
        SaveAs("two!", SavedAt.AddMinutes(10));
        await BackedUpAsync(engine, load);
        SaveAs("three!!", SavedAt.AddMinutes(20));
        EnsureBackupCreated third = await BackedUpAsync(engine, load);
        SaveAs("one", SavedAt);

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(first.Archive.FullPath, report.Verdict.MatchedArchive!.FullPath);
        Assert.Equal(third.Archive.FullPath, report.Newest!.FullPath);
        Assert.Null(report.Verdict.Elapsed);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-144")]
    public async Task Play_more_than_the_slack_after_every_archive_reads_changed_and_no_manifest_beyond_the_baseline()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        SaveAs("one", SavedAt);
        await BackedUpAsync(engine, load);
        SaveAs("two!", SavedAt.AddMinutes(10));
        EnsureBackupCreated newest = await BackedUpAsync(engine, load);
        StatusReport equal = await StatusAsync(engine, load);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);

        // The newest archive is named 08:01; two hours of play later no archive's instant plus 1 h 1 s reaches the save.
        SaveAs("played", new DateTime(2026, 12, 11, 10, 1, 0, DateTimeKind.Utc));
        StatusReport changed = await StatusAsync(_world.Engine(files), load);

        Assert.Equal(StatusVerdictKind.UpToDate, equal.Verdict.Kind);
        Assert.Null(equal.Verdict.MatchedArchive);
        Assert.Equal(StatusVerdictKind.Changed, changed.Verdict.Kind);
        Assert.Null(changed.Verdict.MatchedArchive);
        Assert.Equal([newest.Archive.FullPath], files.OpenedForRead);
    }

    [Theory]
    [InlineData(21, false)]
    [InlineData(20, true)]
    [Trait("Behavior", "BHV-STATUS-145")]
    public async Task The_search_reads_at_most_20_manifests_beyond_the_baseline_and_a_miss_reads_changed(int others, bool matches)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        SaveAs("match", SavedAt);
        EnsureBackupCreated wanted = await BackedUpAsync(engine, load);
        for (int i = 1; i <= others; i++)
        {
            SaveAs($"other {i}", SavedAt.AddSeconds(i));
            await BackedUpAsync(engine, load);
        }

        SaveAs("match", SavedAt);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);

        StatusReport report = await StatusAsync(_world.Engine(files), load);

        // The baseline is one read, the search at most 20 more; with 21 others the 20th other is the last one read and the match is never reached.
        Assert.Equal(21, files.OpenedForRead.Count);
        Assert.Equal(matches ? StatusVerdictKind.UpToDate : StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.Equal(matches ? wanted.Archive.FullPath : null, report.Verdict.MatchedArchive?.FullPath);
    }

    [Theory]
    [InlineData(0.7, true)]
    [InlineData(3570.0, true)]
    [InlineData(3601.0, true)]
    [InlineData(3602.0, false)]
    [Trait("Behavior", "BHV-STATUS-147")]
    public async Task An_archive_whose_instant_lies_up_to_an_hour_and_a_second_before_the_true_time_still_matches(double secondsAfterTheStamp, bool matches)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();

        // The archive is stamped 08:00:00. A save written 0.7 s after the stamp is what a name stamp truncated to whole
        // seconds looks like; 59 min 30 s is an archive whose ambiguous autumn hour resolved to the earlier instant.
        DateTime restoredWrite = new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc).AddSeconds(secondsAfterTheStamp);
        SaveAs("first", restoredWrite);
        EnsureBackupCreated wanted = await BackedUpAsync(engine, load);
        SaveAs("second, longer", SavedAt);
        await BackedUpAsync(engine, load);
        SaveAs("first", restoredWrite);

        StatusReport report = await StatusAsync(engine, load);

        Assert.Equal(matches ? StatusVerdictKind.UpToDate : StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.Equal(matches ? wanted.Archive.FullPath : null, report.Verdict.MatchedArchive?.FullPath);
    }

    // ------------------------------------------------------------------ a list of files that does not fit its archive (D-04)

    // The game id the lists inside the v1-over-v2 fixtures name, and the names v1.0.2 gave those archives.
    private const string Listed = "fixture-game";
    private const string FlatName = "2026-12-28_203846.zip";
    private const string TreeName = "2026-12-28_203847.zip";

    [Theory]
    [InlineData("changed-flat.zip", FlatName, null)]
    [InlineData("changed-tree.zip", TreeName, null)]
    [InlineData("unchanged.zip", TreeName, "profile/settings.cfg")]
    [InlineData("unchanged-empty-folder.zip", TreeName, null)]
    [Trait("Behavior", "BHV-STATUS-152")]
    public async Task Saves_that_equal_only_a_list_that_does_not_fit_its_archive_are_not_fully_checked_until_a_backup(
        string fixture, string v1Name, string? deleted)
    {
        (EngineServices engine, CatalogLoad load) = await StartListedAsync();
        string placed = PlaceStale(fixture, v1Name);
        await WriteListedStateAsync(engine, placed);
        if (deleted is not null)
        {
            // A v1 backup whose only change is a deleted file.
            await using ZipArchive zip = await ZipFile.OpenAsync(placed, ZipArchiveMode.Update, Ct);
            zip.GetEntry(deleted)!.Delete();
        }

        StatusReport report = await ListedStatusAsync(engine, load);
        EnsureBackupResult pressed = await BackupWorld.BackupAsync(engine, load, Listed, EnsureBackupOptions.ForBackupButton, ct: Ct);
        StatusReport afterwards = await ListedStatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NotFullyChecked, report.Verdict.Kind);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
        Assert.IsType<EnsureBackupCreated>(pressed);
        Assert.Equal(StatusVerdictKind.UpToDate, afterwards.Verdict.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-152")]
    public async Task Saves_that_equal_the_files_of_an_archive_with_a_stale_list_are_not_fully_checked()
    {
        (EngineServices engine, CatalogLoad load) = await StartListedAsync();
        string placed = PlaceStale("changed-flat.zip", FlatName);
        await ZipFile.ExtractToDirectoryAsync(placed, _world.SaveFolder(Listed), Ct);
        Directory.Delete(Path.Combine(_world.SaveFolder(Listed), ".savegamebunker"), recursive: true);

        StatusReport report = await ListedStatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.NotFullyChecked, report.Verdict.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-152")]
    public async Task An_older_archive_that_fits_its_list_answers_behind_a_newer_one_that_does_not()
    {
        // The v2 backup is taken first, on the earlier day the world starts on.
        (EngineServices engine, CatalogLoad load) = (_world.Engine(), await _world.LoadAsync(Listed));
        string placed = PlaceStale("changed-flat.zip", FlatName);
        await WriteListedStateAsync(engine, placed);
        File.Move(placed, placed + ".aside");
        EnsureBackupCreated holds = Assert.IsType<EnsureBackupCreated>(
            await BackupWorld.BackupAsync(engine, load, Listed, ct: Ct));
        File.Move(placed + ".aside", placed);
        Stamp(holds.Archive.FullPath, new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc));

        PassTheFixtureDay();

        StatusReport report = await ListedStatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(placed, report.Newest!.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-152")]
    public async Task The_search_for_an_older_match_does_not_trust_a_list_that_does_not_fit_its_archive()
    {
        (EngineServices engine, CatalogLoad load) = await StartListedAsync();
        string placed = PlaceStale("changed-flat.zip", FlatName);
        await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(_world.SaveFolder(Listed)).FullName, "other.sav"), "newer saves", Ct);
        EnsureBackupCreated newer = Assert.IsType<EnsureBackupCreated>(
            await BackupWorld.BackupAsync(engine, load, Listed, ct: Ct));
        Stamp(newer.Archive.FullPath, new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc));
        Directory.Delete(_world.SaveFolder(Listed), recursive: true);
        await WriteListedStateAsync(engine, placed);

        StatusReport report = await ListedStatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.Null(report.Verdict.MatchedArchive);
        Assert.Equal(newer.Archive.FullPath, report.Newest!.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-152")]
    public async Task A_v1_backup_that_matches_its_list_is_still_the_baseline()
    {
        (EngineServices engine, CatalogLoad load) = await StartListedAsync();
        string placed = PlaceStale("unchanged.zip", TreeName);
        await WriteListedStateAsync(engine, placed);

        StatusReport report = await ListedStatusAsync(engine, load);

        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
    }

    // The clock stands after the day the fixtures' names say, so their archives are not dated ahead.
    private async Task<(EngineServices Engine, CatalogLoad Load)> StartListedAsync()
    {
        PassTheFixtureDay();
        return (_world.Engine(), await _world.LoadAsync(Listed));
    }

    private void PassTheFixtureDay() =>
        _world.Clock.Advance(new DateTimeOffset(2026, 12, 29, 8, 0, 0, TimeSpan.Zero) - _world.Clock.GetUtcNow());

    private static Task<StatusReport> ListedStatusAsync(EngineServices engine, CatalogLoad load) =>
        engine.Status.CheckAsync(load, GameId.Create(Listed)!, null, Ct);

    // A copy of a v1-over-v2 fixture under the name v1 gave it, which is part of what the engine reads.
    private string PlaceStale(string fixture, string v1Name)
    {
        Directory.CreateDirectory(_world.ArchiveFolder(Listed));
        string target = Path.Combine(_world.ArchiveFolder(Listed), v1Name);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", fixture), target);
        Stamp(target, new DateTime(2026, 12, 28, 20, 40, 0, DateTimeKind.Utc));
        return target;
    }

    // The saves as the list inside the archive describes them: its files by name, length and time, and its empty folders.
    private async Task WriteListedStateAsync(EngineServices engine, string archivePath)
    {
        StoredArchive archive = engine.Archives.List(_world.BackupFolder, GameId.Create(Listed)!)
            .Archives.Single(candidate => candidate.FullPath == archivePath);
        Manifest list = (await engine.Archives.ReadManifestAsync(archive, Ct)).Value!;
        foreach (ManifestFile file in list.Files)
        {
            Stamp(_world.WriteSave(file.Path, new string('o', (int)file.Length), Listed), file.LastWriteUtc);
        }

        foreach (string folder in list.EmptyDirectories)
        {
            Directory.CreateDirectory(Path.Combine(_world.SaveFolder(Listed), folder));
        }
    }

    private static string ListEverything(string folder) =>
        string.Join('\n', Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => $"{path}|{(Directory.Exists(path) ? 0 : new FileInfo(path).Length)}"));
}
