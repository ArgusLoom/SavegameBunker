using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// How a save folder is scanned, how it is compared with the newest backup, and which comparison
/// results make a bulk run back a game up. Asserted through <see cref="IStatusDriver"/> only. The
/// comparison and the bulk rules are pure truth tables, so their tests build in-memory values and
/// touch no filesystem; the scan tests build their save folders inside the test's own
/// <see cref="TestWorld"/>. Wording is not part of the contract: a verdict is a
/// <see cref="ComparisonKind"/>, and a bulk run closes with a <see cref="BulkOutcome"/> shape.
/// </summary>
public abstract class StatusContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    // ---------------------------------------------------------------------------------------------
    // Comparison: a pure truth table over a save snapshot and a list of archives.
    // ---------------------------------------------------------------------------------------------

    /// <summary>An archive named the way the app names one, so its name kind and its file name agree.</summary>
    private static ArchiveInfo Archive(DateTime takenAt, string fileName = "a.zip") =>
        new(fileName, takenAt, 100, fileName.Contains("-partial", StringComparison.Ordinal)
            ? ArchiveNameKind.Partial
            : ArchiveNameKind.Plain);

    private static SaveSnapshot Found(DateTime? lastModified) => new(SaveKind.Found, 1, 10, lastModified, false);

    private static SaveSnapshot NoSaves() => new(SaveKind.NoSaves, 0, 0, null, false);

    private static SaveSnapshot PathError() => new(SaveKind.PathError, 0, 0, null, false);

    [Fact]
    [Trait("Behavior", "BHV-STATUS-001")]
    [Trait("Slice", "Status")]
    public void Unreachable_backup_folder_returns_BackupFolderNotAvailable_even_with_found_saves_and_backups()
    {
        var driver = CreateDriver();
        var save = new SaveSnapshot(SaveKind.Found, 3, 300, DateTime.Now, false);
        var backups = new[] { Archive(DateTime.Now) };

        var comparison = driver.Compare(save, backupRootReachable: false, backups);

        Assert.Equal(ComparisonKind.BackupFolderNotAvailable, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-002")]
    [Trait("Slice", "Status")]
    public void Found_saves_with_a_strictly_later_backup_returns_UpToDate_and_carries_its_TakenAt()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);
        var takenAt = lastModified.AddMinutes(5);

        var comparison = driver.Compare(Found(lastModified), true, [Archive(takenAt)]);

        Assert.Equal(ComparisonKind.UpToDate, comparison.Kind);
        Assert.Equal(takenAt, comparison.NewestTakenAt);
    }

    // A -partial archive (its backup skipped unreadable files) never makes the game up to date:
    // the verdict comes from the newest complete archive, or from the partial one's own verdict.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-003")]
    [Trait("Slice", "Status")]
    public void A_newer_partial_archive_does_not_make_the_game_up_to_date()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);
        var save = Found(lastModified);
        var partial = Archive(lastModified.AddMinutes(5), "2026-08-01_120500-partial.zip");
        var older = Archive(lastModified.AddDays(-1), "2026-07-31_120000.zip");

        Assert.Equal(ComparisonKind.LastBackupPartial, driver.Compare(save, true, [partial, older]).Kind);

        // Only a partial archive after the last change: its own verdict (never "never backed up",
        // never a zero-length "changed since"), naming that archive.
        var onlyPartial = driver.Compare(save, true, [partial]);
        Assert.Equal(ComparisonKind.LastBackupPartial, onlyPartial.Kind);
        Assert.Equal(partial.TakenAt, onlyPartial.NewestTakenAt);
        Assert.True(driver.NeedsBackup(onlyPartial.Kind));
    }

    // Restoring a -partial archive newer than every complete one must not yield a negative
    // "changed since backup" duration.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-004")]
    [Trait("Slice", "Status")]
    public void After_restoring_a_partial_archive_the_elapsed_time_is_never_negative()
    {
        var driver = CreateDriver();
        var partialAt = new DateTime(2026, 11, 10);
        var save = Found(partialAt.AddMinutes(-1));
        var partial = Archive(partialAt, "2026-11-10_000000-partial.zip");
        var complete = Archive(new DateTime(2026, 11, 1), "2026-11-01_000000.zip");

        var comparison = driver.Compare(save, true, [partial, complete], restoredArchiveTakenAt: partialAt);

        Assert.NotEqual(ComparisonKind.UpToDate, comparison.Kind);
        // A span exists exactly for a "changed since backup" verdict (IStatusDriver), so a missing span
        // cannot satisfy the test for such a verdict, and a span on any other verdict is wrong.
        if (comparison.Kind == ComparisonKind.SavesChangedSinceBackup)
        {
            Assert.NotNull(comparison.Elapsed);
            Assert.True(comparison.Elapsed.Value >= TimeSpan.Zero);
        }
        else
        {
            Assert.Null(comparison.Elapsed);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-005")]
    [Trait("Slice", "Status")]
    public void Found_saves_with_a_backup_taken_at_exactly_LastModified_returns_UpToDate()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);

        var comparison = driver.Compare(Found(lastModified), true, [Archive(lastModified)]);

        Assert.Equal(ComparisonKind.UpToDate, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-006")]
    [Trait("Slice", "Status")]
    public void Found_saves_with_a_backup_one_tick_earlier_returns_SavesChangedSinceBackup_with_elapsed()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);
        var takenAt = lastModified.AddTicks(-1);

        var comparison = driver.Compare(Found(lastModified), true, [Archive(takenAt)]);

        Assert.Equal(ComparisonKind.SavesChangedSinceBackup, comparison.Kind);
        Assert.Equal(takenAt, comparison.NewestTakenAt);
        Assert.Equal(lastModified - takenAt, comparison.Elapsed);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-007")]
    [Trait("Slice", "Status")]
    public void Found_saves_with_an_empty_backup_list_returns_NeverBackedUp_with_no_newest_timestamp()
    {
        var driver = CreateDriver();

        var comparison = driver.Compare(Found(DateTime.Now), true, []);

        Assert.Equal(ComparisonKind.NeverBackedUp, comparison.Kind);
        Assert.Null(comparison.NewestTakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-008")]
    [Trait("Slice", "Status")]
    public void NoSaves_with_an_empty_backup_list_returns_NoSaveData_with_no_newest_timestamp()
    {
        var driver = CreateDriver();

        var comparison = driver.Compare(NoSaves(), true, []);

        Assert.Equal(ComparisonKind.NoSaveData, comparison.Kind);
        Assert.Null(comparison.NewestTakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-009")]
    [Trait("Slice", "Status")]
    public void NoSaves_with_a_backup_available_returns_NoSaveData_but_still_carries_the_newest_TakenAt()
    {
        var driver = CreateDriver();
        var takenAt = DateTime.Now;

        var comparison = driver.Compare(NoSaves(), true, [Archive(takenAt)]);

        Assert.Equal(ComparisonKind.NoSaveData, comparison.Kind);
        Assert.NotNull(comparison.NewestTakenAt);
        Assert.Equal(takenAt, comparison.NewestTakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-010")]
    [Trait("Slice", "Status")]
    public void PathError_folds_into_NoSaveData_with_no_backups()
    {
        var driver = CreateDriver();

        var comparison = driver.Compare(PathError(), true, []);

        Assert.Equal(ComparisonKind.NoSaveData, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-011")]
    [Trait("Slice", "Status")]
    public void PathError_folds_into_NoSaveData_and_still_carries_the_newest_TakenAt_when_backups_exist()
    {
        var driver = CreateDriver();
        var takenAt = DateTime.Now;

        var comparison = driver.Compare(PathError(), true, [Archive(takenAt)]);

        Assert.Equal(ComparisonKind.NoSaveData, comparison.Kind);
        Assert.Equal(takenAt, comparison.NewestTakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-012")]
    [Trait("Slice", "Status")]
    public void Found_with_a_null_LastModified_folds_into_NoSaveData_rather_than_throwing()
    {
        var driver = CreateDriver();

        var comparison = driver.Compare(new SaveSnapshot(SaveKind.Found, 0, 0, null, false), true, []);

        Assert.Equal(ComparisonKind.NoSaveData, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-013")]
    [Trait("Slice", "Status")]
    public void Two_archives_sharing_a_TakenAt_reads_position_zero_and_never_the_last_element()
    {
        var driver = CreateDriver();
        var sharedTakenAt = new DateTime(2026, 8, 1, 12, 0, 0);
        var save = Found(sharedTakenAt.AddMinutes(-10));
        // Supplied newest-first, as the listing guarantees; a stray read of the last element here would
        // still land on an equal TakenAt, so the next test holds the real risk.
        var backups = new[] { Archive(sharedTakenAt, "b.zip"), Archive(sharedTakenAt, "a.zip") };

        var comparison = driver.Compare(save, true, backups);

        Assert.Equal(backups[0].TakenAt, comparison.NewestTakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-014")]
    [Trait("Slice", "Status")]
    public void Given_a_list_supplied_newest_first_the_result_never_reads_the_last_element()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);
        var newest = lastModified.AddMinutes(10);
        var oldest = lastModified.AddDays(-30);
        var backups = new[] { Archive(newest, "newest.zip"), Archive(oldest, "oldest.zip") };

        var comparison = driver.Compare(Found(lastModified), true, backups);

        Assert.Equal(newest, comparison.NewestTakenAt);
        Assert.NotEqual(oldest, comparison.NewestTakenAt);
    }

    // The misleading-verdict scenario: a restore writes a fresh safety backup (newest, taken just now)
    // before overwriting the saves with an OLDER archive (restoredAt). The restored files' old
    // timestamps make the saves look older than that safety backup, which alone would read as up to
    // date, but the newest backup holds the different, newer content, not what is on disk now.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-015")]
    [Trait("Slice", "Status")]
    public void Restoring_an_older_archive_reports_SavesChangedSinceBackup_against_the_newer_safety_backup_despite_the_mtime_comparison_alone_reading_UpToDate()
    {
        var driver = CreateDriver();
        var restoredAt = new DateTime(2026, 1, 1, 0, 0, 0);
        var newestTakenAt = restoredAt.AddDays(300);

        var comparison = driver.Compare(Found(restoredAt), true, [Archive(newestTakenAt)], restoredArchiveTakenAt: restoredAt);

        Assert.Equal(ComparisonKind.SavesChangedSinceBackup, comparison.Kind);
        Assert.Equal(newestTakenAt, comparison.NewestTakenAt);
        Assert.Equal(newestTakenAt - restoredAt, comparison.Elapsed);
    }

    // Restoring whatever is already the newest backup must not be affected by the restored-archive
    // hint: the disk content genuinely matches the newest backup.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-016")]
    [Trait("Slice", "Status")]
    public void Restoring_the_newest_archive_itself_still_returns_UpToDate()
    {
        var driver = CreateDriver();
        var takenAt = new DateTime(2026, 1, 1, 0, 0, 0);

        var comparison = driver.Compare(Found(takenAt), true, [Archive(takenAt)], restoredArchiveTakenAt: takenAt);

        Assert.Equal(ComparisonKind.UpToDate, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-017")]
    [Trait("Slice", "Status")]
    public void A_null_restoredArchiveTakenAt_leaves_the_plain_mtime_comparison_unaffected()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);

        var comparison = driver.Compare(Found(lastModified), true, [Archive(lastModified.AddMinutes(5))], restoredArchiveTakenAt: null);

        Assert.Equal(ComparisonKind.UpToDate, comparison.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-018")]
    [Trait("Slice", "Status")]
    public void Compare_called_twice_with_equal_inputs_returns_two_equal_results()
    {
        var driver = CreateDriver();
        var lastModified = new DateTime(2026, 8, 1, 12, 0, 0);
        var backups = new[] { Archive(lastModified.AddMinutes(5)) };

        var first = driver.Compare(Found(lastModified), true, backups);
        var second = driver.Compare(Found(lastModified), true, backups);

        Assert.Equal(first, second);
    }

    // ---------------------------------------------------------------------------------------------
    // Save-status scan: what a real save folder holds, as the status row reports it.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Writes a catalog with one game whose save folder template is <paramref name="saveDir"/>.</summary>
    private static string CatalogFor(TestWorld world, string saveDir) =>
        world.WriteCatalog(world.BackupRoot, (GameId, DisplayName, saveDir));

    /// <summary>Writes a file of <paramref name="bytes"/> bytes into the game's save folder.</summary>
    private static string WriteSave(TestWorld world, string relativePath, int bytes, DateTime? lastWriteUtc = null) =>
        world.WriteFile(Path.Combine("saves", GameId, relativePath), new string('x', bytes), lastWriteUtc);

    [Fact]
    [Trait("Behavior", "BHV-STATUS-019")]
    [Trait("Slice", "Status")]
    public async Task A_directory_holding_three_files_reports_found_with_their_total_size_and_newest_write_time()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "a.dat", 10, new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc));
        WriteSave(world, "b.dat", 20, new DateTime(2026, 5, 1, 10, 0, 1, DateTimeKind.Utc));
        var newest = WriteSave(world, "c.dat", 30, new DateTime(2026, 5, 2, 10, 0, 0, DateTimeKind.Utc));
        var newestWrite = File.GetLastWriteTime(newest);

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Equal(3, status.FileCount);
        Assert.Equal(60, status.TotalBytes);
        Assert.NotNull(status.LastModified);
        Assert.Equal(newestWrite, status.LastModified!.Value, TimeSpan.FromSeconds(2));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-020")]
    [Trait("Slice", "Status")]
    public async Task Files_in_nested_subdirectories_are_included_in_the_totals()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "top.dat", 5);
        WriteSave(world, Path.Combine("nested", "deeper", "bottom.dat"), 7);

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Equal(2, status.FileCount);
        Assert.Equal(12, status.TotalBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-021")]
    [Trait("Slice", "Status")]
    public async Task A_resolved_directory_that_does_not_exist_reports_no_saves_with_zero_counts()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var missing = world.Root.Combine("does-not-exist");

        var status = await driver.GetStatusAsync(CatalogFor(world, missing), GameId);

        Assert.Equal(SaveKind.NoSaves, status.SaveKind);
        Assert.Equal(0, status.FileCount);
        Assert.Equal(0, status.TotalBytes);
        Assert.Null(status.LastModified);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-022")]
    [Trait("Slice", "Status")]
    public async Task A_resolved_directory_that_exists_but_is_empty_reports_no_saves_with_zero_counts()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.NoSaves, status.SaveKind);
        Assert.Equal(0, status.FileCount);
        Assert.Equal(0, status.TotalBytes);
        Assert.Null(status.LastModified);
    }

    // A template that cannot be resolved is a configuration mistake the user has to fix, so it must
    // never read as the unremarkable "no saves yet". The engine's explanation text is wording and not
    // part of the contract: the kind alone says what is wrong.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-023")]
    [Trait("Slice", "Status")]
    public async Task A_template_the_resolver_rejects_reports_a_path_error_and_never_no_saves()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();

        var status = await driver.GetStatusAsync(CatalogFor(world, "%NOT_A_REAL_VARIABLE%/saves"), GameId);

        Assert.Equal(SaveKind.PathError, status.SaveKind);
        Assert.NotEqual(SaveKind.NoSaves, status.SaveKind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-024")]
    [Trait("Slice", "Status")]
    public async Task A_subdirectory_the_process_cannot_enumerate_still_reports_the_files_it_could_read()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "readable.dat", 10);
        LayoutGenerator.DenyReadSubfolderOnly(saveDir, "locked");

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Equal(1, status.FileCount);
        Assert.Equal(10, status.TotalBytes);
    }

    // A link is never followed, so a junction pointing back at its own parent cannot make the walk loop.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-025")]
    [Trait("Slice", "Status")]
    public async Task A_self_referencing_directory_junction_is_not_followed_so_the_walk_terminates()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Junction(world.Root.Path) is { } why)
            Assert.Skip(why);
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, Path.Combine("sub", "real.dat"), 10);
        LayoutGenerator.Junction(world.Root, Path.Combine("saves", GameId, "sub", "loop"), saveDir);

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Equal(1, status.FileCount);
    }

    // The limits are strictly greater than: a save set exactly at either limit is not flagged.
    [Theory]
    [InlineData(20_000, 0, false)]
    [InlineData(20_001, 0, true)]
    [InlineData(0, 5L * 1024 * 1024 * 1024, false)]
    [InlineData(0, 5L * 1024 * 1024 * 1024 + 1, true)]
    [Trait("Behavior", "BHV-STATUS-026")]
    [Trait("Slice", "Status")]
    public void Oversized_thresholds_are_strictly_greater_than_not_greater_or_equal(long files, long bytes, bool expected)
    {
        var driver = CreateDriver();

        Assert.Equal(expected, driver.IsOversized(files, bytes));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-027")]
    [Trait("Slice", "Status")]
    public async Task Scanning_the_same_unchanged_directory_twice_returns_equal_results()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var catalog = CatalogFor(world, world.SaveDir(GameId));
        WriteSave(world, "a.dat", 10);
        WriteSave(world, Path.Combine("nested", "b.dat"), 20);

        var first = await driver.GetStatusAsync(catalog, GameId);
        var second = await driver.GetStatusAsync(catalog, GameId);

        Assert.Equal(first.FileCount, second.FileCount);
        Assert.Equal(first.TotalBytes, second.TotalBytes);
        Assert.Equal(first.LastModified, second.LastModified);
    }

    // The row must never look more complete than it is: what the scan could not read is reported next
    // to the readable totals, the same unreadable paths a backup of this folder reports.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-028")]
    [Trait("Slice", "Status")]
    public async Task An_unreadable_subdirectory_is_reported_as_a_skipped_path_alongside_the_readable_totals()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "readable.dat", 10);
        LayoutGenerator.DenyReadSubfolderOnly(saveDir, "locked");

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Equal(1, status.FileCount);
        Assert.Equal(["locked"], status.SkippedPaths);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-029")]
    [Trait("Slice", "Status")]
    public async Task A_fully_readable_directory_reports_no_skipped_paths()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "a.dat", 10);

        var status = await driver.GetStatusAsync(CatalogFor(world, saveDir), GameId);

        Assert.Equal(SaveKind.Found, status.SaveKind);
        Assert.Empty(status.SkippedPaths);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-030")]
    [Trait("Slice", "Status")]
    public async Task Scanning_twice_reports_the_same_unreadable_path_both_times()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var saveDir = world.SaveDir(GameId);
        WriteSave(world, "readable.dat", 10);
        LayoutGenerator.DenyReadSubfolderOnly(saveDir, "locked");
        var catalog = CatalogFor(world, saveDir);

        var first = await driver.GetStatusAsync(catalog, GameId);
        var second = await driver.GetStatusAsync(catalog, GameId);

        Assert.Equal(["locked"], first.SkippedPaths);
        Assert.Equal(["locked"], second.SkippedPaths);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-031")]
    [Trait("Slice", "Status")]
    public async Task An_unreadable_save_folder_root_reports_no_saves_with_the_root_as_the_skipped_path()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var saveDir = world.SaveDir(GameId);
        var catalog = CatalogFor(world, saveDir);
        LayoutGenerator.DenyRead(saveDir);

        var status = await driver.GetStatusAsync(catalog, GameId);

        Assert.Equal(SaveKind.NoSaves, status.SaveKind);
        Assert.Equal(["."], status.SkippedPaths);
    }

    // ---------------------------------------------------------------------------------------------
    // Bulk-run rules: which verdicts make a bulk run back a game up, which rows it covers, and how
    // the run closes.
    // ---------------------------------------------------------------------------------------------

    // Exactly the verdicts that leave the user with unprotected saves select a game for a backup; the
    // others cannot be backed up or do not need it. LastBackupPartial is included because a partial
    // archive never covers the current saves. The v1 test pinned five of the six kinds (it also held a
    // transient "still checking" row, which the driver has no kind for).
    [Theory]
    [InlineData(ComparisonKind.UpToDate, false)]
    [InlineData(ComparisonKind.SavesChangedSinceBackup, true)]
    [InlineData(ComparisonKind.NeverBackedUp, true)]
    [InlineData(ComparisonKind.LastBackupPartial, true)]
    [InlineData(ComparisonKind.NoSaveData, false)]
    [InlineData(ComparisonKind.BackupFolderNotAvailable, false)]
    [Trait("Behavior", "BHV-STATUS-032")]
    [Trait("Slice", "Status")]
    public void NeedsBackup_is_true_only_for_changed_never_backed_up_and_last_backup_partial(
        ComparisonKind kind, bool expected)
    {
        var driver = CreateDriver();

        Assert.Equal(expected, driver.NeedsBackup(kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-033")]
    [Trait("Slice", "Status")]
    public void ChangedTargets_keeps_input_order_and_skips_busy_rows()
    {
        var driver = CreateDriver();
        var rows = new[]
        {
            new BulkRow("Alpha", ComparisonKind.SavesChangedSinceBackup),
            new BulkRow("Beta", ComparisonKind.NeverBackedUp),
            new BulkRow("Gamma", ComparisonKind.UpToDate),
            new BulkRow("Delta", ComparisonKind.SavesChangedSinceBackup, IsBusy: true),
        };

        var targets = driver.BulkBackupTargets(rows);

        Assert.Equal(["Alpha", "Beta"], targets);
    }

    // A ticked game is an explicit per-game choice, so its verdict does not filter it; only a busy row is left out.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-034")]
    [Trait("Slice", "Status")]
    public void SelectedTargets_keeps_input_order_and_skips_busy_rows()
    {
        var driver = CreateDriver();
        var rows = new[]
        {
            new BulkRow("Alpha", ComparisonKind.UpToDate, IsSelected: true),
            new BulkRow("Beta", ComparisonKind.NeverBackedUp),
            new BulkRow("Gamma", ComparisonKind.NoSaveData, IsBusy: true, IsSelected: true),
        };

        var targets = driver.BulkSelectedTargets(rows);

        Assert.Equal(["Alpha"], targets);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-035")]
    [Trait("Slice", "Status")]
    public void BackupOutcome_names_the_single_game_when_one_target_succeeds()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkBackupOutcome(["Alpha"], []);

        Assert.True(outcome.Success);
        Assert.Equal(BulkOutcomeKind.SingleSucceeded, outcome.Kind);
        Assert.Equal(["Alpha"], outcome.Names);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-036")]
    [Trait("Slice", "Status")]
    public void BackupOutcome_counts_the_games_when_several_targets_succeed()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkBackupOutcome(["Alpha", "Beta"], []);

        Assert.True(outcome.Success);
        Assert.Equal(BulkOutcomeKind.AllSucceeded, outcome.Kind);
        Assert.Equal(2, outcome.Succeeded);
        Assert.Equal(2, outcome.Attempted);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-037")]
    [Trait("Slice", "Status")]
    public void BackupOutcome_reports_partial_failure_with_counts_and_names()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkBackupOutcome(["Alpha", "Beta", "Gamma"], ["Beta", "Gamma"]);

        Assert.False(outcome.Success);
        Assert.Equal(BulkOutcomeKind.PartialFailure, outcome.Kind);
        Assert.Equal(1, outcome.Succeeded);
        Assert.Equal(3, outcome.Attempted);
        Assert.Equal(["Beta", "Gamma"], outcome.Names);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-038")]
    [Trait("Slice", "Status")]
    public void RestoreOutcome_is_a_cancel_when_nothing_was_restored_and_nothing_failed()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkRestoreOutcome(["Alpha"], 0, [], []);

        Assert.False(outcome.Success);
        Assert.True(outcome.Cancelled);
        Assert.Equal(BulkOutcomeKind.Cancelled, outcome.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-039")]
    [Trait("Slice", "Status")]
    public void RestoreOutcome_failure_wins_over_declined()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkRestoreOutcome(["Alpha", "Beta", "Gamma"], 1, ["Gamma"], ["Beta"]);

        Assert.False(outcome.Success);
        Assert.False(outcome.Cancelled);
        Assert.Equal(BulkOutcomeKind.PartialFailure, outcome.Kind);
        Assert.Equal(1, outcome.Succeeded);
        Assert.Equal(3, outcome.Attempted);
        Assert.Equal(["Gamma"], outcome.Names);
    }

    // A run in which a game was declined must never claim "all" over it: it names the declined games
    // and counts how many were actually restored.
    [Fact]
    [Trait("Behavior", "BHV-STATUS-040")]
    [Trait("Slice", "Status")]
    public void RestoreOutcome_names_declined_games_without_claiming_all()
    {
        var driver = CreateDriver();

        var outcome = driver.BulkRestoreOutcome(["Alpha", "Beta"], 1, [], ["Beta"]);

        Assert.True(outcome.Success);
        Assert.False(outcome.Cancelled);
        Assert.Equal(BulkOutcomeKind.PartialSkipped, outcome.Kind);
        Assert.Equal(1, outcome.Succeeded);
        Assert.Equal(2, outcome.Attempted);
        Assert.Equal(["Beta"], outcome.Names);
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-041")]
    [Trait("Slice", "Status")]
    public void RestoreOutcome_names_the_single_game_or_counts_all()
    {
        var driver = CreateDriver();

        var one = driver.BulkRestoreOutcome(["Alpha"], 1, [], []);
        var all = driver.BulkRestoreOutcome(["Alpha", "Beta"], 2, [], []);

        Assert.True(one.Success);
        Assert.Equal(BulkOutcomeKind.SingleSucceeded, one.Kind);
        Assert.Equal(["Alpha"], one.Names);
        Assert.True(all.Success);
        Assert.Equal(BulkOutcomeKind.AllSucceeded, all.Kind);
        Assert.Equal(2, all.Succeeded);
    }
}
